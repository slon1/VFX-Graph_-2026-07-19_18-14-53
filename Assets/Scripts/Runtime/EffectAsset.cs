using System.Collections.Generic;
using UnityEngine;

/// <summary>Dormant insurance (ADR-031). SetupBinders always uses Primitive and ignores this.</summary>
public enum ParticleRenderMode
{
    Vfx = 0,
    Primitive = 1,
}

public enum ParticleColorSource
{
    Value = 0,
    Direction = 1,
}

public enum ParticleBlendMode
{
    Alpha = 0,
    Additive = 1,
    Mix = 2,
}

public enum ParticleMixResolution
{
    Half = 0,
    Full = 1,
}

public enum TrailMode
{
    Soft = 0,
    Stroke = 1,
}

/// <summary>
/// One effect = one asset: data source config + field declarations + ordered pass list.
/// Field resources are declaration-owned (policy C): runtime never auto-creates them.
/// </summary>
[CreateAssetMenu(fileName = "NewEffect", menuName = "M3D/Effect Asset")]
public sealed class EffectAsset : ScriptableObject
{
    [SerializeField] private DataSourceKind sourceKind = DataSourceKind.Cube;
    [SerializeField] private CubeSource cubeSource = new CubeSource();
    [SerializeField] private MeshSource meshSource = new MeshSource();
    [SerializeField] private BitmapSource bitmapSource = new BitmapSource();
    [SerializeField] private NoneSource noneSource = new NoneSource();
    [SerializeField] private SwarmSource swarmSource = new SwarmSource();
    [SerializeField, Min(0f)] private float simulationSpeed = 1f;
    [SerializeField] private List<FieldDescriptor> fields = new List<FieldDescriptor>();
    [SerializeReference] private List<SimPass> passes = new List<SimPass>();
    [SerializeField] private List<DebugFieldQuadSlot> debugFieldQuads = new List<DebugFieldQuadSlot>();
    [SerializeField] private List<TeamProfile> teams = new List<TeamProfile>();
    [SerializeField] private List<SwarmPoint> swarmPoints = new List<SwarmPoint>();
    [SerializeField] private ParticleRenderMode particleRenderMode = ParticleRenderMode.Vfx;
    [SerializeField, Min(0f)] private float particleSize = 0.05f;
    [SerializeField] private Color particleColor = Color.white;
    [SerializeField] private Gradient particleGradient;
    [SerializeField, Min(0f)] private float particleValueScale = 1f;
    [SerializeField] private ParticleColorSource particleColorSource = ParticleColorSource.Direction;
    [SerializeField] private Vector3 particleColorAxis = new Vector3(0f, 0f, 1f);
    [SerializeField] private ParticleBlendMode particleBlendMode = ParticleBlendMode.Alpha;
    [SerializeField, Range(0f, 1f)] private float particleSoftness;
    [SerializeField, Min(0f)] private float particleMinPixelSize;
    [SerializeField] private float mixGain = 2f;
    [SerializeField] private ParticleMixResolution mixResolution = ParticleMixResolution.Half;
    [SerializeField] private bool trailEnabled;
    [SerializeField] private float trailLifetime = 1.5f;
    [SerializeField] private float trailIntensity = 0.6f;
    [SerializeField] private float trailSizeScale = 1f;
    [SerializeField] private float trailTexelSize = 0.25f;
    [SerializeField] private int trailSampleStride = 1;
    [SerializeField] private float trailPlaneY;
    [SerializeField] private TrailMode trailMode;
    [SerializeField] private float strokeWidth = 0.25f;
    [SerializeField] private float strokeEdge = 1f;
    [SerializeField] private float strokeMaxLength = 4f;
    [SerializeField] private ParticleTrailSettings trailSettings;
    [SerializeField] private bool skipDeadTeam;

    // Legacy flags — migrated into debugFieldQuads via OnValidate, then cleared.
    [SerializeField, HideInInspector] private bool showVelocityFieldQuad;
    [SerializeField, HideInInspector] private bool showDensityFieldQuad;

    public float SimulationSpeed => simulationSpeed;
    public IReadOnlyList<FieldDescriptor> Fields => fields;
    public IReadOnlyList<SimPass> Passes => passes;
    public IReadOnlyList<DebugFieldQuadSlot> DebugFieldQuads => debugFieldQuads;

    public IReadOnlyList<TeamProfile> Teams
    {
        get
        {
            if (teams == null)
            {
                teams = new List<TeamProfile>();
            }

            return teams;
        }
    }

    public void SetTeams(IReadOnlyList<TeamProfile> value)
    {
        teams = value == null
            ? new List<TeamProfile>()
            : new List<TeamProfile>(value);
    }

    public IReadOnlyList<SwarmPoint> SwarmPoints
    {
        get
        {
            if (swarmPoints == null)
            {
                swarmPoints = new List<SwarmPoint>();
            }

            return swarmPoints;
        }
    }

    public void SetSwarmPoints(IReadOnlyList<SwarmPoint> value)
    {
        swarmPoints = value == null
            ? new List<SwarmPoint>()
            : new List<SwarmPoint>(value);
    }
    public ParticleRenderMode ParticleRenderMode => particleRenderMode;
    public float ParticleSize => particleSize;
    public Color ParticleColor => particleColor;
    public Gradient ParticleGradient => particleGradient;
    public float ParticleValueScale => particleValueScale;
    public ParticleColorSource ParticleColorSource => particleColorSource;
    public Vector3 ParticleColorAxis => particleColorAxis;
    public ParticleBlendMode ParticleBlendMode => particleBlendMode;
    public float ParticleSoftness => particleSoftness;
    public float ParticleMinPixelSize => particleMinPixelSize;
    public float MixGain => mixGain;
    public ParticleMixResolution MixResolution => mixResolution;
    public bool TrailEnabled => trailEnabled;
    public float TrailLifetime => trailLifetime;
    public float TrailIntensity => trailIntensity;
    public float TrailSizeScale => trailSizeScale;
    public float TrailTexelSize => trailTexelSize;
    public int TrailSampleStride => trailSampleStride;
    public float TrailPlaneY => trailPlaneY;
    public TrailMode TrailMode => trailMode;
    public float StrokeWidth => strokeWidth;
    public float StrokeEdge => strokeEdge;
    public float StrokeMaxLength => strokeMaxLength;
    public ParticleTrailSettings TrailSettings => trailSettings;
    public bool SkipDeadTeam => skipDeadTeam;

    public void SetSkipDeadTeam(bool value)
    {
        skipDeadTeam = value;
    }

    public TrailParams ResolveTrail()
    {
        if (trailSettings != null)
        {
            return TrailParams.FromSettings(trailSettings);
        }

        return TrailParams.FromEffect(this);
    }

    public void SetTrailSettings(ParticleTrailSettings settings)
    {
        trailSettings = settings;
    }

    public void SetParticleBlend(
        ParticleBlendMode mode,
        float softness,
        float minPixelSize,
        float mixGain = 2f,
        ParticleMixResolution resolution = ParticleMixResolution.Half)
    {
        particleBlendMode = mode;
        particleSoftness = Mathf.Clamp01(softness);
        particleMinPixelSize = Mathf.Max(0f, minPixelSize);
        this.mixGain = mixGain;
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
        trailEnabled = enabled;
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
    }

    public System.Collections.Generic.IReadOnlyList<string> ValidateParticleFields()
    {
        var errors = new System.Collections.Generic.List<string>();
        if (mixGain <= 0f)
        {
            errors.Add("mixGain must be greater than 0.");
        }

        if (trailSettings != null)
        {
            IReadOnlyList<string> settingsErrors = trailSettings.Validate();
            for (int i = 0; i < settingsErrors.Count; i++)
            {
                errors.Add("trailSettings: " + settingsErrors[i]);
            }

            return errors;
        }

        IReadOnlyList<string> trailErrors = TrailParams.FromEffect(this).Validate();
        for (int i = 0; i < trailErrors.Count; i++)
        {
            errors.Add(trailErrors[i]);
        }

        return errors;
    }

    public IDataSource ResolveSource()
    {
        switch (sourceKind)
        {
            case DataSourceKind.Cube:
                return cubeSource;
            case DataSourceKind.Mesh:
                return meshSource;
            case DataSourceKind.Bitmap:
                return bitmapSource;
            case DataSourceKind.None:
                return noneSource;
            case DataSourceKind.Swarm:
                if (swarmSource == null)
                {
                    swarmSource = new SwarmSource();
                }

                return swarmSource;
            default:
                throw new System.ArgumentOutOfRangeException(
                    nameof(sourceKind), sourceKind, "Unknown data source kind.");
        }
    }

    /// <summary>Editor seeding — used by M3DDemoTools before AssetDatabase.CreateAsset.</summary>
    public void EditorConfigure(
        DataSourceKind kind,
        float speed,
        SimPass[] passList,
        FieldDescriptor[] fieldList = null,
        DebugFieldQuadSlot[] debugQuads = null)
    {
        sourceKind = kind;
        simulationSpeed = speed;
        passes = new List<SimPass>(passList);
        fields = fieldList != null
            ? new List<FieldDescriptor>(fieldList)
            : new List<FieldDescriptor>();
        debugFieldQuads = debugQuads != null
            ? new List<DebugFieldQuadSlot>(debugQuads)
            : new List<DebugFieldQuadSlot>();
        showVelocityFieldQuad = false;
        showDensityFieldQuad = false;
    }

#if UNITY_EDITOR
    /// <summary>Inspector entry-point so migration runs even if OnValidate did not fire yet.</summary>
    /// <returns>True if legacy flags were converted into slots.</returns>
    public bool EditorEnsureDebugQuadMigration()
    {
        return MigrateLegacyDebugQuads();
    }

    private void OnValidate()
    {
        MigrateLegacyDebugQuads();
    }

    /// <summary>
    /// One-shot: ShowVelocity/ShowDensity bools → debugFieldQuads entries, then clear flags.
    /// </summary>
    private bool MigrateLegacyDebugQuads()
    {
        if (!showVelocityFieldQuad && !showDensityFieldQuad)
        {
            return false;
        }

        if (debugFieldQuads == null)
        {
            debugFieldQuads = new List<DebugFieldQuadSlot>();
        }

        if (showVelocityFieldQuad)
        {
            string velocityName = ResolveLegacyVelocityFieldName();
            if (!string.IsNullOrEmpty(velocityName) && !HasDebugSlot(velocityName))
            {
                debugFieldQuads.Add(DebugFieldQuadSlot.Velocity(velocityName));
            }

            showVelocityFieldQuad = false;
        }

        if (showDensityFieldQuad)
        {
            string densityName = ResolveLegacyDensityFieldName();
            if (!string.IsNullOrEmpty(densityName) && !HasDebugSlot(densityName))
            {
                debugFieldQuads.Add(DebugFieldQuadSlot.Density(densityName));
            }

            showDensityFieldQuad = false;
        }

        return true;
    }

    private bool HasDebugSlot(string fieldName)
    {
        for (int i = 0; i < debugFieldQuads.Count; i++)
        {
            if (string.Equals(debugFieldQuads[i].fieldName, fieldName, System.StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private string ResolveLegacyVelocityFieldName()
    {
        if (FindFieldName("velocity") != null)
        {
            return "velocity";
        }

        if (FindFieldName("agentVelocity") != null)
        {
            return "agentVelocity";
        }

        for (int i = 0; i < fields.Count; i++)
        {
            if (fields[i] != null && fields[i].Semantic == FieldSemantic.Velocity)
            {
                return fields[i].Name;
            }
        }

        return "velocity";
    }

    private string ResolveLegacyDensityFieldName()
    {
        if (FindFieldName("density") != null)
        {
            return "density";
        }

        for (int i = 0; i < fields.Count; i++)
        {
            if (fields[i] != null && fields[i].Semantic == FieldSemantic.Scalar)
            {
                return fields[i].Name;
            }
        }

        return "density";
    }

    private string FindFieldName(string name)
    {
        for (int i = 0; i < fields.Count; i++)
        {
            if (fields[i] != null && string.Equals(fields[i].Name, name, System.StringComparison.Ordinal))
            {
                return name;
            }
        }

        return null;
    }

    /// <summary>
    /// Appends default FieldDescriptors for any FieldReads/FieldWrites names
    /// not already declared. Does not overwrite existing entries.
    /// </summary>
    public int MaterializeMissingFields()
    {
        HashSet<string> existing = new HashSet<string>(System.StringComparer.Ordinal);
        for (int i = 0; i < fields.Count; i++)
        {
            if (fields[i] != null && !string.IsNullOrEmpty(fields[i].Name))
            {
                existing.Add(fields[i].Name);
            }
        }

        int added = 0;
        for (int p = 0; p < passes.Count; p++)
        {
            SimPass pass = passes[p];
            if (pass == null)
            {
                continue;
            }

            added += MaterializeFromRequests(pass.FieldReads, existing);
            added += MaterializeFromRequests(pass.FieldWrites, existing);
        }

        return added;
    }

    private int MaterializeFromRequests(IReadOnlyList<FieldRequest> requests, HashSet<string> existing)
    {
        int added = 0;
        for (int i = 0; i < requests.Count; i++)
        {
            FieldRequest request = requests[i];
            if (string.IsNullOrEmpty(request.FieldName) || existing.Contains(request.FieldName))
            {
                continue;
            }

            fields.Add(FieldDescriptor.CreateDefault(request.FieldName, request.RequiredSemantic));
            existing.Add(request.FieldName);
            added++;
        }

        return added;
    }
#endif
}
