using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.VFX;

/// <summary>
/// Runtime owner: simulation resources (ParticleSet, FieldSet), services (input, GPU),
/// frame loop, and render binders. Knows nothing about concrete effects —
/// everything comes from the EffectAsset. No domain branches (fluid/boids).
/// </summary>
public sealed class SimulationWorld : MonoBehaviour
{
    [SerializeField] private EffectAsset effect;
    [SerializeField] private ComputeShader[] passLibrary;
    [SerializeField] private VisualEffect visualEffect;
    [SerializeField] private InputRouter inputRouter;
    [SerializeField] private bool renderParticles = true;
    [SerializeField] private bool logMixStats;
    [SerializeField] private bool useRuntimeCopy;
    [SerializeField] private bool overlayDebugFieldQuads;

    public const int MaxStrokesPerFrame = 64;
    public const int StrokeQueueCapacity = 1024;

    /// <summary>Probe switch (ADR-034 P1): false skips PrimitiveParticleBinder.Execute. No Rebuild needed.</summary>
    public bool RenderParticles
    {
        get => renderParticles;
        set => renderParticles = value;
    }

    public bool LogMixStats
    {
        get => logMixStats;
        set => logMixStats = value;
    }

    public bool OverlayDebugFieldQuads
    {
        get => overlayDebugFieldQuads;
        set => overlayDebugFieldQuads = value;
    }

    private readonly Dictionary<string, bool> debugFieldVisibility =
        new Dictionary<string, bool>(StringComparer.Ordinal);

    private int trailStepIndex;
    private int trailGeneration;
    private float pendingTrailDt;
    private bool trailClockActive;
    private Action<int, int> trailConfirm;
    private bool trailOverrideActive;
    private TrailParams trailOverride;

    public int TrailStepIndex => trailStepIndex;

    public int TrailGeneration => trailGeneration;

    public float PendingTrailDt => pendingTrailDt;

    public void SetTrailOverride(in TrailParams value)
    {
        trailOverride = value;
        trailOverrideActive = true;
    }

    public void ClearTrailOverride()
    {
        trailOverrideActive = false;
    }

    internal TrailParams CurrentTrail()
    {
        if (trailOverrideActive)
        {
            return trailOverride;
        }

        EffectAsset active = Effect;
        return active != null ? active.ResolveTrail() : default;
    }

    public void AdvanceTrailStep(float deltaTime)
    {
        TrailParams trailParams = CurrentTrail();
        EffectAsset active = Effect;
        bool trail = active != null
            && trailParams.Enabled
            && active.ParticleBlendMode == ParticleBlendMode.Mix;
        if (!trail)
        {
            pendingTrailDt = 0f;
            trailClockActive = false;
            return;
        }

        if (!trailClockActive)
        {
            pendingTrailDt = 0f;
            trailClockActive = true;
        }

        if (deltaTime > 0f)
        {
            pendingTrailDt += deltaTime;
            trailStepIndex++;
        }
    }

    public void ConfirmTrailStep(int confirmedStep, int confirmedGeneration)
    {
        if (confirmedGeneration == trailGeneration && confirmedStep == trailStepIndex)
        {
            pendingTrailDt = 0f;
        }
    }

    public void NextTrailGeneration()
    {
        trailGeneration++;
        pendingTrailDt = 0f;
        trailStepIndex = 0;
        trailClockActive = false;
    }

    public bool SetRenderedParticleSize(float value)
    {
        bool applied = false;
        for (int i = 0; i < binders.Count; i++)
        {
            if (binders[i] is PrimitiveParticleBinder binder)
            {
                binder.SetSize(value);
                applied = true;
            }
        }

        return applied;
    }

    public EffectAsset Effect
    {
        get
        {
            if (!useRuntimeCopy)
            {
                return effect;
            }

            EnsureRuntimeCopy();
            return runtimeCopy;
        }
    }

    public bool UseRuntimeCopy
    {
        get => useRuntimeCopy;
        set => useRuntimeCopy = value;
    }

    public int PendingStrokeCount => strokeQueueCount;

    public int WorldGeneration => worldGeneration;

    public int LastSpawnAccepted { get; private set; }

    public int LastSpawnRequestId { get; private set; }

    public int LastSpawnStep { get; private set; }

    public float LastSpawnTime { get; private set; }

    public int ParticleCount => particles != null ? particles.Count : 0;

    /// <summary>When true, Update still renders and does not advance the simulation.</summary>
    public bool Paused { get; set; }

    public float SimulationTime => simulationTime;

    public int SimulationStep => simulationStep;

    private ParticleSet particles;
    private FieldSet fields;
    private SimContext context;
    private CommandBuffer commandBuffer;
    private GraphicsBuffer touchBuffer;
    private GraphicsBuffer strokeBuffer;
    private GraphicsBuffer zoneBuffer;
    private GraphicsBuffer zoneCounterBuffer;
    private GraphicsBuffer spawnClaimed;
    private readonly ZoneCommand[] zoneUpload = new ZoneCommand[DeadSlot.MaxZones];
    private readonly ZoneCounter[] zoneCounterClear = new ZoneCounter[DeadSlot.MaxZones];
    private int zoneCount;
    private PoolSpawnRequest pendingSpawn;
    private bool spawnPending;
    private int worldGeneration;
    private int zoneReadSerial;
    private int spawnReadSerial;
    private int spawnRequestSerial;
    private int simulationStep;
    private readonly StrokeSegment[] strokeQueue = new StrokeSegment[StrokeQueueCapacity];
    private readonly StrokeSegment[] strokeUpload = new StrokeSegment[MaxStrokesPerFrame];
    private int strokeQueueCount;
    private bool strokeOverflowWarned;
    private EffectAsset runtimeCopy;
    private EffectAsset runtimeCopySource;
    private GraphicsBuffer teamBuffer;
    private GraphicsBuffer swarmPointBuffer;
    private readonly TeamParams[] teamScratch = new TeamParams[TeamProfile.MaxTeams];
    private readonly Vector4[] swarmPointScratch = new Vector4[SwarmPointParams.Float4Count];
    private readonly TeamRadiusPlayCheck teamRadiusPlayCheck = new TeamRadiusPlayCheck();
    private bool neighborForceEnabled;
    private float currentUpgradeScale = 1f;
    private IDataSource source;
    private readonly TouchForce[] touchScratch = new TouchForce[InputRouter.MaxTouches];
    private readonly Dictionary<SimPass, ProfilingSampler> samplers =
        new Dictionary<SimPass, ProfilingSampler>();
    private readonly List<IRenderBinder> binders = new List<IRenderBinder>();
    private FieldDebugQuadsBinder fieldDebugQuadsBinder;
    private float simulationTime;
    private bool built;

    private void OnEnable()
    {
        Build();
    }

    private void OnDisable()
    {
        ParticleMixStats.LoggingEnabled = false;
        Teardown();
    }

    private void OnDestroy()
    {
        Teardown();
        DestroyRuntimeCopy();
    }

    /// <summary>Rebuilds the whole world without restarting Play Mode.</summary>
    public void Rebuild()
    {
        worldGeneration++;
        zoneReadSerial++;
        spawnReadSerial++;
        NextTrailGeneration();
        ClearStrokes();
        ClearZones();
        spawnPending = false;
        LastSpawnStep = 0;
        LastSpawnTime = 0f;
        simulationStep = 0;
        Teardown();
        Build();
    }

    public bool EnqueueStroke(in StrokeSegment segment)
    {
        if (strokeQueueCount >= StrokeQueueCapacity)
        {
            if (!strokeOverflowWarned)
            {
                strokeOverflowWarned = true;
                Debug.LogWarning("SimulationWorld: stroke queue is full; extra segments are dropped.", this);
            }

            return false;
        }

        strokeQueue[strokeQueueCount] = segment;
        strokeQueueCount++;
        return true;
    }

    public void ClearStrokes()
    {
        strokeQueueCount = 0;
    }

    public void SetZones(ZoneCommand[] zones, int count)
    {
        zoneCount = 0;
        if (zones == null || count <= 0)
        {
            return;
        }

        int take = count < DeadSlot.MaxZones ? count : DeadSlot.MaxZones;
        for (int i = 0; i < take; i++)
        {
            zoneUpload[i] = zones[i];
        }

        zoneCount = take;
    }

    public void ClearZones()
    {
        zoneCount = 0;
    }

    public bool TryEnqueuePoolSpawn(in PoolSpawnRequest request)
    {
        if (request.Count <= 0 || spawnPending)
        {
            return false;
        }

        pendingSpawn = request;
        spawnPending = true;
        return true;
    }

    public bool SpawnPending => spawnPending;

    /// <summary>Runtime upgrade multiplier for team current. Missing or non-positive values act as 1.</summary>
    public float CurrentUpgradeScale
    {
        get => currentUpgradeScale;
        set => currentUpgradeScale = value > 0f ? value : 1f;
    }

    public void ResetZoneSlot(int slot)
    {
        if (zoneCounterBuffer == null || slot < 0 || slot >= DeadSlot.MaxZones)
        {
            return;
        }

        zoneCounterClear[slot] = default;
        zoneCounterBuffer.SetData(zoneCounterClear, slot, slot, 1);
    }

    public void RequestZoneCounters(Action<ZoneReadbackResult> callback)
    {
        RequestZoneCounters(callback, false);
    }

    public void RequestZoneCounters(Action<ZoneReadbackResult> callback, bool forceError)
    {
        if (callback == null)
        {
            return;
        }

        int generation = worldGeneration;
        zoneReadSerial++;
        int step = simulationStep;
        if (forceError || zoneCounterBuffer == null)
        {
            callback(new ZoneReadbackResult
            {
                Success = false,
                Generation = generation,
                Step = step,
                Counters = null,
            });
            return;
        }

        AsyncGPUReadback.Request(zoneCounterBuffer, request =>
        {
            if (generation != worldGeneration)
            {
                return;
            }

            if (request.hasError)
            {
                callback(new ZoneReadbackResult
                {
                    Success = false,
                    Generation = generation,
                    Step = step,
                    Counters = null,
                });
                return;
            }

            var data = request.GetData<ZoneCounter>();
            var copy = new ZoneCounter[data.Length];
            for (int i = 0; i < data.Length; i++)
            {
                copy[i] = data[i];
            }

            callback(new ZoneReadbackResult
            {
                Success = true,
                Generation = generation,
                Step = step,
                Counters = copy,
            });
        });
    }

    public int ReadSpawnClaimed()
    {
        if (spawnClaimed == null)
        {
            return 0;
        }

        var data = new uint[1];
        spawnClaimed.GetData(data);
        return (int)data[0];
    }

    public void RequestSpawnClaimed(Action<SpawnReadbackResult> callback)
    {
        if (callback == null)
        {
            return;
        }

        int generation = worldGeneration;
        spawnReadSerial++;
        int requestId = LastSpawnRequestId;
        int step = simulationStep;
        if (spawnClaimed == null)
        {
            callback(new SpawnReadbackResult
            {
                Success = false,
                Generation = generation,
                RequestId = requestId,
                Step = step,
                Claimed = 0,
            });
            return;
        }

        AsyncGPUReadback.Request(spawnClaimed, request =>
        {
            if (generation != worldGeneration)
            {
                return;
            }

            if (request.hasError)
            {
                callback(new SpawnReadbackResult
                {
                    Success = false,
                    Generation = generation,
                    RequestId = requestId,
                    Step = step,
                    Claimed = 0,
                });
                return;
            }

            var data = request.GetData<uint>();
            callback(new SpawnReadbackResult
            {
                Success = true,
                Generation = generation,
                RequestId = requestId,
                Step = step,
                Claimed = data.Length > 0 ? (int)data[0] : 0,
            });
        });
    }

    public bool TryGetParticleBuffer(AttributeId id, out GraphicsBuffer buffer)
    {
        buffer = null;
        if (!built || particles == null)
        {
            return false;
        }

        return particles.TryGet(id, out buffer);
    }

    /// <summary>Diagnostic death mark. Same write as Kill: teamId 7 and zero velocity.</summary>
    public void DispatchMarkDead(int keepPerGroup, int groupSize)
    {
        if (!built || context == null || commandBuffer == null)
        {
            return;
        }

        commandBuffer.Clear();
        PoolMarkDead.Dispatch(context, keepPerGroup, groupSize);
        Graphics.ExecuteCommandBuffer(commandBuffer);
    }

    public void SetDebugFieldVisible(string fieldName, bool visible)
    {
        if (string.IsNullOrEmpty(fieldName))
        {
            return;
        }

        debugFieldVisibility[fieldName] = visible;
        fieldDebugQuadsBinder?.SetFieldVisible(fieldName, visible);
    }

    public bool TryGetDebugQuad(string fieldName, out Transform quad)
    {
        quad = null;
        return fieldDebugQuadsBinder != null && fieldDebugQuadsBinder.TryGetQuad(fieldName, out quad);
    }

    private void ApplyDebugFieldVisibility()
    {
        if (fieldDebugQuadsBinder == null)
        {
            return;
        }

        if (overlayDebugFieldQuads && !debugFieldVisibility.ContainsKey("current"))
        {
            debugFieldVisibility["current"] = false;
        }

        foreach (KeyValuePair<string, bool> pair in debugFieldVisibility)
        {
            fieldDebugQuadsBinder.SetFieldVisible(pair.Key, pair.Value);
        }
    }

    private void Update()
    {
        if (!built)
        {
            return;
        }

        ParticleMixStats.LoggingEnabled = logMixStats;
        EffectAsset active = Effect;
        if (Paused)
        {
            RenderOnly();
            return;
        }

        float deltaTime = Time.deltaTime * active.SimulationSpeed;
        AdvanceTrailStep(deltaTime);
        simulationTime += deltaTime;
        context.Time = simulationTime;
        context.SimulationStep = simulationStep;

        int touchCount = 0;
        if (inputRouter != null)
        {
            touchCount = inputRouter.Sample(touchScratch);
            if (touchCount > 0)
            {
                touchBuffer.SetData(touchScratch, 0, 0, touchCount);
            }
        }

        context.TouchCount = touchCount;
        context.SkipDeadTeam = active.SkipDeadTeam;
        context.CurrentUpgradeScale = currentUpgradeScale;
        context.WorldGeneration = worldGeneration;
        UploadStrokes();
        UploadZones();
        UploadSpawn();
        source.Tick(particles);

        if (teamBuffer != null)
        {
            TeamParams.Upload(teamBuffer, active.Teams, teamScratch);
            context.TeamMaxRadius = MaxTeamRadius(active.Teams);
        }

        if (swarmPointBuffer != null)
        {
            SwarmPointParams.Upload(swarmPointBuffer, active.SwarmPoints, swarmPointScratch);
            context.SwarmPointCount = LiveSwarmPointCount(active.SwarmPoints);
        }

        if (neighborForceEnabled && context.SpatialHash != null)
        {
            Vector2 cell = context.SpatialHash.Layout.CellSize;
            string warning = teamRadiusPlayCheck.Check(active.Teams, Mathf.Min(cell.x, cell.y));
            if (warning != null)
            {
                Debug.LogWarning(warning, this);
            }
        }

        commandBuffer.Clear();
        IReadOnlyList<SimPass> passes = active.Passes;
        for (int i = 0; i < passes.Count; i++)
        {
            SimPass pass = passes[i];
            if (pass == null || !pass.Enabled)
            {
                continue;
            }

            if (!samplers.TryGetValue(pass, out ProfilingSampler sampler))
            {
                sampler = new ProfilingSampler(pass.DisplayName);
                samplers.Add(pass, sampler);
            }

            using (new ProfilingScope(commandBuffer, sampler))
            {
                int repeat = pass.RepeatCount;
                for (int r = 0; r < repeat; r++)
                {
                    pass.Execute(context, deltaTime);
                    if (pass.LastExecuteDispatched)
                    {
                        SwapPingPongFields(pass);
                    }
                }
            }
        }

        Graphics.ExecuteCommandBuffer(commandBuffer);
        simulationStep++;
        context.SimulationStep = simulationStep;

        RenderOnly();
    }

    private void RenderOnly()
    {
        PushTrailFrame();
        for (int i = 0; i < binders.Count; i++)
        {
            if (!renderParticles && binders[i] is PrimitiveParticleBinder)
            {
                continue;
            }

            binders[i].Execute(context);
        }
    }

    internal void PushTrailFrame()
    {
        EffectAsset active = Effect;
        if (active == null)
        {
            return;
        }

        if (trailConfirm == null)
        {
            trailConfirm = ConfirmTrailStep;
        }

        TrailParams trailParams = CurrentTrail();
        TrailBounds.TryGet(active, out Vector3 center, out Vector3 extents);
        for (int i = 0; i < binders.Count; i++)
        {
            if (binders[i] is PrimitiveParticleBinder binder)
            {
                binder.SetTrail(
                    trailParams.Enabled,
                    trailParams.Lifetime,
                    trailParams.Intensity,
                    trailParams.SizeScale,
                    trailParams.TexelSize,
                    trailParams.SampleStride,
                    trailParams.PlaneY,
                    trailParams.Mode,
                    trailParams.StrokeWidth,
                    trailParams.StrokeEdge,
                    trailParams.StrokeMaxLength);
                binder.SetTrailFrame(
                    pendingTrailDt,
                    trailStepIndex,
                    trailGeneration,
                    center,
                    extents,
                    trailConfirm);
            }
        }
    }

    private void SwapPingPongFields(SimPass pass)
    {
        IReadOnlyList<FieldRequest> writes = pass.FieldWrites;
        for (int i = 0; i < writes.Count; i++)
        {
            FieldRequest request = writes[i];
            if (request.Access == FieldAccess.WritePingPong)
            {
                fields.Swap(request.FieldName);
            }
        }
    }

    private void Build()
    {
        if (built)
        {
            return;
        }

        if (visualEffect == null)
        {
            visualEffect = GetComponent<VisualEffect>();
        }

        if (Effect == null || passLibrary == null || passLibrary.Length == 0)
        {
            Debug.LogError(
                "SimulationWorld: EffectAsset and pass library compute shaders must be assigned.",
                this);
            enabled = false;
            return;
        }

        source = Effect.ResolveSource();
        particles = new ParticleSet();
        source.Setup(particles);

        commandBuffer = new CommandBuffer { name = "M3D Simulation" };
        fields = new FieldSet();

        try
        {
            fields.Allocate(Effect.Fields, commandBuffer);
            Graphics.ExecuteCommandBuffer(commandBuffer);
            commandBuffer.Clear();
        }
        catch (Exception exception)
        {
            Debug.LogError($"SimulationWorld: field allocation failed: {exception.Message}", this);
            Teardown();
            enabled = false;
            return;
        }

        if (!ValidateFieldRequests())
        {
            Teardown();
            enabled = false;
            return;
        }

        try
        {
            RepeatCountValidator.Validate(Effect.Passes);
            SquareTexelValidator.Validate(Effect.Passes, fields);
            IReadOnlyList<string> hashWarnings = SpatialHashValidator.Validate(Effect.Passes, Effect);
            for (int i = 0; i < hashWarnings.Count; i++)
            {
                Debug.LogWarning(hashWarnings[i], this);
            }

            IReadOnlyList<string> pointWarnings = SwarmPointValidator.Validate(Effect.Passes, Effect);
            for (int i = 0; i < pointWarnings.Count; i++)
            {
                Debug.LogWarning(pointWarnings[i], this);
            }
        }
        catch (Exception exception)
        {
            Debug.LogError(exception.Message, this);
            Teardown();
            enabled = false;
            return;
        }

        if (!ValidateAndAllocateFieldAccum())
        {
            Teardown();
            enabled = false;
            return;
        }

        AutoRegisterAttributes();
        InitializePositionFromRest();

        touchBuffer = new GraphicsBuffer(
            GraphicsBuffer.Target.Structured, InputRouter.MaxTouches, TouchForce.Stride);
        touchBuffer.SetData(new TouchForce[InputRouter.MaxTouches]);

        strokeBuffer = new GraphicsBuffer(
            GraphicsBuffer.Target.Structured, MaxStrokesPerFrame, StrokeSegment.Stride);
        strokeBuffer.SetData(new StrokeSegment[MaxStrokesPerFrame]);
        strokeOverflowWarned = false;

        zoneBuffer = new GraphicsBuffer(
            GraphicsBuffer.Target.Structured, DeadSlot.MaxZones, ZoneCommand.Stride);
        zoneBuffer.SetData(new ZoneCommand[DeadSlot.MaxZones]);
        zoneCounterBuffer = new GraphicsBuffer(
            GraphicsBuffer.Target.Structured, DeadSlot.MaxZones, ZoneCounter.Stride);
        zoneCounterBuffer.SetData(new ZoneCounter[DeadSlot.MaxZones]);
        spawnClaimed = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, sizeof(uint));
        spawnClaimed.SetData(new uint[] { 0u });

        context = new SimContext(particles, fields, passLibrary, touchBuffer);
        context.StrokeBuffer = strokeBuffer;
        context.StrokeCount = 0;
        context.ZoneBuffer = zoneBuffer;
        context.ZoneCounterBuffer = zoneCounterBuffer;
        context.ZoneCount = 0;
        context.SpawnClaimed = spawnClaimed;
        context.SpawnCount = 0;
        context.SpawnDiskCount = 4;
        context.SpawnMixTeams = 0;
        context.SpawnMixPeriod = 0;
        context.CurrentUpgradeScale = currentUpgradeScale;
        context.SimulationStep = 0;
        context.SkipDeadTeam = Effect.SkipDeadTeam;
        context.WorldGeneration = worldGeneration;
        context.Cmd = commandBuffer;
        if (Effect.Teams.Count > 0)
        {
            teamBuffer = new GraphicsBuffer(
                GraphicsBuffer.Target.Structured, TeamProfile.MaxTeams, TeamParams.Stride);
            TeamParams.Upload(teamBuffer, Effect.Teams, teamScratch);
            context.Teams = teamBuffer;
            context.TeamMaxRadius = MaxTeamRadius(Effect.Teams);
        }

        if (Effect.SwarmPoints.Count > 0)
        {
            swarmPointBuffer = new GraphicsBuffer(
                GraphicsBuffer.Target.Structured,
                SwarmPointParams.Float4Count,
                sizeof(float) * 4);
            SwarmPointParams.Upload(swarmPointBuffer, Effect.SwarmPoints, swarmPointScratch);
            context.SwarmPoints = swarmPointBuffer;
            context.SwarmPointCount = LiveSwarmPointCount(Effect.SwarmPoints);
        }

        IReadOnlyList<SimPass> passes = Effect.Passes;
        neighborForceEnabled = false;
        for (int i = 0; i < passes.Count; i++)
        {
            SimPass pass = passes[i];
            if (pass == null || !pass.Enabled)
            {
                continue;
            }

            if (pass is BoidNeighborForcePass)
            {
                neighborForceEnabled = true;
            }

            try
            {
                pass.Initialize(context);
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    $"SimulationWorld: failed to initialize pass '{pass.DisplayName}': {exception.Message}",
                    this);
                Teardown();
                enabled = false;
                return;
            }
        }

        SetupBinders();
        System.Collections.Generic.IReadOnlyList<string> renderErrors = Effect.ValidateParticleFields();
        for (int i = 0; i < renderErrors.Count; i++)
        {
            Debug.LogWarning("SimulationWorld: " + renderErrors[i], this);
        }

        simulationTime = 0f;
        simulationStep = 0;
        built = true;
        Debug.Log(
            $"SimulationWorld: effect '{Effect.name}' ready ({particles.Count} points, " +
            $"{Effect.Fields.Count} fields, source '{source.Name}', {passes.Count} passes).",
            this);
    }

    private bool ValidateFieldRequests()
    {
        IReadOnlyList<SimPass> passes = Effect.Passes;
        for (int p = 0; p < passes.Count; p++)
        {
            SimPass pass = passes[p];
            if (pass == null)
            {
                continue;
            }

            if (!ValidateRequestList(pass, pass.FieldReads, isWrite: false) ||
                !ValidateRequestList(pass, pass.FieldWrites, isWrite: true))
            {
                return false;
            }

            // Same field must not mix WriteInPlace and WritePingPong on one pass.
            Dictionary<string, FieldAccess> writeAccess =
                new Dictionary<string, FieldAccess>(StringComparer.Ordinal);
            for (int i = 0; i < pass.FieldWrites.Count; i++)
            {
                FieldRequest request = pass.FieldWrites[i];
                if (writeAccess.TryGetValue(request.FieldName, out FieldAccess existing) &&
                    existing != request.Access)
                {
                    Debug.LogError(
                        $"SimulationWorld: pass '{pass.DisplayName}' has conflicting FieldAccess " +
                        $"on '{request.FieldName}' ({existing} vs {request.Access}).",
                        this);
                    return false;
                }

                writeAccess[request.FieldName] = request.Access;
            }

            if (!ValidatePassFieldCoordinates(pass))
            {
                return false;
            }
        }

        return true;
    }

    private bool ValidateAndAllocateFieldAccum()
    {
        FieldAccumPassValidator.Result validation = FieldAccumPassValidator.Validate(
            Effect.Passes,
            name => fields.TryGet(name, out SimField field) ? field.Descriptor : null);

        for (int i = 0; i < validation.Warnings.Count; i++)
        {
            Debug.LogWarning(validation.Warnings[i], this);
        }

        if (!validation.Success)
        {
            for (int i = 0; i < validation.Errors.Count; i++)
            {
                Debug.LogError(validation.Errors[i], this);
            }

            return false;
        }

        IReadOnlyList<SimPass> passes = Effect.Passes;
        for (int p = 0; p < passes.Count; p++)
        {
            SimPass pass = passes[p];
            if (pass == null || !pass.Enabled)
            {
                continue;
            }

            if (!AllocateAccumFromClears(pass) ||
                !AllocateAccumFromRequests(pass, pass.FieldAccumWrites) ||
                !AllocateAccumFromRequests(pass, pass.FieldAccumReads))
            {
                return false;
            }
        }

        return true;
    }

    private bool AllocateAccumFromClears(SimPass pass)
    {
        IReadOnlyList<FieldAccumClearRequest> clears = pass.FieldAccumClears;
        for (int i = 0; i < clears.Count; i++)
        {
            FieldAccumClearRequest request = clears[i];
            if (!fields.TryGet(request.FieldName, out SimField field))
            {
                return false;
            }

            try
            {
                fields.GetOrCreateAccumBuffer(field.Descriptor, request.Channels);
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    $"SimulationWorld: failed to allocate accum for '{request.FieldName}': {exception.Message}",
                    this);
                return false;
            }
        }

        return true;
    }

    private bool AllocateAccumFromRequests(SimPass pass, IReadOnlyList<FieldAccumRequest> requests)
    {
        for (int i = 0; i < requests.Count; i++)
        {
            FieldAccumRequest request = requests[i];
            if (!fields.TryGet(request.FieldName, out SimField field))
            {
                return false;
            }

            try
            {
                fields.GetOrCreateAccumBuffer(field.Descriptor, request.Channels);
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    $"SimulationWorld: failed to allocate accum for '{request.FieldName}': {exception.Message}",
                    this);
                return false;
            }
        }

        return true;
    }

    private bool ValidateRequestList(SimPass pass, IReadOnlyList<FieldRequest> requests, bool isWrite)
    {
        for (int i = 0; i < requests.Count; i++)
        {
            FieldRequest request = requests[i];
            if (string.IsNullOrEmpty(request.FieldName))
            {
                Debug.LogError(
                    $"SimulationWorld: pass '{pass.DisplayName}' has an empty field name.",
                    this);
                return false;
            }

            if (!fields.TryGet(request.FieldName, out SimField field))
            {
                Debug.LogError(
                    $"SimulationWorld: pass '{pass.DisplayName}' references undeclared field " +
                    $"'{request.FieldName}'. Add it to EffectAsset.Fields or use Materialize missing fields.",
                    this);
                return false;
            }

            FieldDescriptor descriptor = field.Descriptor;
            if (descriptor.Semantic != request.RequiredSemantic &&
                request.RequiredSemantic != FieldSemantic.Custom)
            {
                Debug.LogError(
                    $"SimulationWorld: pass '{pass.DisplayName}' requires field '{request.FieldName}' " +
                    $"with semantic {request.RequiredSemantic}, but declaration is {descriptor.Semantic}.",
                    this);
                return false;
            }

            if (!FieldRequest.ChannelsCompatible(
                    request.Access, request.Channels, descriptor.ChannelCount))
            {
                string expected = request.Access == FieldAccess.Read
                    ? $">= {request.Channels}"
                    : $"== {request.Channels}";
                Debug.LogError(
                    $"SimulationWorld: field '{request.FieldName}' used by pass '{pass.DisplayName}' " +
                    $"with Access={request.Access} requires channel count {expected}, but descriptor " +
                    $"format {descriptor.Format} has {descriptor.ChannelCount} channel(s)." +
                    (isWrite
                        ? " UAV write requires exact channel count; change the field format or the pass."
                        : string.Empty),
                    this);
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// FieldKernelPass pushes one FieldParams block from the primary field. All fields on a
    /// pass must share plane basis; write fields must also share resolution (dispatch size).
    /// Read fields may differ in resolution (normalized UV sampling — e.g. high-res dye).
    /// </summary>
    private bool ValidatePassFieldCoordinates(SimPass pass)
    {
        IReadOnlyList<FieldRequest> writes = pass.FieldWrites;
        IReadOnlyList<FieldRequest> reads = pass.FieldReads;
        if (writes.Count == 0 && reads.Count == 0)
        {
            return true;
        }

        // Primary = first write, else first read — matches FieldKernelPass.
        string primaryName = writes.Count > 0 ? writes[0].FieldName : reads[0].FieldName;
        if (!fields.TryGet(primaryName, out SimField primaryField))
        {
            return true; // undeclared already reported
        }

        FieldDescriptor primary = primaryField.Descriptor;

        if (!ValidatePlaneAgainstPrimary(pass, reads, primary, primaryName) ||
            !ValidatePlaneAgainstPrimary(pass, writes, primary, primaryName))
        {
            return false;
        }

        for (int i = 0; i < writes.Count; i++)
        {
            string name = writes[i].FieldName;
            if (string.Equals(name, primaryName, StringComparison.Ordinal))
            {
                continue;
            }

            if (!fields.TryGet(name, out SimField otherField))
            {
                continue;
            }

            FieldDescriptor other = otherField.Descriptor;
            if (other.Resolution != primary.Resolution)
            {
                Debug.LogError(
                    $"SimulationWorld: pass '{pass.DisplayName}' write fields '{primaryName}' and '{name}' " +
                    $"have different resolutions ({primary.Resolution} vs {other.Resolution}). " +
                    "All write fields on one pass must share resolution (dispatch is sized to primary).",
                    this);
                return false;
            }
        }

        return true;
    }

    private bool ValidatePlaneAgainstPrimary(
        SimPass pass,
        IReadOnlyList<FieldRequest> requests,
        FieldDescriptor primary,
        string primaryName)
    {
        for (int i = 0; i < requests.Count; i++)
        {
            string name = requests[i].FieldName;
            if (string.Equals(name, primaryName, StringComparison.Ordinal))
            {
                continue;
            }

            if (!fields.TryGet(name, out SimField otherField))
            {
                continue;
            }

            FieldDescriptor other = otherField.Descriptor;
            if (other.Origin != primary.Origin ||
                other.AxisU != primary.AxisU ||
                other.AxisV != primary.AxisV ||
                other.Size != primary.Size)
            {
                Debug.LogError(
                    $"SimulationWorld: pass '{pass.DisplayName}' fields '{primaryName}' and '{name}' " +
                    "have different plane bases. All fields on one FieldKernelPass must share " +
                    "origin/axisU/axisV/size (single FieldParams block).",
                    this);
                return false;
            }
        }

        return true;
    }

    private void SetupBinders()
    {
        binders.Clear();

        if (particles.Count > 0)
        {
            PrimitiveParticleBinder primitiveBinder = new PrimitiveParticleBinder(
                Effect.ParticleSize,
                Effect.ParticleColor,
                Effect.ParticleGradient,
                Effect.ParticleValueScale,
                Effect.Teams,
                Effect.ParticleColorSource,
                Effect.ParticleColorAxis,
                Effect.ParticleBlendMode,
                Effect.ParticleSoftness,
                Effect.ParticleMinPixelSize,
                Effect.MixGain,
                Effect.MixResolution);
            primitiveBinder.SetSkipDeadTeam(Effect.SkipDeadTeam);
            primitiveBinder.Initialize(context);
            binders.Add(primitiveBinder);
            StopVfxPlayback();
        }
        else
        {
            // Field-only: stop spawning leftover VFX points from a previous effect.
            StopVfxPlayback();
        }

        IReadOnlyList<DebugFieldQuadSlot> debugQuads = Effect.DebugFieldQuads;
        if (debugQuads != null && debugQuads.Count > 0)
        {
            fieldDebugQuadsBinder = new FieldDebugQuadsBinder(debugQuads, transform, overlayDebugFieldQuads);
            fieldDebugQuadsBinder.Initialize(context);
            ApplyDebugFieldVisibility();
            binders.Add(fieldDebugQuadsBinder);
        }
    }

    private void StopVfxPlayback()
    {
        if (visualEffect == null)
        {
            return;
        }

        if (visualEffect.HasFloat("SpawnCount"))
        {
            visualEffect.SetFloat("SpawnCount", 0f);
        }

        visualEffect.Reinit();
    }

    private void AutoRegisterAttributes()
    {
        // NoneSource: Capacity 0 — GraphicsBuffer cannot be allocated; particle passes early-out on Count==0.
        if (particles.Capacity <= 0)
        {
            return;
        }

        IReadOnlyList<SimPass> passes = Effect.Passes;
        for (int i = 0; i < passes.Count; i++)
        {
            SimPass pass = passes[i];
            if (pass == null)
            {
                continue;
            }

            RegisterMissing(pass.Reads);
            RegisterMissing(pass.Writes);
        }

        if (!particles.Schema.Has(BuiltinAttributes.Position))
        {
            RegisterZeroed(BuiltinAttributes.Position);
        }
    }

    private void RegisterMissing(IReadOnlyList<AttributeId> ids)
    {
        for (int i = 0; i < ids.Count; i++)
        {
            if (!particles.Schema.Has(ids[i]))
            {
                RegisterZeroed(ids[i]);
            }
        }
    }

    private void RegisterZeroed(AttributeId id)
    {
        GraphicsBuffer buffer = particles.RegisterAttribute(id);
        buffer.SetData(new byte[buffer.count * buffer.stride]);
    }

    private void InitializePositionFromRest()
    {
        if (particles.TryGet(BuiltinAttributes.RestPosition, out GraphicsBuffer rest) &&
            particles.TryGet(BuiltinAttributes.Position, out GraphicsBuffer position))
        {
            Graphics.CopyBuffer(rest, position);
        }
    }

    private void Teardown()
    {
        built = false;

        for (int i = 0; i < binders.Count; i++)
        {
            if (binders[i] is IDisposable disposable &&
                !ReferenceEquals(binders[i], fieldDebugQuadsBinder))
            {
                disposable.Dispose();
            }
        }

        binders.Clear();

        fieldDebugQuadsBinder?.Dispose();
        fieldDebugQuadsBinder = null;

        if (Effect != null)
        {
            IReadOnlyList<SimPass> passes = Effect.Passes;
            for (int i = 0; i < passes.Count; i++)
            {
                if (passes[i] is IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }
        }

        fields?.Dispose();
        fields = null;
        particles?.Dispose();
        particles = null;
        touchBuffer?.Dispose();
        touchBuffer = null;
        strokeBuffer?.Dispose();
        strokeBuffer = null;
        zoneBuffer?.Dispose();
        zoneBuffer = null;
        zoneCounterBuffer?.Dispose();
        zoneCounterBuffer = null;
        spawnClaimed?.Dispose();
        spawnClaimed = null;
        teamBuffer?.Dispose();
        teamBuffer = null;
        swarmPointBuffer?.Dispose();
        swarmPointBuffer = null;
        neighborForceEnabled = false;
        teamRadiusPlayCheck.Forget();
        commandBuffer?.Release();
        commandBuffer = null;
        samplers.Clear();
        context = null;
        source = null;
    }

    private void UploadStrokes()
    {
        int take = strokeQueueCount < MaxStrokesPerFrame ? strokeQueueCount : MaxStrokesPerFrame;
        if (take > 0 && strokeBuffer != null)
        {
            for (int i = 0; i < take; i++)
            {
                strokeUpload[i] = strokeQueue[i];
            }

            strokeBuffer.SetData(strokeUpload, 0, 0, take);
            int remain = strokeQueueCount - take;
            if (remain > 0)
            {
                System.Array.Copy(strokeQueue, take, strokeQueue, 0, remain);
            }

            strokeQueueCount = remain;
        }

        if (context != null)
        {
            context.StrokeCount = take;
        }
    }

    private void UploadZones()
    {
        if (context == null)
        {
            return;
        }

        if (zoneCount > 0 && zoneBuffer != null)
        {
            zoneBuffer.SetData(zoneUpload, 0, 0, zoneCount);
        }

        context.ZoneCount = zoneCount;
        context.ZoneBuffer = zoneBuffer;
        context.ZoneCounterBuffer = zoneCounterBuffer;
    }

    private void UploadSpawn()
    {
        if (context == null)
        {
            return;
        }

        if (!spawnPending)
        {
            context.SpawnCount = 0;
            context.SpawnMixTeams = 0;
            context.SpawnMixPeriod = 0;
            LastSpawnAccepted = 0;
            return;
        }

        context.SpawnCount = pendingSpawn.Count;
        context.SpawnSeed = pendingSpawn.Seed;
        context.SpawnDisk0 = pendingSpawn.Disk0;
        context.SpawnDisk1 = pendingSpawn.Disk1;
        context.SpawnDisk2 = pendingSpawn.Disk2;
        context.SpawnDisk3 = pendingSpawn.Disk3;
        context.SpawnDiskCount = pendingSpawn.DiskCount > 0 ? pendingSpawn.DiskCount : 4;
        context.SpawnMixTeams = pendingSpawn.MixTeams;
        context.SpawnMixPeriod = pendingSpawn.MixPeriod;
        LastSpawnAccepted = pendingSpawn.Count;
        LastSpawnRequestId = ++spawnRequestSerial;
        LastSpawnStep = simulationStep;
        LastSpawnTime = simulationTime;
        spawnPending = false;
    }

    private void EnsureRuntimeCopy()
    {
        if (effect == null)
        {
            DestroyRuntimeCopy();
            return;
        }

        if (runtimeCopy != null && runtimeCopySource == effect)
        {
            return;
        }

        DestroyRuntimeCopy();
        runtimeCopy = Instantiate(effect);
        runtimeCopy.name = effect.name;
        runtimeCopySource = effect;
    }

    private void DestroyRuntimeCopy()
    {
        if (runtimeCopy == null)
        {
            runtimeCopySource = null;
            return;
        }

        if (Application.isPlaying)
        {
            Destroy(runtimeCopy);
        }
        else
        {
            DestroyImmediate(runtimeCopy);
        }

        runtimeCopy = null;
        runtimeCopySource = null;
    }

    private static int LiveSwarmPointCount(IReadOnlyList<SwarmPoint> points)
    {
        if (points == null)
        {
            return 0;
        }

        return points.Count < SwarmPoint.MaxPoints ? points.Count : SwarmPoint.MaxPoints;
    }

    private static float MaxTeamRadius(IReadOnlyList<TeamProfile> teams)
    {
        float max = 0f;
        if (teams == null)
        {
            return max;
        }

        for (int i = 0; i < teams.Count; i++)
        {
            TeamProfile profile = teams[i];
            if (profile == null)
            {
                continue;
            }

            if (profile.SeparationRadius > max)
            {
                max = profile.SeparationRadius;
            }

            if (profile.AlignmentRadius > max)
            {
                max = profile.AlignmentRadius;
            }

            if (profile.CohesionRadius > max)
            {
                max = profile.CohesionRadius;
            }
        }

        return max;
    }
}
