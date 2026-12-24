using UnityEngine;

/// <summary>
/// Perf scene driver: a radius-8 loop in 1 s, every 3 s.
/// </summary>
public sealed class InkPerfLoop : MonoBehaviour
{
    [SerializeField] private SimulationWorld world;
    [SerializeField] private float radius = 8f;
    [SerializeField] private float duration = 1f;
    [SerializeField] private float period = 3f;
    [SerializeField] private float strokeRadius = 3f;
    [SerializeField] private int segments = 32;
    [SerializeField] private Vector2 center;

    private float clock;
    private bool drawing;
    private Vector3 previous;

    public Vector2 Center
    {
        get => center;
        set => center = value;
    }

    private void Awake()
    {
        if (world == null)
        {
            world = GetComponent<SimulationWorld>();
        }
    }

    private void Update()
    {
        clock += Time.deltaTime;
        float cycle = clock % period;
        if (cycle <= duration)
        {
            Vector2 point = LoopPath.Point(center, radius, 1f, duration, cycle);
            Vector3 worldPoint = new Vector3(point.x, 0f, point.y);
            if (!drawing)
            {
                drawing = true;
                previous = worldPoint;
                return;
            }

            if (world != null)
            {
                world.EnqueueStroke(new StrokeSegment
                {
                    A = previous,
                    Radius = strokeRadius,
                    B = worldPoint,
                    Weight = 1f,
                });
            }

            previous = worldPoint;
        }
        else
        {
            drawing = false;
        }
    }
}
