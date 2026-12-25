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
    [SerializeField] private int perfSeed = 1;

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
    private int lastSeenSpawnRequest;
    private int pendingClaimWave;
    private int pendingClaimSeed;
    private int finalStep;
    private bool finalStepLatched;
    private Rect startRect = new Rect(0f, 0f, 280f, 204f);
    private Rect resultRect = new Rect(0f, 0f, 280f, 140f);

    public Phase CurrentPhase => phase;
    public bool CombatEnabled => phase == Phase.Match && world != null && !world.Paused;
    public bool BonusEnabled => bonusEnabled;
    public StrokePreset Preset => strokePreset;
    public float ActiveStrokeRadius => strokePreset == StrokePreset.Wide ? WideStrokeRadius : BasicStrokeRadius;
    public float ActiveStrokeCostPerMeter => strokePreset == StrokePreset.Wide ? WideStrokeCostPerMeter : strokeCostPerMeter;
    public float Ink => ink;
    public float InkSpentStroke => inkSpentStroke;
    public float InkSpentFire => inkSpentFire;
    public float BonusGranted => bonusGranted;
    public int Health => health;
    public string ResultText => resultText;
    public int FinalStep => finalStep;
    public int WavesAccepted => wavesAccepted;
    public int LastSpawnClaimed => lastSpawnClaimed;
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

        beacon.Configure(beaconRadius);
    }

    private void Start()
    {
        Bind();
        if (InkG3Launch.TryGetPair(out _, out _, out _))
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

        return false;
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

        if (Time.time < cooldownUntil)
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
        cooldownUntil = Time.time + fireCooldown;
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
        if (phase != Phase.Start)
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
            " cost=" + ActiveStrokeCostPerMeter.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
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
        phase = Phase.Start;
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

        if (nextWave >= WaveCount)
        {
            return;
        }

        float due = WaveTime(nextWave);
        if (world.SimulationTime + 1e-4f < due)
        {
            return;
        }

        int waveNumber = nextWave + 1;
        int seed = waveNumber;
        TrySendWave(waveNumber, seed, due);
    }

    private void TrySendWave(int waveNumber, int seed, float due)
    {
        bool left = (waveNumber % 2) == 1;
        if (world.SpawnPending)
        {
            waveHeld = true;
            heldWave = waveNumber;
            heldSeed = seed;
            heldWaveAt = due;
            return;
        }

        bool ok = world.TryEnqueuePoolSpawn(MakeWave(left, seed));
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
        wavesAccepted++;
        pendingClaimWave = waveNumber;
        pendingClaimSeed = seed;
        Debug.Log(
            "INK_G3 wave=" + waveNumber +
            " side=" + (left ? "L" : "R") +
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
        RequestSpawnClaim(pendingClaimWave, pendingClaimSeed);
        pendingClaimWave = 0;
    }

    private void RequestSpawnClaim(int waveNumber, int seed)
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
            int missing = Mathf.Max(0, WaveSize - lastSpawnClaimed);
            Debug.Log(
                "INK_G3 spawn wave=" + waveNumber +
                " seed=" + seed +
                " request=" + result.RequestId +
                " claimed=" + lastSpawnClaimed +
                " missing=" + missing +
                " step=" + result.Step);
        });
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
            Radius = beaconRadius,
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
            if (!finalStepLatched)
            {
                finalStep = world.SimulationStep;
                finalStepLatched = true;
            }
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

        ApplyBeacon(result);
        ApplyFlashBonus(result);
        if (health <= 0 && !defeatLatched && phase == Phase.Match && !HoldFinish && !perfLoad)
        {
            defeatLatched = true;
            EnterAwaitResult();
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
        float remain = phase == Phase.Match || phase == Phase.AwaitResult
            ? Mathf.Max(0f, matchSeconds - (world != null ? world.SimulationTime : 0f))
            : matchSeconds;
        GUI.Label(new Rect(8f, 52f, 320f, 22f), "время " + remain.ToString("0.0"));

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

            if (GUI.Button(new Rect(rect.x + 12f, rect.y + 140f, 120f, 32f), "Начать"))
            {
                BeginMatch(keepBonus: true);
            }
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

    private Rect StartGuiRect()
    {
        startRect.x = Screen.width * 0.5f - 140f;
        startRect.y = Screen.height * 0.5f - 102f;
        return startRect;
    }

    private Rect ResultGuiRect()
    {
        resultRect.x = Screen.width * 0.5f - 140f;
        resultRect.y = Screen.height * 0.5f - 70f;
        return resultRect;
    }
}
