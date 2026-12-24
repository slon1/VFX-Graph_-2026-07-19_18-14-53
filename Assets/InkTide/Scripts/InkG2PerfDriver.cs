using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Reproducible G2 Perf modes: stroke only, fire cycle, or 90% dead.
/// Launch: -inkG2Mode stroke|fire|dead90
/// </summary>
public sealed class InkG2PerfDriver : MonoBehaviour
{
    public enum Mode
    {
        StrokeOnly = 0,
        Fire = 1,
        Dead90 = 2,
    }

    public const float CycleSeconds = 3f;
    public const float TapAt = 1.0f;
    public const float FlashAt = 1.3f;
    public const float ExtinguishAt = 2.8f;
    public const float FireWarmup = 8f;
    public static readonly Vector2 SharedCenter = Vector2.zero;

    [SerializeField] private SimulationWorld world;
    [SerializeField] private InkFireController fire;
    [SerializeField] private InkPerfLoop loop;
    [SerializeField] private Mode mode = Mode.StrokeOnly;
    [SerializeField] private int startLive = 10000;

    private float clock;
    private int cycleIndex;
    private bool tapped;
    private bool refillQueued;
    private bool refillConfirmed = true;
    private bool markedDead;
    private bool countPending;
    private int lastLive;
    private int lastDead;
    private int liveBeforeRefill;
    private bool refillLogged;
    private int refillCycle;
    private int tapLive;
    private int tapDead;

    public Mode CurrentMode => mode;

    public void SetMode(Mode next)
    {
        mode = next;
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

        if (InkG2Launch.TryGetPair(out int pairIndex, out bool drawLoop))
        {
            EnterPairMode(pairIndex, drawLoop);
            return;
        }

        ApplyLaunchMode();
        if (fire != null)
        {
            fire.StartLive = startLive;
        }
    }

    public void EnterPairMode(int pairIndex, bool drawLoop)
    {
        if (loop != null)
        {
            loop.enabled = false;
        }

        InkG2PairCompare pair = GetComponent<InkG2PairCompare>();
        if (pair != null)
        {
            pair.Configure(pairIndex, drawLoop);
            if (InkG2Launch.TryGetPairSetupScatter())
            {
                pair.UseScatterSetup();
            }

            pair.enabled = true;
        }

        Debug.Log("INK_G2_LAUNCH pair=" + pairIndex + " branch=" + (drawLoop ? "loop" : "wait"));
        enabled = false;
    }

    private void Start()
    {
        if (mode == Mode.Dead90 && world != null)
        {
            int capacity = Mathf.Max(world.ParticleCount, startLive);
            int groups = 4;
            int groupSize = Mathf.Max(1, capacity / groups);
            int keep = Mathf.Max(1, (capacity / 10) / groups);
            world.DispatchMarkDead(keep, groupSize);
            markedDead = true;
            Debug.Log("INK_G2_DEAD90 capacity=" + capacity + " keepPerGroup=" + keep + " groupSize=" + groupSize);
        }

        if (loop != null)
        {
            loop.Center = SharedCenter;
            loop.enabled = true;
        }

        if (mode == Mode.Fire)
        {
            Debug.Log(
                "INK_G2_FIRE warmup=" + FireWarmup.ToString("0.0") +
                " center=" + SharedCenter.x + "," + SharedCenter.y);
        }
    }

    private void Update()
    {
        clock += Time.deltaTime;
        if (mode == Mode.Fire && clock < FireWarmup)
        {
            RequestCounts();
            return;
        }

        float fireClock = mode == Mode.Fire ? clock - FireWarmup : clock;
        float cycle = fireClock % CycleSeconds;
        int nextCycle = (int)(fireClock / CycleSeconds);
        if (nextCycle != cycleIndex)
        {
            if (mode == Mode.Fire && !refillConfirmed)
            {
                RequestCounts();
                return;
            }

            cycleIndex = nextCycle;
            tapped = false;
            refillQueued = false;
            LogCycle();
        }

        if (mode == Mode.Fire && fire != null)
        {
            if (!tapped && cycle >= TapAt && refillConfirmed && lastLive == startLive && lastDead == 0)
            {
                tapped = fire.TryPlace(SharedCenter);
                tapLive = lastLive;
                tapDead = lastDead;
                Debug.Log(
                    "INK_G2_FIRE tap cycle=" + cycleIndex +
                    " ok=" + (tapped ? 1 : 0) +
                    " live=" + tapLive +
                    " dead=" + tapDead);
            }

            if (tapped && !refillQueued && cycle >= ExtinguishAt && fire.ZonesIdle)
            {
                refillQueued = fire.TryRefill();
                if (refillQueued)
                {
                    refillConfirmed = false;
                }

                liveBeforeRefill = lastLive;
                refillLogged = false;
                refillCycle = cycleIndex;
                Debug.Log(
                    "INK_G2_FIRE refill cycle=" + cycleIndex +
                    " liveBefore=" + lastLive +
                    " deadBefore=" + lastDead +
                    " queued=" + (refillQueued ? 1 : 0));
            }
        }

        RequestCounts();
    }

    private void ApplyLaunchMode()
    {
        string[] args = InkG2Launch.GetLaunchArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] != "-inkG2Mode")
            {
                continue;
            }

            string value = args[i + 1];
            if (value == "fire")
            {
                mode = Mode.Fire;
            }
            else if (value == "dead90")
            {
                mode = Mode.Dead90;
            }
            else
            {
                mode = Mode.StrokeOnly;
            }
        }
    }

    private void RequestCounts()
    {
        if (countPending || world == null || !world.TryGetParticleBuffer(BuiltinAttributes.TeamId, out GraphicsBuffer teams))
        {
            return;
        }

        countPending = true;
        AsyncGPUReadback.Request(teams, request =>
        {
            countPending = false;
            if (request.hasError)
            {
                return;
            }

            var data = request.GetData<uint>();
            int live = 0;
            int dead = 0;
            for (int i = 0; i < data.Length; i++)
            {
                if (data[i] == DeadSlot.TeamId)
                {
                    dead++;
                }
                else if (data[i] <= 1u)
                {
                    live++;
                }
            }

            lastLive = live;
            lastDead = dead;
            if (refillQueued && !refillLogged && live == startLive && dead == 0)
            {
                refillLogged = true;
                refillConfirmed = true;
                Debug.Log(
                    "INK_G2_FIRE refillDone cycle=" + refillCycle +
                    " liveBefore=" + liveBeforeRefill +
                    " liveAfter=" + live +
                    " spawned=" + (live - liveBeforeRefill) +
                    " dead=" + dead);
            }
        });
    }

    private void LogCycle()
    {
        int zones = fire != null ? fire.ActiveZoneCount : 0;
        int kills = fire != null ? fire.KillTotal : 0;
        Debug.Log(
            "INK_G2_CYCLE mode=" + mode +
            " cycle=" + cycleIndex +
            " live=" + lastLive +
            " dead=" + lastDead +
            " zones=" + zones +
            " kills=" + kills +
            " marked=" + (markedDead ? 1 : 0));
    }
}
