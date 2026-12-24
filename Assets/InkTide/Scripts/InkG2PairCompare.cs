using UnityEngine;

/// <summary>
/// Scripted pair comparison. Both branches share seed, start, center and tap time.
/// Launch: -inkG2Pair 0..4 -inkG2Branch loop|wait
/// Scatter setup: -inkG2PairSetup scatter
/// Loop coordinates are fixed before the series.
/// </summary>
[DefaultExecutionOrder(-60)]
public sealed class InkG2PairCompare : MonoBehaviour
{
    public const float LoopRadius = 8f;
    public const float LoopSeconds = 1f;
    public const float StrokeRadius = 3f;
    public static readonly Vector2 LoopCenter = new Vector2(-40f, -15f);
    public static readonly Vector2 ScatterLoopCenter = Vector2.zero;
    public static readonly Vector2 ScatterTap = new Vector2(8f, 0f);
    public const float ScatterTapAt = 2.5f;
    public const float ScatterFlashAt = 2.8f;
    public const int ScatterLive = 2500;
    public const float ScatterMinX = -14f;
    public const float ScatterMaxX = 6f;
    public const float ScatterMinZ = -12f;
    public const float ScatterMaxZ = 12f;
    public const float FixedStep = 1f / 60f;
    public const int PairCount = 5;

    [SerializeField] private SimulationWorld world;
    [SerializeField] private InkFireController fire;
    [SerializeField] private int pairIndex;
    [SerializeField] private bool drawLoop = true;
    [SerializeField] private int segments = 32;

    private float clock;
    private bool drawing;
    private Vector3 previous;
    private bool tapped;
    private bool logged;
    private bool configured;
    private bool setupLogged;
    private bool scatter;
    private bool scatterReady;
    private bool preflashRequested;
    private bool preflashReady;
    private int preflashLive;

    public int PairIndex => pairIndex;
    public bool DrawLoop => drawLoop;
    public bool ScatterSetup => scatter;

    public void Configure(int pair, bool loop)
    {
        pairIndex = Mathf.Clamp(pair, 0, PairCount - 1);
        drawLoop = loop;
        configured = true;
    }

    public void UseScatterSetup()
    {
        scatter = true;
        scatterReady = false;
        clock = 0f;
        drawing = false;
        tapped = false;
        logged = false;
        preflashRequested = false;
        preflashReady = false;
        setupLogged = false;
        Time.captureDeltaTime = FixedStep;
        LogSetup();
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

        if (!configured)
        {
            ApplyLaunch();
        }

        if (InkG2Launch.TryGetPairSetupScatter())
        {
            scatter = true;
        }

        if (scatter)
        {
            Time.captureDeltaTime = FixedStep;
        }

        if (!isActiveAndEnabled)
        {
            return;
        }

        LogSetup();
    }

    private void OnEnable()
    {
        if (!configured)
        {
            ApplyLaunch();
        }

        if (InkG2Launch.TryGetPairSetupScatter())
        {
            scatter = true;
        }

        if (scatter)
        {
            Time.captureDeltaTime = FixedStep;
        }

        DisablePerfDrivers();
        LogSetup();
    }

    private void OnDisable()
    {
        if (scatter)
        {
            Time.captureDeltaTime = 0f;
        }
    }

    private void LogSetup()
    {
        if (setupLogged)
        {
            return;
        }

        setupLogged = true;
        if (scatter)
        {
            Debug.Log(
                "INK_G2_PAIR setup pair=" + pairIndex +
                " branch=" + (drawLoop ? "loop" : "wait") +
                " setup=scatter seed=" + (pairIndex + 1) +
                " live=" + ScatterLive +
                " rect=" + ScatterMinX + "," + ScatterMaxX + "," + ScatterMinZ + "," + ScatterMaxZ +
                " heading=+X loopCenter=0,0 tap=" + ScatterTap.x + "," + ScatterTap.y +
                " tapAt=" + ScatterTapAt.ToString("0.0") +
                " flashAt=" + ScatterFlashAt.ToString("0.0") +
                " dt=1/60");
            return;
        }

        Debug.Log(
            "INK_G2_PAIR setup pair=" + pairIndex +
            " branch=" + (drawLoop ? "loop" : "wait") +
            " seed=1 center=" + LoopCenter.x + "," + LoopCenter.y +
            " tapAt=" + LoopSeconds);
    }

    private void Update()
    {
        if (scatter && !scatterReady)
        {
            scatterReady = TryApplyScatterStart();
            return;
        }

        clock += Time.deltaTime;
        Vector2 loopCenter = scatter ? ScatterLoopCenter : LoopCenter;
        float tapAt = scatter ? ScatterTapAt : LoopSeconds;
        Vector2 tapAtPoint = scatter ? ScatterTap : LoopCenter;

        if (drawLoop && clock <= LoopSeconds)
        {
            Vector2 point = LoopPath.Point(loopCenter, LoopRadius, 1f, LoopSeconds, clock);
            Vector3 worldPoint = new Vector3(point.x, 0f, point.y);
            if (!drawing)
            {
                drawing = true;
                previous = worldPoint;
            }
            else if (world != null)
            {
                world.EnqueueStroke(new StrokeSegment
                {
                    A = previous,
                    Radius = StrokeRadius,
                    B = worldPoint,
                    Weight = 1f,
                });
                previous = worldPoint;
            }
        }

        if (scatter && !preflashRequested && clock >= ScatterFlashAt - 2f * FixedStep)
        {
            RequestPreflashCount();
        }

        if (!tapped && clock >= tapAt && fire != null)
        {
            tapped = fire.TryPlace(tapAtPoint);
            Debug.Log("INK_G2_PAIR tap pair=" + pairIndex + " ok=" + (tapped ? 1 : 0));
        }

        if (tapped && !logged && fire != null && fire.CountersSettled && fire.LastFinalReady && clock >= tapAt + 1.8f
            && (!scatter || preflashReady))
        {
            logged = true;
            if (scatter)
            {
                Debug.Log(
                    "INK_G2_PAIR done pair=" + pairIndex +
                    " branch=" + (drawLoop ? "loop" : "wait") +
                    " setup=scatter seed=" + (pairIndex + 1) +
                    " preflash=" + preflashLive +
                    " flash=" + fire.LastFlash +
                    " total=" + fire.LastZoneTotal +
                    " kills=" + fire.KillTotal +
                    " combo=" + fire.ComboText);
            }
            else
            {
                Debug.Log(
                    "INK_G2_PAIR done pair=" + pairIndex +
                    " branch=" + (drawLoop ? "loop" : "wait") +
                    " flash=" + fire.LastFlash +
                    " total=" + fire.LastZoneTotal +
                    " kills=" + fire.KillTotal +
                    " combo=" + fire.ComboText);
            }
        }
    }

    private bool TryApplyScatterStart()
    {
        if (world == null
            || !world.TryGetParticleBuffer(BuiltinAttributes.Position, out GraphicsBuffer position)
            || !world.TryGetParticleBuffer(BuiltinAttributes.RestPosition, out GraphicsBuffer rest)
            || !world.TryGetParticleBuffer(BuiltinAttributes.Heading, out GraphicsBuffer heading)
            || !world.TryGetParticleBuffer(BuiltinAttributes.Velocity, out GraphicsBuffer velocity)
            || !world.TryGetParticleBuffer(BuiltinAttributes.TeamId, out GraphicsBuffer teams))
        {
            return false;
        }

        int count = position.count;
        var positions = new Vector3[count];
        var headings = new Vector3[count];
        var velocities = new Vector3[count];
        var teamIds = new uint[count];
        var random = new System.Random(pairIndex + 1);
        int live = Mathf.Min(ScatterLive, count);
        for (int i = 0; i < count; i++)
        {
            if (i < live)
            {
                float x = ScatterMinX + (float)random.NextDouble() * (ScatterMaxX - ScatterMinX);
                float z = ScatterMinZ + (float)random.NextDouble() * (ScatterMaxZ - ScatterMinZ);
                positions[i] = new Vector3(x, 0f, z);
                headings[i] = new Vector3(1f, 0f, 0f);
                teamIds[i] = 0u;
            }
            else
            {
                positions[i] = new Vector3(0f, 0f, 0f);
                headings[i] = new Vector3(1f, 0f, 0f);
                teamIds[i] = DeadSlot.TeamId;
            }
        }

        position.SetData(positions);
        rest.SetData(positions);
        heading.SetData(headings);
        velocity.SetData(velocities);
        teams.SetData(teamIds);
        Debug.Log(
            "INK_G2_PAIR scatterStart pair=" + pairIndex +
            " seed=" + (pairIndex + 1) +
            " live=" + live +
            " dead=" + (count - live) +
            " capacity=" + count);
        return true;
    }

    private void RequestPreflashCount()
    {
        if (world == null
            || !world.TryGetParticleBuffer(BuiltinAttributes.Position, out GraphicsBuffer position)
            || !world.TryGetParticleBuffer(BuiltinAttributes.TeamId, out GraphicsBuffer teams))
        {
            return;
        }

        preflashRequested = true;
        var pos = new Vector3[position.count];
        var team = new uint[teams.count];
        position.GetData(pos);
        teams.GetData(team);
        int live = 0;
        int n = Mathf.Min(pos.Length, team.Length);
        float r2 = InkFireController.Radius * InkFireController.Radius;
        for (int i = 0; i < n; i++)
        {
            if (team[i] > 1u)
            {
                continue;
            }

            float dx = pos[i].x - ScatterTap.x;
            float dz = pos[i].z - ScatterTap.y;
            if (dx * dx + dz * dz <= r2)
            {
                live++;
            }
        }

        preflashLive = live;
        preflashReady = true;
        Debug.Log(
            "INK_G2_PAIR preflash pair=" + pairIndex +
            " branch=" + (drawLoop ? "loop" : "wait") +
            " liveInCircle=" + live);
    }

    private void ApplyLaunch()
    {
        if (InkG2Launch.TryGetPair(out int parsed, out bool loop))
        {
            Configure(parsed, loop);
        }
    }

    private void DisablePerfDrivers()
    {
        InkG2PerfDriver driver = GetComponent<InkG2PerfDriver>();
        if (driver != null)
        {
            driver.enabled = false;
        }

        InkPerfLoop loop = GetComponent<InkPerfLoop>();
        if (loop != null)
        {
            loop.enabled = false;
        }
    }
}
