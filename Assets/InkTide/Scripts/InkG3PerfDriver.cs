using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Deterministic G3 Perf load: stroke, fire, pool refill, beacon hits.
/// </summary>
public sealed class InkG3PerfDriver : MonoBehaviour
{
    public const float CycleSeconds = 3f;
    public const float TapAt = 1.0f;
    public static readonly Vector2 SharedCenter = new Vector2(-18f, 0f);

    [SerializeField] private SimulationWorld world;
    [SerializeField] private InkFireController fire;
    [SerializeField] private InkPerfLoop loop;
    [SerializeField] private InkMatchController match;
    [SerializeField] private int startLive = 10000;
    [SerializeField] private int refillSeedBase = 1;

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
    }

    private void Start()
    {
        if (loop != null)
        {
            loop.Center = SharedCenter;
            loop.enabled = true;
        }

        Debug.Log("INK_G3_PERF seedBase=" + refillSeedBase + " startLive=" + startLive);
    }

    private void Update()
    {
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
            Debug.Log("INK_G3_PERF tap cycle=" + cycleIndex + " ok=" + (tapped ? 1 : 0) + " live=" + lastLive);
        }

        if (!refillQueued && cycle >= 2.4f)
        {
            RequestLiveThenSpawn();
        }

        RequestCounts();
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

            var data = request.GetData<uint>();
            int live = 0;
            for (int i = 0; i < data.Length; i++)
            {
                if (data[i] <= 1u)
                {
                    live++;
                }
            }

            lastLive = live;
            int need = Mathf.Max(0, startLive - live);
            if (need <= 0)
            {
                Debug.Log("INK_G3_PERF refill live=" + live + " spawn=0");
                return;
            }

            refillCount++;
            int seed = refillSeedBase + refillCount - 1;
            bool ok = world.TryEnqueuePoolSpawn(InkFireController.MakeSpawn(need, seed));
            Debug.Log("INK_G3_PERF refill live=" + live + " need=" + need + " seed=" + seed + " queued=" + (ok ? 1 : 0));
        });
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

            var data = request.GetData<uint>();
            int live = 0;
            for (int i = 0; i < data.Length; i++)
            {
                if (data[i] <= 1u)
                {
                    live++;
                }
            }

            lastLive = live;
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
            "INK_G3_PERF cycle=" + cycleIndex +
            " live=" + lastLive +
            " fireShare=" + fireShare.ToString("0.###") +
            " beacon=" + beaconHits +
            " refill=" + refillCount);
    }
}
