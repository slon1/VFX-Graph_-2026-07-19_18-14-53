using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Development overlay for G1a play. Collapses and edits the runtime copy only.
/// </summary>
public sealed class InkTidePanel : MonoBehaviour
{
    private const float DefaultW = 6f;
    private const float DefaultLambda = 0.5f;
    private const float DefaultPull = 0.8f;
    private const float DefaultR = 3f;
    private const float DefaultDrift = 0f;
    private const float DefaultA = 0.6f;
    private const float DefaultCruise = 6f;
    private const float DefaultTurn = 4f;
    private static readonly Rect CollapsedRect = new Rect(8f, 8f, 90f, 24f);

    [SerializeField] private SimulationWorld world;
    [SerializeField] private InkInput input;
    [SerializeField] private LoopRetentionMeter meter;
    [SerializeField] private bool showCurrentToggle;
    [SerializeField] private InkFireController fire;
    [SerializeField] private bool hidePlayDiagnostics;

    private bool collapsed;
    private Rect panelRect = new Rect(8f, 8f, 280f, 520f);
    private float w = DefaultW;
    private float lambda = DefaultLambda;
    private float pull = DefaultPull;
    private float radius = DefaultR;
    private float drift = DefaultDrift;
    private float attraction = DefaultA;
    private float cruise = DefaultCruise;
    private float turn = DefaultTurn;
    private int pointMode = 1;
    private bool showCurrent;
    private readonly List<float> loopShares = new List<float>(5);
    private bool probing;
    private int probeIndex;
    private StrokeGestureKind[] probeWant;
    private float probePauseUntil;
    private int probeOk;
    private bool waitingGesture;
    private Vector2 panelScroll;

    public bool Probing => probing;

    public bool ContainsScreenPoint(Vector2 screen)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (!isActiveAndEnabled)
        {
            return false;
        }

        Rect gui = collapsed ? CollapsedRect : panelRect;
        return gui.Contains(new Vector2(screen.x, Screen.height - screen.y));
#else
        return false;
#endif
    }

    private void Awake()
    {
        if (world == null)
        {
            world = GetComponent<SimulationWorld>();
        }

        if (input == null)
        {
            input = GetComponent<InkInput>();
        }

        if (meter == null)
        {
            meter = GetComponent<LoopRetentionMeter>();
        }

        if (fire == null)
        {
            fire = GetComponent<InkFireController>();
        }

        ReadFromEffect();
        ApplyCurrentVisibility();
    }

    private void OnEnable()
    {
        if (input != null)
        {
            input.GestureFinished += OnGestureFinished;
        }

        ReadFromEffect();
        ApplyCurrentVisibility();
    }

    private void ApplyCurrentVisibility()
    {
        if (world != null && showCurrentToggle)
        {
            world.SetDebugFieldVisible("current", showCurrent);
        }
    }

    private void OnDisable()
    {
        if (input != null)
        {
            input.GestureFinished -= OnGestureFinished;
        }
    }

    private void Update()
    {
        if (!probing)
        {
            return;
        }

        if (waitingGesture)
        {
            return;
        }

        if (Time.unscaledTime < probePauseUntil)
        {
            return;
        }

        if (probeIndex >= 20)
        {
            probing = false;
            Debug.Log("INK_GESTURE_DONE ok=" + probeOk + "/20");
            return;
        }

        waitingGesture = true;
    }

    private void OnGUI()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (collapsed)
        {
            if (GUI.Button(CollapsedRect, "InkTide"))
            {
                collapsed = false;
            }

            DrawProbePrompt();
            return;
        }

        float maxHeight = Mathf.Max(240f, Screen.height - 16f);
        if (panelRect.height > maxHeight)
        {
            panelRect.height = maxHeight;
        }

        panelRect = GUI.Window(7101, panelRect, DrawWindow, "InkTide");
        DrawProbePrompt();
#endif
    }

    private void DrawWindow(int id)
    {
        if (GUI.Button(new Rect(panelRect.width - 24f, 2f, 20f, 18f), "–"))
        {
            collapsed = true;
        }

        panelScroll = GUILayout.BeginScrollView(panelScroll);
        GUILayout.Space(8f);
        w = Slider("W", w, 0f, 12f);
        lambda = Slider("λ", lambda, 0f, 2f);
        pull = Slider("Pull", pull, 0f, 1.5f);
        radius = Slider("R", radius, 0.5f, 8f);
        drift = Slider("снос", drift, 0f, 6f);
        attraction = Slider("A", attraction, 0f, 2f);
        cruise = Slider("cruise", cruise, 0f, 12f);
        turn = Slider("turn", turn, 0f, 8f);
        ApplySliders();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("0") && pointMode != 0)
        {
            SetPointMode(0);
        }

        if (GUILayout.Button("1") && pointMode != 1)
        {
            SetPointMode(1);
        }

        if (GUILayout.Button("2") && pointMode != 2)
        {
            SetPointMode(2);
        }

        GUILayout.EndHorizontal();

        if (showCurrentToggle)
        {
            bool next = GUILayout.Toggle(showCurrent, "показать current");
            if (next != showCurrent)
            {
                showCurrent = next;
                ApplyCurrentVisibility();
            }
        }

        if (!hidePlayDiagnostics && GUILayout.Button("Restart") && world != null)
        {
            world.Rebuild();
            fire?.NotifyRestart();
            meter?.CancelAttempt("restart");
            ApplyCurrentVisibility();
        }

        if (!hidePlayDiagnostics && fire != null)
        {
            bool canRefill = fire.ZonesIdle && (world == null || !world.SpawnPending);
            GUI.enabled = canRefill;
            if (GUILayout.Button("Новый рой"))
            {
                fire.TryRefill();
            }

            GUI.enabled = true;
        }

        if (GUILayout.Button("Defaults"))
        {
            RestoreDefaults();
        }

        if (!hidePlayDiagnostics && GUILayout.Button("Проба жестов") && !probing)
        {
            StartProbe();
        }

        if (GUILayout.Button("INK_PARAMS"))
        {
            Debug.Log(
                "INK_PARAMS W=" + F(w) +
                " lambda=" + F(lambda) +
                " Pull=" + F(pull) +
                " R=" + F(radius) +
                " drift=" + F(drift) +
                " A=" + F(attraction) +
                " cruise=" + F(cruise) +
                " turn=" + F(turn) +
                " points=" + pointMode);
        }

        int taps = input != null ? input.TapCount : 0;
        int strokes = input != null ? input.StrokeCount : 0;
        GUILayout.Label("тапы " + taps + "  штрихи " + strokes);

        if (meter != null)
        {
            meter.CopyResults(loopShares);
            GUILayout.Label("петли:");
            for (int i = 0; i < loopShares.Count; i++)
            {
                GUILayout.Label((i + 1) + ": " + loopShares[i].ToString("0.###"));
            }

            if (loopShares.Count > 0)
            {
                GUILayout.Label("медиана " + meter.MedianShare.ToString("0.###"));
            }
        }

        GUILayout.EndScrollView();
        GUI.DragWindow();
    }

    private void DrawProbePrompt()
    {
        if (!probing || probeIndex >= 20 || Time.unscaledTime < probePauseUntil)
        {
            return;
        }

        string want = probeWant[probeIndex] == StrokeGestureKind.Tap ? "ТАП" : "ШТРИХ";
        GUI.Box(new Rect(Screen.width * 0.5f - 80f, 24f, 160f, 36f), want);
    }

    private void StartProbe()
    {
        probeWant = new StrokeGestureKind[20];
        int taps = 0;
        for (int i = 0; i < 20; i++)
        {
            probeWant[i] = i < 10 ? StrokeGestureKind.Tap : StrokeGestureKind.Stroke;
        }

        for (int i = 19; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            StrokeGestureKind tmp = probeWant[i];
            probeWant[i] = probeWant[j];
            probeWant[j] = tmp;
        }

        for (int i = 0; i < 20; i++)
        {
            if (probeWant[i] == StrokeGestureKind.Tap)
            {
                taps++;
            }
        }

        if (taps != 10)
        {
            probeWant[0] = StrokeGestureKind.Tap;
        }

        probing = true;
        probeIndex = 0;
        probeOk = 0;
        probePauseUntil = 0f;
        waitingGesture = false;
    }

    private void OnGestureFinished(StrokeGestureKind got, float duration, float maxDist, float screenWidth)
    {
        if (!probing || !waitingGesture || probeIndex >= 20)
        {
            return;
        }

        bool ok = got == probeWant[probeIndex];
        if (ok)
        {
            probeOk++;
        }

        string want = probeWant[probeIndex] == StrokeGestureKind.Tap ? "tap" : "stroke";
        string gotText = got == StrokeGestureKind.Tap ? "tap" : got == StrokeGestureKind.Stroke ? "stroke" : "none";
        float width = Mathf.Max(screenWidth, 1f);
        Debug.Log(
            "INK_GESTURE i=" + probeIndex +
            " want=" + want +
            " got=" + gotText +
            " ok=" + (ok ? 1 : 0) +
            " dur=" + F(duration) +
            " move=" + F(maxDist) +
            " frac=" + F(maxDist / width));
        probeIndex++;
        waitingGesture = false;
        probePauseUntil = Time.unscaledTime + 0.5f;
    }

    private void ReadFromEffect()
    {
        if (world == null || world.Effect == null)
        {
            return;
        }

        EffectAsset effect = world.Effect;
        IReadOnlyList<SimPass> passes = effect.Passes;
        int sampleIndex = 0;
        for (int i = 0; i < passes.Count; i++)
        {
            if (passes[i] is DecayFieldPass decay && decay.FieldName == "current")
            {
                lambda = decay.DecayRate;
            }
            else if (passes[i] is StrokeInjectFieldPass inject)
            {
                pull = inject.Pull;
            }
            else if (passes[i] is SampleVelocityFieldPass sample)
            {
                if (sampleIndex == 0)
                {
                    w = sample.Strength;
                }
                else
                {
                    drift = sample.Strength;
                }

                sampleIndex++;
            }
        }

        if (effect.Teams.Count > 0)
        {
            cruise = effect.Teams[0].Cruise;
            turn = effect.Teams[0].Turn;
        }

        if (effect.SwarmPoints.Count > 0)
        {
            attraction = effect.SwarmPoints[0].Weight;
        }

        pointMode = effect.SwarmPoints.Count;
        if (input != null)
        {
            radius = input.StrokeRadius;
        }
    }

    private void ApplySliders()
    {
        if (world == null || world.Effect == null)
        {
            return;
        }

        EffectAsset effect = world.Effect;
        IReadOnlyList<SimPass> passes = effect.Passes;
        int sampleIndex = 0;
        for (int i = 0; i < passes.Count; i++)
        {
            if (passes[i] is DecayFieldPass decay && decay.FieldName == "current")
            {
                decay.DecayRate = lambda;
            }
            else if (passes[i] is StrokeInjectFieldPass inject)
            {
                inject.Pull = pull;
            }
            else if (passes[i] is SampleVelocityFieldPass sample)
            {
                sample.Strength = sampleIndex == 0 ? w : drift;
                sampleIndex++;
            }
        }

        IReadOnlyList<TeamProfile> teams = effect.Teams;
        for (int i = 0; i < teams.Count; i++)
        {
            teams[i].Cruise = cruise;
            teams[i].Turn = turn;
        }

        IReadOnlyList<SwarmPoint> points = effect.SwarmPoints;
        int pointLimit = points.Count;
        if (fire != null)
        {
            // Temporary repulsion points appended by the fire trial are not panel-owned:
            // rewriting their weight would flip repulsion into attraction.
            pointLimit = Mathf.Min(pointLimit, fire.TemporarySwarmPointStartIndex);
        }

        for (int i = 0; i < pointLimit; i++)
        {
            points[i].Weight = attraction;
        }

        if (input != null)
        {
            input.StrokeRadius = radius;
        }
    }

    private void SetPointMode(int mode)
    {
        pointMode = mode;
        if (world == null || world.Effect == null)
        {
            return;
        }

        if (mode == 0)
        {
            world.Effect.SetSwarmPoints(System.Array.Empty<SwarmPoint>());
        }
        else if (mode == 1)
        {
            world.Effect.SetSwarmPoints(new[] { Point(0f, 0f) });
        }
        else
        {
            world.Effect.SetSwarmPoints(new[] { Point(-20f, 0f), Point(20f, 0f) });
        }

        world.Rebuild();
    }

    private void RestoreDefaults()
    {
        w = DefaultW;
        lambda = DefaultLambda;
        pull = DefaultPull;
        radius = DefaultR;
        drift = DefaultDrift;
        attraction = DefaultA;
        cruise = DefaultCruise;
        turn = DefaultTurn;
        SetPointMode(1);
        ApplySliders();
    }

    private SwarmPoint Point(float x, float z)
    {
        return new SwarmPoint
        {
            PositionXZ = new Vector2(x, z),
            Weight = attraction,
            Radius = 10f,
            Edge = 0.25f,
        };
    }

    private static float Slider(string label, float value, float min, float max)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(56f));
        value = GUILayout.HorizontalSlider(value, min, max);
        GUILayout.Label(value.ToString("0.00"), GUILayout.Width(40f));
        GUILayout.EndHorizontal();
        return value;
    }

    private static string F(float value)
    {
        return value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    }
}
