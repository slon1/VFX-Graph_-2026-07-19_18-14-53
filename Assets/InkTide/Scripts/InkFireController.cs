using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Game-layer fire: tap places a circle, clock drives charge and burn, GPU zones kill.
/// Rules stay out of the core.
/// </summary>
[DefaultExecutionOrder(-50)]
public sealed class InkFireController : MonoBehaviour
{
    public const float Radius = 5f;
    public const float RepulsionRadiusMultiplier = 1.1f;
    public const float RepulsionRadius = Radius * RepulsionRadiusMultiplier;
    public const float RepulsionEdge = 0.25f;
    public const uint KillMask = 0b11;

    [SerializeField] private SimulationWorld world;
    [SerializeField] private InkInput input;
    [SerializeField] private InkTidePanel panel;
    [SerializeField] private LoopRetentionMeter meter;
    [SerializeField] private Camera rayCamera;
    [SerializeField] private int startLive = 5000;
    [SerializeField] private InkMatchController match;
    [SerializeField] private bool refillEnabled = true;

    private readonly Slot[] slots = new Slot[DeadSlot.MaxFireSlots];
    private readonly ZoneCommand[] zoneScratch = new ZoneCommand[DeadSlot.MaxFireSlots];
    private readonly int[] zoneOrder = new int[DeadSlot.MaxFireSlots];
    private readonly InkFireVisual[] visuals = new InkFireVisual[DeadSlot.MaxFireSlots];
    private int nextOrder = 1;
    private int lastBurningCount;
    private int killTotal;
    private readonly System.Collections.Generic.List<IgnitionRecord> ignitions =
        new System.Collections.Generic.List<IgnitionRecord>(16);
    private bool horizonLatched;
    private int horizonStep;
    private string comboText = "";
    private string busyText = "";
    private float busyUntil;
    private bool refillQueued;
    private int refillSerial;
    private bool hudReadPending;
    private EffectAsset repulsionEffect;
    private IReadOnlyList<SwarmPoint> baselinePoints;
    private readonly Vector2[] repulsionCenters = new Vector2[DeadSlot.MaxFireSlots];
    private readonly float[] repulsionWeights = new float[DeadSlot.MaxFireSlots];
    private readonly SwarmPoint[] repulsionPoints = new SwarmPoint[DeadSlot.MaxFireSlots];
    private int appliedRepulsionCount;

    public event Action<int> SlotClockAdvanced;
    public event Action<int> FirstBurnStepDetected;

    public int KillTotal => killTotal;
    public int IgnitionCount => ignitions.Count;
    public string ComboText => comboText;
    public uint LastFlash { get; private set; }
    public uint LastZoneTotal { get; private set; }
    public bool LastFinalReady { get; private set; }

    public bool CountersSettled
    {
        get
        {
            if (!ZonesIdle)
            {
                return false;
            }

            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] != null && (slots[i].WaitingFinal || !slots[i].CounterReady))
                {
                    return false;
                }
            }

            return true;
        }
    }
    public int StartLive
    {
        get => startLive;
        set => startLive = Mathf.Max(0, value);
    }

    public int LastPlacedSlot { get; private set; } = -1;

    public bool HasTemporarySwarmPoints => repulsionEffect != null;

    /// <summary>Index of the first temporary repulsion point, or int.MaxValue when none is applied.</summary>
    public int TemporarySwarmPointStartIndex =>
        repulsionEffect != null ? baselinePoints.Count : int.MaxValue;

    public bool TryGetSlotClock(
        int slotIndex, out Vector2 center, out float charge01,
        out bool started, out bool burning, out bool firstBurnStep)
    {
        center = default;
        charge01 = 0f;
        started = false;
        burning = false;
        firstBurnStep = false;
        if (slotIndex < 0 || slotIndex >= slots.Length)
        {
            return false;
        }

        Slot slot = slots[slotIndex];
        if (slot == null || slot.Clock == null)
        {
            return false;
        }

        center = slot.Center;
        charge01 = slot.Clock.Charge01;
        started = slot.Clock.Started;
        burning = slot.Clock.Burning;
        firstBurnStep = slot.Clock.FirstBurnStep;
        return slot.Active || slot.Clock.Started;
    }

    public bool HasFreeSlot
    {
        get
        {
            EnsureReady();
            return FindFreeSlot() >= 0;
        }
    }

    public bool ZonesIdle
    {
        get
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].Active)
                {
                    return false;
                }
            }

            return true;
        }
    }

    public int ActiveZoneCount
    {
        get
        {
            int n = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].Active)
                {
                    n++;
                }
            }

            return n;
        }
    }

    private void Awake()
    {
        EnsureReady();
    }

    private void EnsureReady()
    {
        if (world == null)
        {
            world = GetComponent<SimulationWorld>();
        }

        if (input == null)
        {
            input = GetComponent<InkInput>();
        }

        if (panel == null)
        {
            panel = GetComponent<InkTidePanel>();
        }

        if (meter == null)
        {
            meter = GetComponent<LoopRetentionMeter>();
        }

        if (match == null)
        {
            match = GetComponent<InkMatchController>();
        }

        if (rayCamera == null)
        {
            rayCamera = Camera.main;
        }

        if (slots[0] != null)
        {
            return;
        }

        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = new Slot { Clock = new InkFireClock(), CounterReady = true };
            GameObject host = new GameObject("InkFireVisual" + i);
            host.transform.SetParent(transform, false);
            visuals[i] = host.AddComponent<InkFireVisual>();
        }
    }

    private void OnEnable()
    {
        if (input != null)
        {
            input.Tapped += OnTapped;
        }
    }

    private void OnDisable()
    {
        if (input != null)
        {
            input.Tapped -= OnTapped;
        }

        RestoreBaselinePoints();
    }

    private void Update()
    {
        EnsureReady();
        if (world == null)
        {
            return;
        }

        bool paused = world.Paused;
        float dt = paused ? 0f : Time.deltaTime * (world.Effect != null ? world.Effect.SimulationSpeed : 1f);
        bool repulsionActive = match != null && match.FireRepulsionFieldEnabled;
        float repulsionStrength = match != null ? match.FireRepulsionStrength : 0f;
        int repulsionCount = 0;
        int zoneCount = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            Slot slot = slots[i];
            if (!slot.Active)
            {
                visuals[i].Hide();
                continue;
            }

            if (!paused)
            {
                slot.Clock.Advance(dt, Time.unscaledTime);
            }

            SlotClockAdvanced?.Invoke(i);
            if (repulsionActive && repulsionStrength > 0f && slot.Clock.Burning)
            {
                float fade = slot.Clock.FirstBurnStep ? 1f
                    : 1f - Mathf.Clamp01((slot.Clock.Age - slot.Clock.Charge) / InkFireClock.BurnSeconds);
                repulsionCenters[repulsionCount] = slot.Center;
                repulsionWeights[repulsionCount] = -repulsionStrength * fade;
                repulsionCount++;
            }

            bool burning = slot.Clock.Burning || slot.Clock.FirstBurnStep;
            try
            {
                visuals[i].Show(slot.Center, Radius, slot.Clock.Charge01, slot.Clock.FlashVisible, burning);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("INK_FIRE visual " + ex.GetType().Name);
            }
            if (burning)
            {
                zoneOrder[zoneCount] = i;
                zoneCount++;
            }

            if (slot.Clock.Finished)
            {
                if (!slot.BurnEndLogged)
                {
                    slot.BurnEndLogged = true;
                    LogBurnEnd(i);
                }

                slot.Active = false;
                slot.WaitingFinal = true;
                RequestFinal(i);
            }
        }

        SyncTemporaryPoints(repulsionCount,
            match != null ? match.FireRepulsionEdge : RepulsionEdge,
            match != null ? match.FireRepulsionRadius : RepulsionRadius);
        SortZonesByCreation(zoneCount);
        for (int i = 0; i < zoneCount; i++)
        {
            int index = zoneOrder[i];
            Slot slot = slots[index];
            bool firstStep = slot.Clock.FirstBurnStep;
            if (firstStep && !slot.BurnStartLogged)
            {
                slot.BurnStartLogged = true;
                LogBurnStart(index);
                FirstBurnStepDetected?.Invoke(index);
            }

            zoneScratch[i] = new ZoneCommand
            {
                Center = slot.Center,
                Radius = Radius,
                TeamMask = KillMask,
                Action = (uint)ZoneAction.Kill,
                SlotId = (uint)index,
                FirstStep = firstStep ? 1u : 0u,
                Order = (uint)slot.Order,
            };
        }

        lastBurningCount = zoneCount;
        if (match == null)
        {
            world.SetZones(zoneScratch, zoneCount);
        }

        if (zoneCount > 0 && !paused)
        {
            RequestHudCounters();
        }

        RetryFailedFinals();
    }

    public bool TryPlace(Vector2 center)
    {
        EnsureReady();
        int index = FindFreeSlot();
        if (index < 0)
        {
            busyText = "Огонь занят";
            busyUntil = Time.unscaledTime + 1.2f;
            Debug.Log("INK_FIRE reject reason=slots_full");
            return false;
        }

        world.ResetZoneSlot(index);
        Slot slot = slots[index];
        slot.Active = true;
        slot.WaitingFinal = false;
        slot.CounterReady = false;
        slot.Center = center;
        slot.Order = nextOrder++;
        slot.FlashLogged = false;
        slot.ReadbackFlashLogged = false;
        slot.BurnStartLogged = false;
        slot.BurnEndLogged = false;
        slot.LastTotal = 0;
        slot.LastFlash = 0;
        slot.BonusGranted = false;
        LastFinalReady = false;
        LastPlacedSlot = index;
        ignitions.Add(new IgnitionRecord
        {
            Slot = index,
            Order = slot.Order,
            PlaceStep = world.SimulationStep,
        });
        float charge = match != null ? match.ActiveChargeSeconds : InkFireClock.ChargeSeconds;
        slot.Clock.Start(charge);
        Debug.Log(
            "INK_FIRE place slot=" + index +
            " x=" + center.x.ToString("0.###") +
            " z=" + center.y.ToString("0.###") +
            " t=" + world.SimulationTime.ToString("0.###") +
            " step=" + world.SimulationStep);
        return true;
    }

    public int CopyBurningZones(ZoneCommand[] dest, int offset)
    {
        int n = lastBurningCount;
        if (dest == null)
        {
            return n;
        }

        for (int i = 0; i < n && offset + i < dest.Length; i++)
        {
            dest[offset + i] = zoneScratch[i];
        }

        return n;
    }

    public void ShowReject(string reason)
    {
        busyText = reason;
        busyUntil = Time.unscaledTime + 1.2f;
    }

    private void SyncTemporaryPoints(int count, float edge, float radius)
    {
        EffectAsset effect = world.Effect;
        if (repulsionEffect != effect || count == 0)
        {
            RestoreBaselinePoints();
        }

        if (effect == null || count == 0)
        {
            return;
        }

        if (repulsionEffect == null)
        {
            repulsionEffect = effect;
            baselinePoints = effect.SwarmPoints;
        }

        for (int i = 0; i < count; i++)
        {
            SwarmPoint point = repulsionPoints[i] ??= new SwarmPoint();
            point.PositionXZ = repulsionCenters[i];
            point.Weight = repulsionWeights[i];
            point.Radius = radius;
            point.Edge = edge;
        }

        if (appliedRepulsionCount != count)
        {
            var points = new List<SwarmPoint>(baselinePoints.Count + count);
            points.AddRange(baselinePoints);
            for (int i = 0; i < count; i++)
            {
                points.Add(repulsionPoints[i]);
            }

            effect.SetSwarmPoints(points);
            appliedRepulsionCount = count;
        }
    }

    private void RestoreBaselinePoints()
    {
        if (repulsionEffect != null)
        {
            repulsionEffect.SetSwarmPoints(baselinePoints);
        }

        repulsionEffect = null;
        baselinePoints = null;
        appliedRepulsionCount = 0;
    }

    public bool TryRefill()
    {
        if (!refillEnabled || match != null || !ZonesIdle || refillQueued || world.SpawnPending)
        {
            return false;
        }

        refillQueued = true;
        refillSerial++;
        meter?.CancelAttempt("refill");
        RequestLiveThenSpawn();
        return true;
    }

    public void GrantFlashBonuses(ZoneCounter[] counters, InkMatchController target)
    {
        if (counters == null || target == null)
        {
            return;
        }

        int n = counters.Length < slots.Length ? counters.Length : slots.Length;
        for (int i = 0; i < n; i++)
        {
            Slot slot = slots[i];
            if (slot == null || slot.BonusGranted)
            {
                continue;
            }

            uint flash = counters[i].Flash;
            if (flash == 0 && !slot.FlashLogged)
            {
                continue;
            }

            if (flash == 0)
            {
                continue;
            }

            slot.BonusGranted = true;
            target.TryGrantFlashBonus(i, flash);
        }
    }

    public void NotifyRestart()
    {
        EnsureReady();
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i].Active = false;
            slots[i].WaitingFinal = false;
            slots[i].CounterReady = true;
            slots[i].RetryFinal = false;
            visuals[i].Hide();
        }

        killTotal = 0;
        ignitions.Clear();
        horizonLatched = false;
        horizonStep = 0;
        comboText = "";
        LastFlash = 0;
        LastZoneTotal = 0;
        LastFinalReady = false;
        refillQueued = false;
        hudReadPending = false;
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i].LastTotal = 0;
            slots[i].LastFlash = 0;
            slots[i].BonusGranted = false;
            slots[i].FlashLogged = false;
            slots[i].ReadbackFlashLogged = false;
            slots[i].BurnStartLogged = false;
            slots[i].BurnEndLogged = false;
        }
        meter?.CancelAttempt("restart");
        LastPlacedSlot = -1;
        RestoreBaselinePoints();
        world?.ClearZones();
    }

    private void OnTapped(int finger, Vector2 screen)
    {
        if (panel != null && panel.Probing)
        {
            return;
        }

        if (match != null && !match.CombatEnabled)
        {
            return;
        }

        if (!TryWorld(screen, out Vector3 worldPos))
        {
            return;
        }

        if (match != null && !match.TryAcceptFire(out string reason))
        {
            ShowReject(reason);
            Debug.Log("INK_FIRE reject reason=" + reason);
            return;
        }

        if (TryPlace(new Vector2(worldPos.x, worldPos.z)))
        {
            match?.NotifyFireAccepted();
        }
    }

    private int FindFreeSlot()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (!slots[i].Active && !slots[i].WaitingFinal && slots[i].CounterReady)
            {
                return i;
            }
        }

        return -1;
    }

    private void SortZonesByCreation(int count)
    {
        for (int i = 1; i < count; i++)
        {
            int key = zoneOrder[i];
            int j = i - 1;
            while (j >= 0 && slots[zoneOrder[j]].Order > slots[key].Order)
            {
                zoneOrder[j + 1] = zoneOrder[j];
                j--;
            }

            zoneOrder[j + 1] = key;
        }
    }

    private void RequestHudCounters()
    {
        if (hudReadPending)
        {
            return;
        }

        hudReadPending = true;
        int generation = world.WorldGeneration;
        world.RequestZoneCounters(result => OnHud(generation, result));
    }

    private void OnHud(int generation, ZoneReadbackResult result)
    {
        hudReadPending = false;
        if (generation != world.WorldGeneration)
        {
            return;
        }

        if (!result.Success || result.Counters == null)
        {
            return;
        }

        ApplyCounters(result.Counters, result.Step, logFlash: true);
    }

    private void RequestFinal(int index)
    {
        int generation = world.WorldGeneration;
        world.RequestZoneCounters(result => OnFinal(index, generation, result, false));
    }

    private void OnFinal(int index, int generation, ZoneReadbackResult result, bool retried)
    {
        if (generation != world.WorldGeneration)
        {
            return;
        }

        if (!result.Success || result.Counters == null || index >= result.Counters.Length)
        {
            if (!retried)
            {
                world.RequestZoneCounters(retry => OnFinal(index, generation, retry, true));
                return;
            }

            Debug.LogWarning("INK_FIRE readback failed slot=" + index);
            slots[index].WaitingFinal = true;
            slots[index].CounterReady = false;
            slots[index].RetryFinal = true;
            return;
        }

        ApplyCounters(result.Counters, result.Step, logFlash: true);
        slots[index].WaitingFinal = false;
        slots[index].CounterReady = true;
        slots[index].RetryFinal = false;
        ZoneCounter counter = result.Counters[index];
        SettleIgnition(index, slots[index].Order, counter.Flash, counter.Total, result.Step);
        GrantIgnitionBonus(index, counter.Flash);
        LastFlash = counter.Flash;
        LastZoneTotal = counter.Total;
        LastFinalReady = true;
        if (!slots[index].FlashLogged)
        {
            slots[index].FlashLogged = true;
            Debug.Log("INK_FIRE slot=" + index + " flash=" + counter.Flash + " total=" + counter.Total);
            comboText = counter.Flash >= 2 ? "Комбо ×" + counter.Flash : "";
        }

        Debug.Log("INK_FIRE final slot=" + index + " flash=" + counter.Flash + " total=" + counter.Total);
    }

    private void ApplyCounters(ZoneCounter[] counters, int readbackStep, bool logFlash)
    {
        int n = counters.Length < slots.Length ? counters.Length : slots.Length;
        for (int i = 0; i < n; i++)
        {
            Slot slot = slots[i];
            if (!slot.Active && !slot.WaitingFinal && slot.CounterReady && slot.LastTotal == 0 && counters[i].Total == 0)
            {
                continue;
            }

            if (counters[i].Total > slot.LastTotal)
            {
                killTotal += (int)(counters[i].Total - slot.LastTotal);
            }

            slot.LastTotal = counters[i].Total;
            slot.LastFlash = counters[i].Flash;
            if (logFlash && !slot.ReadbackFlashLogged && slot.LastFlash > 0)
            {
                slot.ReadbackFlashLogged = true;
                Debug.Log(
                    "INK_FIRE readback slot=" + i +
                    " flash=" + slot.LastFlash +
                    " total=" + slot.LastTotal +
                    " step_readback=" + readbackStep);
            }

            if (logFlash && !slot.FlashLogged && slot.LastFlash > 0)
            {
                slot.FlashLogged = true;
                Debug.Log("INK_FIRE slot=" + i + " flash=" + slot.LastFlash + " total=" + slot.LastTotal);
                comboText = slot.LastFlash >= 2 ? "Комбо ×" + slot.LastFlash : "";
            }
        }
    }

    private void LogBurnStart(int index)
    {
        if (world == null)
        {
            return;
        }

        Debug.Log(
            "INK_FIRE burn_start slot=" + index +
            " t=" + world.SimulationTime.ToString("0.###") +
            " step=" + world.SimulationStep);
    }

    private void LogBurnEnd(int index)
    {
        if (world == null)
        {
            return;
        }

        Debug.Log(
            "INK_FIRE burn_end slot=" + index +
            " t=" + world.SimulationTime.ToString("0.###") +
            " step=" + world.SimulationStep);
    }

    private void RetryFailedFinals()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (!slots[i].RetryFinal)
            {
                continue;
            }

            slots[i].RetryFinal = false;
            RequestFinal(i);
        }
    }

    private void RequestLiveThenSpawn()
    {
        if (!world.TryGetParticleBuffer(BuiltinAttributes.TeamId, out GraphicsBuffer teams))
        {
            refillQueued = false;
            return;
        }

        int generation = world.WorldGeneration;
        int serial = refillSerial;
        AsyncGPUReadback.Request(teams, request =>
        {
            if (serial != refillSerial || generation != world.WorldGeneration)
            {
                return;
            }

            refillQueued = false;
            if (request.hasError)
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

            int need = Mathf.Max(0, startLive - live);
            if (need <= 0)
            {
                Debug.Log("INK_REFILL live=" + live + " spawn=0");
                return;
            }

            bool ok = world.TryEnqueuePoolSpawn(MakeSpawn(need, live + 17));
            Debug.Log("INK_REFILL live=" + live + " need=" + need + " queued=" + (ok ? 1 : 0));
        });
    }

    public static PoolSpawnRequest MakeSpawn(int count, int seed)
    {
        return new PoolSpawnRequest
        {
            Count = count,
            Seed = seed,
            Disk0 = new Vector4(-56f, -12f, 4f, 0f),
            Disk1 = new Vector4(-56f, 12f, 4f, 0f),
            Disk2 = new Vector4(56f, -12f, 4f, 0f),
            Disk3 = new Vector4(56f, 12f, 4f, 0f),
        };
    }

    private bool TryWorld(Vector2 screen, out Vector3 worldPos)
    {
        worldPos = default;
        if (rayCamera == null)
        {
            return false;
        }

        Ray ray = rayCamera.ScreenPointToRay(screen);
        Plane plane = new Plane(Vector3.up, Vector3.zero);
        if (!plane.Raycast(ray, out float enter))
        {
            return false;
        }

        worldPos = ray.GetPoint(enter);
        return true;
    }

    private void OnGUI()
    {
        GUI.Label(new Rect(Screen.width - 260f, 8f, 250f, 24f), "убийства " + killTotal);
        if (!string.IsNullOrEmpty(comboText))
        {
            GUI.Label(new Rect(Screen.width - 260f, 32f, 250f, 24f), comboText);
        }

        if (Time.unscaledTime < busyUntil)
        {
            GUI.Box(new Rect(Screen.width * 0.5f - 70f, 64f, 140f, 28f), busyText);
        }
    }

    public void LatchHorizon(int step)
    {
        horizonLatched = true;
        horizonStep = step;
    }

    public bool TrySumIgnitions(out uint flash, out uint kills)
    {
        flash = 0;
        kills = 0;
        for (int i = 0; i < ignitions.Count; i++)
        {
            if (!ignitions[i].Settled)
            {
                return false;
            }

            flash += ignitions[i].Flash;
            kills += ignitions[i].Total;
        }

        return true;
    }

    public void SettleFromSnapshot(ZoneReadbackResult result)
    {
        if (!result.Success || result.Counters == null)
        {
            return;
        }

        if (horizonLatched && result.Step < horizonStep)
        {
            return;
        }

        if (horizonLatched && result.Step > horizonStep)
        {
            return;
        }

        for (int i = 0; i < ignitions.Count; i++)
        {
            IgnitionRecord ignition = ignitions[i];
            if (ignition.Settled)
            {
                continue;
            }

            int slot = ignition.Slot;
            if (slot < 0 || slot >= slots.Length || slot >= result.Counters.Length)
            {
                continue;
            }

            if (slots[slot].Order != ignition.Order)
            {
                continue;
            }

            SettleIgnition(slot, ignition.Order, result.Counters[slot].Flash, result.Counters[slot].Total, result.Step);
            GrantIgnitionBonus(slot, result.Counters[slot].Flash);
        }
    }

    private void SettleIgnition(int slot, int order, uint flash, uint total, int step)
    {
        if (horizonLatched && step > horizonStep)
        {
            return;
        }

        for (int i = 0; i < ignitions.Count; i++)
        {
            IgnitionRecord ignition = ignitions[i];
            if (ignition.Slot != slot || ignition.Order != order || ignition.Settled)
            {
                continue;
            }

            ignition.Flash = flash;
            ignition.Total = total;
            ignition.Settled = true;
            ignitions[i] = ignition;
            return;
        }
    }

    private void GrantIgnitionBonus(int slot, uint flash)
    {
        if (match == null || flash == 0 || slots[slot] == null || slots[slot].BonusGranted)
        {
            return;
        }

        slots[slot].BonusGranted = true;
        match.TryGrantFlashBonus(slot, flash);
    }

    private struct IgnitionRecord
    {
        public int Slot;
        public int Order;
        public int PlaceStep;
        public uint Flash;
        public uint Total;
        public bool Settled;
    }

    private sealed class Slot
    {
        public bool Active;
        public bool WaitingFinal;
        public bool CounterReady;
        public bool FlashLogged;
        public bool ReadbackFlashLogged;
        public bool BurnStartLogged;
        public bool BurnEndLogged;
        public bool RetryFinal;
        public int Order;
        public uint LastTotal;
        public uint LastFlash;
        public bool BonusGranted;
        public Vector2 Center;
        public InkFireClock Clock;
    }
}
