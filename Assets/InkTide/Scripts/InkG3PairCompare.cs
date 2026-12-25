using UnityEngine;

/// <summary>
/// Scripted G3 pair branch on [0, 16). Coordinates locked from the first-wave probe.
/// </summary>
public sealed class InkG3PairCompare : MonoBehaviour
{
    public const float Horizon = 16f;
    public const int LoopSegments = 32;

    [SerializeField] private SimulationWorld world;
    [SerializeField] private InkMatchController match;
    [SerializeField] private InkFireController fire;
    [SerializeField] private InkInput input;
    [SerializeField] private bool prepared = true;
    [SerializeField] private bool bonus;
    [SerializeField] private Vector2 loopCenter = new Vector2(-26f, 0f);
    [SerializeField] private float loopRadius = 8f;
    [SerializeField] private float loopStart = 4.2f;
    [SerializeField] private float loopSeconds = 1f;
    [SerializeField] private float tapAt = 5.9f;
    [SerializeField] private Vector2 tapPoint = new Vector2(-18f, 0f);
    [SerializeField] private float directTapPeriod = 0.8f;
    [SerializeField] private float directTapStart = 1.2f;

    private int pairIndex;
    private float clock;
    private bool started;
    private bool finished;
    private bool tapped;
    private float nextDirectTap;
    private int loopSegment;
    private Vector3 loopPrev;
    private int accepted;
    private int rejected;
    private bool horizonReadIssued;

    public void Configure(int index, bool preparedBranch, bool bonusEnabled)
    {
        pairIndex = index;
        prepared = preparedBranch;
        bonus = bonusEnabled;
        match?.SetBonusEnabled(bonusEnabled);
    }

    private void Awake()
    {
        if (world == null)
        {
            world = GetComponent<SimulationWorld>();
        }

        if (match == null)
        {
            match = GetComponent<InkMatchController>();
        }

        if (fire == null)
        {
            fire = GetComponent<InkFireController>();
        }

        if (input == null)
        {
            input = GetComponent<InkInput>();
        }
    }

    private void Start()
    {
        match?.SetBonusEnabled(bonus);
        if (match != null)
        {
            match.HoldFinish = true;
        }

        match?.BeginMatch(keepBonus: true);
        started = true;
        nextDirectTap = directTapStart;
        loopPrev = new Vector3(loopCenter.x + loopRadius, 0f, loopCenter.y);
        Debug.Log(
            "INK_G3_PAIR pair=" + pairIndex +
            " branch=" + (prepared ? "prepared" : "direct") +
            " bonus=" + (bonus ? 1 : 0) +
            " loop=" + loopCenter.x + "," + loopCenter.y +
            " loopStart=" + loopStart +
            " tapAt=" + tapAt +
            " tap=" + tapPoint.x + "," + tapPoint.y);
    }

    private void Update()
    {
        if (!started || finished || world == null || match == null)
        {
            return;
        }

        clock = world.SimulationTime;
        if (prepared)
        {
            DrivePrepared();
        }
        else
        {
            DriveDirect();
        }

        if (clock >= Horizon)
        {
            finished = true;
            world.Paused = true;
            RequestHorizon();
        }
    }

    private void DrivePrepared()
    {
        DrawLoopProgress();

        if (!tapped && clock >= tapAt)
        {
            tapped = true;
            PlaceFire(tapPoint);
        }
    }

    private void DriveDirect()
    {
        if (clock < nextDirectTap)
        {
            return;
        }

        nextDirectTap = clock + directTapPeriod;
        PlaceFire(new Vector2(PathX(clock), 0f));
    }

    private void PlaceFire(Vector2 point)
    {
        bool ok = fire != null && match.TryAcceptFire(out _) && fire.TryPlace(point);
        if (ok)
        {
            match.NotifyFireAccepted();
            accepted++;
        }
        else
        {
            rejected++;
        }
    }

    private void DrawLoopProgress()
    {
        if (clock < loopStart || loopSegment >= LoopSegments || loopSeconds <= 0f)
        {
            return;
        }

        float u = Mathf.Clamp01((clock - loopStart) / loopSeconds);
        int target = u >= 1f ? LoopSegments : Mathf.FloorToInt(u * LoopSegments);
        while (loopSegment < target)
        {
            loopSegment++;
            float a = loopSegment * Mathf.PI * 2f / LoopSegments;
            Vector3 next = new Vector3(
                loopCenter.x + Mathf.Cos(a) * loopRadius,
                0f,
                loopCenter.y + Mathf.Sin(a) * loopRadius);
            match.HandleStrokeSegment(0, loopPrev, next, 3f);
            loopPrev = next;
        }
    }

    /// <summary>First-wave centroid X from the editor probe: t=2.054 → x=-49.76, 5.86 m/s.</summary>
    public static float PathX(float time)
    {
        return Mathf.Clamp(-49.76f + 5.86f * (time - 2.054f), -56f, -4f);
    }

    private void RequestHorizon()
    {
        if (horizonReadIssued || world == null)
        {
            return;
        }

        horizonReadIssued = true;
        int generation = world.WorldGeneration;
        int step = world.SimulationStep;
        world.RequestZoneCounters(result => OnHorizon(generation, step, result));
    }

    private void OnHorizon(int generation, int latchedStep, ZoneReadbackResult result)
    {
        if (world == null || generation != world.WorldGeneration)
        {
            return;
        }

        if (!result.Success || result.Counters == null || result.Step < latchedStep)
        {
            horizonReadIssued = false;
            RequestHorizon();
            return;
        }

        uint beacon = 0;
        uint kills = 0;
        uint flashKills = 0;
        int n = result.Counters.Length;
        for (int i = 0; i < n; i++)
        {
            if (i == DeadSlot.BeaconSlot)
            {
                beacon = result.Counters[i].Total;
            }

            if (i < DeadSlot.MaxFireSlots)
            {
                kills += result.Counters[i].Total;
                flashKills += result.Counters[i].Flash;
            }
        }

        Debug.Log(
            "INK_G3_PAIR done pair=" + pairIndex +
            " branch=" + (prepared ? "prepared" : "direct") +
            " bonus=" + (bonus ? 1 : 0) +
            " accepted=" + accepted +
            " rejected=" + rejected +
            " step=" + result.Step);
        Debug.Log(
            "INK_G3_PAIR metrics pair=" + pairIndex +
            " branch=" + (prepared ? "prepared" : "direct") +
            " bonus=" + (bonus ? 1 : 0) +
            " stroke=" + match.InkSpentStroke.ToString("0.###") +
            " fire=" + match.InkSpentFire.ToString("0.###") +
            " bonusInk=" + match.BonusGranted.ToString("0.###") +
            " flashKills=" + flashKills +
            " kills=" + kills +
            " beacon=" + beacon +
            " hp=" + match.Health +
            " ink=" + match.Ink.ToString("0.###") +
            " step=" + result.Step);
    }
}
