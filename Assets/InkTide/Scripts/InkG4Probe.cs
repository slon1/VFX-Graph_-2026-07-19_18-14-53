using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Diagnostic G4 window: empty pool, one wave, 15 s after the spawn step.
/// </summary>
public sealed class InkG4Probe : MonoBehaviour
{
    public const float WindowSeconds = 15f;
    public const int LoopSegments = 32;

    [SerializeField] private SimulationWorld world;
    [SerializeField] private InkMatchController match;
    [SerializeField] private InkFireController fire;
    [SerializeField] private InkInput input;
    [SerializeField] private bool mixed;
    [SerializeField] private bool left = true;
    [SerializeField] private int seed = 1;
    [SerializeField] private bool loop = true;
    [SerializeField] private Vector2 loopCenter = Vector2.zero;
    [SerializeField] private float loopRadius = 5f;
    [SerializeField] private float loopStart = 8.0f;
    [SerializeField] private float loopSeconds = 1f;
    [SerializeField] private float tapAt = 9.6f;
    [SerializeField] private Vector2 tapPoint = Vector2.zero;
    [SerializeField] private float interceptStrokeX = -41.6f;
    [SerializeField] private float interceptStrokeHalf = 16f;
    [SerializeField] private float interceptStrokeStart = 1.6f;
    [SerializeField] private float interceptStrokeSeconds = 0.6f;
    [SerializeField] private int interceptStrokeSegments = 16;
    [SerializeField] private float interceptFireAt = 6.2f;
    [SerializeField] private float interceptFireX = -30f;
    [SerializeField] private float interceptFireZ = 14f;
    [SerializeField] private int interceptFireLimit = 1;

    private bool started;
    private bool finished;
    private bool tapped;
    private bool spawnBound;
    private float spawnAt = -1f;
    private int spawnStep;
    private int spawnRequestId;
    private float cpuClaimAt = -1f;
    private int loopSegment;
    private int interceptSegment;
    private Vector3 loopPrev;
    private Vector3 interceptPrev;
    private int accepted;
    private int rejected;
    private float firstFireAt = -1f;
    private Vector2 firstFirePoint;
    private bool horizonReadIssued;
    private int horizonRetries;
    private int latchedStep;
    private float finishAt;
    private InkMatchController.Upgrade upgrade;
    private bool completed;

    public bool Completed => completed;
    public static string LastDoneLine { get; private set; }

    public void Configure(bool mixedWave, bool leftSide, int waveSeed, bool loopTactic, InkMatchController.Upgrade startUpgrade)
    {
        mixed = mixedWave;
        left = leftSide;
        seed = waveSeed;
        loop = loopTactic;
        upgrade = startUpgrade;
        loopCenter = Vector2.zero;
        tapPoint = Vector2.zero;
        interceptStrokeX = left ? -Mathf.Abs(interceptStrokeX) : Mathf.Abs(interceptStrokeX);
        interceptFireX = left ? -Mathf.Abs(interceptFireX) : Mathf.Abs(interceptFireX);
    }

    /// <summary>
    /// Loop point for a segment: 0 is the start, <see cref="LoopSegments"/> closes the loop.
    /// The right side mirrors the left across the loop centre in X (xR = 2*cx - xL), Z is
    /// unchanged, so the point order is kept and the winding reverses. Both sides share
    /// this trajectory, so neither side can jump across the diameter.
    /// </summary>
    public static Vector3 LoopPoint(int segment, bool leftSide, Vector2 center, float radius)
    {
        float a = segment * Mathf.PI * 2f / LoopSegments;
        float sign = leftSide ? 1f : -1f;
        return new Vector3(
            center.x + sign * Mathf.Cos(a) * radius,
            0f,
            center.y + Mathf.Sin(a) * radius);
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
        match?.BeginMatch(keepBonus: true);
        Arm();
    }

    public void Arm()
    {
        started = true;
        finished = false;
        tapped = false;
        spawnBound = false;
        spawnAt = -1f;
        spawnStep = 0;
        spawnRequestId = 0;
        cpuClaimAt = -1f;
        loopSegment = 0;
        interceptSegment = 0;
        accepted = 0;
        rejected = 0;
        firstFireAt = -1f;
        firstFirePoint = Vector2.zero;
        completed = false;
        LastDoneLine = null;
        horizonReadIssued = false;
        horizonRetries = 0;
        latchedStep = 0;
        finishAt = 0f;
        loopPrev = LoopPoint(0, left, loopCenter, loopRadius);
        interceptPrev = new Vector3(interceptStrokeX, 0f, -interceptStrokeHalf);
        Debug.Log(
            "INK_G4_PROBE start mixed=" + (mixed ? 1 : 0) +
            " side=" + (left ? "L" : "R") +
            " seed=" + seed +
            " tactic=" + (loop ? "loop" : "intercept") +
            " upgrade=" + upgrade);
    }

    private void Update()
    {
        if (!started || world == null || match == null)
        {
            return;
        }

        if (finished)
        {
            if (!horizonReadIssued)
            {
                RequestHorizon();
            }

            return;
        }

        BindSpawn();
        if (spawnBound)
        {
            float since = world.SimulationTime - spawnAt;
            if (loop)
            {
                DriveLoop(since);
            }
            else
            {
                DriveIntercept(since);
            }

            if (world.SimulationTime + 1e-4f >= spawnAt + WindowSeconds)
            {
                finished = true;
                finishAt = world.SimulationTime;
                latchedStep = world.SimulationStep;
                world.Paused = true;
                fire?.LatchHorizon(latchedStep);
                RequestHorizon();
            }
        }
    }

    private void BindSpawn()
    {
        if (spawnBound || match.LastSpawnClaimed <= 0)
        {
            return;
        }

        if (world.LastSpawnRequestId != 0 && match.LastSpawnRequestId != 0
            && world.LastSpawnRequestId != match.LastSpawnRequestId)
        {
            return;
        }

        spawnBound = true;
        spawnAt = match.LastSpawnTime > 0f ? match.LastSpawnTime : world.LastSpawnTime;
        spawnStep = match.LastSpawnStep > 0 ? match.LastSpawnStep : world.LastSpawnStep;
        spawnRequestId = match.LastSpawnRequestId != 0 ? match.LastSpawnRequestId : world.LastSpawnRequestId;
        cpuClaimAt = match.CpuSpawnReadbackTime;
        Debug.Log(
            "INK_G4_PROBE spawn request=" + spawnRequestId +
            " step=" + spawnStep +
            " t=" + spawnAt.ToString("0.###") +
            " cpu=" + cpuClaimAt.ToString("0.###") +
            " claimed=" + match.LastSpawnClaimed);
    }

    private void DriveLoop(float since)
    {
        DrawLoopProgress(since);
        if (!tapped && since >= tapAt)
        {
            tapped = true;
            PlaceFire(tapPoint);
        }
    }

    private void DriveIntercept(float since)
    {
        DrawInterceptStroke(since);
        if (!tapped && since >= interceptFireAt && accepted < interceptFireLimit)
        {
            tapped = true;
            PlaceFire(new Vector2(interceptFireX, interceptFireZ));
        }
    }

    private void PlaceFire(Vector2 point)
    {
        bool ok = fire != null && match.TryAcceptFire(out _) && fire.TryPlace(point);
        if (ok)
        {
            match.NotifyFireAccepted();
            accepted++;
            if (firstFireAt < 0f)
            {
                firstFireAt = world != null ? world.SimulationTime - spawnAt : 0f;
                firstFirePoint = point;
            }
        }
        else
        {
            rejected++;
        }
    }

    private void DrawLoopProgress(float since)
    {
        if (since < loopStart || loopSegment >= LoopSegments || loopSeconds <= 0f)
        {
            return;
        }

        float u = Mathf.Clamp01((since - loopStart) / loopSeconds);
        int target = u >= 1f ? LoopSegments : Mathf.FloorToInt(u * LoopSegments);
        while (loopSegment < target)
        {
            loopSegment++;
            Vector3 next = LoopPoint(loopSegment, left, loopCenter, loopRadius);
            match.HandleStrokeSegment(0, loopPrev, next, InkMatchController.WideStrokeRadius);
            loopPrev = next;
        }
    }

    private void DrawInterceptStroke(float since)
    {
        if (since < interceptStrokeStart || interceptSegment >= interceptStrokeSegments || interceptStrokeSeconds <= 0f)
        {
            return;
        }

        float u = Mathf.Clamp01((since - interceptStrokeStart) / interceptStrokeSeconds);
        int target = u >= 1f ? interceptStrokeSegments : Mathf.FloorToInt(u * interceptStrokeSegments);
        while (interceptSegment < target)
        {
            interceptSegment++;
            float z = -interceptStrokeHalf + (2f * interceptStrokeHalf * interceptSegment / interceptStrokeSegments);
            Vector3 next = new Vector3(interceptStrokeX, 0f, z);
            match.HandleStrokeSegment(0, interceptPrev, next, InkMatchController.WideStrokeRadius);
            interceptPrev = next;
        }
    }

    private void RequestHorizon()
    {
        if (horizonReadIssued || world == null)
        {
            return;
        }

        horizonReadIssued = true;
        int generation = world.WorldGeneration;
        int step = latchedStep > 0 ? latchedStep : world.SimulationStep;
        world.RequestZoneCounters(result => OnHorizon(generation, step, result));
    }

    private void OnHorizon(int generation, int step, ZoneReadbackResult result)
    {
        if (world == null || generation != world.WorldGeneration)
        {
            return;
        }

        if (!result.Success || result.Counters == null || result.Step < step)
        {
            horizonRetries++;
            horizonReadIssued = false;
            Debug.LogWarning(
                "INK_G4_PROBE retry reason=" + (!result.Success || result.Counters == null ? "read_failed" : "stale_step") +
                " step=" + result.Step +
                " latched=" + step +
                " retries=" + horizonRetries);
            if (horizonRetries >= 8)
            {
                Debug.LogError("INK_G4_PROBE invalid reason=read_failed retries=" + horizonRetries);
            }

            return;
        }

        fire?.SettleFromSnapshot(result);
        uint flash = 0;
        uint kills = 0;
        if (fire != null && !fire.TrySumIgnitions(out flash, out kills))
        {
            horizonRetries++;
            horizonReadIssued = false;
            Debug.LogWarning("INK_G4_PROBE retry reason=ignitions_open retries=" + horizonRetries);
            return;
        }

        uint beacon = 0;
        if (result.Counters.Length > DeadSlot.BeaconSlot)
        {
            beacon = result.Counters[DeadSlot.BeaconSlot].Total;
        }

        int live = 0;
        if (world.TryGetParticleBuffer(BuiltinAttributes.TeamId, out GraphicsBuffer teams))
        {
            uint[] ids = new uint[teams.count];
            teams.GetData(ids);
            for (int i = 0; i < ids.Length; i++)
            {
                if (ids[i] != DeadSlot.TeamId)
                {
                    live++;
                }
            }
        }

        int claimed = match != null ? match.LastSpawnClaimed : 0;
        int accounted = (int)kills + (int)beacon + live;
        float stroke = match != null ? match.InkSpentStroke : 0f;
        float fireSpend = match != null ? match.InkSpentFire : 0f;
        float bonus = match != null ? match.BonusGranted : 0f;
        LastDoneLine =
            "INK_G4_PROBE done mixed=" + (mixed ? 1 : 0) +
            " side=" + (left ? "L" : "R") +
            " seed=" + seed +
            " tactic=" + (loop ? "loop" : "intercept") +
            " upgrade=" + upgrade +
            " spawnAt=" + spawnAt.ToString("0.###") +
            " spawnStep=" + spawnStep +
            " request=" + spawnRequestId +
            " cpuClaim=" + cpuClaimAt.ToString("0.###") +
            " finishAt=" + finishAt.ToString("0.###") +
            " claimed=" + claimed +
            " beacon=" + beacon +
            " hp=" + (match != null ? match.Health : 0) +
            " flash=" + flash +
            " kills=" + kills +
            " stroke=" + stroke.ToString("0.###") +
            " fire=" + fireSpend.ToString("0.###") +
            " bonus=" + bonus.ToString("0.###") +
            " net=" + (stroke + fireSpend - bonus).ToString("0.###") +
            " live=" + live +
            " accounted=" + accounted +
            " balance=" + (accounted == claimed ? 1 : 0) +
            " accepted=" + accepted +
            " rejected=" + rejected +
            " fireAt=" + firstFireAt.ToString("0.###") +
            " fireX=" + firstFirePoint.x.ToString("0.###") +
            " fireZ=" + firstFirePoint.y.ToString("0.###") +
            " hpZero=" + (match != null && match.HpZeroConfirmed ? 1 : 0) +
            " hpZeroAt=" + (match != null ? match.HpZeroTime.ToString("0.###") : "0") +
            " hpZeroStep=" + (match != null ? match.HpZeroStep : 0) +
            " step=" + step;
        Debug.Log(LastDoneLine);
        if (accounted != claimed)
        {
            Debug.LogError(
                "INK_G4_PROBE invalid reason=balance claimed=" + claimed +
                " kills=" + kills +
                " beacon=" + beacon +
                " live=" + live);
        }

        completed = true;
    }
}
