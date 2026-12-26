using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// G4 Perf load scene driver (based on the G3 Perf driver): loop stroke, repeated
/// fire with the repulsion field, GPU-spawn refill holding the live count at target.
/// Pool size is applied to the runtime copy of the effect in Awake, before
/// SimulationWorld.Build (OnEnable) allocates the particle buffers. Invalid
/// -m3d_g4_pool/-m3d_g4_live requests stop the run (error log, empty arena).
/// </summary>
[DefaultExecutionOrder(-1000)]
public sealed class InkG4PerfDriver : MonoBehaviour
{
    public const float CycleSeconds = 3f;
    public const float TapAt = 1.0f;
    public const float RefillAt = 2.4f;
    public static readonly Vector2 SharedCenter = new Vector2(-18f, 0f);

    [SerializeField] private SimulationWorld world;
    [SerializeField] private InkFireController fire;
    [SerializeField] private InkPerfLoop loop;
    [SerializeField] private InkMatchController match;

    private int targetLive = PerfArgs.DefaultG4PerfLive;
    private int requestedPool = PerfArgs.DefaultG4PerfPool;
    private bool invalidRequest;
    private float clock;
    private int cycleIndex;
    private bool tapped;
    private bool refillQueued;
    private int refillSerial;
    private int refillCount;
    private int lastLive;
    private bool countPending;
    private int fireSteps;
    private int steps;
    private int beaconHits;
    private int fillRemaining;
    private int fillSerial;
    private bool fillPrepared;

    public int ResolvedPool => requestedPool;
    public int ResolvedLive => targetLive;
    public bool InvalidRequest => invalidRequest;

#if UNITY_EDITOR
    private const string EditorPoolKey = "InkG4.Perf.Pool";
    private const string EditorLiveKey = "InkG4.Perf.Live";
    private const string EditorFlagKey = "InkG4.Perf.Flag";

    /// <summary>One-time editor override (survives Play domain reload via SessionState).</summary>
    public static void SetEditorOverride(int pool, int live)
    {
        UnityEditor.SessionState.SetInt(EditorPoolKey, pool);
        UnityEditor.SessionState.SetInt(EditorLiveKey, live);
        UnityEditor.SessionState.SetBool(EditorFlagKey, true);
    }

    private static bool TryConsumeEditorOverride(out int pool, out int live)
    {
        pool = 0;
        live = 0;
        if (!UnityEditor.SessionState.GetBool(EditorFlagKey, false))
        {
            return false;
        }

        pool = UnityEditor.SessionState.GetInt(EditorPoolKey, 0);
        live = UnityEditor.SessionState.GetInt(EditorLiveKey, 0);
        UnityEditor.SessionState.EraseBool(EditorFlagKey);
        return true;
    }
#endif

    public static bool ValidateG4Config(int pool, int live, out string error)
    {
        if (pool <= 0 || pool > PerfArgs.MaxG4PerfPool)
        {
            error = "g4_pool=" + pool + " out of range 1.." + PerfArgs.MaxG4PerfPool;
            return false;
        }

        if (live <= 0)
        {
            error = "g4_live=" + live + " out of range";
            return false;
        }

        if (live > pool)
        {
            error = "g4_live=" + live + " exceeds g4_pool=" + pool;
            return false;
        }

        error = null;
        return true;
    }

    /// <summary>Rescales swarm spawn counts proportionally so they sum exactly to pool.</summary>
    public static int RescaleSpawns(SwarmSource swarm, int pool)
    {
        if (swarm == null || swarm.Spawns == null || swarm.Spawns.Count == 0 || pool <= 0)
        {
            return 0;
        }

        long existing = 0;
        for (int i = 0; i < swarm.Spawns.Count; i++)
        {
            existing += swarm.Spawns[i].Count;
        }

        int assigned = 0;
        for (int i = 0; i < swarm.Spawns.Count; i++)
        {
            int count = existing > 0
                ? (int)((long)pool * swarm.Spawns[i].Count / existing)
                : 0;
            swarm.Spawns[i].Count = count;
            assigned += count;
        }

        swarm.Spawns[0].Count += pool - assigned;
        return pool;
    }

    public static PoolSpawnRequest MakePerfSpawn(int count, int seed)
    {
        PoolSpawnRequest request = InkFireController.MakeSpawn(count, seed);
        request.MixTeams = 1;
        request.MixPeriod = InkMatchController.FastEveryTenth;
        return request;
    }

    private void Awake()
    {
        if (world == null)
        {
            world = GetComponent<SimulationWorld>();
        }

        if (fire == null)
        {
            fire = GetComponent<InkFireController>();
        }

        if (loop == null)
        {
            loop = GetComponent<InkPerfLoop>();
        }

        if (match == null)
        {
            match = GetComponent<InkMatchController>();
        }

        string error = null;
        int pool = PerfArgs.DefaultG4PerfPool;
        int live = PerfArgs.DefaultG4PerfLive;
#if UNITY_EDITOR
        if (TryConsumeEditorOverride(out int editorPool, out int editorLive))
        {
            pool = editorPool;
            live = editorLive;
            if (!ValidateG4Config(pool, live, out error))
            {
                // keep resolved values for the error log
            }
        }
        else
#endif
        {
            PerfArgs args = PerfArgs.Parse(InkG2Launch.GetLaunchArgs());
            pool = args.G4Pool;
            live = args.G4Live;
            error = args.G4PerfError;
        }

        requestedPool = pool;
        targetLive = live;
        if (error != null)
        {
            invalidRequest = true;
            Debug.LogError("INK_G4_PERF_ERROR reason=" + error + " reqPool=" + pool + " reqLive=" + live);
            // Stop the measurement window itself: no warmup/measure/DONE.
            if (Camera.main != null)
            {
                FPSDisplay fps = Camera.main.GetComponent<FPSDisplay>();
                if (fps != null)
                {
                    fps.enabled = false;
                }
            }

            return;
        }

        ApplyPool(pool);
    }

    private void ApplyPool(int pool)
    {
        if (world == null)
        {
            return;
        }

        // world.Effect returns the runtime copy (useRuntimeCopy), so the
        // shared effect asset is never mutated. Awake order (-1000) puts this
        // before SimulationWorld.OnEnable -> Build.
        EffectAsset effect = world.Effect;
        if (effect != null && effect.ResolveSource() is SwarmSource swarm)
        {
            RescaleSpawns(swarm, pool);
        }
    }

    private void Start()
    {
        if (world == null)
        {
            return;
        }

        if (invalidRequest)
        {
            world.DispatchMarkDead(0, 1);
            if (loop != null)
            {
                loop.enabled = false;
            }

            return;
        }

        if (loop != null)
        {
            loop.Center = SharedCenter;
            loop.enabled = true;
        }

        Debug.Log(
            "INK_G4_PERF start reqPool=" + requestedPool +
            " allocPool=" + world.ParticleCount +
            " reqLive=" + targetLive +
            " charge=" + (match != null ? match.ActiveChargeSeconds.ToString("0.###", CultureInfo.InvariantCulture) : "na") +
            " fireRadius=" + InkFireController.Radius.ToString("0.###", CultureInfo.InvariantCulture) +
            " fieldStr=" + (match != null ? match.FireRepulsionStrength.ToString("0.###", CultureInfo.InvariantCulture) : "na") +
            " fieldRad=" + (match != null ? match.FireRepulsionRadius.ToString("0.###", CultureInfo.InvariantCulture) : "na") +
            " fieldEdge=" + (match != null ? match.FireRepulsionEdge.ToString("0.###", CultureInfo.InvariantCulture) : "na"));

        // Initial fill preparation happens on the first Update (below): the
        // match controller rebuilds the world in its own Start, which runs
        // after this Start (execution order -1000) and would resurrect the
        // swarm source fill.
    }

    private void Update()
    {
        if (invalidRequest)
        {
            if (!fillPrepared && world != null)
            {
                fillPrepared = true;
                world.DispatchMarkDead(0, 1);
            }

            return;
        }

        if (world == null || world.Paused)
        {
            return;
        }

        steps++;
        if (fire != null && fire.ActiveZoneCount > 0)
        {
            fireSteps++;
        }

        clock += Time.deltaTime;
        float cycle = clock % CycleSeconds;
        int nextCycle = (int)(clock / CycleSeconds);
        if (nextCycle != cycleIndex)
        {
            cycleIndex = nextCycle;
            tapped = false;
            refillQueued = false;
            LogCycle();
        }

        if (!tapped && cycle >= TapAt && fire != null)
        {
            tapped = fire.TryPlace(SharedCenter);
            Debug.Log("INK_G4_PERF tap cycle=" + cycleIndex + " ok=" + (tapped ? 1 : 0) + " live=" + lastLive);
        }

        if (!fillPrepared)
        {
            fillPrepared = true;
            // Initial fill through the ordinary GPU spawn (10% fast), not the
            // all-team0 swarm source: clear the source fill first.
            world.DispatchMarkDead(0, 1);
            fillRemaining = targetLive;
            Debug.Log("INK_G4_PERF fill prepared target=" + targetLive);
        }

        PumpInitialFill();

        if (!refillQueued && cycle >= RefillAt)
        {
            RequestLiveThenSpawn();
        }

        RequestCounts();
    }

    private void PumpInitialFill()
    {
        if (fillRemaining <= 0 || world.SpawnPending)
        {
            return;
        }

        int chunk = fillRemaining;
        int seed = 700000 + fillSerial;
        bool ok = world.TryEnqueuePoolSpawn(MakePerfSpawn(chunk, seed));
        if (ok)
        {
            fillRemaining -= chunk;
            fillSerial++;
            Debug.Log("INK_G4_PERF fill queued=" + chunk + " remaining=" + fillRemaining + " seed=" + seed);
        }
    }

    private void RequestLiveThenSpawn()
    {
        if (world.SpawnPending || !world.TryGetParticleBuffer(BuiltinAttributes.TeamId, out GraphicsBuffer teams))
        {
            return;
        }

        refillQueued = true;
        int generation = world.WorldGeneration;
        int serial = ++refillSerial;
        AsyncGPUReadback.Request(teams, request =>
        {
            if (serial != refillSerial || generation != world.WorldGeneration)
            {
                return;
            }

            if (request.hasError)
            {
                refillQueued = false;
                return;
            }

            int live = CountLive(request.GetData<uint>());
            lastLive = live;
            int need = Mathf.Max(0, targetLive - live);
            if (need <= 0)
            {
                Debug.Log("INK_G4_PERF refill live=" + live + " spawn=0");
                return;
            }

            refillCount++;
            int seed = 800000 + refillCount;
            bool ok = world.TryEnqueuePoolSpawn(MakePerfSpawn(need, seed));
            Debug.Log("INK_G4_PERF refill live=" + live + " need=" + need + " seed=" + seed + " queued=" + (ok ? 1 : 0));
        });
    }

    private static int CountLive(Unity.Collections.NativeArray<uint> data)
    {
        int live = 0;
        for (int i = 0; i < data.Length; i++)
        {
            if (data[i] <= 1u)
            {
                live++;
            }
        }

        return live;
    }

    private void RequestCounts()
    {
        if (countPending || !world.TryGetParticleBuffer(BuiltinAttributes.TeamId, out GraphicsBuffer teams))
        {
            return;
        }

        countPending = true;
        int generation = world.WorldGeneration;
        AsyncGPUReadback.Request(teams, request =>
        {
            countPending = false;
            if (generation != world.WorldGeneration || request.hasError)
            {
                return;
            }

            lastLive = CountLive(request.GetData<uint>());
        });

        world.RequestZoneCounters(result =>
        {
            if (!result.Success || result.Counters == null || result.Counters.Length <= DeadSlot.BeaconSlot)
            {
                return;
            }

            beaconHits = (int)result.Counters[DeadSlot.BeaconSlot].Total;
        });
    }

    private void LogCycle()
    {
        float fireShare = steps > 0 ? (float)fireSteps / steps : 0f;
        Debug.Log(
            "INK_G4_PERF cycle=" + cycleIndex +
            " live=" + lastLive +
            " target=" + targetLive +
            " fireShare=" + fireShare.ToString("0.###", CultureInfo.InvariantCulture) +
            " beacon=" + beaconHits +
            " refill=" + refillCount);
    }
}
