using System.Globalization;
using UnityEngine;

/// <summary>
/// Temporary scripted driver for an ordinary G4 match (rebalance control pair).
/// Not a probe window: no probeRun, growth and field run as in manual Play.
/// Actions are timed from the simulation time of the actual wave spawn
/// (LastSpawnTime), even when the spawn claim arrives later.
/// Measurement ends when wave 5 spawns or the match is lost.
/// </summary>
public sealed class InkG4ControlMatch : MonoBehaviour
{
    // Fixed input scenario (DOC/last/ink-tide-combat-rebalance-control-scenario.txt).
    public const float LoopStartSeconds = 8.0f;
    public const float LoopSeconds = 1f;
    public const float LoopFireAtSeconds = 9.6f;
    public const float LoopRadius = 5f;
    public const float InterceptStrokeStartSeconds = 1.6f;
    public const float InterceptStrokeSeconds = 0.6f;
    public const int InterceptStrokeSegments = 16;
    public const float InterceptStrokeHalf = 16f;
    public const float InterceptStrokeX = 41.6f;
    public const float InterceptFireAtSeconds = 6.2f;
    public const int EndWave = 5;

    // Odd (loop) waves: base scenario (loop + centre fire at +9.6 s) plus
    // calibration strengthening, fixed before the comparison. Calibration
    // runs (report §7): one fire loses wave 1 (0 HP at +15 s); ~85 particles
    // leak to the beacon in the first ~0.5 s of the pulse, before the +9.6
    // flash; late centre fires (+11 s and later) and late ring cleanup fires
    // on (+-5,0)/(0,+-5) find almost nobody (0-4 kills) — the surviving
    // wave-1 particles are a straggler stream that reaches the beacon
    // during wave 2, outside the fire discs' reach and timing. Fixed
    // strengthening: an early centre fire whose flash meets the pulse head
    // (+7.9 s) and a follow-up after the base burn (+11.4 s). Waves 2 and 4
    // keep the one-fire scenario untouched.
    private static readonly float[] LoopFireTimes = { 7.9f, LoopFireAtSeconds, 11.4f };

    private SimulationWorld world;
    private InkMatchController match;
    private InkFireController fire;

    private int fastEvery = InkMatchController.FastEveryFifth;
    private bool began;
    private bool done;
    private bool choiceSelectedForPause;
    private int boundRequestId;
    private int wave;
    private float spawnAt = -1f;
    private int loopSegment;
    private Vector3 loopPrev;
    private int interceptSegment;
    private Vector3 interceptPrev;
    private int loopFireIndex;
    private bool interceptFireDone;

    public void Configure(int fastEveryValue)
    {
        fastEvery = fastEveryValue == InkMatchController.FastEveryTenth
            ? InkMatchController.FastEveryTenth
            : InkMatchController.FastEveryFifth;
    }

    private void Awake()
    {
        world = GetComponent<SimulationWorld>();
        match = GetComponent<InkMatchController>();
        fire = GetComponent<InkFireController>();
    }

    private void Start()
    {
        if (match == null || began)
        {
            return;
        }

        began = true;
        match.BeginMatch(true);
        Debug.Log(
            "INK_G4_CONTROL start fastEvery=" + fastEvery +
            " bonus=" + (match.BonusEnabled ? 1 : 0) +
            " growth=" + (match.BeaconGrowthTrial ? 1 : 0) +
            " field=" + (match.FireRepulsionTrial && match.FireRepulsionFieldEnabled ? 1 : 0) +
            " strength=" + match.FireRepulsionStrength.ToString("0.###", CultureInfo.InvariantCulture) +
            " radius=" + match.FireRepulsionRadius.ToString("0.###", CultureInfo.InvariantCulture) +
            " edge=" + match.FireRepulsionEdge.ToString("0.###", CultureInfo.InvariantCulture));
    }

    private void Update()
    {
        if (!began || done || match == null || world == null)
        {
            return;
        }

        if (match.CurrentPhase == InkMatchController.Phase.Result)
        {
            Finish("result");
            return;
        }

        if (match.CurrentPhase == InkMatchController.Phase.Choice && !choiceSelectedForPause)
        {
            choiceSelectedForPause = true;
            match.SelectUpgrade(InkMatchController.Upgrade.StrongCurrent);
            Debug.Log("INK_G4_CONTROL choice upgrade=StrongCurrent step=" + world.SimulationStep);
        }
        else if (match.CurrentPhase != InkMatchController.Phase.Choice)
        {
            choiceSelectedForPause = false;
        }

        BindSpawn();
        if (done || wave < 1 || wave > 4)
        {
            return;
        }

        float since = world.SimulationTime - spawnAt;
        if ((wave % 2) == 1)
        {
            DriveLoop(since);
        }
        else
        {
            DriveIntercept(since);
        }
    }

    private void BindSpawn()
    {
        int requestId = match.LastSpawnRequestId;
        if (requestId == 0 || requestId == boundRequestId || match.LastSpawnStep <= 0)
        {
            return;
        }

        boundRequestId = requestId;
        wave++;
        spawnAt = match.LastSpawnTime > 0f ? match.LastSpawnTime : world.LastSpawnTime;
        loopSegment = 0;
        loopPrev = InkG4Probe.LoopPoint(0, true, Vector2.zero, LoopRadius);
        interceptSegment = 0;
        interceptPrev = new Vector3(InterceptStrokeX, 0f, -InterceptStrokeHalf);
        loopFireIndex = 0;
        interceptFireDone = false;
        Debug.Log(
            "INK_G4_CONTROL spawn wave=" + wave +
            " request=" + requestId +
            " step=" + match.LastSpawnStep +
            " t=" + spawnAt.ToString("0.###", CultureInfo.InvariantCulture) +
            " wavesAccepted=" + match.WavesAccepted);

        if (wave >= EndWave)
        {
            Finish("wave" + EndWave + "_spawn");
        }
    }

    private void DriveLoop(float since)
    {
        if (since >= LoopStartSeconds && loopSegment < InkG4Probe.LoopSegments)
        {
            float u = Mathf.Clamp01((since - LoopStartSeconds) / LoopSeconds);
            int target = u >= 1f ? InkG4Probe.LoopSegments : Mathf.FloorToInt(u * InkG4Probe.LoopSegments);
            while (loopSegment < target)
            {
                loopSegment++;
                Vector3 next = InkG4Probe.LoopPoint(loopSegment, true, Vector2.zero, LoopRadius);
                match.HandleStrokeSegment(0, loopPrev, next, InkMatchController.WideStrokeRadius);
                loopPrev = next;
            }
        }

        while (loopFireIndex < LoopFireCount() && since >= LoopFireTime(loopFireIndex))
        {
            PlaceFire(Vector2.zero, LoopFireTime(loopFireIndex));
            loopFireIndex++;
        }
    }

    private void DriveIntercept(float since)
    {
        if (since >= InterceptStrokeStartSeconds && interceptSegment < InterceptStrokeSegments)
        {
            float u = Mathf.Clamp01((since - InterceptStrokeStartSeconds) / InterceptStrokeSeconds);
            int target = u >= 1f ? InterceptStrokeSegments : Mathf.FloorToInt(u * InterceptStrokeSegments);
            while (interceptSegment < target)
            {
                interceptSegment++;
                float z = -InterceptStrokeHalf
                    + (2f * InterceptStrokeHalf * interceptSegment / InterceptStrokeSegments);
                Vector3 next = new Vector3(InterceptStrokeX, 0f, z);
                match.HandleStrokeSegment(0, interceptPrev, next, InkMatchController.WideStrokeRadius);
                interceptPrev = next;
            }
        }

        if (!interceptFireDone && since >= InterceptFireAtSeconds)
        {
            interceptFireDone = true;
            PlaceFire(new Vector2(30f, 14f), InterceptFireAtSeconds);
        }
    }

    private int LoopFireCount() => LoopFireTimes.Length;

    private float LoopFireTime(int index) => LoopFireTimes[index];

    private void PlaceFire(Vector2 point, float scheduledAt)
    {
        bool accepted = match.TryAcceptFire(out string reason);
        bool ok = accepted && fire != null && fire.TryPlace(point);
        Debug.Log(
            "INK_G4_CONTROL fire wave=" + wave +
            " at=" + scheduledAt.ToString("0.###", CultureInfo.InvariantCulture) +
            " since=" + (world.SimulationTime - spawnAt).ToString("0.###", CultureInfo.InvariantCulture) +
            " point=" + point.x.ToString("0.###", CultureInfo.InvariantCulture) + "," + point.y.ToString("0.###", CultureInfo.InvariantCulture) +
            " ok=" + (ok ? 1 : 0) +
            (string.IsNullOrEmpty(reason) ? string.Empty : " reason=" + reason));
    }

    private void Finish(string reason)
    {
        if (done)
        {
            return;
        }

        done = true;
        world.Paused = true;
        Debug.Log(
            "INK_G4_CONTROL done fastEvery=" + fastEvery +
            " reason=" + reason +
            " wave=" + wave +
            " wavesAccepted=" + match.WavesAccepted +
            " health=" + match.Health +
            " strokeSpent=" + match.InkSpentStroke.ToString("0.###", CultureInfo.InvariantCulture) +
            " fireSpent=" + match.InkSpentFire.ToString("0.###", CultureInfo.InvariantCulture) +
            " step=" + world.SimulationStep +
            " t=" + world.SimulationTime.ToString("0.###", CultureInfo.InvariantCulture));
    }
}
