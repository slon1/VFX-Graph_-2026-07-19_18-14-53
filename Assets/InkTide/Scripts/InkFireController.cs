using System;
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
    public const uint KillMask = 0b11;

    [SerializeField] private SimulationWorld world;
    [SerializeField] private InkInput input;
    [SerializeField] private InkTidePanel panel;
    [SerializeField] private LoopRetentionMeter meter;
    [SerializeField] private Camera rayCamera;
    [SerializeField] private int startLive = 5000;

    private readonly Slot[] slots = new Slot[DeadSlot.MaxZones];
    private readonly ZoneCommand[] zoneScratch = new ZoneCommand[DeadSlot.MaxZones];
    private readonly int[] zoneOrder = new int[DeadSlot.MaxZones];
    private readonly InkFireVisual[] visuals = new InkFireVisual[DeadSlot.MaxZones];
    private int nextOrder = 1;
    private int killTotal;
    private string comboText = "";
    private string busyText = "";
    private float busyUntil;
    private bool refillQueued;
    private int refillSerial;
    private bool hudReadPending;

    public int KillTotal => killTotal;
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
    }

    private void Update()
    {
        EnsureReady();
        if (world == null)
        {
            return;
        }

        float dt = Time.deltaTime * (world.Effect != null ? world.Effect.SimulationSpeed : 1f);
        int zoneCount = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            Slot slot = slots[i];
            if (!slot.Active)
            {
                visuals[i].Hide();
                continue;
            }

            slot.Clock.Advance(dt, Time.unscaledTime);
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
                slot.Active = false;
                slot.WaitingFinal = true;
                RequestFinal(i);
            }
        }

        SortZonesByCreation(zoneCount);
        for (int i = 0; i < zoneCount; i++)
        {
            int index = zoneOrder[i];
            Slot slot = slots[index];
            zoneScratch[i] = new ZoneCommand
            {
                Center = slot.Center,
                Radius = Radius,
                TeamMask = KillMask,
                Action = (uint)ZoneAction.Kill,
                SlotId = (uint)index,
                FirstStep = slot.Clock.FirstBurnStep ? 1u : 0u,
                Order = (uint)slot.Order,
            };
        }

        world.SetZones(zoneScratch, zoneCount);
        if (zoneCount > 0)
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
        slot.LastTotal = 0;
        slot.LastFlash = 0;
        LastFinalReady = false;
        slot.Clock.Start();
        return true;
    }

    public bool TryRefill()
    {
        if (!ZonesIdle || refillQueued || world.SpawnPending)
        {
            return false;
        }

        refillQueued = true;
        refillSerial++;
        meter?.CancelAttempt("refill");
        RequestLiveThenSpawn();
        return true;
    }

    public void NotifyRestart()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i].Active = false;
            slots[i].WaitingFinal = false;
            slots[i].CounterReady = true;
            slots[i].RetryFinal = false;
            visuals[i].Hide();
        }

        killTotal = 0;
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
        }
        meter?.CancelAttempt("restart");
        world?.ClearZones();
    }

    private void OnTapped(int finger, Vector2 screen)
    {
        if (panel != null && panel.Probing)
        {
            return;
        }

        if (!TryWorld(screen, out Vector3 worldPos))
        {
            return;
        }

        TryPlace(new Vector2(worldPos.x, worldPos.z));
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

        ApplyCounters(result.Counters, logFlash: true);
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

        ApplyCounters(result.Counters, logFlash: true);
        slots[index].WaitingFinal = false;
        slots[index].CounterReady = true;
        slots[index].RetryFinal = false;
        ZoneCounter counter = result.Counters[index];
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

    private void ApplyCounters(ZoneCounter[] counters, bool logFlash)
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
            if (logFlash && !slot.FlashLogged && slot.LastFlash > 0)
            {
                slot.FlashLogged = true;
                Debug.Log("INK_FIRE slot=" + i + " flash=" + slot.LastFlash + " total=" + slot.LastTotal);
                comboText = slot.LastFlash >= 2 ? "Комбо ×" + slot.LastFlash : "";
            }
        }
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

    private sealed class Slot
    {
        public bool Active;
        public bool WaitingFinal;
        public bool CounterReady;
        public bool FlashLogged;
        public bool RetryFinal;
        public int Order;
        public uint LastTotal;
        public uint LastFlash;
        public Vector2 Center;
        public InkFireClock Clock;
    }
}
