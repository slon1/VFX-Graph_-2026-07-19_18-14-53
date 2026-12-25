using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

/// <summary>
/// Device EnhancedTouch and editor mouse. Stroke segments go to SimulationWorld.
/// </summary>
[DefaultExecutionOrder(-100)]
public sealed class InkInput : MonoBehaviour
{
    private const int MouseId = 0;
    private const float TapMarkSeconds = 0.3f;

    [SerializeField] private SimulationWorld world;
    [SerializeField] private Camera rayCamera;
    [SerializeField] private InkTidePanel panel;
    [SerializeField] private LoopRetentionMeter meter;
    [SerializeField] private InkMatchController match;
    [SerializeField] private float strokeRadius = 3f;

    private readonly StrokeGestureRecognizer recognizer = new StrokeGestureRecognizer();
    private readonly bool[] blocked = new bool[StrokeGestureRecognizer.MaxFingers];
    private readonly int[] blockedIds = new int[StrokeGestureRecognizer.MaxFingers];
    private readonly bool[] aborted = new bool[StrokeGestureRecognizer.MaxFingers];
    private readonly int[] abortedIds = new int[StrokeGestureRecognizer.MaxFingers];
    private int tapCount;
    private int strokeCount;
    private float tapMarkUntil;
    private Vector2 tapMarkScreen;
    private bool mouseHeld;

    public int TapCount => tapCount;
    public int StrokeCount => strokeCount;

    public float StrokeRadius
    {
        get => strokeRadius;
        set => strokeRadius = Mathf.Max(0f, value);
    }

    public event System.Action<StrokeGestureKind> GestureResolved;
    public event System.Action<StrokeGestureKind, float, float, float> GestureFinished;
    public event System.Action<int, Vector2> Tapped;

    private void Awake()
    {
        if (world == null)
        {
            world = GetComponent<SimulationWorld>();
        }

        if (rayCamera == null)
        {
            rayCamera = Camera.main;
        }

        if (match == null)
        {
            match = GetComponent<InkMatchController>();
        }

        recognizer.Tapped += OnTapped;
        recognizer.StrokeBegan += OnStrokeBegan;
        recognizer.StrokeMoved += OnStrokeMoved;
        recognizer.StrokeEnded += OnStrokeEnded;
        recognizer.Released += OnReleased;
    }

    private void OnEnable()
    {
        if (!Application.isEditor)
        {
            EnhancedTouchSupport.Enable();
        }
    }

    private void OnDisable()
    {
        if (!Application.isEditor)
        {
            EnhancedTouchSupport.Disable();
        }
    }

    private void Update()
    {
        float width = Screen.width;
        if (Application.isEditor)
        {
            SampleMouse(width);
            return;
        }

        var touches = Touch.activeTouches;
        for (int i = 0; i < touches.Count; i++)
        {
            Touch touch = touches[i];
            StrokeGesturePhase phase;
            switch (touch.phase)
            {
                case TouchPhase.Began:
                    phase = StrokeGesturePhase.Began;
                    break;
                case TouchPhase.Moved:
                case TouchPhase.Stationary:
                    phase = StrokeGesturePhase.Moved;
                    break;
                case TouchPhase.Ended:
                    phase = StrokeGesturePhase.Ended;
                    break;
                case TouchPhase.Canceled:
                    phase = StrokeGesturePhase.Canceled;
                    break;
                default:
                    continue;
            }

            Feed(touch.touchId, phase, touch.screenPosition, (float)touch.time, width);
        }
    }

    private void OnGUI()
    {
        if (Time.unscaledTime > tapMarkUntil)
        {
            return;
        }

        const float size = 28f;
        Rect rect = new Rect(tapMarkScreen.x - size * 0.5f, Screen.height - tapMarkScreen.y - size * 0.5f, size, size);
        GUI.Box(rect, "○");
    }

    private void SampleMouse(float width)
    {
        Mouse mouse = Mouse.current;
        if (mouse == null)
        {
            return;
        }

        Vector2 position = mouse.position.ReadValue();
        float time = Time.unscaledTime;
        bool pressed = mouse.leftButton.isPressed;
        if (pressed && !mouseHeld)
        {
            mouseHeld = true;
            Feed(MouseId, StrokeGesturePhase.Began, position, time, width);
        }
        else if (mouseHeld && pressed)
        {
            Feed(MouseId, StrokeGesturePhase.Moved, position, time, width);
        }
        else if (mouseHeld && !pressed)
        {
            mouseHeld = false;
            Feed(MouseId, StrokeGesturePhase.Ended, position, time, width);
        }
    }

    private void Feed(int id, StrokeGesturePhase phase, Vector2 position, float time, float width)
    {
        int slot = id % StrokeGestureRecognizer.MaxFingers;
        if (slot < 0)
        {
            slot += StrokeGestureRecognizer.MaxFingers;
        }

        if (phase == StrokeGesturePhase.Began)
        {
            blocked[slot] = (panel != null && panel.ContainsScreenPoint(position))
                || (match != null && match.ContainsScreenPoint(position));
            blockedIds[slot] = id;
            aborted[slot] = false;
        }

        if (aborted[slot] && abortedIds[slot] == id)
        {
            if (phase == StrokeGesturePhase.Ended || phase == StrokeGesturePhase.Canceled)
            {
                aborted[slot] = false;
            }

            return;
        }

        if (blocked[slot] && blockedIds[slot] == id)
        {
            if (phase == StrokeGesturePhase.Ended || phase == StrokeGesturePhase.Canceled)
            {
                blocked[slot] = false;
            }

            return;
        }

        if (match != null && !match.CombatEnabled)
        {
            return;
        }

        recognizer.Handle(id, phase, position, time, width);
    }

    public void AbortFinger(int id)
    {
        int slot = id % StrokeGestureRecognizer.MaxFingers;
        if (slot < 0)
        {
            slot += StrokeGestureRecognizer.MaxFingers;
        }

        aborted[slot] = true;
        abortedIds[slot] = id;
        meter?.CancelAttempt("ink");
    }

    public void AbortHeldGestures()
    {
        for (int slot = 0; slot < aborted.Length; slot++)
        {
            aborted[slot] = true;
            abortedIds[slot] = blockedIds[slot];
        }

        mouseHeld = false;
        meter?.CancelAttempt("pause");
    }

    private void OnTapped(int id, Vector2 screen)
    {
        tapCount++;
        tapMarkScreen = screen;
        tapMarkUntil = Time.unscaledTime + TapMarkSeconds;
        GestureResolved?.Invoke(StrokeGestureKind.Tap);
        Tapped?.Invoke(id, screen);
    }

    private void OnStrokeBegan(int id, Vector2 screen)
    {
        strokeCount++;
        if (meter != null && TryWorld(screen, out Vector3 worldPos))
        {
            meter.BeginStroke(id, worldPos);
        }
    }

    private void OnStrokeMoved(int id, Vector2 from, Vector2 to)
    {
        if (world == null || !TryWorld(from, out Vector3 a) || !TryWorld(to, out Vector3 b))
        {
            return;
        }

        if (match != null)
        {
            match.HandleStrokeSegment(id, a, b, strokeRadius);
            return;
        }

        world.EnqueueStroke(new StrokeSegment
        {
            A = a,
            Radius = strokeRadius,
            B = b,
            Weight = 1f,
        });
        meter?.AddStrokePoint(id, b);
    }

    private void OnStrokeEnded(int id)
    {
        meter?.EndStroke(id);
        GestureResolved?.Invoke(StrokeGestureKind.Stroke);
    }

    private void OnReleased(int id, StrokeGestureKind kind, float duration, float maxDist, float screenWidth)
    {
        GestureFinished?.Invoke(kind, duration, maxDist, screenWidth);
    }

    private bool TryWorld(Vector2 screen, out Vector3 worldPos)
    {
        worldPos = default;
        if (rayCamera == null)
        {
            return false;
        }

        Ray ray = rayCamera.ScreenPointToRay(screen);
        if (Mathf.Abs(ray.direction.y) < 1e-5f)
        {
            return false;
        }

        float t = -ray.origin.y / ray.direction.y;
        if (t < 0f)
        {
            return false;
        }

        worldPos = ray.origin + ray.direction * t;
        worldPos.y = 0f;
        return true;
    }
}
