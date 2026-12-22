using UnityEngine;

/// <summary>
/// Scene switch between Soft and Stroke. Writes only a runtime override.
/// </summary>
public sealed class ParticleTrailController : MonoBehaviour
{
    [SerializeField] private SimulationWorld world;
    [SerializeField] private ParticleTrailSettings softPreset;
    [SerializeField] private ParticleTrailSettings strokePreset;
    [SerializeField] private TrailMode startMode = TrailMode.Soft;
    [SerializeField] private float trailLifetime = 1.5f;
    [SerializeField] private float trailIntensity = 0.6f;
    [SerializeField] private float strokeWidth = 0.25f;
    [SerializeField] private float strokeEdge = 1f;
    [SerializeField] private float strokeMaxLength = 4f;
    [SerializeField] private bool trailEnabled = true;
    [SerializeField] private float trailSizeScale = 1f;
    [SerializeField] private float trailTexelSize = 0.25f;
    [SerializeField] private int trailSampleStride = 1;
    [SerializeField] private float trailPlaneY;
    [SerializeField] private TrailMode trailMode = TrailMode.Soft;
    [SerializeField] private bool showPanel = true;
    [SerializeField] private bool widthRaised;

    public TrailMode Mode => trailMode;
    public float TexelSize => trailTexelSize;
    public bool WidthRaised => widthRaised;
    public float StrokeWidth => strokeWidth;

    private void Awake()
    {
        if (world == null)
        {
            world = FindAnyObjectByType<SimulationWorld>();
        }
    }

    private void OnEnable()
    {
        SetMode(startMode);
    }

    private void OnDisable()
    {
        if (world != null)
        {
            world.ClearTrailOverride();
        }
    }

    private void OnValidate()
    {
        RaiseWidth();
        if (Application.isPlaying)
        {
            ApplyWorkingCopy();
        }
    }

    public void SetMode(TrailMode mode)
    {
        ParticleTrailSettings preset = mode == TrailMode.Stroke ? strokePreset : softPreset;
        if (preset != null)
        {
            LoadPreset(preset);
        }
        else
        {
            trailMode = mode;
        }

        ApplyWorkingCopy();
    }

    public void Toggle()
    {
        SetMode(trailMode == TrailMode.Stroke ? TrailMode.Soft : TrailMode.Stroke);
    }

    public void ApplyPreset(ParticleTrailSettings preset)
    {
        if (preset == null)
        {
            return;
        }

        LoadPreset(preset);
        ApplyWorkingCopy();
    }

    public void SetLifetime(float value)
    {
        trailLifetime = value;
        ApplyWorkingCopy();
    }

    private void LoadPreset(ParticleTrailSettings preset)
    {
        trailEnabled = preset.TrailEnabled;
        trailMode = preset.TrailMode;
        trailLifetime = preset.TrailLifetime;
        trailIntensity = preset.TrailIntensity;
        trailSizeScale = preset.TrailSizeScale;
        trailTexelSize = preset.TrailTexelSize;
        trailSampleStride = preset.TrailSampleStride;
        trailPlaneY = preset.TrailPlaneY;
        strokeWidth = preset.StrokeWidth;
        strokeEdge = preset.StrokeEdge;
        strokeMaxLength = preset.StrokeMaxLength;
        RaiseWidth();
    }

    private void RaiseWidth()
    {
        float floor = 2f * Mathf.Max(trailTexelSize, 0f);
        widthRaised = strokeWidth < floor;
        if (widthRaised)
        {
            strokeWidth = floor;
        }
    }

    private void ApplyWorkingCopy()
    {
        if (world == null)
        {
            world = FindAnyObjectByType<SimulationWorld>();
        }

        if (world == null)
        {
            return;
        }

        RaiseWidth();
        world.SetTrailOverride(new TrailParams(
            trailEnabled,
            trailMode,
            trailLifetime,
            trailIntensity,
            trailSizeScale,
            trailTexelSize,
            trailSampleStride,
            trailPlaneY,
            strokeWidth,
            strokeEdge,
            strokeMaxLength));
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void OnGUI()
    {
        if (!showPanel)
        {
            return;
        }

        GUILayout.BeginArea(new Rect(12f, 12f, 280f, 260f), GUI.skin.box);
        GUILayout.Label("Trail " + trailMode + "  texel " + trailTexelSize.ToString("0.###")
            + "  T " + M3DTrailUpdate.TextureWidth + "x" + M3DTrailUpdate.TextureHeight);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Soft"))
        {
            SetMode(TrailMode.Soft);
        }

        if (GUILayout.Button("Stroke"))
        {
            SetMode(TrailMode.Stroke);
        }

        GUILayout.EndHorizontal();
        trailLifetime = GUILayout.HorizontalSlider(trailLifetime, 0.05f, 8f);
        GUILayout.Label("lifetime " + trailLifetime.ToString("0.00"));
        trailIntensity = GUILayout.HorizontalSlider(trailIntensity, 0f, 2f);
        GUILayout.Label("intensity " + trailIntensity.ToString("0.00"));
        float floor = 2f * Mathf.Max(trailTexelSize, 0f);
        strokeWidth = GUILayout.HorizontalSlider(Mathf.Max(strokeWidth, floor), floor, 2f);
        GUILayout.Label(widthRaised
            ? "width " + strokeWidth.ToString("0.00") + " raised to two texels"
            : "width " + strokeWidth.ToString("0.00"));
        strokeEdge = GUILayout.HorizontalSlider(strokeEdge, 0f, 4f);
        GUILayout.Label("edge " + strokeEdge.ToString("0.00"));
        if (Application.isPlaying)
        {
            ApplyWorkingCopy();
        }

        GUILayout.EndArea();
    }
#endif
}
