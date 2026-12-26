using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// G3 match: start pause, waves, ink, beacon HP, HUD and restart.
/// Combat rules stay in the game layer.
/// </summary>
[DefaultExecutionOrder(-40)]
public sealed class InkMatchController : MonoBehaviour
{
    public enum Phase
    {
        Start = 0,
        Match = 1,
        AwaitResult = 2,
        Result = 3,
        AwaitChoice = 4,
        Choice = 5,
    }

    public enum Upgrade
    {
        None = 0,
        FastIgnite = 1,
        StrongCurrent = 2,
    }

    public enum StrokePreset
    {
        Basic = 0,
        Wide = 1,
    }

    public const int WaveCount = 20;
    public const int WaveSize = 500;
    public const float FirstWaveAt = 1f;
    public const float WavePeriod = 15f;
    public const float BasicStrokeRadius = 3f;
    public const float WideStrokeRadius = 4f;
    public const float WideStrokeCostPerMeter = 0.3f;
    public const float StrongCurrentScale = 1.25f;
    public const float FastCurrentResponse = 0.6f;
    public const float BeaconRadiusBeforeWave2 = 4f;
    public const float BeaconRadiusBeforeWave3 = 4.5f;
    public const int FastEveryFifth = 5;
    public const int FastEveryTenth = 10;
    // Rebalance trial defaults (owner-selected). Diagnostic probe windows keep
    // InkG4Launch.DefaultRepulsionStrength / InkFireController.RepulsionRadius.
    public const float TrialRepulsionStrength = 10f;
    public const float TrialRepulsionRadius = 10f;
    public const float TrialRepulsionEdge = 0.25f;

    [SerializeField] private SimulationWorld world;
    [SerializeField] private InkFireController fire;
    [SerializeField] private InkInput input;
    [SerializeField] private LoopRetentionMeter meter;
    [SerializeField] private InkBeaconVisual beacon;
    [SerializeField] private bool bonusEnabled;
    [SerializeField] private bool autoStart;
    [SerializeField] private bool perfLoad;
    [SerializeField] private bool startEmpty = true;
    [SerializeField] private float matchSeconds = 300f;
    [SerializeField] private int beaconHealth = 100;
    [SerializeField] private float inkCapacity = 100f;
    [SerializeField] private float inkRegen = 5f;
    [SerializeField] private StrokePreset strokePreset;
    [SerializeField] private float strokeCostPerMeter = 0.5f;
    [SerializeField] private float fireCost = 15f;
    [SerializeField] private float fireCooldown = 0.75f;
    [SerializeField] private float beaconRadius = 3f;
    [SerializeField] private bool beaconGrowthTrial;
    [SerializeField] private bool fireRepulsionTrial;
    [SerializeField] private bool fireRepulsionFieldEnabled = true;
    [SerializeField] private float fireRepulsionStrength = TrialRepulsionStrength;
    [SerializeField] private float fireRepulsionEdge = TrialRepulsionEdge;
    [SerializeField] private float fireRepulsionRadius = TrialRepulsionRadius;
    [SerializeField] private int fastEvery = 5;
    [SerializeField] private int perfSeed = 1;
    [SerializeField] private bool g4Mode;

    private readonly ZoneCommand[] zoneScratch = new ZoneCommand[DeadSlot.MaxZones];
    private Phase phase = Phase.Start;
    private float ink;
    private int health;
    private uint appliedBeacon;
    private float cooldownUntil;
    private int nextWave;
    private bool waveHeld;
    private int heldWave;
    private float heldWaveAt;
    private int heldSeed;
    private bool spawnReadPending;
    private int spawnReadGeneration;
    private bool counterReadPending;
    private bool finalReadIssued;
    private bool defeatLatched;
    private string resultText = "";
    private int matchSerial;
    private float bonusGranted;
    private float inkSpentStroke;
    private float inkSpentFire;
    private int wavesAccepted;
    private int lastSpawnClaimed;
    private int lastSpawnRequestId;
    private int lastSpawnStep;
    private float lastSpawnTime;
    private float cpuSpawnReadbackTime;
    private int lastSeenSpawnRequest;
    private bool hpZeroConfirmed;
    private float hpZeroTime;
    private int hpZeroStep;
    private int pendingClaimWave;
    private int pendingClaimSeed;
    private int pendingClaimMixed;
    private int pendingClaimMixPeriod;
    private bool pendingClaimLeft;
    private int finalStep;
    private bool finalStepLatched;
    private Rect startRect = new Rect(0f, 0f, 280f, 228f);
    private Rect resultRect = new Rect(0f, 0f, 280f, 140f);
    private Rect choiceRect = new Rect(0f, 0f, 320f, 232f);
    private float matchClock;
    private Upgrade upgrade;
    private int pendingChoiceWave;
    private int resumeWave;
    private bool choiceReadIssued;
    private bool probeRun;
    private bool controlRun;
    private bool probeMixed;
    private bool probeLeft = true;
    private int probeSeed = 1;
    private Upgrade probeUpgrade;
    private float activeBeaconRadius;
    private float probeBeaconRadius;

    public Phase CurrentPhase => phase;
    public bool CombatEnabled => phase == Phase.Match && world != null && !world.Paused;
    public bool BonusEnabled => bonusEnabled;
    public StrokePreset Preset => strokePreset;
    public float ActiveStrokeRadius => strokePreset == StrokePreset.Wide ? WideStrokeRadius : BasicStrokeRadius;
    public float ActiveStrokeCostPerMeter => strokePreset == StrokePreset.Wide ? WideStrokeCostPerMeter : strokeCostPerMeter;
    public float ActiveChargeSeconds => fireRepulsionTrial
        ? InkFireClock.TrialChargeSeconds
        : upgrade == Upgrade.FastIgnite ? InkFireClock.FastChargeSeconds : InkFireClock.ChargeSeconds;
    public Upgrade CurrentUpgrade => upgrade;
    public bool G4Mode => g4Mode;
    public bool ProbeRun => probeRun;
    public bool ControlRun => controlRun;
    public bool BeaconGrowthTrial => beaconGrowthTrial;
    public bool FireRepulsionTrial => fireRepulsionTrial;
    public bool FireRepulsionFieldEnabled => fireRepulsionTrial && fireRepulsionFieldEnabled;
    public float FireRepulsionStrength => Mathf.Max(0f, fireRepulsionStrength);
    public float FireRepulsionEdge => probeRun ? InkFireController.RepulsionEdge : fireRepulsionEdge;
    public float FireRepulsionRadius => probeRun ? InkFireController.RepulsionRadius : fireRepulsionRadius;
    public int FastPeriod => fastEvery == FastEveryTenth ? FastEveryTenth : FastEveryFifth;
    private bool ShowRepulsionControls => isActiveAndEnabled && phase == Phase.Match && g4Mode && fireRepulsionTrial && !probeRun;

    public float ActiveBeaconRadius
    {
        get
        {
            if (activeBeaconRadius > 0f)
            {
                return activeBeaconRadius;
            }

            if (probeRun && probeBeaconRadius > 0f)
            {
                return probeBeaconRadius;
            }

            return beaconRadius;
        }
    }

    /// <summary>Radius the beacon will have after the choice on the current pause (unchanged outside the trial).</summary>
    public float PendingBeaconRadius
    {
        get
        {
            if (!beaconGrowthTrial || probeRun || !g4Mode)
            {
                return ActiveBeaconRadius;
            }

            if (pendingChoiceWave == 2)
            {
                return BeaconRadiusBeforeWave2;
            }

            if (pendingChoiceWave == 3)
            {
                return BeaconRadiusBeforeWave3;
            }

            return ActiveBeaconRadius;
        }
    }
    public float MatchClock => g4Mode ? matchClock : Time.time;
    public float Ink => ink;
    public float InkSpentStroke => inkSpentStroke;
    public float InkSpentFire => inkSpentFire;
    public float BonusGranted => bonusGranted;
    public int Health => health;
    public string ResultText => resultText;
    public int FinalStep => finalStep;
    public int WavesAccepted => wavesAccepted;
    public int LastSpawnClaimed => lastSpawnClaimed;
    public int LastSpawnRequestId => lastSpawnRequestId;
    public int LastSpawnStep => lastSpawnStep;
    public float LastSpawnTime => lastSpawnTime;
    public float CpuSpawnReadbackTime => cpuSpawnReadbackTime;
    public bool HpZeroConfirmed => hpZeroConfirmed;
    public float HpZeroTime => hpZeroTime;
    public int HpZeroStep => hpZeroStep;
    public float MatchSeconds
    {
        get => matchSeconds;
        set => matchSeconds = Mathf.Max(0.1f, value);
    }

    public bool PerfLoad
    {
        get => perfLoad;
        set => perfLoad = value;
    }

    /// <summary>Pair measurement keeps stepping through [0, 16) after the beacon reaches zero.</summary>
    public bool HoldFinish { get; set; }

    private void Awake()
    {
        Bind();
        ApplyLaunchFlags();
        if (beacon == null)
        {
            GameObject host = new GameObject("InkBeacon");
            host.transform.SetParent(transform, false);
            beacon = host.AddComponent<InkBeaconVisual>();
        }

        activeBeaconRadius = ActiveBeaconRadius;
        beacon.Configure(activeBeaconRadius);
    }

    private void Start()
    {
        Bind();
        if (InkG3Launch.TryGetPair(out _, out _, out _))
        {
            return;
        }

        if (InkG4Launch.TryGetProbe(out _, out _, out _, out _, out _, out _))
        {
            return;
        }

        if (phase == Phase.Match)
        {
            return;
        }

        ResetMatchState();
        if (world != null)
        {
            world.Paused = true;
            if (startEmpty && !perfLoad)
            {
                world.DispatchMarkDead(0, 1);
            }
        }

        SubmitBeaconOnly();
        if (autoStart || perfLoad)
        {
            BeginMatch(keepBonus: true);
        }
    }

    private void Update()
    {
        Bind();
        if (world == null)
        {
            return;
        }

        if (phase == Phase.Match)
        {
            float dt = Time.deltaTime * (world.Effect != null ? world.Effect.SimulationSpeed : 1f);
            if (!world.Paused)
            {
                ink = Mathf.Min(inkCapacity, ink + inkRegen * dt);
                if (g4Mode)
                {
                    matchClock += dt;
                }
            }

            if (!perfLoad)
            {
                TryLaunchWaves();
                TryReadSpawnClaim();
            }

            SubmitMatchZones();
            RequestCounters();
            if (!perfLoad && !HoldFinish && world.SimulationTime >= matchSeconds)
            {
                EnterAwaitResult();
            }
        }
        else if (phase == Phase.AwaitChoice)
        {
            RequestCounters();
        }
        else if (phase == Phase.AwaitResult)
        {
            RequestCounters();
        }
        else
        {
            SubmitBeaconOnly();
        }
    }

    public bool ContainsScreenPoint(Vector2 screen)
    {
        Vector2 gui = new Vector2(screen.x, Screen.height - screen.y);
        if (phase == Phase.Start)
        {
            return StartGuiRect().Contains(gui);
        }

        if (phase == Phase.Result)
        {
            return ResultGuiRect().Contains(gui);
        }

        if (phase == Phase.Choice || phase == Phase.AwaitChoice)
        {
            return ChoiceGuiRect().Contains(gui);
        }

        return ShowRepulsionControls && RepulsionGuiRect().Contains(gui);
    }

    public bool TryAcceptFire(out string reason)
    {
        reason = "";
        if (!CombatEnabled)
        {
            reason = "Огонь занят";
            return false;
        }

        if (fire != null && !fire.HasFreeSlot)
        {
            reason = "Огонь занят";
            return false;
        }

        if (CooldownNow() < cooldownUntil)
        {
            reason = "Огонь перезаряжается";
            return false;
        }

        if (ink + 1e-4f < fireCost)
        {
            reason = "Мало чернил";
            return false;
        }

        return true;
    }

    public void NotifyFireAccepted()
    {
        ink = Mathf.Max(0f, ink - fireCost);
        inkSpentFire += fireCost;
        cooldownUntil = CooldownNow() + fireCooldown;
    }

    public void HandleStrokeSegment(int finger, Vector3 a, Vector3 b, float radius)
    {
        if (!CombatEnabled || world == null)
        {
            return;
        }

        float length = Vector3.Distance(a, b);
        if (length <= 1e-4f)
        {
            return;
        }

        float costPerMeter = ActiveStrokeCostPerMeter;
        if (ink <= 1e-4f || costPerMeter <= 0f)
        {
            input?.AbortFinger(finger);
            meter?.CancelAttempt("ink");
            return;
        }

        float affordable = ink / costPerMeter;
        Vector3 end = b;
        bool abort = false;
        if (affordable < length)
        {
            end = Vector3.Lerp(a, b, affordable / length);
            length = affordable;
            abort = true;
        }

        bool accepted = world.EnqueueStroke(new StrokeSegment
        {
            A = a,
            Radius = radius,
            B = end,
            Weight = 1f,
        });
        if (!accepted)
        {
            Debug.Log("INK_STROKE overflow queue=" + world.PendingStrokeCount);
            return;
        }

        float cost = length * costPerMeter;
        ink = Mathf.Max(0f, ink - cost);
        inkSpentStroke += cost;
        meter?.AddStrokePoint(finger, end);
        if (abort)
        {
            input?.AbortFinger(finger);
            meter?.CancelAttempt("ink");
        }
    }

    public void SetBonusEnabled(bool enabled)
    {
        if (phase == Phase.Start)
        {
            bonusEnabled = enabled;
        }
    }

    public void SetStrokePreset(StrokePreset preset)
    {
        if (phase != Phase.Start || g4Mode)
        {
            return;
        }

        strokePreset = preset;
        Bind();
        if (input != null)
        {
            input.StrokeRadius = ActiveStrokeRadius;
        }
    }

    public void BeginMatch(bool keepBonus)
    {
        Bind();
        if (g4Mode)
        {
            strokePreset = StrokePreset.Wide;
        }

        if (input != null)
        {
            input.StrokeRadius = ActiveStrokeRadius;
        }

        matchSerial++;
        ResetMatchState();
        if (world != null)
        {
            world.Rebuild();
            world.Paused = false;
            if (startEmpty && !perfLoad)
            {
                world.DispatchMarkDead(0, 1);
            }

            for (int i = 0; i < DeadSlot.MaxZones; i++)
            {
                world.ResetZoneSlot(i);
            }
        }

        fire?.NotifyRestart();
        meter?.CancelAttempt("restart");
        ApplyUpgrade(probeRun ? probeUpgrade : Upgrade.None);
        phase = Phase.Match;
        if (!perfLoad && Camera.main != null)
        {
            FPSDisplay fps = Camera.main.GetComponent<FPSDisplay>();
            fps?.StartMatchMeasure(matchSeconds);
        }

        Debug.Log(
            "INK_G3 start bonus=" + (bonusEnabled ? 1 : 0) +
            " empty=" + (startEmpty && !perfLoad ? 1 : 0) +
            " seconds=" + matchSeconds.ToString("0.###") +
            " seedRule=waveIndex" +
            " preset=" + (strokePreset == StrokePreset.Wide ? "wide" : "basic") +
            " radius=" + ActiveStrokeRadius.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
            " cost=" + ActiveStrokeCostPerMeter.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
            " g4=" + (g4Mode ? 1 : 0) +
            " upgrade=" + upgrade);
    }

    public void PlayAgain()
    {
        BeginMatch(keepBonus: true);
    }

    public static int FlashBonus(uint flash)
    {
        return Mathf.Min(10, (int)(flash / 20u));
    }

    public static PoolSpawnRequest MakeWave(bool left, int seed)
    {
        if (left)
        {
            return new PoolSpawnRequest
            {
                Count = WaveSize,
                Seed = seed,
                DiskCount = 2,
                Disk0 = new Vector4(-56f, -12f, 4f, 0f),
                Disk1 = new Vector4(-56f, 12f, 4f, 0f),
            };
        }

        return new PoolSpawnRequest
        {
            Count = WaveSize,
            Seed = seed,
            DiskCount = 2,
            Disk0 = new Vector4(56f, -12f, 4f, 0f),
            Disk1 = new Vector4(56f, 12f, 4f, 0f),
        };
    }

    public static float WaveTime(int waveIndex)
    {
        return FirstWaveAt + WavePeriod * waveIndex;
    }

    private void Bind()
    {
        if (world == null)
        {
            world = GetComponent<SimulationWorld>();
        }

        if (fire == null)
        {
            fire = GetComponent<InkFireController>();
        }

        if (input == null)
        {
            input = GetComponent<InkInput>();
        }

        if (meter == null)
        {
            meter = GetComponent<LoopRetentionMeter>();
        }
    }

    private void ApplyLaunchFlags()
    {
        string[] args = InkG3Launch.GetLaunchArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "-inkG3Bonus" && i + 1 < args.Length)
            {
                bonusEnabled = args[i + 1] != "0";
            }
            else if (args[i] == "-inkG3AutoStart")
            {
                autoStart = true;
            }
            else if (args[i] == "-inkG3MatchSeconds" && i + 1 < args.Length
                && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float seconds))
            {
                matchSeconds = Mathf.Max(0.1f, seconds);
            }
            else if (args[i] == "-inkG4Bonus" && i + 1 < args.Length)
            {
                bonusEnabled = args[i + 1] != "0";
            }
        }

        if (g4Mode)
        {
            strokePreset = StrokePreset.Wide;
        }
    }

    private void ResetMatchState()
    {
        ink = inkCapacity;
        health = beaconHealth;
        appliedBeacon = 0;
        cooldownUntil = 0f;
        nextWave = 0;
        waveHeld = false;
        spawnReadPending = false;
        counterReadPending = false;
        finalReadIssued = false;
        finalStep = 0;
        finalStepLatched = false;
        defeatLatched = false;
        resultText = "";
        bonusGranted = 0f;
        inkSpentStroke = 0f;
        inkSpentFire = 0f;
        wavesAccepted = 0;
        lastSpawnClaimed = 0;
        lastSpawnRequestId = 0;
        lastSpawnStep = 0;
        lastSpawnTime = 0f;
        cpuSpawnReadbackTime = 0f;
        hpZeroConfirmed = false;
        hpZeroTime = 0f;
        hpZeroStep = 0;
        matchClock = 0f;
        pendingChoiceWave = 0;
        resumeWave = 0;
        choiceReadIssued = false;
        upgrade = Upgrade.None;
        phase = Phase.Start;
        // Restart keeps the trial choice but returns the beacon to its base (probe-fixed) radius.
        activeBeaconRadius = probeRun && probeBeaconRadius > 0f ? probeBeaconRadius : beaconRadius;
        beacon?.Configure(activeBeaconRadius);
    }

    public void SetBeaconGrowthTrial(bool enabled)
    {
        if (phase == Phase.Start)
        {
            beaconGrowthTrial = enabled;
        }
    }

    public void SetFireRepulsionTrial(bool enabled)
    {
        if (phase == Phase.Start)
        {
            fireRepulsionTrial = enabled;
            fireRepulsionFieldEnabled = true;
        }
    }

    public void SetFastPeriod(int period)
    {
        if (phase == Phase.Start && (period == FastEveryFifth || period == FastEveryTenth))
        {
            fastEvery = period;
        }
    }

    /// <summary>Temporary ordinary-match control run (not a probe window): growth + field on, bonus off, share from the queue.</summary>
    public void ConfigureControl(int fastPeriod)
    {
        controlRun = true;
        probeRun = false;
        g4Mode = true;
        bonusEnabled = false;
        beaconGrowthTrial = true;
        fireRepulsionTrial = true;
        fireRepulsionFieldEnabled = true;
        fastEvery = fastPeriod == FastEveryTenth ? FastEveryTenth : FastEveryFifth;
    }

    public void ConfigureProbe(bool mixed, bool left, int seed, Upgrade startUpgrade, float fixedBeaconRadius)
    {
        ConfigureProbe(mixed, left, seed, startUpgrade, fixedBeaconRadius, false, false, fireRepulsionStrength);
    }

    public void ConfigureProbe(
        bool mixed, bool left, int seed, Upgrade startUpgrade, float fixedBeaconRadius,
        bool repulsionTrial, bool repulsionField, float repulsionStrength)
    {
        probeRun = true;
        fireRepulsionTrial = repulsionTrial;
        fireRepulsionFieldEnabled = repulsionField;
        if (repulsionTrial)
        {
            beaconGrowthTrial = false;
        }

        if (InkG4Launch.IsAllowedRepulsionStrength(repulsionStrength))
        {
            fireRepulsionStrength = repulsionStrength;
        }
        else
        {
            Debug.LogError(
                "INK_G4_PROBE invalid repulsionStrength=" + repulsionStrength.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
                " allowed=0..10");
            fireRepulsionStrength = InkG4Launch.DefaultRepulsionStrength;
        }
        probeMixed = mixed;
        probeLeft = left;
        probeSeed = Mathf.Max(1, seed);
        probeUpgrade = startUpgrade;
        if (InkG4Launch.IsAllowedBeaconRadius(fixedBeaconRadius))
        {
            probeBeaconRadius = fixedBeaconRadius;
        }
        else
        {
            Debug.LogError(
                "INK_G4_PROBE invalid beaconRadius=" + fixedBeaconRadius.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
                " allowed=3,4,4.5");
            probeBeaconRadius = beaconRadius;
        }
        g4Mode = true;
        bonusEnabled = true;
        strokePreset = StrokePreset.Wide;
        autoStart = true;
        HoldFinish = true;
        matchSeconds = 20f;
    }

    public void TickEarlyPause()
    {
        Bind();
        if (!g4Mode || probeRun || world == null || phase != Phase.Match || world.Paused)
        {
            return;
        }

        if (nextWave >= WaveCount)
        {
            return;
        }

        int upcoming = nextWave + 1;
        if (upcoming == resumeWave)
        {
            return;
        }

        if (upcoming != 2 && upcoming != 3)
        {
            return;
        }

        float due = WaveTime(nextWave);
        if (world.SimulationTime + 1e-4f < due)
        {
            return;
        }

        EnterChoicePause(upcoming);
    }

    public void SelectUpgrade(Upgrade next)
    {
        if (phase != Phase.Choice)
        {
            return;
        }

        ApplyUpgrade(next);
        int choiceWave = pendingChoiceWave;
        ApplyBeaconGrowth(choiceWave);
        resumeWave = pendingChoiceWave;
        pendingChoiceWave = 0;
        finalStepLatched = false;
        phase = Phase.Match;
        if (world != null)
        {
            world.Paused = false;
        }

        Debug.Log("INK_G4 choice upgrade=" + upgrade + " wave=" + (nextWave + 1));
    }

    private void ApplyBeaconGrowth(int choiceWave)
    {
        if (!beaconGrowthTrial || !g4Mode || probeRun)
        {
            return;
        }

        float next = choiceWave == 2
            ? BeaconRadiusBeforeWave2
            : choiceWave == 3 ? BeaconRadiusBeforeWave3 : 0f;
        if (next <= 0f || Mathf.Approximately(activeBeaconRadius, next))
        {
            return;
        }

        float previous = ActiveBeaconRadius;
        activeBeaconRadius = next;
        beacon?.Configure(activeBeaconRadius);
        Debug.Log(
            "INK_G4 growth wave=" + choiceWave +
            " radius=" + previous.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
            "->" + activeBeaconRadius.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
            " step=" + (world != null ? world.SimulationStep : 0));
    }

    private void EnterChoicePause(int upcomingWave)
    {
        pendingChoiceWave = upcomingWave;
        choiceReadIssued = false;
        phase = Phase.AwaitChoice;
        if (world != null)
        {
            world.Paused = true;
            finalStep = world.SimulationStep;
            finalStepLatched = true;
        }

        input?.AbortHeldGestures();
        meter?.CancelAttempt("pause");
        Debug.Log(
            "INK_G4 pause wave=" + upcomingWave +
            " t=" + (world != null ? world.SimulationTime.ToString("0.###") : "0") +
            " step=" + (world != null ? world.SimulationStep : 0));
    }

    private void ApplyUpgrade(Upgrade next)
    {
        upgrade = next;
        if (world != null)
        {
            world.CurrentUpgradeScale = next == Upgrade.StrongCurrent ? StrongCurrentScale : 1f;
        }
    }

    private float CooldownNow()
    {
        return g4Mode ? matchClock : Time.time;
    }

    private void TryLaunchWaves()
    {
        if (world.Paused)
        {
            return;
        }

        if (waveHeld)
        {
            TrySendWave(heldWave, heldSeed, heldWaveAt);
            return;
        }

        if (nextWave >= WaveCount || (probeRun && nextWave >= 1))
        {
            return;
        }

        float due = WaveTime(nextWave);
        if (world.SimulationTime + 1e-4f < due)
        {
            return;
        }

        int waveNumber = nextWave + 1;
        int seed = probeRun ? probeSeed : waveNumber;
        TrySendWave(waveNumber, seed, due);
    }

    private void TrySendWave(int waveNumber, int seed, float due)
    {
        bool left = probeRun ? probeLeft : (waveNumber % 2) == 1;
        bool mixed = g4Mode && (probeRun ? probeMixed : (waveNumber % 2) == 0);
        if (world.SpawnPending)
        {
            waveHeld = true;
            heldWave = waveNumber;
            heldSeed = seed;
            heldWaveAt = due;
            return;
        }

        PoolSpawnRequest request = MakeWave(left, seed);
        request.MixTeams = mixed ? 1 : 0;
        request.MixPeriod = mixed ? FastPeriod : 0;
        bool ok = world.TryEnqueuePoolSpawn(request);
        if (!ok)
        {
            waveHeld = true;
            heldWave = waveNumber;
            heldSeed = seed;
            heldWaveAt = due;
            return;
        }

        waveHeld = false;
        nextWave = waveNumber;
        if (resumeWave == waveNumber)
        {
            resumeWave = 0;
        }

        wavesAccepted++;
        pendingClaimWave = waveNumber;
        pendingClaimSeed = seed;
        pendingClaimMixed = mixed ? 1 : 0;
        pendingClaimMixPeriod = mixed ? FastPeriod : 0;
        pendingClaimLeft = left;
        Debug.Log(
            (g4Mode ? "INK_G4" : "INK_G3") + " wave=" + waveNumber +
            " side=" + (left ? "L" : "R") +
            " mixed=" + (mixed ? 1 : 0) +
            " seed=" + seed +
            " due=" + due.ToString("0.###") +
            " t=" + world.SimulationTime.ToString("0.###") +
            " step=" + world.SimulationStep);
    }

    private void TryReadSpawnClaim()
    {
        if (pendingClaimWave <= 0 || world.SpawnPending || world.LastSpawnRequestId == lastSeenSpawnRequest)
        {
            return;
        }

        lastSeenSpawnRequest = world.LastSpawnRequestId;
        RequestSpawnClaim(pendingClaimWave, pendingClaimSeed, pendingClaimMixed, pendingClaimMixPeriod, pendingClaimLeft);
        pendingClaimWave = 0;
    }

    private void RequestSpawnClaim(int waveNumber, int seed, int mixed, int mixPeriod, bool left)
    {
        if (spawnReadPending || world == null)
        {
            return;
        }

        spawnReadPending = true;
        spawnReadGeneration = world.WorldGeneration;
        int serial = matchSerial;
        world.RequestSpawnClaimed(result =>
        {
            spawnReadPending = false;
            if (serial != matchSerial || result.Generation != spawnReadGeneration)
            {
                return;
            }

            if (!result.Success)
            {
                return;
            }

            lastSpawnClaimed = Mathf.Min(result.Claimed, WaveSize);
            lastSpawnRequestId = result.RequestId;
            lastSpawnStep = world != null ? world.LastSpawnStep : result.Step;
            lastSpawnTime = world != null ? world.LastSpawnTime : 0f;
            cpuSpawnReadbackTime = Time.realtimeSinceStartup;
            int missing = Mathf.Max(0, WaveSize - lastSpawnClaimed);
            Debug.Log(
                (g4Mode ? "INK_G4" : "INK_G3") + " spawn wave=" + waveNumber +
                " seed=" + seed +
                " request=" + result.RequestId +
                " claimed=" + lastSpawnClaimed +
                " missing=" + missing +
                " step=" + result.Step);
            if (g4Mode)
            {
                LogSpawnComposition(waveNumber, result.RequestId, lastSpawnClaimed, mixed, mixPeriod, left);
            }
        });
    }

    private void LogSpawnComposition(int waveNumber, int requestId, int claimed, int mixed, int mixPeriod, bool left)
    {
        int period = mixPeriod > 0 ? mixPeriod : FastEveryFifth;
        int requestedFast = mixed != 0 ? (WaveSize / 2) / period : 0;
        int requestedRegular = (WaveSize / 2) - requestedFast;
        int regular0 = 0;
        int fast0 = 0;
        int regular1 = 0;
        int fast1 = 0;
        if (world != null
            && world.TryGetParticleBuffer(BuiltinAttributes.TeamId, out GraphicsBuffer teams)
            && world.TryGetParticleBuffer(BuiltinAttributes.Position, out GraphicsBuffer positions))
        {
            uint[] ids = new uint[teams.count];
            Vector3[] pos = new Vector3[positions.count];
            teams.GetData(ids);
            positions.GetData(pos);
            for (int i = 0; i < ids.Length; i++)
            {
                if (ids[i] == DeadSlot.TeamId)
                {
                    continue;
                }

                bool upper = pos[i].z >= 0f;
                if (ids[i] == 1u)
                {
                    if (upper)
                    {
                        fast1++;
                    }
                    else
                    {
                        fast0++;
                    }
                }
                else if (upper)
                {
                    regular1++;
                }
                else
                {
                    regular0++;
                }
            }
        }

        int accepted = Mathf.Min(claimed, WaveSize);
        int disk0 = (accepted + 1) / 2;
        int disk1 = accepted / 2;
        int expectFast0 = mixed != 0 ? disk0 / period : 0;
        int expectFast1 = mixed != 0 ? disk1 / period : 0;
        int expectRegular0 = disk0 - expectFast0;
        int expectRegular1 = disk1 - expectFast1;
        Debug.Log(
            "INK_G4 composition wave=" + waveNumber +
            " request=" + requestId +
            " side=" + (left ? "L" : "R") +
            " mixed=" + mixed +
            " mixPeriod=" + (mixed != 0 ? period : 0) +
            " claimed=" + claimed +
            " reqD0r=" + requestedRegular +
            " reqD0f=" + requestedFast +
            " reqD1r=" + requestedRegular +
            " reqD1f=" + requestedFast +
            " expD0r=" + expectRegular0 +
            " expD0f=" + expectFast0 +
            " expD1r=" + expectRegular1 +
            " expD1f=" + expectFast1 +
            " liveD0r=" + regular0 +
            " liveD0f=" + fast0 +
            " liveD1r=" + regular1 +
            " liveD1f=" + fast1 +
            " missD0r=" + Mathf.Max(0, requestedRegular - expectRegular0) +
            " missD0f=" + Mathf.Max(0, requestedFast - expectFast0) +
            " missD1r=" + Mathf.Max(0, requestedRegular - expectRegular1) +
            " missD1f=" + Mathf.Max(0, requestedFast - expectFast1));
    }

    private void SubmitMatchZones()
    {
        int count = 0;
        if (fire != null)
        {
            count = fire.CopyBurningZones(zoneScratch, 0);
        }

        zoneScratch[count] = BeaconZone();
        world.SetZones(zoneScratch, count + 1);
    }

    private void SubmitBeaconOnly()
    {
        if (world == null)
        {
            return;
        }

        zoneScratch[0] = BeaconZone();
        world.SetZones(zoneScratch, 1);
    }

    private ZoneCommand BeaconZone()
    {
        return new ZoneCommand
        {
            Center = Vector2.zero,
            Radius = ActiveBeaconRadius,
            TeamMask = 0b11,
            Action = (uint)ZoneAction.Kill,
            SlotId = (uint)DeadSlot.BeaconSlot,
            FirstStep = 0u,
            Order = 1000u,
        };
    }

    private void EnterAwaitResult()
    {
        if (world != null)
        {
            world.Paused = true;
            finalStep = world.SimulationStep;
            finalStepLatched = true;
        }

        phase = Phase.AwaitResult;
        finalReadIssued = false;
    }

    /// <summary>Stops new steps and waits for counters that cover the latched step.</summary>
    public void StopAndAwaitCounters()
    {
        EnterAwaitResult();
    }

    public void ApplyCounterSnapshot(ZoneReadbackResult result)
    {
        OnCounters(matchSerial, world != null ? world.WorldGeneration : 0, result);
    }

    private void RequestCounters()
    {
        if (counterReadPending || world == null)
        {
            return;
        }

        if (phase == Phase.AwaitResult && finalReadIssued)
        {
            return;
        }

        counterReadPending = true;
        int generation = world.WorldGeneration;
        int serial = matchSerial;
        if (phase == Phase.AwaitResult)
        {
            finalReadIssued = true;
        }

        world.RequestZoneCounters(result => OnCounters(serial, generation, result));
    }

    private void OnCounters(int serial, int generation, ZoneReadbackResult result)
    {
        counterReadPending = false;
        if (serial != matchSerial || generation != world.WorldGeneration)
        {
            return;
        }

        if (!result.Success || result.Counters == null)
        {
            if (phase == Phase.AwaitResult)
            {
                finalReadIssued = false;
            }

            return;
        }

        bool coversBoundary = !finalStepLatched || result.Step >= finalStep;
        if (phase == Phase.AwaitChoice || phase == Phase.AwaitResult)
        {
            if (!result.Success)
            {
                if (phase == Phase.AwaitResult)
                {
                    finalReadIssued = false;
                }

                return;
            }

            // G4: на паузе выбора не принимаем снимок предыдущей границы. G3 финиш:
            // устаревший снимок до finalStep обновляет счётчик, исход ждёт шага finalStep.
            if (phase == Phase.AwaitChoice && !coversBoundary)
            {
                return;
            }
        }

        ApplyBeacon(result);
        ApplyFlashBonus(result);
        if (health <= 0 && !defeatLatched && phase == Phase.Match && !HoldFinish && !perfLoad)
        {
            defeatLatched = true;
            EnterAwaitResult();
        }

        if (phase == Phase.AwaitChoice)
        {
            if (!finalStepLatched || result.Step < finalStep)
            {
                return;
            }

            if (health <= 0 && !HoldFinish)
            {
                defeatLatched = true;
                EnterAwaitResult();
                resultText = "Поражение";
                phase = Phase.Result;
                return;
            }

            phase = Phase.Choice;
            Debug.Log("INK_G4 choice open wave=" + pendingChoiceWave + " hp=" + health + " upgrade=" + upgrade);
            return;
        }

        if (phase != Phase.AwaitResult || !result.Success)
        {
            return;
        }

        if (!finalStepLatched || result.Step < finalStep)
        {
            finalReadIssued = false;
            return;
        }

        resultText = health <= 0 ? "Поражение" : "Победа";
        phase = Phase.Result;
        if (!perfLoad && Camera.main != null)
        {
            FPSDisplay fps = Camera.main.GetComponent<FPSDisplay>();
            fps?.EndMatchMeasure();
        }

        Debug.Log(
            "INK_G3 result " + resultText +
            " hp=" + health +
            " ink=" + ink.ToString("0.###") +
            " stroke=" + inkSpentStroke.ToString("0.###") +
            " fire=" + inkSpentFire.ToString("0.###") +
            " bonus=" + bonusGranted.ToString("0.###") +
            " step=" + result.Step +
            " final=" + finalStep);
    }

    private void ApplyBeacon(ZoneReadbackResult result)
    {
        if (result.Counters.Length <= DeadSlot.BeaconSlot)
        {
            return;
        }

        uint total = result.Counters[DeadSlot.BeaconSlot].Total;
        if (total > appliedBeacon)
        {
            int delta = (int)(total - appliedBeacon);
            health = Mathf.Max(0, health - delta);
            appliedBeacon = total;
            if (health <= 0 && !hpZeroConfirmed)
            {
                hpZeroConfirmed = true;
                hpZeroTime = world != null ? world.SimulationTime : 0f;
                hpZeroStep = result.Step;
            }
            Debug.Log(
                "INK_G3 beacon hit delta=" + delta +
                " hp=" + health +
                " total=" + total +
                " step=" + result.Step);
        }
    }

    private void ApplyFlashBonus(ZoneReadbackResult result)
    {
        if (!bonusEnabled || fire == null || result.Counters == null)
        {
            return;
        }

        // Bonus is applied from fire slot flash once per zone via fire HUD logs.
        // Re-read flash here and grant from a local mask stored on the fire controller.
        fire.GrantFlashBonuses(result.Counters, this);
    }

    public bool TryGrantFlashBonus(int slot, uint flash)
    {
        if (!bonusEnabled || flash == 0)
        {
            return false;
        }

        int add = FlashBonus(flash);
        if (add <= 0)
        {
            Debug.Log("INK_G3 bonus slot=" + slot + " flash=" + flash + " add=0");
            return true;
        }

        float before = ink;
        ink = Mathf.Min(inkCapacity, ink + add);
        bonusGranted += ink - before;
        Debug.Log("INK_G3 bonus slot=" + slot + " flash=" + flash + " add=" + add + " ink=" + ink.ToString("0.###"));
        return true;
    }

    private void OnGUI()
    {
        GUI.Label(new Rect(8f, 8f, 320f, 22f), "маяк " + health);
        GUI.Label(new Rect(8f, 30f, 320f, 22f), "чернила " + ink.ToString("0.0"));
        float remain = phase == Phase.Match || phase == Phase.AwaitResult || phase == Phase.AwaitChoice || phase == Phase.Choice
            ? Mathf.Max(0f, matchSeconds - (world != null ? world.SimulationTime : 0f))
            : matchSeconds;
        GUI.Label(new Rect(8f, 52f, 320f, 22f), "время " + remain.ToString("0.0"));

        if (ShowRepulsionControls)
        {
            DrawRepulsionControls();
        }

        if (phase == Phase.Start)
        {
            Rect rect = StartGuiRect();
            GUI.Box(rect, "Старт");
            GUI.Label(new Rect(rect.x + 12f, rect.y + 28f, 250f, 22f), "Симуляция на паузе");
            bool next = GUI.Toggle(new Rect(rect.x + 12f, rect.y + 56f, 250f, 22f), bonusEnabled, "Бонус за вспышку");
            if (next != bonusEnabled)
            {
                bonusEnabled = next;
            }

            float startY = 84f;
            if (!g4Mode)
            {
                bool basic = GUI.Toggle(new Rect(rect.x + 12f, rect.y + 84f, 250f, 22f), strokePreset == StrokePreset.Basic, "Базовый · 3 м · 0,5/м");
                if (basic && strokePreset != StrokePreset.Basic)
                {
                    SetStrokePreset(StrokePreset.Basic);
                }

                bool wide = GUI.Toggle(new Rect(rect.x + 12f, rect.y + 108f, 250f, 22f), strokePreset == StrokePreset.Wide, "Широкий · 4 м · 0,3/м");
                if (wide && strokePreset != StrokePreset.Wide)
                {
                    SetStrokePreset(StrokePreset.Wide);
                }

                startY = 140f;
            }
            else
            {
                GUI.Label(new Rect(rect.x + 12f, rect.y + 84f, 250f, 22f), "Штрих 4 м · 0,3/м");
                bool growth = GUI.Toggle(new Rect(rect.x + 12f, rect.y + 108f, 250f, 22f), beaconGrowthTrial, "Рост маяка (проба)");
                if (growth != beaconGrowthTrial)
                {
                    beaconGrowthTrial = growth;
                }

                bool repulsion = GUI.Toggle(new Rect(rect.x + 12f, rect.y + 132f, 250f, 22f), fireRepulsionTrial, "Поле отталкивания (проба)");
                if (repulsion != fireRepulsionTrial)
                {
                    SetFireRepulsionTrial(repulsion);
                }

                bool tenPercent = GUI.Toggle(
                    new Rect(rect.x + 12f, rect.y + 156f, 250f, 22f),
                    FastPeriod == FastEveryTenth,
                    FastPeriod == FastEveryTenth ? "Скоростные 10% · каждый 10-й" : "Скоростные 20% · каждый 5-й");
                if (tenPercent != (FastPeriod == FastEveryTenth))
                {
                    SetFastPeriod(tenPercent ? FastEveryTenth : FastEveryFifth);
                }

                startY = 190f;
            }

            if (GUI.Button(new Rect(rect.x + 12f, rect.y + startY, 120f, 32f), "Начать"))
            {
                BeginMatch(keepBonus: true);
            }
        }
        else if (phase == Phase.Choice || phase == Phase.AwaitChoice)
        {
            Rect rect = ChoiceGuiRect();
            GUI.Box(rect, phase == Phase.AwaitChoice ? "Пауза" : "Выбор улучшения");
            int wave = pendingChoiceWave > 0 ? pendingChoiceWave : nextWave + 1;
            bool left = (wave % 2) == 1;
            bool mixed = (wave % 2) == 0;
            GUI.Label(new Rect(rect.x + 12f, rect.y + 28f, 290f, 22f), "Волна " + wave + " · " + (left ? "слева" : "справа"));
            int fastCount = mixed ? WaveSize / FastPeriod : 0;
            GUI.Label(
                new Rect(rect.x + 12f, rect.y + 50f, 290f, 22f),
                mixed ? (WaveSize - fastCount) + " обычных · " + fastCount + " скоростных" : "500 обычных");
            if (wave >= 3)
            {
                GUI.Label(new Rect(rect.x + 12f, rect.y + 72f, 290f, 22f), "Сейчас: " + UpgradeLabel(upgrade));
            }

            if (beaconGrowthTrial && !probeRun && (wave == 2 || wave == 3))
            {
                GUI.Label(
                    new Rect(rect.x + 12f, rect.y + 92f, 290f, 22f),
                    "Маяк вырастет с " + FormatRadius(ActiveBeaconRadius) + " до " + FormatRadius(PendingBeaconRadius) + " м");
            }

            GUI.enabled = phase == Phase.Choice;
            if (GUI.Button(
                new Rect(rect.x + 12f, rect.y + 120f, 290f, 36f),
                fireRepulsionTrial ? "Быстрый розжиг · проба: заряд 0,5 с" : "Быстрый розжиг · 0,15 с"))
            {
                SelectUpgrade(Upgrade.FastIgnite);
            }

            if (GUI.Button(new Rect(rect.x + 12f, rect.y + 164f, 290f, 36f), "Усиленное течение · 1,25"))
            {
                SelectUpgrade(Upgrade.StrongCurrent);
            }

            GUI.enabled = true;
        }
        else if (phase == Phase.Result)
        {
            Rect rect = ResultGuiRect();
            GUI.Box(rect, resultText);
            GUI.Label(new Rect(rect.x + 12f, rect.y + 32f, 250f, 22f), "здоровье " + health);
            if (GUI.Button(new Rect(rect.x + 12f, rect.y + 72f, 140f, 32f), "Играть снова"))
            {
                PlayAgain();
            }
        }
    }

    private static Rect RepulsionGuiRect()
    {
        return new Rect(Screen.width - 218f, Screen.height - 144f, 210f, 136f);
    }

    private void DrawRepulsionControls()
    {
        Rect rect = RepulsionGuiRect();
        GUI.Box(rect, "Отталкивание");
        fireRepulsionFieldEnabled = GUI.Toggle(
            new Rect(rect.x + 10f, rect.y + 21f, 190f, 18f), fireRepulsionFieldEnabled, "Поле включено");
        GUI.Label(new Rect(rect.x + 10f, rect.y + 39f, 190f, 18f), "Сила " + FireRepulsionStrength.ToString("0.00"));
        fireRepulsionStrength = GUI.HorizontalSlider(
            new Rect(rect.x + 10f, rect.y + 57f, 190f, 14f), FireRepulsionStrength, 0f, InkG4Launch.MaxRepulsionStrength);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 70f, 190f, 18f), "Смягчение края " + fireRepulsionEdge.ToString("0.00"));
        fireRepulsionEdge = GUI.HorizontalSlider(
            new Rect(rect.x + 10f, rect.y + 87f, 190f, 14f), fireRepulsionEdge, 0f, 0.5f);
        GUI.Label(new Rect(rect.x + 10f, rect.y + 102f, 190f, 18f), "Радиус поля " + fireRepulsionRadius.ToString("0.0") + " м");
        fireRepulsionRadius = GUI.HorizontalSlider(
            new Rect(rect.x + 10f, rect.y + 119f, 190f, 14f), fireRepulsionRadius, 1f, 10f);
    }

    private Rect StartGuiRect()
    {
        startRect.x = Screen.width * 0.5f - 140f;
        startRect.y = Screen.height * 0.5f - 114f;
        return startRect;
    }

    private Rect ResultGuiRect()
    {
        resultRect.x = Screen.width * 0.5f - 140f;
        resultRect.y = Screen.height * 0.5f - 70f;
        return resultRect;
    }

    private Rect ChoiceGuiRect()
    {
        choiceRect.x = Screen.width * 0.5f - 160f;
        choiceRect.y = Screen.height * 0.5f - 110f;
        return choiceRect;
    }

    private static string FormatRadius(float radius)
    {
        return radius.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
    }

    private static string UpgradeLabel(Upgrade value)
    {
        if (value == Upgrade.FastIgnite)
        {
            return "быстрый розжиг";
        }

        if (value == Upgrade.StrongCurrent)
        {
            return "усиленное течение";
        }

        return "нет";
    }
}
