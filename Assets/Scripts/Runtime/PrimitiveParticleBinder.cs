using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Present-step: camera-facing quads from ParticleSet.Position via Graphics.RenderPrimitives.
/// Optional LUT by ParticleSet.Value (ADR-031). Does not copy or read back buffers.
/// </summary>
public sealed class PrimitiveParticleBinder : IRenderBinder, IDisposable
{
    private const int LutWidth = 256;

    private static readonly int PositionsId = Shader.PropertyToID("_Positions");
    private static readonly int SizeId = Shader.PropertyToID("_Size");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int ValuesId = Shader.PropertyToID("_Values");
    private static readonly int LutTexId = Shader.PropertyToID("_LutTex");
    private static readonly int ScaleId = Shader.PropertyToID("_Scale");
    private static readonly int UseLutId = Shader.PropertyToID("_UseLut");
    private static readonly int TeamIdsId = Shader.PropertyToID("_TeamIds");
    private static readonly int UseTeamsId = Shader.PropertyToID("_UseTeams");
    private static readonly int TeamCountId = Shader.PropertyToID("_TeamCount");
    private static readonly int VelocitiesId = Shader.PropertyToID("_Velocities");
    private static readonly int UseDirectionId = Shader.PropertyToID("_UseDirection");
    private static readonly int DirAxisId = Shader.PropertyToID("_DirAxis");
    private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
    private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
    private static readonly int SoftnessId = Shader.PropertyToID("_Softness");
    private static readonly int MinPixelSizeId = Shader.PropertyToID("_MinPixelSize");
    private static readonly int SkipDeadTeamId = Shader.PropertyToID("_SkipDeadTeam");

    private const string MixFeatureWarning = "Mix requires M3DParticleMixFeature";
    private const string TrailMixWarning = "trails require Mix";

    private static bool trailMixWarningIssued;

    private float size;
    private ParticleBlendMode blendMode;
    private float softness;
    private float minPixelSize;
    private float mixGain;
    private ParticleMixResolution mixResolution;
    private bool trailRequested;
    private bool trailEnabled;
    private float trailLifetime = 1.5f;
    private float trailIntensity = 0.6f;
    private float trailSizeScale = 1f;
    private float trailTexelSize = 0.25f;
    private int trailSampleStride = 1;
    private float trailPlaneY;
    private TrailMode trailMode;
    private float strokeWidth = 0.25f;
    private float strokeEdge = 1f;
    private float strokeMaxLength = 4f;
    private float trailDt;
    private int trailStep;
    private int trailGeneration;
    private Vector3 trailCenter;
    private Vector3 trailExtents;
    private Action<int, int> trailConfirm;
    private readonly Color color;
    private readonly Gradient gradient;
    private readonly float valueScale;
    private readonly ParticleColorSource colorSource;
    private readonly Vector3 colorAxis;
    private Vector3 resolvedAxis;
    private IReadOnlyList<TeamProfile> teams;
    private Material material;
    private Material accumMaterial;
    private MaterialPropertyBlock props;
    private bool mixRegistered;
    private bool mixWarningIssued;
    private RenderParams renderParams;
    private Texture2D lutTexture;
    private Texture2D teamLut;
    private GraphicsBuffer valuesBuffer;
    private GraphicsBuffer teamBuffer;
    private Texture2D dummyLut;
    private GraphicsBuffer dummyValues;
    private GraphicsBuffer dummyTeamIds;
    private GraphicsBuffer velocitiesBuffer;
    private GraphicsBuffer dummyVelocities;
    private bool hasValueAttribute;
    private int teamCount;
    private int instanceCount;
    private bool skipDeadTeam;

    public void SetSkipDeadTeam(bool value)
    {
        skipDeadTeam = value;
    }

#if UNITY_EDITOR
    private Gradient fallbackGradient;
    private Color[] uploadedPixels;
    private Color[] scratchPixels;
    private int executeCount;
    private bool teamCountWarningIssued;
#endif

    internal bool UsesTeamPalette { get; private set; }

    internal bool UsesDirectionColor { get; private set; }

    internal const int LiveLutCheckInterval = 8;

    internal int LutCheckCount { get; private set; }

    internal int LutRefreshCount { get; private set; }

    public PrimitiveParticleBinder(float size, Color color, Gradient gradient, float valueScale)
        : this(size, color, gradient, valueScale, null)
    {
    }

    public PrimitiveParticleBinder(
        float size, Color color, Gradient gradient, float valueScale, IReadOnlyList<TeamProfile> teams)
        : this(size, color, gradient, valueScale, teams, ParticleColorSource.Value, new Vector3(0f, 0f, 1f))
    {
    }

    public PrimitiveParticleBinder(
        float size,
        Color color,
        Gradient gradient,
        float valueScale,
        IReadOnlyList<TeamProfile> teams,
        ParticleColorSource colorSource,
        Vector3 colorAxis,
        ParticleBlendMode blendMode = ParticleBlendMode.Alpha,
        float softness = 0f,
        float minPixelSize = 0f,
        float mixGain = 2f,
        ParticleMixResolution mixResolution = ParticleMixResolution.Half)
    {
        this.size = size;
        this.color = color;
        this.gradient = gradient;
        this.valueScale = valueScale;
        this.teams = teams;
        this.colorSource = colorSource;
        this.colorAxis = colorAxis;
        this.blendMode = blendMode;
        this.softness = Mathf.Clamp01(softness);
        this.minPixelSize = Mathf.Max(0f, minPixelSize);
        this.mixGain = mixGain;
        this.mixResolution = mixResolution;
    }

    public float Size => size;

    public float Softness => softness;

    public float MinPixelSize => minPixelSize;

    public void SetSize(float value)
    {
        size = value;
    }

    public void SetBlendMode(ParticleBlendMode mode)
    {
        blendMode = mode;
        EnsureAccumMaterial();
        ApplyMaterialState();
        ApplyTrailGate();
        UpdateRegistration();
    }

    public void SetMix(float gain, ParticleMixResolution resolution)
    {
        mixGain = gain;
        mixResolution = resolution;
    }

    public void SetTrail(
        bool enabled,
        float lifetime,
        float intensity,
        float sizeScale,
        float texelSize,
        int sampleStride,
        float planeY,
        TrailMode mode = TrailMode.Soft,
        float strokeWidth = 0.25f,
        float strokeEdge = 1f,
        float strokeMaxLength = 4f)
    {
        trailRequested = enabled;
        trailLifetime = lifetime;
        trailIntensity = intensity;
        trailSizeScale = sizeScale;
        trailTexelSize = texelSize;
        trailSampleStride = sampleStride;
        trailPlaneY = planeY;
        trailMode = mode;
        this.strokeWidth = strokeWidth;
        this.strokeEdge = strokeEdge;
        this.strokeMaxLength = strokeMaxLength;
        ApplyTrailGate();
    }

    public void SetTrailFrame(
        float dt,
        int step,
        int generation,
        Vector3 center,
        Vector3 extents,
        Action<int, int> confirm)
    {
        trailDt = dt;
        trailStep = step;
        trailGeneration = generation;
        trailCenter = center;
        trailExtents = extents;
        trailConfirm = confirm;
    }

    public static void ResetTrailWarningForTests()
    {
        trailMixWarningIssued = false;
    }

    public void SetSoftness(float value)
    {
        softness = Mathf.Clamp01(value);
        ApplyMaterialState();
    }

    public void SetMinPixelSize(float value)
    {
        minPixelSize = Mathf.Max(0f, value);
        ApplyMaterialState();
    }

    public void Initialize(SimContext context)
    {
        Shader shader = Shader.Find("M3D/ParticleBillboard");
        if (shader == null)
        {
            Debug.LogError("PrimitiveParticleBinder: shader 'M3D/ParticleBillboard' not found.");
            return;
        }

        material = new Material(shader) { name = "M3D_ParticleBillboard" };
        EnsureAccumMaterial();
        ApplyMaterialState();
        props = new MaterialPropertyBlock();
        instanceCount = context.Particles.Count;

        hasValueAttribute = context.Particles.TryGet(BuiltinAttributes.Value, out valuesBuffer);
        bool hasVelocity = context.Particles.TryGet(BuiltinAttributes.Velocity, out velocitiesBuffer);
        Vector3 axis = colorAxis.sqrMagnitude < 1e-12f ? new Vector3(0f, 0f, 1f) : colorAxis;
        resolvedAxis = axis.normalized;
        UsesDirectionColor = colorSource == ParticleColorSource.Direction && hasVelocity;
        UsesTeamPalette = teams != null
            && teams.Count > 0
            && context.Particles.TryGet(BuiltinAttributes.TeamId, out teamBuffer);
        if (UsesTeamPalette)
        {
            teamCount = teams.Count < TeamProfile.MaxTeams ? teams.Count : TeamProfile.MaxTeams;
#if UNITY_EDITOR
            fallbackGradient = gradient ?? DebugFieldQuadSlot.DefaultFireGradient();
            uploadedPixels = new Color[LutWidth * teamCount];
            scratchPixels = new Color[LutWidth * teamCount];
            for (int row = 0; row < teamCount; row++)
            {
                BuildLutPixels(RowGradient(teams[row], fallbackGradient), LutWidth, uploadedPixels, row * LutWidth);
            }

            teamLut = CreateTeamLut(teamCount, uploadedPixels);
#else
            Gradient playerFallback = gradient ?? DebugFieldQuadSlot.DefaultFireGradient();
            Gradient[] rows = new Gradient[teamCount];
            for (int i = 0; i < teamCount; i++)
            {
                rows[i] = RowGradient(teams[i], playerFallback);
            }

            teamLut = BakeTeamLut(rows);
            teams = null;
#endif
        }
        else
        {
            teams = null;
        }

        if (UsesTeamPalette)
        {
            if (!hasValueAttribute)
            {
                dummyValues = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, sizeof(float));
            }
        }
        else if (hasValueAttribute || UsesDirectionColor)
        {
            lutTexture = BakeLutTexture(gradient ?? DebugFieldQuadSlot.DefaultFireGradient());
            if (!hasValueAttribute)
            {
                dummyValues = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, sizeof(float));
            }
        }
        else
        {
            dummyValues = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, sizeof(float));
            dummyLut = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                name = "M3D_ParticleBillboard_DummyLut",
                hideFlags = HideFlags.HideAndDontSave,
            };
            dummyLut.Apply(false, true);
        }

        if (velocitiesBuffer == null)
        {
            dummyVelocities = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, sizeof(float) * 3);
        }

        if (!UsesTeamPalette)
        {
            dummyTeamIds = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, sizeof(uint));
        }

        renderParams = new RenderParams(material)
        {
            matProps = props,
            worldBounds = new Bounds(Vector3.zero, Vector3.one * 1e5f),
            shadowCastingMode = ShadowCastingMode.Off,
        };
        UpdateRegistration();
    }

    public void Execute(SimContext context)
    {
        if (material == null)
        {
            return;
        }

#if UNITY_EDITOR
        // Play tuning of team colors stays in the Editor. A player build keeps the Initialize LUT.
        if (UsesTeamPalette && teams != null)
        {
            executeCount++;
            if (executeCount % LiveLutCheckInterval == 0)
            {
                CheckLiveTeamLut();
            }
        }
#endif

        if (instanceCount <= 0)
        {
            return;
        }

        GraphicsBuffer positions = context.Particles.Get(BuiltinAttributes.Position);
        props.SetBuffer(PositionsId, positions);
        props.SetFloat(SizeId, size);
        props.SetColor(ColorId, color);
        props.SetBuffer(VelocitiesId, velocitiesBuffer != null ? velocitiesBuffer : dummyVelocities);
        if (UsesDirectionColor)
        {
            props.SetFloat(UseDirectionId, 1f);
            props.SetVector(DirAxisId, resolvedAxis);
        }
        else
        {
            props.SetFloat(UseDirectionId, 0f);
            props.SetVector(DirAxisId, new Vector4(0f, 0f, 1f, 0f));
        }

        props.SetFloat(SkipDeadTeamId, skipDeadTeam ? 1f : 0f);
        if (skipDeadTeam && teamBuffer != null)
        {
            props.SetBuffer(TeamIdsId, teamBuffer);
        }

        if (UsesTeamPalette)
        {
            props.SetBuffer(TeamIdsId, teamBuffer);
            props.SetFloat(UseTeamsId, 1f);
            props.SetFloat(TeamCountId, teamCount);
            props.SetTexture(LutTexId, teamLut);
            if (UsesDirectionColor || hasValueAttribute)
            {
                props.SetBuffer(ValuesId, hasValueAttribute ? valuesBuffer : dummyValues);
                props.SetFloat(ScaleId, UsesDirectionColor ? 1f : valueScale);
                props.SetFloat(UseLutId, 1f);
            }
            else
            {
                props.SetBuffer(ValuesId, dummyValues);
                props.SetFloat(UseLutId, 0f);
            }
        }
        else if (hasValueAttribute || UsesDirectionColor)
        {
            props.SetBuffer(ValuesId, hasValueAttribute ? valuesBuffer : dummyValues);
            props.SetTexture(LutTexId, lutTexture);
            props.SetFloat(ScaleId, UsesDirectionColor ? 1f : valueScale);
            props.SetFloat(UseLutId, 1f);
            props.SetBuffer(TeamIdsId, skipDeadTeam && teamBuffer != null ? teamBuffer : dummyTeamIds);
            props.SetFloat(UseTeamsId, 0f);
            props.SetFloat(TeamCountId, 1f);
        }
        else
        {
            props.SetBuffer(ValuesId, dummyValues);
            props.SetTexture(LutTexId, dummyLut);
            props.SetFloat(UseLutId, 0f);
            props.SetBuffer(TeamIdsId, skipDeadTeam && teamBuffer != null ? teamBuffer : dummyTeamIds);
            props.SetFloat(UseTeamsId, 0f);
            props.SetFloat(TeamCountId, 1f);
        }

        if (blendMode == ParticleBlendMode.Mix)
        {
            if (NeedsAlphaFallback())
            {
                if (!mixWarningIssued)
                {
                    mixWarningIssued = true;
                    Debug.LogWarning(MixFeatureWarning);
                }

                Graphics.RenderPrimitives(renderParams, MeshTopology.Triangles, 6, instanceCount);
            }

            return;
        }

        Graphics.RenderPrimitives(renderParams, MeshTopology.Triangles, 6, instanceCount);
    }

    internal bool TryCopyDraw(out ParticleMixRegistry.DrawCall draw)
    {
        draw = default;
        if (blendMode != ParticleBlendMode.Mix || accumMaterial == null || props == null || instanceCount <= 0)
        {
            return false;
        }

        draw.AccumMaterial = accumMaterial;
        draw.Props = props;
        draw.InstanceCount = instanceCount;
        draw.Gain = mixGain;
        draw.Resolution = mixResolution;
        draw.WorldSize = size;
        draw.TrailEnabled = trailEnabled;
        draw.TrailLifetime = trailLifetime;
        draw.TrailIntensity = trailIntensity;
        draw.TrailSizeScale = trailSizeScale;
        draw.TrailTexelSize = trailTexelSize;
        draw.TrailSampleStride = trailSampleStride;
        draw.TrailPlaneY = trailPlaneY;
        draw.TrailMode = trailMode;
        draw.StrokeWidth = strokeWidth;
        draw.StrokeEdge = strokeEdge;
        draw.StrokeMaxLength = strokeMaxLength;
        draw.TrailDt = trailDt;
        draw.TrailStep = trailStep;
        draw.TrailGeneration = trailGeneration;
        draw.TrailCenter = trailCenter;
        draw.TrailExtents = trailExtents;
        draw.TrailConfirm = trailConfirm;
        return true;
    }

    private void ApplyTrailGate()
    {
        if (trailRequested && blendMode != ParticleBlendMode.Mix)
        {
            if (!trailMixWarningIssued)
            {
                trailMixWarningIssued = true;
                Debug.LogWarning(TrailMixWarning);
            }

            trailEnabled = false;
            return;
        }

        trailEnabled = trailRequested;
    }

    private void EnsureAccumMaterial()
    {
        if (blendMode != ParticleBlendMode.Mix || accumMaterial != null)
        {
            return;
        }

        Shader shader = Shader.Find("M3D/ParticleMixAccum");
        if (shader == null)
        {
            Debug.LogError("PrimitiveParticleBinder: shader 'M3D/ParticleMixAccum' not found.");
            return;
        }

        accumMaterial = new Material(shader) { name = "M3D_ParticleMixAccum" };
    }

    private void UpdateRegistration()
    {
        bool shouldRegister = blendMode == ParticleBlendMode.Mix && material != null;
        if (shouldRegister && !mixRegistered)
        {
            ParticleMixRegistry.Register(this);
            mixRegistered = true;
        }
        else if (!shouldRegister && mixRegistered)
        {
            ParticleMixRegistry.Unregister(this);
            mixRegistered = false;
        }
    }

    private bool NeedsAlphaFallback()
    {
        return Time.frameCount > 2 && M3DParticleMixFeature.LastFeatureFrame < Time.frameCount - 1;
    }

    private void ApplyMaterialState()
    {
        if (material == null)
        {
            return;
        }

        UnityEngine.Rendering.BlendMode destination = blendMode == ParticleBlendMode.Additive
            ? UnityEngine.Rendering.BlendMode.One
            : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha;
        material.SetInt(SrcBlendId, (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetInt(DstBlendId, (int)destination);
        material.SetFloat(SoftnessId, softness);
        material.SetFloat(MinPixelSizeId, minPixelSize);
        if (accumMaterial != null)
        {
            accumMaterial.SetFloat(MinPixelSizeId, minPixelSize);
        }
    }

    public void Dispose()
    {
        if (mixRegistered)
        {
            ParticleMixRegistry.Unregister(this);
            mixRegistered = false;
        }

        DestroyObject(ref accumMaterial);
        DestroyObject(ref material);
        DestroyObject(ref lutTexture);
        DestroyObject(ref teamLut);
        DestroyObject(ref dummyLut);
        if (dummyValues != null)
        {
            dummyValues.Release();
            dummyValues = null;
        }

        if (dummyTeamIds != null)
        {
            dummyTeamIds.Release();
            dummyTeamIds = null;
        }

        if (dummyVelocities != null)
        {
            dummyVelocities.Release();
            dummyVelocities = null;
        }

        teams = null;
    }

    internal static void BuildLutPixels(Gradient gradient, int width, Color[] destination, int offset)
    {
        float inv = 1f / (width - 1);
        for (int i = 0; i < width; i++)
        {
            destination[offset + i] = gradient.Evaluate(i * inv);
        }
    }

    internal static Color[] BuildLutPixels(Gradient gradient, int width)
    {
        Color[] pixels = new Color[width];
        BuildLutPixels(gradient, width, pixels, 0);
        return pixels;
    }

    private static Texture2D BakeLutTexture(Gradient gradient)
    {
        Texture2D texture = new Texture2D(LutWidth, 1, TextureFormat.RGBA32, false, true)
        {
            name = "M3D_ParticleBillboard_LUT",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave,
        };

        texture.SetPixels(BuildLutPixels(gradient, LutWidth));
        texture.Apply(false, true);
        return texture;
    }

#if !UNITY_EDITOR
    private static Texture2D BakeTeamLut(Gradient[] rows)
    {
        Color[] pixels = new Color[LutWidth * rows.Length];
        for (int row = 0; row < rows.Length; row++)
        {
            BuildLutPixels(rows[row], LutWidth, pixels, row * LutWidth);
        }

        return CreateTeamLut(rows.Length, pixels);
    }
#endif

    private static Texture2D CreateTeamLut(int height, Color[] pixels)
    {
        Texture2D texture = new Texture2D(LutWidth, height, TextureFormat.RGBA32, false, true)
        {
            name = "M3D_ParticleBillboard_TeamLUT",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave,
        };

        texture.SetPixels(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private static Gradient RowGradient(TeamProfile profile, Gradient fallback)
    {
        Gradient row = profile != null ? profile.Color : null;
        return row ?? fallback;
    }

#if UNITY_EDITOR
    private void CheckLiveTeamLut()
    {
        LutCheckCount++;
        int liveCount = teams.Count < TeamProfile.MaxTeams ? teams.Count : TeamProfile.MaxTeams;
        if (liveCount != teamCount && !teamCountWarningIssued)
        {
            teamCountWarningIssued = true;
            Debug.LogWarning(
                "PrimitiveParticleBinder: team count changed after Initialize. Rebuild to resize the team palette.");
        }

        for (int row = 0; row < teamCount; row++)
        {
            TeamProfile profile = row < teams.Count ? teams[row] : null;
            BuildLutPixels(RowGradient(profile, fallbackGradient), LutWidth, scratchPixels, row * LutWidth);
        }

        if (!PixelsDiffer(uploadedPixels, scratchPixels))
        {
            return;
        }

        Array.Copy(scratchPixels, uploadedPixels, uploadedPixels.Length);
        teamLut.SetPixels(uploadedPixels);
        teamLut.Apply(false, false);
        LutRefreshCount++;
    }

    private static bool PixelsDiffer(Color[] stored, Color[] fresh)
    {
        for (int i = 0; i < stored.Length; i++)
        {
            Color left = stored[i];
            Color right = fresh[i];
            if (left.r != right.r || left.g != right.g || left.b != right.b || left.a != right.a)
            {
                return true;
            }
        }

        return false;
    }
#endif

    private static void DestroyObject<T>(ref T obj) where T : UnityEngine.Object
    {
        if (obj == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            UnityEngine.Object.Destroy(obj);
        }
        else
        {
            UnityEngine.Object.DestroyImmediate(obj);
        }

        obj = null;
    }
}
