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

        return effect != null ? effect.ResolveTrail() : default;
    }

    public void AdvanceTrailStep(float deltaTime)
    {
        TrailParams trailParams = CurrentTrail();
        bool trail = effect != null
            && trailParams.Enabled
            && effect.ParticleBlendMode == ParticleBlendMode.Mix;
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

    public EffectAsset Effect => effect;

    private ParticleSet particles;
    private FieldSet fields;
    private SimContext context;
    private CommandBuffer commandBuffer;
    private GraphicsBuffer touchBuffer;
    private GraphicsBuffer teamBuffer;
    private GraphicsBuffer swarmPointBuffer;
    private readonly TeamParams[] teamScratch = new TeamParams[TeamProfile.MaxTeams];
    private readonly Vector4[] swarmPointScratch = new Vector4[SwarmPointParams.Float4Count];
    private readonly TeamRadiusPlayCheck teamRadiusPlayCheck = new TeamRadiusPlayCheck();
    private bool neighborForceEnabled;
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
    }

    /// <summary>Rebuilds the whole world without restarting Play Mode.</summary>
    public void Rebuild()
    {
        NextTrailGeneration();
        Teardown();
        Build();
    }

    private void Update()
    {
        if (!built)
        {
            return;
        }

        ParticleMixStats.LoggingEnabled = logMixStats;
        float deltaTime = Time.deltaTime * effect.SimulationSpeed;
        AdvanceTrailStep(deltaTime);
        simulationTime += deltaTime;
        context.Time = simulationTime;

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
        source.Tick(particles);

        if (teamBuffer != null)
        {
            TeamParams.Upload(teamBuffer, effect.Teams, teamScratch);
            context.TeamMaxRadius = MaxTeamRadius(effect.Teams);
        }

        if (swarmPointBuffer != null)
        {
            SwarmPointParams.Upload(swarmPointBuffer, effect.SwarmPoints, swarmPointScratch);
            context.SwarmPointCount = LiveSwarmPointCount(effect.SwarmPoints);
        }

        if (neighborForceEnabled && context.SpatialHash != null)
        {
            Vector2 cell = context.SpatialHash.Layout.CellSize;
            string warning = teamRadiusPlayCheck.Check(effect.Teams, Mathf.Min(cell.x, cell.y));
            if (warning != null)
            {
                Debug.LogWarning(warning, this);
            }
        }

        commandBuffer.Clear();
        IReadOnlyList<SimPass> passes = effect.Passes;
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
        if (effect == null)
        {
            return;
        }

        if (trailConfirm == null)
        {
            trailConfirm = ConfirmTrailStep;
        }

        TrailParams trailParams = CurrentTrail();
        TrailBounds.TryGet(effect, out Vector3 center, out Vector3 extents);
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

        if (effect == null || passLibrary == null || passLibrary.Length == 0)
        {
            Debug.LogError(
                "SimulationWorld: EffectAsset and pass library compute shaders must be assigned.",
                this);
            enabled = false;
            return;
        }

        source = effect.ResolveSource();
        particles = new ParticleSet();
        source.Setup(particles);

        commandBuffer = new CommandBuffer { name = "M3D Simulation" };
        fields = new FieldSet();

        try
        {
            fields.Allocate(effect.Fields, commandBuffer);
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
            RepeatCountValidator.Validate(effect.Passes);
            SquareTexelValidator.Validate(effect.Passes, fields);
            IReadOnlyList<string> hashWarnings = SpatialHashValidator.Validate(effect.Passes, effect);
            for (int i = 0; i < hashWarnings.Count; i++)
            {
                Debug.LogWarning(hashWarnings[i], this);
            }

            IReadOnlyList<string> pointWarnings = SwarmPointValidator.Validate(effect.Passes, effect);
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

        context = new SimContext(particles, fields, passLibrary, touchBuffer);
        context.Cmd = commandBuffer;
        if (effect.Teams.Count > 0)
        {
            teamBuffer = new GraphicsBuffer(
                GraphicsBuffer.Target.Structured, TeamProfile.MaxTeams, TeamParams.Stride);
            TeamParams.Upload(teamBuffer, effect.Teams, teamScratch);
            context.Teams = teamBuffer;
            context.TeamMaxRadius = MaxTeamRadius(effect.Teams);
        }

        if (effect.SwarmPoints.Count > 0)
        {
            swarmPointBuffer = new GraphicsBuffer(
                GraphicsBuffer.Target.Structured,
                SwarmPointParams.Float4Count,
                sizeof(float) * 4);
            SwarmPointParams.Upload(swarmPointBuffer, effect.SwarmPoints, swarmPointScratch);
            context.SwarmPoints = swarmPointBuffer;
            context.SwarmPointCount = LiveSwarmPointCount(effect.SwarmPoints);
        }

        IReadOnlyList<SimPass> passes = effect.Passes;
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
        System.Collections.Generic.IReadOnlyList<string> renderErrors = effect.ValidateParticleFields();
        for (int i = 0; i < renderErrors.Count; i++)
        {
            Debug.LogWarning("SimulationWorld: " + renderErrors[i], this);
        }

        simulationTime = 0f;
        built = true;
        Debug.Log(
            $"SimulationWorld: effect '{effect.name}' ready ({particles.Count} points, " +
            $"{effect.Fields.Count} fields, source '{source.Name}', {passes.Count} passes).",
            this);
    }

    private bool ValidateFieldRequests()
    {
        IReadOnlyList<SimPass> passes = effect.Passes;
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
            effect.Passes,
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

        IReadOnlyList<SimPass> passes = effect.Passes;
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
                effect.ParticleSize,
                effect.ParticleColor,
                effect.ParticleGradient,
                effect.ParticleValueScale,
                effect.Teams,
                effect.ParticleColorSource,
                effect.ParticleColorAxis,
                effect.ParticleBlendMode,
                effect.ParticleSoftness,
                effect.ParticleMinPixelSize,
                effect.MixGain,
                effect.MixResolution);
            primitiveBinder.Initialize(context);
            binders.Add(primitiveBinder);
            StopVfxPlayback();
        }
        else
        {
            // Field-only: stop spawning leftover VFX points from a previous effect.
            StopVfxPlayback();
        }

        IReadOnlyList<DebugFieldQuadSlot> debugQuads = effect.DebugFieldQuads;
        if (debugQuads != null && debugQuads.Count > 0)
        {
            fieldDebugQuadsBinder = new FieldDebugQuadsBinder(debugQuads, transform);
            fieldDebugQuadsBinder.Initialize(context);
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

        IReadOnlyList<SimPass> passes = effect.Passes;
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

        if (effect != null)
        {
            IReadOnlyList<SimPass> passes = effect.Passes;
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
