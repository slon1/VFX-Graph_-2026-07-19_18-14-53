using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.VFX;

/// <summary>
/// Deterministic setup helpers: create demo EffectAssets and wire the open scene.
/// </summary>
public static class M3DDemoTools
{
    private const string EffectsFolder = "Assets/Effects";
    private const string TwistedCubePath = EffectsFolder + "/TwistedCube.asset";
    private const string GalaxySwirlPath = EffectsFolder + "/GalaxySwirl.asset";
    private const string ReactiveDustPath = EffectsFolder + "/ReactiveDust.asset";
    private const string HybridTouchFieldPath = EffectsFolder + "/HybridTouchField.asset";
    private const string AgentFieldEchoPath = EffectsFolder + "/AgentFieldEcho.asset";
    private const string GrayScottBoidsPath = EffectsFolder + "/Gray-Scott-Boids.asset";
    private const string Fluid2DPath = EffectsFolder + "/Fluid2D.asset";
    private const string Fluid2DHarrisOrderPath = EffectsFolder + "/Fluid2D_HarrisOrder.asset";
    private const string Fluid2DVorticityPath = EffectsFolder + "/Fluid2D_Vorticity.asset";
    private const string Fluid2DMacCormackDyePath = EffectsFolder + "/Fluid2D_MacCormackDye.asset";
    private const string Fluid2DHighResDyePath = EffectsFolder + "/Fluid2D_HighResDye.asset";
    private const string Fluid2DDyeInjectPath = EffectsFolder + "/Fluid2D_DyeInject.asset";
    private const string Fluid2DDyeInjectVcPath = EffectsFolder + "/Fluid2D_DyeInjectVC.asset";
    private const string PhysarumPath = EffectsFolder + "/Physarum.asset";
    private const string PhysarumFluidPath = EffectsFolder + "/Physarum_Fluid.asset";
    private const string HashProbe30kPath = EffectsFolder + "/HashProbe_30k.asset";
    private const string HashProbe100kPath = EffectsFolder + "/HashProbe_100k.asset";
    private const string HashProbe30kScene = "Assets/Scenes/HashProbe_30k.unity";
    private const string HashProbe100kScene = "Assets/Scenes/HashProbe_100k.unity";
    private const string BoidsHashPath = EffectsFolder + "/Boids_hash.asset";
    private const string BoidsHashScene = "Assets/Scenes/Boids_Hash.unity";
    private const string BoidsHashClassicPath = EffectsFolder + "/Boids_hash_classic.asset";
    private const string BoidsHashClassicScene = "Assets/Scenes/Boids_HashClassic.unity";
    private const string BoidsHashClassicPointsPath = EffectsFolder + "/Boids_hash_classic_points.asset";
    private const string BoidsHashClassicPointsScene = "Assets/Scenes/Boids_HashClassicPoints.unity";
    private const string BoidsHashClassicVelPath = EffectsFolder + "/Boids_hash_classic_vel.asset";
    private const string BoidsHashClassicVelScene = "Assets/Scenes/Boids_HashClassicVel.unity";
    private const string BoidsHashTwoTeamsPath = EffectsFolder + "/Boids_hash_2teams.asset";
    private const string BoidsHashTwoTeamsScene = "Assets/Scenes/Boids_Hash_2Teams.unity";
    private const string BoidsHashP400cPath = EffectsFolder + "/Boids_hash_P400c.asset";
    private const string BoidsHashP400cScene = "Assets/Scenes/Boids_Hash_P400c.unity";
    private const float P400cSimulationSpeed = 1f;
    private const float P400cParticleSize = 0.5f;
    private const float P400cParticleValueScale = 1f;
    private const float P400cCameraSize = 112f;
    private static readonly Vector3 P400cExtents = new Vector3(112f, 0f, 112f);
    private static readonly Vector3 P400cCameraPosition = new Vector3(0f, 40f, 0f);
    private const string CurlNoise2DPath = EffectsFolder + "/CurlNoise2D.asset";
    private const string CurlNoise2DScene = "Assets/Scenes/CurlNoise2D.unity";

    private static readonly string[] PassLibraryPaths =
    {
        "Assets/Shaders/GPU/Passes/ShapePasses.compute",
        "Assets/Shaders/GPU/Passes/ForcePasses.compute",
        "Assets/Shaders/GPU/Passes/DynamicsPasses.compute",
        "Assets/Shaders/GPU/Passes/FieldPasses.compute",
        "Assets/Shaders/GPU/Passes/P2GPasses.compute",
        "Assets/Shaders/GPU/Passes/GradientPasses.compute",
        "Assets/Shaders/GPU/Passes/DensityPasses.compute",
        "Assets/Shaders/GPU/Passes/DiffusePasses.compute",
        "Assets/Shaders/GPU/Passes/DecayPasses.compute",
        "Assets/Shaders/GPU/Passes/MultiFieldTestPasses.compute",
        "Assets/Shaders/GPU/Passes/GrayScottPasses.compute",
        "Assets/Shaders/GPU/Passes/FluidPasses.compute",
        "Assets/Shaders/GPU/Passes/TouchGrayScottPasses.compute",
        "Assets/Shaders/GPU/Passes/AgentFieldFeedbackPasses.compute",
        "Assets/Shaders/GPU/Passes/PhysarumPasses.compute",
        "Assets/Shaders/GPU/Passes/SpatialHashPasses.compute",
        "Assets/Shaders/GPU/Passes/HashDebugPasses.compute",
        "Assets/Shaders/GPU/Passes/BoidsPasses.compute",
        "Assets/Shaders/GPU/Passes/FieldNeighborPasses.compute",
        "Assets/Shaders/GPU/Passes/FieldDensityPressure.compute",
        "Assets/Shaders/GPU/Passes/StrokeFieldPasses.compute",
        "Assets/Shaders/GPU/Passes/PoolZonePasses.compute",
    };

    [MenuItem("Tools/M3D/Create Demo Effects")]
    public static void CreateDemoEffects()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        CreateEffect(TwistedCubePath, cubeResolution: 100, simulationSpeed: 1f,
            fields: null,
            debugQuads: null,
            new CopyRestPass(),
            new TwistPass { Strength = 1f });

        CreateEffect(GalaxySwirlPath, cubeResolution: 100, simulationSpeed: 1f,
            fields: null,
            debugQuads: null,
            new VortexPass { Strength = 8f, Radius = 4f, Axis = Vector3.up },
            new CurlNoisePass { Frequency = 0.6f, Amplitude = 1.5f },
            new DragPass { Drag = 0.8f },
            new TouchForcePass { DragStrength = 3f, PushStrength = 0f },
            new IntegratePass(),
            new BoxBoundsPass { Extents = new Vector3(4f, 4f, 4f), Behaviour = BoundsBehaviour.Wrap });

        CreateEffect(ReactiveDustPath, cubeResolution: 100, simulationSpeed: 1f,
            fields: null,
            debugQuads: null,
            new SpringToRestPass { Stiffness = 12f, Damping = 3f },
            new TurbulencePass { Amplitude = 0.6f, Frequency = 1.2f, Octaves = 3 },
            new TouchForcePass { DragStrength = 0f, PushStrength = 25f },
            new DragPass { Drag = 2f },
            new IntegratePass());

        // M2a hybrid DoD: Touch → velocity field → particles → render.
        FieldDescriptor velocityField = FieldDescriptor.CreateDefault("velocity", FieldSemantic.Velocity);
        CreateEffect(HybridTouchFieldPath, cubeResolution: 64, simulationSpeed: 1f,
            fields: new[] { velocityField },
            debugQuads: new[] { DebugFieldQuadSlot.Velocity() },
            new TouchInjectVelocityFieldPass(),
            new DecayFieldPass { DecayRate = 1.5f },
            new SampleVelocityFieldPass { Strength = 1f },
            new DragPass { Drag = 0.5f },
            new IntegratePass(),
            new BoxBoundsPass
            {
                Extents = new Vector3(5f, 0.5f, 5f),
                Behaviour = BoundsBehaviour.Bounce,
                Bounce = 0.2f,
            });

        // M2b.1 P2G round-trip: particles → agentVelocity field (accumulate-onto-decaying).
        // No ClearFieldPass: field remembers recent motion via Decay. Replace semantics =
        // ClearFieldPass → ClearFieldAccum → Scatter → Normalize (same passes, different order).
        FieldDescriptor agentVelocity = FieldDescriptor.CreateDefault("agentVelocity", FieldSemantic.Velocity);
        CreateEffect(AgentFieldEchoPath, cubeResolution: 64, simulationSpeed: 1f,
            fields: new[] { agentVelocity },
            debugQuads: new[] { DebugFieldQuadSlot.Velocity("agentVelocity") },
            new CopyRestPass(),
            new CurlNoisePass { Frequency = 0.5f, Amplitude = 1.2f },
            new DragPass { Drag = 0.8f },
            new SpeedLimitPass { MaxSpeed = 16f },
            new IntegratePass(),
            new BoxBoundsPass
            {
                Extents = new Vector3(5f, 0.5f, 5f),
                Behaviour = BoundsBehaviour.Wrap,
            },
            new ClearFieldAccumPass(),
            new ScatterVelocityToFieldPass(),
            new NormalizeVelocityAccumPass(),
            new DecayFieldPass { FieldName = "agentVelocity", DecayRate = 1.5f });

        AssetDatabase.SaveAssets();
        Debug.Log(
            "M3D: created demo effects: TwistedCube, GalaxySwirl, ReactiveDust, HybridTouchField, AgentFieldEcho.");
    }

    [MenuItem("Tools/M3D/Create Gray-Scott-Boids Effect")]
    public static void CreateGrayScottBoidsEffect()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        Vector2 planeSize = new Vector2(50f, 50f);
        Vector2Int res128 = new Vector2Int(128, 128);
        Vector2Int res32 = new Vector2Int(32, 32);

        FieldDescriptor flockVel = FieldDescriptor.CreateDefault("flockVel", FieldSemantic.Velocity);
        FieldDescriptor cohesionDensity = FieldDescriptor.CreateDefault("cohesionDensity", FieldSemantic.Scalar);
        FieldDescriptor separationDensity = FieldDescriptor.CreateDefault("separationDensity", FieldSemantic.Scalar);
        FieldDescriptor agentPresence = FieldDescriptor.CreateDefault("agentPresence", FieldSemantic.Scalar);
        FieldDescriptor fieldU = FieldDescriptor.CreateDefault("U", FieldSemantic.Scalar);
        FieldDescriptor fieldV = FieldDescriptor.CreateDefault("V", FieldSemantic.Scalar);

        ClearFieldPass clearPresence = new ClearFieldPass();
        ClearFieldAccumPass clearPresenceAccum = new ClearFieldAccumPass();
        ScatterDensityToFieldPass scatterPresence = new ScatterDensityToFieldPass();
        NormalizeDensityAccumPass normalizePresence = new NormalizeDensityAccumPass();
        SetPrivate(clearPresence, "fieldName", "agentPresence");
        SetPrivate(clearPresence, "requiredSemantic", FieldSemantic.Scalar);
        SetPrivate(clearPresence, "channels", 1);
        SetPrivate(clearPresenceAccum, "fieldName", "agentPresence");
        SetPrivate(clearPresenceAccum, "channels", 1);
        SetPrivate(scatterPresence, "targetFieldName", "agentPresence");
        SetPrivate(normalizePresence, "fieldName", "agentPresence");

        ClearFieldAccumPass clearFlockAccum = new ClearFieldAccumPass();
        ScatterVelocityToFieldPass scatterFlock = new ScatterVelocityToFieldPass();
        NormalizeVelocityAccumPass normalizeFlock = new NormalizeVelocityAccumPass();
        SetPrivate(clearFlockAccum, "fieldName", "flockVel");
        SetPrivate(clearFlockAccum, "channels", 2);
        SetPrivate(scatterFlock, "targetFieldName", "flockVel");
        SetPrivate(normalizeFlock, "fieldName", "flockVel");

        ClearFieldAccumPass clearCohesionAccum = new ClearFieldAccumPass();
        ScatterDensityToFieldPass scatterCohesion = new ScatterDensityToFieldPass();
        NormalizeDensityAccumPass normalizeCohesion = new NormalizeDensityAccumPass();
        SetPrivate(clearCohesionAccum, "fieldName", "cohesionDensity");
        SetPrivate(clearCohesionAccum, "channels", 1);
        SetPrivate(scatterCohesion, "targetFieldName", "cohesionDensity");
        SetPrivate(normalizeCohesion, "fieldName", "cohesionDensity");

        ClearFieldAccumPass clearSepAccum = new ClearFieldAccumPass();
        ScatterDensityToFieldPass scatterSep = new ScatterDensityToFieldPass();
        NormalizeDensityAccumPass normalizeSep = new NormalizeDensityAccumPass();
        SetPrivate(clearSepAccum, "fieldName", "separationDensity");
        SetPrivate(clearSepAccum, "channels", 1);
        SetPrivate(scatterSep, "targetFieldName", "separationDensity");
        SetPrivate(normalizeSep, "fieldName", "separationDensity");

        SteerToVelocityFieldPass sampleFlock = new SteerToVelocityFieldPass { Strength = 1f };
        SampleGradientFieldPass sampleCohesion = new SampleGradientFieldPass { Strength = 1f };
        SampleGradientFieldPass sampleSeparation = new SampleGradientFieldPass { Strength = -0.9f };
        sampleFlock.VelocityFieldName = "flockVel";
        SetPrivate(sampleCohesion, "fieldName", "cohesionDensity");
        SetPrivate(sampleSeparation, "fieldName", "separationDensity");

        CreateEffect(
            GrayScottBoidsPath,
            cubeResolution: 25,
            simulationSpeed: 50f,
            fields: new[]
            {
                flockVel, cohesionDensity, separationDensity, agentPresence, fieldU, fieldV,
            },
            debugQuads: new[]
            {
                DebugFieldQuadSlot.Density("U"),
                DebugFieldQuadSlot.Density("V"),
                DebugFieldQuadSlot.Density("agentPresence"),
            },
            new CurlNoisePass { Frequency = 0.8f, Amplitude = 0.04f, Speed = 0.3f },
            new DragPass { Drag = 1.75f },
            new SpeedLimitPass { MaxSpeed = 4f },
            new IntegratePass(),
            new BoxBoundsPass
            {
                Extents = new Vector3(50f, 50f, 50f),
                Behaviour = BoundsBehaviour.Bounce,
                Bounce = 0.6f,
            },
            clearFlockAccum,
            scatterFlock,
            normalizeFlock,
            new DecayFieldPass { FieldName = "flockVel", DecayRate = 2f },
            new DiffuseVelocityFieldPass { FieldName = "flockVel", DiffusionRate = 0.15f },
            new DiffuseVelocityFieldPass { FieldName = "flockVel", DiffusionRate = 0.15f },
            new DiffuseVelocityFieldPass { FieldName = "flockVel", DiffusionRate = 0.15f },
            new DiffuseVelocityFieldPass { FieldName = "flockVel", DiffusionRate = 0.15f },
            new DiffuseVelocityFieldPass { FieldName = "flockVel", DiffusionRate = 0.15f },
            new DiffuseVelocityFieldPass { FieldName = "flockVel", DiffusionRate = 0.15f },
            clearCohesionAccum,
            scatterCohesion,
            normalizeCohesion,
            new DecayFieldScalarPass { FieldName = "cohesionDensity", DecayRate = 2f },
            new DiffuseFieldPass { FieldName = "cohesionDensity", DiffusionRate = 0.18f },
            new DiffuseFieldPass { FieldName = "cohesionDensity", DiffusionRate = 0.18f },
            new DiffuseFieldPass { FieldName = "cohesionDensity", DiffusionRate = 0.18f },
            new DiffuseFieldPass { FieldName = "cohesionDensity", DiffusionRate = 0.18f },
            new DiffuseFieldPass { FieldName = "cohesionDensity", DiffusionRate = 0.18f },
            new DiffuseFieldPass { FieldName = "cohesionDensity", DiffusionRate = 0.18f },
            clearSepAccum,
            scatterSep,
            normalizeSep,
            new DecayFieldScalarPass { FieldName = "separationDensity", DecayRate = 2f },
            sampleFlock,
            sampleCohesion,
            sampleSeparation,
            clearPresence,
            clearPresenceAccum,
            scatterPresence,
            normalizePresence,
            new SeedScalarDiskPass
            {
                FieldName = "V",
                CenterUV = new Vector2(0.5f, 0.5f),
                RadiusUV = 0.06f,
                Value = 1f,
            },
            new GrayScottPass(),
            new GrayScottPass(),
            new AgentBoostFieldPass(),
            new AgentErodeFieldPass(),
            new TouchInjectGrayScottPass());

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(GrayScottBoidsPath);
        SerializedObject so = new SerializedObject(asset);
        SerializedProperty fieldsProp = so.FindProperty("fields");
        for (int i = 0; i < fieldsProp.arraySize; i++)
        {
            SerializedProperty f = fieldsProp.GetArrayElementAtIndex(i);
            string name = f.FindPropertyRelative("id.name").stringValue;
            SerializedProperty res = f.FindPropertyRelative("resolution");
            SerializedProperty size = f.FindPropertyRelative("size");
            SerializedProperty clear = f.FindPropertyRelative("clearValue");
            size.vector2Value = planeSize;
            f.FindPropertyRelative("origin").vector3Value = Vector3.zero;
            f.FindPropertyRelative("axisU").vector3Value = Vector3.right;
            f.FindPropertyRelative("axisV").vector3Value = Vector3.forward;

            if (name == "cohesionDensity")
            {
                res.vector2IntValue = res32;
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R16_SFloat;
            }
            else if (name == "flockVel")
            {
                res.vector2IntValue = new Vector2Int(64, 64);
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R16G16_SFloat;
            }
            else
            {
                res.vector2IntValue = res128;
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R16_SFloat;
            }

            if (name == "U")
            {
                clear.colorValue = Color.white;
            }
            else
            {
                clear.colorValue = Color.clear;
            }
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        Debug.Log("M3D: created Gray-Scott-Boids (boids + agentPresence → GS feedback).");
    }

    /// <summary>
    /// One-way agents → Gray-Scott: particles move (curl/drag) and paint U/V via presence.
    /// No flock fields, no SampleVelocity/Gradient (field does not steer particles).
    /// </summary>
    [MenuItem("Tools/M3D/Create Gray-Scott-Agents Effect")]
    public static void CreateGrayScottAgentsEffect()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        const string path = EffectsFolder + "/Gray-Scott-Agents.asset";
        Vector2 planeSize = new Vector2(50f, 50f);
        Vector2Int res128 = new Vector2Int(128, 128);

        FieldDescriptor agentPresence = FieldDescriptor.CreateDefault("agentPresence", FieldSemantic.Scalar);
        FieldDescriptor fieldU = FieldDescriptor.CreateDefault("U", FieldSemantic.Scalar);
        FieldDescriptor fieldV = FieldDescriptor.CreateDefault("V", FieldSemantic.Scalar);

        ClearFieldPass clearPresence = new ClearFieldPass();
        ClearFieldAccumPass clearPresenceAccum = new ClearFieldAccumPass();
        ScatterDensityToFieldPass scatterPresence = new ScatterDensityToFieldPass();
        NormalizeDensityAccumPass normalizePresence = new NormalizeDensityAccumPass();
        SetPrivate(clearPresence, "fieldName", "agentPresence");
        SetPrivate(clearPresence, "requiredSemantic", FieldSemantic.Scalar);
        SetPrivate(clearPresence, "channels", 1);
        SetPrivate(clearPresenceAccum, "fieldName", "agentPresence");
        SetPrivate(clearPresenceAccum, "channels", 1);
        SetPrivate(scatterPresence, "targetFieldName", "agentPresence");
        SetPrivate(normalizePresence, "fieldName", "agentPresence");

        CreateEffect(
            path,
            cubeResolution: 25,
            simulationSpeed: 20f,
            fields: new[] { agentPresence, fieldU, fieldV },
            debugQuads: new[]
            {
                DebugFieldQuadSlot.Density("U"),
                DebugFieldQuadSlot.Density("V"),
                DebugFieldQuadSlot.Density("agentPresence"),
            },
            new CurlNoisePass { Frequency = 0.8f, Amplitude = 0.04f, Speed = 0.3f },
            new DragPass { Drag = 1.75f },
            new SpeedLimitPass { MaxSpeed = 4f },
            new IntegratePass(),
            new BoxBoundsPass
            {
                Extents = new Vector3(50f, 50f, 50f),
                Behaviour = BoundsBehaviour.Bounce,
                Bounce = 0.6f,
            },
            clearPresence,
            clearPresenceAccum,
            scatterPresence,
            normalizePresence,
            new SeedScalarDiskPass
            {
                FieldName = "V",
                CenterUV = new Vector2(0.5f, 0.5f),
                RadiusUV = 0.06f,
                Value = 1f,
            },
            new GrayScottPass(),
            new GrayScottPass(),
            new AgentBoostFieldPass(),
            new AgentErodeFieldPass(),
            new TouchInjectGrayScottPass());

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        SerializedObject so = new SerializedObject(asset);
        SerializedProperty fieldsProp = so.FindProperty("fields");
        for (int i = 0; i < fieldsProp.arraySize; i++)
        {
            SerializedProperty f = fieldsProp.GetArrayElementAtIndex(i);
            string name = f.FindPropertyRelative("id.name").stringValue;
            f.FindPropertyRelative("resolution").vector2IntValue = res128;
            f.FindPropertyRelative("size").vector2Value = planeSize;
            f.FindPropertyRelative("origin").vector3Value = Vector3.zero;
            f.FindPropertyRelative("axisU").vector3Value = Vector3.right;
            f.FindPropertyRelative("axisV").vector3Value = Vector3.forward;
            f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R16_SFloat;
            f.FindPropertyRelative("clearValue").colorValue =
                name == "U" ? Color.white : Color.clear;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        Debug.Log("M3D: created Gray-Scott-Agents (one-way agents → GS, no field→particle feedback).");
    }

    private static void SetPrivate(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(
            fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null)
        {
            throw new System.InvalidOperationException(
                $"M3D: field '{fieldName}' not found on {target.GetType().Name}.");
        }

        field.SetValue(target, value);
    }

    [MenuItem("Tools/M3D/Setup Open Scene")]
    public static void SetupOpenScene()
    {
        VisualEffect vfx = Object.FindAnyObjectByType<VisualEffect>();
        if (vfx == null)
        {
            Debug.LogError("M3D: no VisualEffect found in the open scene.");
            return;
        }

        GameObject host = vfx.gameObject;
        int removed = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(host);
        if (removed > 0)
        {
            Debug.Log($"M3D: removed {removed} missing script(s) from '{host.name}'.");
        }

        SimulationWorld world = host.GetComponent<SimulationWorld>();
        if (world == null)
        {
            world = host.AddComponent<SimulationWorld>();
        }

        InputRouter router = host.GetComponent<InputRouter>();
        if (router == null)
        {
            router = host.AddComponent<InputRouter>();
        }

        EffectAsset defaultEffect = AssetDatabase.LoadAssetAtPath<EffectAsset>(TwistedCubePath);
        if (defaultEffect == null)
        {
            Debug.LogError("M3D: demo effects not found — run Tools/M3D/Create Demo Effects first.");
            return;
        }

        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = defaultEffect;
        worldSo.FindProperty("visualEffect").objectReferenceValue = vfx;
        worldSo.FindProperty("inputRouter").objectReferenceValue = router;

        SerializedProperty library = worldSo.FindProperty("passLibrary");
        library.arraySize = PassLibraryPaths.Length;
        for (int i = 0; i < PassLibraryPaths.Length; i++)
        {
            ComputeShader shader = AssetDatabase.LoadAssetAtPath<ComputeShader>(PassLibraryPaths[i]);
            if (shader == null)
            {
                Debug.LogError($"M3D: compute shader not found at '{PassLibraryPaths[i]}'.");
                return;
            }

            library.GetArrayElementAtIndex(i).objectReferenceValue = shader;
        }

        worldSo.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject routerSo = new SerializedObject(router);
        routerSo.FindProperty("targetCamera").objectReferenceValue = Camera.main;
        routerSo.FindProperty("planeMode").enumValueIndex = (int)InteractionPlaneMode.GroundXZ;
        routerSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(host.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log($"M3D: scene wired — '{host.name}' now runs '{defaultEffect.name}'.");
    }

    [MenuItem("Tools/M3D/Assign HybridTouchField To Scene")]
    public static void AssignHybridToScene()
    {
        SimulationWorld world = Object.FindAnyObjectByType<SimulationWorld>();
        EffectAsset hybrid = AssetDatabase.LoadAssetAtPath<EffectAsset>(HybridTouchFieldPath);
        if (world == null || hybrid == null)
        {
            Debug.LogError("M3D: SimulationWorld or HybridTouchField.asset missing.");
            return;
        }

        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = hybrid;
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        InputRouter router = world.GetComponent<InputRouter>();
        if (router != null)
        {
            SerializedObject routerSo = new SerializedObject(router);
            routerSo.FindProperty("planeMode").enumValueIndex = (int)InteractionPlaneMode.GroundXZ;
            routerSo.ApplyModifiedPropertiesWithoutUndo();
        }

        // Ensure FieldPasses.compute is in the library.
        SerializedProperty library = worldSo.FindProperty("passLibrary");
        EnsurePassLibrary(library);
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("M3D: scene assigned HybridTouchField (GroundXZ).");
    }

    [MenuItem("Tools/M3D/Assign AgentFieldEcho To Scene")]
    public static void AssignAgentFieldEchoToScene()
    {
        SimulationWorld world = Object.FindAnyObjectByType<SimulationWorld>();
        EffectAsset echo = AssetDatabase.LoadAssetAtPath<EffectAsset>(AgentFieldEchoPath);
        if (world == null || echo == null)
        {
            Debug.LogError("M3D: SimulationWorld or AgentFieldEcho.asset missing — run Create Demo Effects.");
            return;
        }

        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = echo;
        SerializedProperty library = worldSo.FindProperty("passLibrary");
        EnsurePassLibrary(library);
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        InputRouter router = world.GetComponent<InputRouter>();
        if (router != null)
        {
            SerializedObject routerSo = new SerializedObject(router);
            routerSo.FindProperty("planeMode").enumValueIndex = (int)InteractionPlaneMode.GroundXZ;
            routerSo.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("M3D: scene assigned AgentFieldEcho (P2G accumulate-onto-decaying).");
    }

    [MenuItem("Tools/M3D/Create Fluid2D Effect")]
    public static void CreateFluid2DEffect()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        Vector2Int res128 = new Vector2Int(128, 128);
        Vector2 planeSize = new Vector2(32f, 32f);

        FieldDescriptor velocity = FieldDescriptor.CreateDefault("velocity", FieldSemantic.Velocity);
        FieldDescriptor fluidD = FieldDescriptor.CreateDefault("fluidD", FieldSemantic.Scalar);
        FieldDescriptor fluidPhi = FieldDescriptor.CreateDefault("fluidPhi", FieldSemantic.Scalar);
        FieldDescriptor dye = FieldDescriptor.CreateDefault("dye", FieldSemantic.Scalar);

        DebugFieldQuadSlot velocityQuad = DebugFieldQuadSlot.Velocity();
        velocityQuad.colorScale = 0.125f;

        CreateEffect(
            Fluid2DPath,
            cubeResolution: 1,
            simulationSpeed: 1f,
            kind: DataSourceKind.None,
            fields: new[] { velocity, fluidD, fluidPhi, dye },
            debugQuads: new[] { velocityQuad, DebugFieldQuadSlot.Density("dye") },
            new TouchInjectVelocityFieldPass(),
            new SeedScalarDiskPass
            {
                FieldName = "dye",
                CenterUV = new Vector2(0.5f, 0.5f),
                RadiusUV = 0.08f,
                Value = 1f,
            },
            new DivergenceFieldPass(),
            new ZeroMeanScalarPass(),
            new JacobiPhiPass { Iterations = 40 },
            new SubtractPhiGradientPass(),
            new SolidWallVelocityPass(),
            new AdvectVelocityFieldPass
            {
                FieldName = "velocity",
                DissipationRate = 0f,
            },
            new SolidWallVelocityPass(),
            new AdvectScalarPass
            {
                ScalarField = "dye",
                VelocityField = "velocity",
                DissipationRate = 0f,
            });

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(Fluid2DPath);
        SerializedObject so = new SerializedObject(asset);
        SerializedProperty fieldsProp = so.FindProperty("fields");
        for (int i = 0; i < fieldsProp.arraySize; i++)
        {
            SerializedProperty f = fieldsProp.GetArrayElementAtIndex(i);
            string name = f.FindPropertyRelative("id.name").stringValue;
            f.FindPropertyRelative("resolution").vector2IntValue = res128;
            f.FindPropertyRelative("size").vector2Value = planeSize;
            f.FindPropertyRelative("origin").vector3Value = Vector3.zero;
            f.FindPropertyRelative("axisU").vector3Value = Vector3.right;
            f.FindPropertyRelative("axisV").vector3Value = Vector3.forward;
            f.FindPropertyRelative("clearValue").colorValue = Color.clear;
            if (name == "velocity")
            {
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R16G16_SFloat;
            }
            else if (name == "dye")
            {
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R16_SFloat;
            }
            else
            {
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R32_SFloat;
            }
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();

        System.Text.StringBuilder log = new System.Text.StringBuilder();
        log.Append("M3D: created Fluid2D. Passes:");
        for (int i = 0; i < asset.Passes.Count; i++)
        {
            log.Append(' ');
            log.Append(asset.Passes[i].GetType().Name);
            if (i < asset.Passes.Count - 1)
            {
                log.Append(',');
            }
        }

        log.Append(" Formats:");
        for (int i = 0; i < asset.Fields.Count; i++)
        {
            log.Append(' ');
            log.Append(asset.Fields[i].Name);
            log.Append('=');
            log.Append(asset.Fields[i].Format);
        }

        Debug.Log(log.ToString());
    }

    [MenuItem("Tools/M3D/Assign Fluid2D To Scene")]
    public static void AssignFluid2DToScene()
    {
        SimulationWorld world = Object.FindAnyObjectByType<SimulationWorld>();
        EffectAsset fluid = AssetDatabase.LoadAssetAtPath<EffectAsset>(Fluid2DPath);
        if (world == null || fluid == null)
        {
            Debug.LogError("M3D: SimulationWorld or Fluid2D.asset missing — run Tools/M3D/Create Fluid2D Effect.");
            return;
        }

        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = fluid;
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        InputRouter router = world.GetComponent<InputRouter>();
        if (router != null)
        {
            SerializedObject routerSo = new SerializedObject(router);
            routerSo.FindProperty("planeMode").enumValueIndex = (int)InteractionPlaneMode.GroundXZ;
            routerSo.ApplyModifiedPropertiesWithoutUndo();
        }

        SerializedProperty library = worldSo.FindProperty("passLibrary");
        EnsurePassLibrary(library);
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("M3D: scene assigned Fluid2D (GroundXZ). visualEffect left in place.");
    }

    [MenuItem("Tools/M3D/Create Fluid2D HarrisOrder Experiment")]
    public static void CreateFluid2DHarrisOrderExperiment()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        Vector2Int res128 = new Vector2Int(128, 128);
        Vector2 planeSize = new Vector2(32f, 32f);

        FieldDescriptor velocity = FieldDescriptor.CreateDefault("velocity", FieldSemantic.Velocity);
        FieldDescriptor fluidD = FieldDescriptor.CreateDefault("fluidD", FieldSemantic.Scalar);
        FieldDescriptor fluidPhi = FieldDescriptor.CreateDefault("fluidPhi", FieldSemantic.Scalar);
        FieldDescriptor dye = FieldDescriptor.CreateDefault("dye", FieldSemantic.Scalar);

        DebugFieldQuadSlot velocityQuad = DebugFieldQuadSlot.Velocity();
        velocityQuad.colorScale = 0.125f;

        CreateEffect(
            Fluid2DHarrisOrderPath,
            cubeResolution: 1,
            simulationSpeed: 1f,
            kind: DataSourceKind.None,
            fields: new[] { velocity, fluidD, fluidPhi, dye },
            debugQuads: new[] { velocityQuad, DebugFieldQuadSlot.Density("dye") },
            new TouchInjectVelocityFieldPass(),
            new SeedScalarDiskPass
            {
                FieldName = "dye",
                CenterUV = new Vector2(0.5f, 0.5f),
                RadiusUV = 0.08f,
                Value = 1f,
            },
            new AdvectVelocityFieldPass
            {
                FieldName = "velocity",
                DissipationRate = 0f,
            },
            new DivergenceFieldPass(),
            new ZeroMeanScalarPass(),
            new JacobiPhiPass { Iterations = 40 },
            new SubtractPhiGradientPass(),
            new SolidWallVelocityPass(),
            new AdvectScalarPass
            {
                ScalarField = "dye",
                VelocityField = "velocity",
                DissipationRate = 0f,
            });

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(Fluid2DHarrisOrderPath);
        SerializedObject so = new SerializedObject(asset);
        SerializedProperty fieldsProp = so.FindProperty("fields");
        for (int i = 0; i < fieldsProp.arraySize; i++)
        {
            SerializedProperty f = fieldsProp.GetArrayElementAtIndex(i);
            string name = f.FindPropertyRelative("id.name").stringValue;
            f.FindPropertyRelative("resolution").vector2IntValue = res128;
            f.FindPropertyRelative("size").vector2Value = planeSize;
            f.FindPropertyRelative("origin").vector3Value = Vector3.zero;
            f.FindPropertyRelative("axisU").vector3Value = Vector3.right;
            f.FindPropertyRelative("axisV").vector3Value = Vector3.forward;
            f.FindPropertyRelative("clearValue").colorValue = Color.clear;
            if (name == "velocity")
            {
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R16G16_SFloat;
            }
            else if (name == "dye")
            {
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R16_SFloat;
            }
            else
            {
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R32_SFloat;
            }
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();

        System.Text.StringBuilder log = new System.Text.StringBuilder();
        log.Append("M3D: created Fluid2D HarrisOrder. Passes:");
        for (int i = 0; i < asset.Passes.Count; i++)
        {
            log.Append(' ');
            log.Append(asset.Passes[i].GetType().Name);
            if (i < asset.Passes.Count - 1)
            {
                log.Append(',');
            }
        }

        log.Append(" Formats:");
        for (int i = 0; i < asset.Fields.Count; i++)
        {
            log.Append(' ');
            log.Append(asset.Fields[i].Name);
            log.Append('=');
            log.Append(asset.Fields[i].Format);
        }

        Debug.Log(log.ToString());
    }

    [MenuItem("Tools/M3D/Assign Fluid2D HarrisOrder Experiment To Scene")]
    public static void AssignFluid2DHarrisOrderToScene()
    {
        SimulationWorld world = Object.FindAnyObjectByType<SimulationWorld>();
        EffectAsset fluid = AssetDatabase.LoadAssetAtPath<EffectAsset>(Fluid2DHarrisOrderPath);
        if (world == null || fluid == null)
        {
            Debug.LogError(
                "M3D: SimulationWorld or Fluid2D_HarrisOrder.asset missing — " +
                "run Tools/M3D/Create Fluid2D HarrisOrder Experiment.");
            return;
        }

        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = fluid;
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        InputRouter router = world.GetComponent<InputRouter>();
        if (router != null)
        {
            SerializedObject routerSo = new SerializedObject(router);
            routerSo.FindProperty("planeMode").enumValueIndex = (int)InteractionPlaneMode.GroundXZ;
            routerSo.ApplyModifiedPropertiesWithoutUndo();
        }

        SerializedProperty library = worldSo.FindProperty("passLibrary");
        EnsurePassLibrary(library);
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("M3D: scene assigned Fluid2D HarrisOrder (GroundXZ). visualEffect left in place.");
    }

    [MenuItem("Tools/M3D/Create Fluid2D Vorticity Experiment")]
    public static void CreateFluid2DVorticityExperiment()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        Vector2Int res128 = new Vector2Int(128, 128);
        Vector2 planeSize = new Vector2(32f, 32f);

        FieldDescriptor velocity = FieldDescriptor.CreateDefault("velocity", FieldSemantic.Velocity);
        FieldDescriptor fluidD = FieldDescriptor.CreateDefault("fluidD", FieldSemantic.Scalar);
        FieldDescriptor fluidPhi = FieldDescriptor.CreateDefault("fluidPhi", FieldSemantic.Scalar);
        FieldDescriptor dye = FieldDescriptor.CreateDefault("dye", FieldSemantic.Scalar);

        DebugFieldQuadSlot velocityQuad = DebugFieldQuadSlot.Velocity();
        velocityQuad.colorScale = 0.125f;

        CreateEffect(
            Fluid2DVorticityPath,
            cubeResolution: 1,
            simulationSpeed: 1f,
            kind: DataSourceKind.None,
            fields: new[] { velocity, fluidD, fluidPhi, dye },
            debugQuads: new[] { velocityQuad, DebugFieldQuadSlot.Density("dye") },
            new TouchInjectVelocityFieldPass(),
            new SeedScalarDiskPass
            {
                FieldName = "dye",
                CenterUV = new Vector2(0.5f, 0.5f),
                RadiusUV = 0.08f,
                Value = 1f,
            },
            new AdvectVelocityFieldPass
            {
                FieldName = "velocity",
                DissipationRate = 0f,
            },
            new VorticityConfinementPass { EpsilonVc = 1f, BorderMargin = 2 },
            new DivergenceFieldPass(),
            new ZeroMeanScalarPass(),
            new JacobiPhiPass { Iterations = 40 },
            new SubtractPhiGradientPass(),
            new SolidWallVelocityPass(),
            new AdvectScalarPass
            {
                ScalarField = "dye",
                VelocityField = "velocity",
                DissipationRate = 0f,
            });

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(Fluid2DVorticityPath);
        SerializedObject so = new SerializedObject(asset);
        SerializedProperty fieldsProp = so.FindProperty("fields");
        for (int i = 0; i < fieldsProp.arraySize; i++)
        {
            SerializedProperty f = fieldsProp.GetArrayElementAtIndex(i);
            string name = f.FindPropertyRelative("id.name").stringValue;
            f.FindPropertyRelative("resolution").vector2IntValue = res128;
            f.FindPropertyRelative("size").vector2Value = planeSize;
            f.FindPropertyRelative("origin").vector3Value = Vector3.zero;
            f.FindPropertyRelative("axisU").vector3Value = Vector3.right;
            f.FindPropertyRelative("axisV").vector3Value = Vector3.forward;
            f.FindPropertyRelative("clearValue").colorValue = Color.clear;
            if (name == "velocity")
            {
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R16G16_SFloat;
            }
            else if (name == "dye")
            {
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R16_SFloat;
            }
            else
            {
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R32_SFloat;
            }
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();

        System.Text.StringBuilder log = new System.Text.StringBuilder();
        log.Append("M3D: created Fluid2D Vorticity. Passes:");
        for (int i = 0; i < asset.Passes.Count; i++)
        {
            log.Append(' ');
            log.Append(asset.Passes[i].GetType().Name);
            if (i < asset.Passes.Count - 1)
            {
                log.Append(',');
            }
        }

        log.Append(" Formats:");
        for (int i = 0; i < asset.Fields.Count; i++)
        {
            log.Append(' ');
            log.Append(asset.Fields[i].Name);
            log.Append('=');
            log.Append(asset.Fields[i].Format);
        }

        Debug.Log(log.ToString());
    }

    [MenuItem("Tools/M3D/Assign Fluid2D Vorticity Experiment To Scene")]
    public static void AssignFluid2DVorticityToScene()
    {
        SimulationWorld world = Object.FindAnyObjectByType<SimulationWorld>();
        EffectAsset fluid = AssetDatabase.LoadAssetAtPath<EffectAsset>(Fluid2DVorticityPath);
        if (world == null || fluid == null)
        {
            Debug.LogError(
                "M3D: SimulationWorld or Fluid2D_Vorticity.asset missing — " +
                "run Tools/M3D/Create Fluid2D Vorticity Experiment.");
            return;
        }

        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = fluid;
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        InputRouter router = world.GetComponent<InputRouter>();
        if (router != null)
        {
            SerializedObject routerSo = new SerializedObject(router);
            routerSo.FindProperty("planeMode").enumValueIndex = (int)InteractionPlaneMode.GroundXZ;
            routerSo.ApplyModifiedPropertiesWithoutUndo();
        }

        SerializedProperty library = worldSo.FindProperty("passLibrary");
        EnsurePassLibrary(library);
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("M3D: scene assigned Fluid2D Vorticity (GroundXZ). visualEffect left in place.");
    }

    [MenuItem("Tools/M3D/Create Fluid2D MacCormackDye Experiment")]
    public static void CreateFluid2DMacCormackDyeExperiment()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        Vector2Int res128 = new Vector2Int(128, 128);
        Vector2 planeSize = new Vector2(32f, 32f);

        FieldDescriptor velocity = FieldDescriptor.CreateDefault("velocity", FieldSemantic.Velocity);
        FieldDescriptor fluidD = FieldDescriptor.CreateDefault("fluidD", FieldSemantic.Scalar);
        FieldDescriptor fluidPhi = FieldDescriptor.CreateDefault("fluidPhi", FieldSemantic.Scalar);
        FieldDescriptor dye = FieldDescriptor.CreateDefault("dye", FieldSemantic.Scalar);
        FieldDescriptor dyeMacScratch = FieldDescriptor.CreateDefault("dyeMacScratch", FieldSemantic.Scalar);

        DebugFieldQuadSlot velocityQuad = DebugFieldQuadSlot.Velocity();
        velocityQuad.colorScale = 0.125f;

        CreateEffect(
            Fluid2DMacCormackDyePath,
            cubeResolution: 1,
            simulationSpeed: 1f,
            kind: DataSourceKind.None,
            fields: new[] { velocity, fluidD, fluidPhi, dye, dyeMacScratch },
            debugQuads: new[] { velocityQuad, DebugFieldQuadSlot.Density("dye") },
            new TouchInjectVelocityFieldPass(),
            new SeedScalarDiskPass
            {
                FieldName = "dye",
                CenterUV = new Vector2(0.5f, 0.5f),
                RadiusUV = 0.08f,
                Value = 1f,
            },
            new AdvectVelocityFieldPass
            {
                FieldName = "velocity",
                DissipationRate = 0f,
            },
            new VorticityConfinementPass { EpsilonVc = 1f, BorderMargin = 2 },
            new DivergenceFieldPass(),
            new ZeroMeanScalarPass(),
            new JacobiPhiPass { Iterations = 40 },
            new SubtractPhiGradientPass(),
            new SolidWallVelocityPass(),
            new CopyScalarPass
            {
                ScalarField = "dye",
                ScratchField = "dyeMacScratch",
            },
            new AdvectScalarPass
            {
                ScalarField = "dye",
                VelocityField = "velocity",
                DissipationRate = 0f,
                Reverse = false,
            },
            new AdvectScalarPass
            {
                ScalarField = "dye",
                VelocityField = "velocity",
                DissipationRate = 0f,
                Reverse = true,
            },
            new LimitedMacCormackCombinePass
            {
                ScalarField = "dye",
                ScratchField = "dyeMacScratch",
            });

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(Fluid2DMacCormackDyePath);
        SerializedObject so = new SerializedObject(asset);
        SerializedProperty fieldsProp = so.FindProperty("fields");
        for (int i = 0; i < fieldsProp.arraySize; i++)
        {
            SerializedProperty f = fieldsProp.GetArrayElementAtIndex(i);
            string name = f.FindPropertyRelative("id.name").stringValue;
            f.FindPropertyRelative("resolution").vector2IntValue = res128;
            f.FindPropertyRelative("size").vector2Value = planeSize;
            f.FindPropertyRelative("origin").vector3Value = Vector3.zero;
            f.FindPropertyRelative("axisU").vector3Value = Vector3.right;
            f.FindPropertyRelative("axisV").vector3Value = Vector3.forward;
            f.FindPropertyRelative("clearValue").colorValue = Color.clear;
            if (name == "velocity")
            {
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R16G16_SFloat;
            }
            else if (name == "dye" || name == "dyeMacScratch")
            {
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R16_SFloat;
            }
            else
            {
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R32_SFloat;
            }
        }

        so.ApplyModifiedPropertiesWithoutUndo();

        for (int i = 0; i < asset.Passes.Count; i++)
        {
            if (asset.Passes[i] is SeedScalarDiskPass seed)
            {
                seed.RadiusUV = 0.16f;
                break;
            }
        }

        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();

        System.Text.StringBuilder log = new System.Text.StringBuilder();
        log.Append("M3D: created Fluid2D MacCormackDye. Passes:");
        for (int i = 0; i < asset.Passes.Count; i++)
        {
            log.Append(' ');
            log.Append(asset.Passes[i].GetType().Name);
            if (i < asset.Passes.Count - 1)
            {
                log.Append(',');
            }
        }

        log.Append(" Formats:");
        for (int i = 0; i < asset.Fields.Count; i++)
        {
            log.Append(' ');
            log.Append(asset.Fields[i].Name);
            log.Append('=');
            log.Append(asset.Fields[i].Format);
        }

        Debug.Log(log.ToString());
    }

    [MenuItem("Tools/M3D/Assign Fluid2D MacCormackDye Experiment To Scene")]
    public static void AssignFluid2DMacCormackDyeToScene()
    {
        SimulationWorld world = Object.FindAnyObjectByType<SimulationWorld>();
        EffectAsset fluid = AssetDatabase.LoadAssetAtPath<EffectAsset>(Fluid2DMacCormackDyePath);
        if (world == null || fluid == null)
        {
            Debug.LogError(
                "M3D: SimulationWorld or Fluid2D_MacCormackDye.asset missing — " +
                "run Tools/M3D/Create Fluid2D MacCormackDye Experiment.");
            return;
        }

        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = fluid;
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        InputRouter router = world.GetComponent<InputRouter>();
        if (router != null)
        {
            SerializedObject routerSo = new SerializedObject(router);
            routerSo.FindProperty("planeMode").enumValueIndex = (int)InteractionPlaneMode.GroundXZ;
            routerSo.ApplyModifiedPropertiesWithoutUndo();
        }

        SerializedProperty library = worldSo.FindProperty("passLibrary");
        EnsurePassLibrary(library);
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("M3D: scene assigned Fluid2D MacCormackDye (GroundXZ). visualEffect left in place.");
    }

    [MenuItem("Tools/M3D/Create Fluid2D HighResDye Experiment")]
    public static void CreateFluid2DHighResDyeExperiment()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        Vector2Int res128 = new Vector2Int(128, 128);
        Vector2Int res512 = new Vector2Int(512, 512);
        Vector2 planeSize = new Vector2(32f, 32f);

        FieldDescriptor velocity = FieldDescriptor.CreateDefault("velocity", FieldSemantic.Velocity);
        FieldDescriptor fluidD = FieldDescriptor.CreateDefault("fluidD", FieldSemantic.Scalar);
        FieldDescriptor fluidPhi = FieldDescriptor.CreateDefault("fluidPhi", FieldSemantic.Scalar);
        FieldDescriptor dye = FieldDescriptor.CreateDefault("dye", FieldSemantic.Scalar);

        DebugFieldQuadSlot velocityQuad = DebugFieldQuadSlot.Velocity();
        velocityQuad.colorScale = 0.125f;

        CreateEffect(
            Fluid2DHighResDyePath,
            cubeResolution: 1,
            simulationSpeed: 1f,
            kind: DataSourceKind.None,
            fields: new[] { velocity, fluidD, fluidPhi, dye },
            debugQuads: new[] { velocityQuad, DebugFieldQuadSlot.Density("dye") },
            new TouchInjectVelocityFieldPass(),
            new SeedScalarDiskPass
            {
                FieldName = "dye",
                CenterUV = new Vector2(0.5f, 0.5f),
                RadiusUV = 0.08f,
                Value = 1f,
            },
            new DivergenceFieldPass(),
            new ZeroMeanScalarPass(),
            new JacobiPhiPass { Iterations = 40 },
            new SubtractPhiGradientPass(),
            new SolidWallVelocityPass(),
            new AdvectVelocityFieldPass
            {
                FieldName = "velocity",
                DissipationRate = 0f,
            },
            new SolidWallVelocityPass(),
            new AdvectScalarPass
            {
                ScalarField = "dye",
                VelocityField = "velocity",
                DissipationRate = 0f,
            });

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(Fluid2DHighResDyePath);
        SerializedObject so = new SerializedObject(asset);
        SerializedProperty fieldsProp = so.FindProperty("fields");
        for (int i = 0; i < fieldsProp.arraySize; i++)
        {
            SerializedProperty f = fieldsProp.GetArrayElementAtIndex(i);
            string name = f.FindPropertyRelative("id.name").stringValue;
            f.FindPropertyRelative("resolution").vector2IntValue =
                name == "dye" ? res512 : res128;
            f.FindPropertyRelative("size").vector2Value = planeSize;
            f.FindPropertyRelative("origin").vector3Value = Vector3.zero;
            f.FindPropertyRelative("axisU").vector3Value = Vector3.right;
            f.FindPropertyRelative("axisV").vector3Value = Vector3.forward;
            f.FindPropertyRelative("clearValue").colorValue = Color.clear;
            if (name == "velocity")
            {
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R16G16_SFloat;
            }
            else if (name == "dye")
            {
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R16_SFloat;
            }
            else
            {
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R32_SFloat;
            }
        }

        so.ApplyModifiedPropertiesWithoutUndo();

        for (int i = 0; i < asset.Passes.Count; i++)
        {
            if (asset.Passes[i] is SeedScalarDiskPass seed)
            {
                seed.RadiusUV = 0.16f;
                break;
            }
        }

        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();

        System.Text.StringBuilder log = new System.Text.StringBuilder();
        log.Append("M3D: created Fluid2D HighResDye. Passes:");
        for (int i = 0; i < asset.Passes.Count; i++)
        {
            log.Append(' ');
            log.Append(asset.Passes[i].GetType().Name);
            if (i < asset.Passes.Count - 1)
            {
                log.Append(',');
            }
        }

        log.Append(" Formats:");
        for (int i = 0; i < asset.Fields.Count; i++)
        {
            log.Append(' ');
            log.Append(asset.Fields[i].Name);
            log.Append('=');
            log.Append(asset.Fields[i].Format);
            log.Append('@');
            log.Append(asset.Fields[i].Resolution.x);
        }

        Debug.Log(log.ToString());
    }

    [MenuItem("Tools/M3D/Assign Fluid2D HighResDye Experiment To Scene")]
    public static void AssignFluid2DHighResDyeToScene()
    {
        SimulationWorld world = Object.FindAnyObjectByType<SimulationWorld>();
        EffectAsset fluid = AssetDatabase.LoadAssetAtPath<EffectAsset>(Fluid2DHighResDyePath);
        if (world == null || fluid == null)
        {
            Debug.LogError(
                "M3D: SimulationWorld or Fluid2D_HighResDye.asset missing — " +
                "run Tools/M3D/Create Fluid2D HighResDye Experiment.");
            return;
        }

        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = fluid;
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        InputRouter router = world.GetComponent<InputRouter>();
        if (router != null)
        {
            SerializedObject routerSo = new SerializedObject(router);
            routerSo.FindProperty("planeMode").enumValueIndex = (int)InteractionPlaneMode.GroundXZ;
            routerSo.ApplyModifiedPropertiesWithoutUndo();
        }

        SerializedProperty library = worldSo.FindProperty("passLibrary");
        EnsurePassLibrary(library);
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("M3D: scene assigned Fluid2D HighResDye (GroundXZ). visualEffect left in place.");
    }

    [MenuItem("Tools/M3D/Create Fluid2D DyeInject Experiment")]
    public static void CreateFluid2DDyeInjectExperiment()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        Vector2Int res128 = new Vector2Int(128, 128);
        Vector2Int res512 = new Vector2Int(512, 512);
        Vector2 planeSize = new Vector2(32f, 32f);

        FieldDescriptor velocity = FieldDescriptor.CreateDefault("velocity", FieldSemantic.Velocity);
        FieldDescriptor fluidD = FieldDescriptor.CreateDefault("fluidD", FieldSemantic.Scalar);
        FieldDescriptor fluidPhi = FieldDescriptor.CreateDefault("fluidPhi", FieldSemantic.Scalar);
        FieldDescriptor dye = FieldDescriptor.CreateDefault("dye", FieldSemantic.Scalar);

        DebugFieldQuadSlot velocityQuad = DebugFieldQuadSlot.Velocity();
        velocityQuad.colorScale = 0.125f;

        CreateEffect(
            Fluid2DDyeInjectPath,
            cubeResolution: 1,
            simulationSpeed: 1f,
            kind: DataSourceKind.None,
            fields: new[] { velocity, fluidD, fluidPhi, dye },
            debugQuads: new[] { velocityQuad, DebugFieldQuadSlot.Density("dye") },
            new TouchInjectVelocityFieldPass(),
            new SeedScalarDiskPass
            {
                FieldName = "dye",
                CenterUV = new Vector2(0.5f, 0.5f),
                RadiusUV = 0.04f,
                Value = 1f,
            },
            new TouchInjectScalarFieldPass
            {
                FieldName = "dye",
                InjectRate = 60f,
                MaxValue = 1f,
                RadiusScale = 1f,
            },
            new DivergenceFieldPass(),
            new ZeroMeanScalarPass(),
            new JacobiPhiPass { Iterations = 40 },
            new SubtractPhiGradientPass(),
            new SolidWallVelocityPass(),
            new AdvectVelocityFieldPass
            {
                FieldName = "velocity",
                DissipationRate = 0f,
            },
            new SolidWallVelocityPass(),
            new AdvectScalarPass
            {
                ScalarField = "dye",
                VelocityField = "velocity",
                DissipationRate = 0f,
            });

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(Fluid2DDyeInjectPath);
        SerializedObject so = new SerializedObject(asset);
        SerializedProperty fieldsProp = so.FindProperty("fields");
        for (int i = 0; i < fieldsProp.arraySize; i++)
        {
            SerializedProperty f = fieldsProp.GetArrayElementAtIndex(i);
            string name = f.FindPropertyRelative("id.name").stringValue;
            f.FindPropertyRelative("resolution").vector2IntValue =
                name == "dye" ? res512 : res128;
            f.FindPropertyRelative("size").vector2Value = planeSize;
            f.FindPropertyRelative("origin").vector3Value = Vector3.zero;
            f.FindPropertyRelative("axisU").vector3Value = Vector3.right;
            f.FindPropertyRelative("axisV").vector3Value = Vector3.forward;
            f.FindPropertyRelative("clearValue").colorValue = Color.clear;
            if (name == "velocity")
            {
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R16G16_SFloat;
            }
            else if (name == "dye")
            {
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R16_SFloat;
            }
            else
            {
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R32_SFloat;
            }
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);

        System.Text.StringBuilder log = new System.Text.StringBuilder();
        log.Append("M3D: created Fluid2D DyeInject. Passes:");
        for (int i = 0; i < asset.Passes.Count; i++)
        {
            log.Append(' ');
            log.Append(asset.Passes[i].GetType().Name);
            if (i < asset.Passes.Count - 1)
            {
                log.Append(',');
            }
        }

        log.Append(" Formats:");
        for (int i = 0; i < asset.Fields.Count; i++)
        {
            log.Append(' ');
            log.Append(asset.Fields[i].Name);
            log.Append('=');
            log.Append(asset.Fields[i].Format);
            log.Append('@');
            log.Append(asset.Fields[i].Resolution.x);
        }

        Debug.Log(log.ToString());
    }

    [MenuItem("Tools/M3D/Assign Fluid2D DyeInject Experiment To Scene")]
    public static void AssignFluid2DDyeInjectToScene()
    {
        UnityEngine.SceneManagement.Scene active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        SimulationWorld world = null;
        GameObject[] roots = active.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            world = roots[i].GetComponentInChildren<SimulationWorld>(true);
            if (world != null)
            {
                break;
            }
        }

        EffectAsset fluid = AssetDatabase.LoadAssetAtPath<EffectAsset>(Fluid2DDyeInjectPath);
        if (fluid == null)
        {
            Debug.LogError(
                "M3D: Fluid2D_DyeInject.asset missing — " +
                "run Tools/M3D/Create Fluid2D DyeInject Experiment.");
            return;
        }

        if (world == null)
        {
            Debug.LogError(
                "M3D: active scene '" + active.name +
                "' has no SimulationWorld. Nothing was changed.");
            return;
        }

        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = fluid;
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        InputRouter router = world.GetComponent<InputRouter>();
        if (router != null)
        {
            SerializedObject routerSo = new SerializedObject(router);
            routerSo.FindProperty("planeMode").enumValueIndex = (int)InteractionPlaneMode.GroundXZ;
            routerSo.ApplyModifiedPropertiesWithoutUndo();
        }

        SerializedProperty library = worldSo.FindProperty("passLibrary");
        EnsurePassLibrary(library);
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(active);
        EditorSceneManager.SaveScene(active);
        Debug.Log("M3D: active scene assigned Fluid2D DyeInject (GroundXZ). visualEffect left in place.");
    }

    [MenuItem("Tools/M3D/Create Fluid2D DyeInjectVC Experiment")]
    public static void CreateFluid2DDyeInjectVcExperiment()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        Vector2Int res128 = new Vector2Int(128, 128);
        Vector2Int res512 = new Vector2Int(512, 512);
        Vector2 planeSize = new Vector2(32f, 32f);

        FieldDescriptor velocity = FieldDescriptor.CreateDefault("velocity", FieldSemantic.Velocity);
        FieldDescriptor fluidD = FieldDescriptor.CreateDefault("fluidD", FieldSemantic.Scalar);
        FieldDescriptor fluidPhi = FieldDescriptor.CreateDefault("fluidPhi", FieldSemantic.Scalar);
        FieldDescriptor dye = FieldDescriptor.CreateDefault("dye", FieldSemantic.Scalar);

        DebugFieldQuadSlot velocityQuad = DebugFieldQuadSlot.Velocity();
        velocityQuad.colorScale = 0.125f;

        CreateEffect(
            Fluid2DDyeInjectVcPath,
            cubeResolution: 1,
            simulationSpeed: 1f,
            kind: DataSourceKind.None,
            fields: new[] { velocity, fluidD, fluidPhi, dye },
            debugQuads: new[] { velocityQuad, DebugFieldQuadSlot.Density("dye") },
            new TouchInjectVelocityFieldPass(),
            new SeedScalarDiskPass
            {
                FieldName = "dye",
                CenterUV = new Vector2(0.5f, 0.5f),
                RadiusUV = 0.04f,
                Value = 1f,
            },
            new TouchInjectScalarFieldPass
            {
                FieldName = "dye",
                InjectRate = 60f,
                MaxValue = 1f,
                RadiusScale = 1f,
            },
            new VorticityConfinementPass
            {
                VelocityField = "velocity",
                EpsilonVc = 25f,
                BorderMargin = 2,
            },
            new DivergenceFieldPass(),
            new ZeroMeanScalarPass(),
            new JacobiPhiPass { Iterations = 40 },
            new SubtractPhiGradientPass(),
            new SolidWallVelocityPass(),
            new AdvectVelocityFieldPass
            {
                FieldName = "velocity",
                DissipationRate = 0f,
            },
            new SolidWallVelocityPass(),
            new AdvectScalarPass
            {
                ScalarField = "dye",
                VelocityField = "velocity",
                DissipationRate = 0f,
            });

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(Fluid2DDyeInjectVcPath);
        SerializedObject so = new SerializedObject(asset);
        SerializedProperty fieldsProp = so.FindProperty("fields");
        for (int i = 0; i < fieldsProp.arraySize; i++)
        {
            SerializedProperty f = fieldsProp.GetArrayElementAtIndex(i);
            string name = f.FindPropertyRelative("id.name").stringValue;
            f.FindPropertyRelative("resolution").vector2IntValue =
                name == "dye" ? res512 : res128;
            f.FindPropertyRelative("size").vector2Value = planeSize;
            f.FindPropertyRelative("origin").vector3Value = Vector3.zero;
            f.FindPropertyRelative("axisU").vector3Value = Vector3.right;
            f.FindPropertyRelative("axisV").vector3Value = Vector3.forward;
            f.FindPropertyRelative("clearValue").colorValue = Color.clear;
            if (name == "velocity")
            {
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R16G16_SFloat;
            }
            else if (name == "dye")
            {
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R16_SFloat;
            }
            else
            {
                f.FindPropertyRelative("format").intValue = (int)GraphicsFormat.R32_SFloat;
            }
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);

        System.Text.StringBuilder log = new System.Text.StringBuilder();
        log.Append("M3D: created Fluid2D DyeInjectVC. Passes:");
        for (int i = 0; i < asset.Passes.Count; i++)
        {
            log.Append(' ');
            log.Append(asset.Passes[i].GetType().Name);
            if (i < asset.Passes.Count - 1)
            {
                log.Append(',');
            }
        }

        log.Append(" Formats:");
        for (int i = 0; i < asset.Fields.Count; i++)
        {
            log.Append(' ');
            log.Append(asset.Fields[i].Name);
            log.Append('=');
            log.Append(asset.Fields[i].Format);
            log.Append('@');
            log.Append(asset.Fields[i].Resolution.x);
        }

        Debug.Log(log.ToString());
    }

    [MenuItem("Tools/M3D/Assign Fluid2D DyeInjectVC Experiment To Scene")]
    public static void AssignFluid2DDyeInjectVcToScene()
    {
        UnityEngine.SceneManagement.Scene active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        SimulationWorld world = null;
        GameObject[] roots = active.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            world = roots[i].GetComponentInChildren<SimulationWorld>(true);
            if (world != null)
            {
                break;
            }
        }

        EffectAsset fluid = AssetDatabase.LoadAssetAtPath<EffectAsset>(Fluid2DDyeInjectVcPath);
        if (fluid == null)
        {
            Debug.LogError(
                "M3D: Fluid2D_DyeInjectVC.asset missing — " +
                "run Tools/M3D/Create Fluid2D DyeInjectVC Experiment.");
            return;
        }

        if (world == null)
        {
            Debug.LogError(
                "M3D: active scene '" + active.name +
                "' has no SimulationWorld. Nothing was changed.");
            return;
        }

        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = fluid;
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        InputRouter router = world.GetComponent<InputRouter>();
        if (router != null)
        {
            SerializedObject routerSo = new SerializedObject(router);
            routerSo.FindProperty("planeMode").enumValueIndex = (int)InteractionPlaneMode.GroundXZ;
            routerSo.ApplyModifiedPropertiesWithoutUndo();
        }

        SerializedProperty library = worldSo.FindProperty("passLibrary");
        EnsurePassLibrary(library);
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(active);
        EditorSceneManager.SaveScene(active);
        Debug.Log("M3D: active scene assigned Fluid2D DyeInjectVC (GroundXZ). visualEffect left in place.");
    }

    [MenuItem("Tools/M3D/Add F2.3 Scripted Stroke To Scene")]
    public static void AddF23ScriptedStrokeToScene()
    {
        SimulationWorld world = Object.FindAnyObjectByType<SimulationWorld>();
        InputRouter router = Object.FindAnyObjectByType<InputRouter>();
        if (world == null)
        {
            Debug.LogError("M3D: SimulationWorld missing — open Test1 and Setup Open Scene.");
            return;
        }

        GameObject host = router != null ? router.gameObject : world.gameObject;
        if (router == null)
        {
            router = host.GetComponent<InputRouter>();
            if (router == null)
            {
                router = host.AddComponent<InputRouter>();
            }
        }

        ScriptedTouchStroke stroke = host.GetComponent<ScriptedTouchStroke>();
        if (stroke == null)
        {
            stroke = host.AddComponent<ScriptedTouchStroke>();
        }

        stroke.StartUV = new Vector2(0.5f, 0.25f);
        stroke.EndUV = new Vector2(0.5f, 0.75f);
        stroke.Duration = 0.5f;
        stroke.enabled = true;

        SerializedObject worldSo = new SerializedObject(world);
        SerializedProperty routerProp = worldSo.FindProperty("inputRouter");
        if (routerProp.objectReferenceValue == null)
        {
            routerProp.objectReferenceValue = router;
            worldSo.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorUtility.SetDirty(host);
        EditorSceneManager.MarkSceneDirty(host.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log(
            "M3D: ScriptedTouchStroke on '" + host.name +
            "'. After F2.3 visual disable the component, or the next Play will run the script again.");
    }

    [MenuItem("Tools/M3D/Create Physarum Effect")]
    public static void CreatePhysarumEffect()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        FieldDescriptor trail = FieldDescriptor.CreateDefault("trail", FieldSemantic.Scalar);
        DebugFieldQuadSlot trailQuad = DebugFieldQuadSlot.Density("trail");
        trailQuad.colorScale = 0.03f;

        ClearFieldAccumPass clear = new ClearFieldAccumPass();
        SetPrivate(clear, "fieldName", "trail");
        SetPrivate(clear, "channels", 1);

        ScatterDensityToFieldPass scatter = new ScatterDensityToFieldPass();
        SetPrivate(scatter, "targetFieldName", "trail");
        SetPrivate(scatter, "valueScale", 4096f);
        SetPrivate(scatter, "valueBias", 0f);

        NormalizeDensityAccumPass normalize = new NormalizeDensityAccumPass();
        SetPrivate(normalize, "fieldName", "trail");
        SetPrivate(normalize, "valueScale", 4096f);
        SetPrivate(normalize, "valueBias", 0f);

        CreateEffect(
            PhysarumPath,
            cubeResolution: 32,
            simulationSpeed: 1f,
            fields: new[] { trail },
            debugQuads: new[] { trailQuad },
            clear,
            scatter,
            normalize,
            new DecayFieldScalarPass { FieldName = "trail", DecayRate = 0.8f },
            new DiffuseFieldPass { FieldName = "trail", DiffusionRate = 0.15f },
            new DiffuseFieldPass { FieldName = "trail", DiffusionRate = 0.15f },
            new PhysarumSteerPass(),
            new IntegratePass(),
            new BoxBoundsPass
            {
                Center = Vector3.zero,
                Extents = new Vector3(16f, 0f, 16f),
                Behaviour = BoundsBehaviour.Wrap,
            },
            new HeadingToValuePass());

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(PhysarumPath);
        SerializedObject so = new SerializedObject(asset);
        so.FindProperty("cubeSource.cubeSize").floatValue = 32f;
        SerializedProperty field = so.FindProperty("fields").GetArrayElementAtIndex(0);
        field.FindPropertyRelative("resolution").vector2IntValue = new Vector2Int(128, 128);
        field.FindPropertyRelative("size").vector2Value = new Vector2(32f, 32f);
        so.FindProperty("particleSize").floatValue = 0.2f;
        so.FindProperty("particleValueScale").floatValue = 1f;
        so.FindProperty("particleGradient").gradientValue = DebugFieldQuadSlot.DefaultFireGradient();
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();

        SimulationWorld world = Object.FindAnyObjectByType<SimulationWorld>();
        if (world == null)
        {
            Debug.LogError("M3D: Physarum.asset created, but no SimulationWorld in the open scene.");
            return;
        }

        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = asset;
        SerializedProperty library = worldSo.FindProperty("passLibrary");
        EnsurePassLibrary(library);
        worldSo.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("M3D: created Physarum and assigned it to the open scene.");
    }

    [MenuItem("Tools/M3D/Create Physarum Fluid Effect")]
    public static void CreatePhysarumFluidEffect()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        FieldDescriptor trail = FieldDescriptor.CreateDefault("trail", FieldSemantic.Scalar);
        FieldDescriptor velocity = FieldDescriptor.CreateDefault("velocity", FieldSemantic.Velocity);
        DebugFieldQuadSlot trailQuad = DebugFieldQuadSlot.Density("trail");
        trailQuad.colorScale = 0.03f;
        DebugFieldQuadSlot velocityQuad = DebugFieldQuadSlot.Velocity("velocity");
        velocityQuad.colorScale = 0.125f;

        ClearFieldAccumPass clear = new ClearFieldAccumPass();
        SetPrivate(clear, "fieldName", "trail");
        SetPrivate(clear, "channels", 1);

        ScatterDensityToFieldPass scatter = new ScatterDensityToFieldPass();
        SetPrivate(scatter, "targetFieldName", "trail");
        SetPrivate(scatter, "valueScale", 4096f);
        SetPrivate(scatter, "valueBias", 0f);

        NormalizeDensityAccumPass normalize = new NormalizeDensityAccumPass();
        SetPrivate(normalize, "fieldName", "trail");
        SetPrivate(normalize, "valueScale", 4096f);
        SetPrivate(normalize, "valueBias", 0f);

        CreateEffect(
            PhysarumFluidPath,
            cubeResolution: 32,
            simulationSpeed: 1f,
            fields: new[] { trail, velocity },
            debugQuads: new[] { trailQuad, velocityQuad },
            new TouchInjectVelocityFieldPass(),
            new DecayFieldPass { FieldName = "velocity", DecayRate = 0.4f },
            clear,
            scatter,
            normalize,
            new AdvectScalarPass
            {
                ScalarField = "trail",
                VelocityField = "velocity",
                DissipationRate = 0f,
                Reverse = false,
                WrapUv = true,
            },
            new DecayFieldScalarPass { FieldName = "trail", DecayRate = 0.8f },
            new DiffuseFieldPass { FieldName = "trail", DiffusionRate = 0.15f },
            new DiffuseFieldPass { FieldName = "trail", DiffusionRate = 0.15f },
            new PhysarumSteerPass(),
            new IntegratePass(),
            new BoxBoundsPass
            {
                Center = Vector3.zero,
                Extents = new Vector3(16f, 0f, 16f),
                Behaviour = BoundsBehaviour.Wrap,
            },
            new HeadingToValuePass());

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(PhysarumFluidPath);
        SerializedObject so = new SerializedObject(asset);
        so.FindProperty("cubeSource.cubeSize").floatValue = 32f;
        SerializedProperty fields = so.FindProperty("fields");
        for (int i = 0; i < fields.arraySize; i++)
        {
            SerializedProperty field = fields.GetArrayElementAtIndex(i);
            field.FindPropertyRelative("resolution").vector2IntValue = new Vector2Int(128, 128);
            field.FindPropertyRelative("size").vector2Value = new Vector2(32f, 32f);
        }

        so.FindProperty("particleSize").floatValue = 0.2f;
        so.FindProperty("particleValueScale").floatValue = 1f;
        so.FindProperty("particleGradient").gradientValue = DebugFieldQuadSlot.DefaultFireGradient();
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);

        SimulationWorld world = Object.FindAnyObjectByType<SimulationWorld>();
        if (world == null)
        {
            Debug.LogError("M3D: Physarum_Fluid.asset created, but no SimulationWorld in the open scene.");
            return;
        }

        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = asset;
        SerializedProperty library = worldSo.FindProperty("passLibrary");
        EnsurePassLibrary(library);
        worldSo.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("M3D: created Physarum_Fluid and assigned it to the open scene.");
    }

    [MenuItem("Tools/M3D/Create Spatial Hash Probe")]
    public static void CreateSpatialHashProbe()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        CreateHashProbeAsset(HashProbe30kPath, 31);
        CreateHashProbeAsset(HashProbe100kPath, 46);

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogError("M3D: spatial hash probe scenes cancelled; assets were still written.");
            return;
        }

        CreateHashProbeScene(HashProbe30kScene, HashProbe30kPath, "30k");
        CreateHashProbeScene(HashProbe100kScene, HashProbe100kPath, "100k");
        Debug.Log("M3D: created HashProbe_30k / HashProbe_100k assets and scenes.");
    }

    private static void CreateHashProbeAsset(string path, int cubeResolution)
    {
        CreateEffect(
            path,
            cubeResolution,
            simulationSpeed: 1f,
            fields: null,
            debugQuads: null,
            new BuildSpatialHashPass(),
            new ClearVelocityPass(),
            new HeadingSteerPass(),
            new IntegratePass(),
            new BoxBoundsPass
            {
                Center = Vector3.zero,
                Extents = new Vector3(16f, 0f, 16f),
                Behaviour = BoundsBehaviour.Wrap,
            });

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        SerializedObject so = new SerializedObject(asset);
        so.FindProperty("cubeSource.cubeSize").floatValue = 32f;
        so.FindProperty("particleSize").floatValue = 0.2f;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static void CreateHashProbeScene(string scenePath, string assetPath, string label)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Camera camera = Camera.main;
        if (camera != null)
        {
            camera.transform.SetPositionAndRotation(new Vector3(0f, 40f, 0f), Quaternion.Euler(90f, 0f, 0f));
        }

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(assetPath);
        GameObject host = new GameObject("M3D Probe");
        SimulationWorld world = host.AddComponent<SimulationWorld>();
        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = asset;
        worldSo.FindProperty("visualEffect").objectReferenceValue = null;
        worldSo.FindProperty("inputRouter").objectReferenceValue = null;
        EnsurePassLibrary(worldSo.FindProperty("passLibrary"));
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        HashProbeControls controls = host.AddComponent<HashProbeControls>();
        SerializedObject controlsSo = new SerializedObject(controls);
        controlsSo.FindProperty("world").objectReferenceValue = world;
        controlsSo.FindProperty("label").stringValue = label;
        controlsSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, scenePath);
    }

    [MenuItem("Tools/M3D/Create Boids Hash Effect")]
    public static void CreateBoidsHashEffect()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        CreateBoidsHashAsset(BoidsHashPath);

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogError("M3D: Boids Hash scene cancelled; the asset was still written.");
            return;
        }

        CreateBoidsHashScene(BoidsHashScene, BoidsHashPath);
        Debug.Log("M3D: created Boids_hash asset and Boids_Hash scene.");
    }

    private static void CreateBoidsHashAsset(string path)
    {
        EffectAsset existing = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        FieldDescriptor hashCount = FieldDescriptor.CreateDefault("hashCount", FieldSemantic.Scalar);
        SetField(hashCount, "resolution", new Vector2Int(30, 30));
        SetField(hashCount, "size", new Vector2(90f, 90f));
        SetField(hashCount, "origin", new Vector3(0f, -1f, 0f));

        DebugFieldQuadSlot hashQuad = DebugFieldQuadSlot.Density("hashCount");
        hashQuad.colorScale = 0.05f;

        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        asset.EditorConfigure(
            DataSourceKind.Swarm,
            1f,
            new SimPass[]
            {
                new BuildSpatialHashPass
                {
                    Center = Vector3.zero,
                    Extents = new Vector3(45f, 0f, 45f),
                    MinCellSize = 3f,
                    Wrap = true,
                },
                new HashCountsToFieldPass { FieldName = "hashCount" },
                new ClearVelocityPass(),
                new BoidNeighborForcePass { MaxNeighbors = 48, CountCapHits = false },
                new TeamHeadingSteerPass(),
                new IntegratePass(),
                new BoxBoundsPass
                {
                    Center = Vector3.zero,
                    Extents = new Vector3(45f, 0f, 45f),
                    Behaviour = BoundsBehaviour.Wrap,
                },
                new HeadingToValuePass(),
            },
            new[] { hashCount },
            new[] { hashQuad });

        SwarmSource swarm = (SwarmSource)asset.ResolveSource();
        swarm.Seed = 1;
        swarm.Spawns = new System.Collections.Generic.List<SwarmSource.Spawn>
        {
            new SwarmSource.Spawn
            {
                TeamIndex = 0,
                Count = 3000,
                Center = Vector2.zero,
                Radius = 44f,
                InitialDirection = Vector2.zero,
            },
        };
        asset.SetTeams(new[]
        {
            new TeamProfile
            {
                Name = "Swarm",
                SeparationRadius = 3f,
                AlignmentRadius = 3f,
                CohesionRadius = 3f,
                InterGroupSeparationMultiplier = 4f,
                SeparationWeight = 1.2f,
                AlignmentWeight = 0.8f,
                CohesionWeight = 0.6f,
                Cruise = 6f,
                Turn = 4f,
                Color = Team0Gradient(),
            },
        });

        SerializedObject so = new SerializedObject(asset);
        so.FindProperty("particleSize").floatValue = 0.5f;
        so.FindProperty("particleValueScale").floatValue = 1f;
        so.ApplyModifiedPropertiesWithoutUndo();
        SetField(asset, "particleGradient", DebugFieldQuadSlot.DefaultFireGradient());

        AssetDatabase.CreateAsset(asset, path);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static void CreateBoidsHashScene(string scenePath, string assetPath)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Camera camera = Camera.main;
        if (camera != null)
        {
            camera.orthographic = true;
            camera.orthographicSize = 46f;
            camera.transform.SetPositionAndRotation(new Vector3(0f, 40f, 0f), Quaternion.Euler(90f, 0f, 0f));
        }

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(assetPath);
        GameObject host = new GameObject("M3D Boids Hash");
        SimulationWorld world = host.AddComponent<SimulationWorld>();
        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = asset;
        worldSo.FindProperty("visualEffect").objectReferenceValue = null;
        worldSo.FindProperty("inputRouter").objectReferenceValue = null;
        EnsurePassLibrary(worldSo.FindProperty("passLibrary"));
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, scenePath);
    }

    [MenuItem("Tools/M3D/Create Boids Hash Classic Effect")]
    public static void CreateBoidsHashClassicEffect()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        CreateBoidsHashClassicAsset(BoidsHashClassicPath, false);

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogError("M3D: Boids Hash Classic scene cancelled; the asset was still written.");
            return;
        }

        CreateBoidsHashScene(BoidsHashClassicScene, BoidsHashClassicPath);
        Debug.Log("M3D: created Boids_hash_classic asset and Boids_HashClassic scene.");
    }

    [MenuItem("Tools/M3D/Create Boids Hash Classic Points Effect")]
    public static void CreateBoidsHashClassicPointsEffect()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        CreateBoidsHashClassicAsset(BoidsHashClassicPointsPath, true);

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogError("M3D: Boids Hash Classic Points scene cancelled; the asset was still written.");
            return;
        }

        CreateBoidsHashScene(BoidsHashClassicPointsScene, BoidsHashClassicPointsPath);
        Debug.Log("M3D: created Boids_hash_classic_points asset and Boids_HashClassicPoints scene.");
    }

    [MenuItem("Tools/M3D/Create Boids Hash Classic Vel Effect")]
    public static void CreateBoidsHashClassicVelEffect()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        CreateBoidsHashClassicVelAsset(BoidsHashClassicVelPath);

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogError("M3D: Boids Hash Classic Vel scene cancelled; the asset was still written.");
            return;
        }

        CreateBoidsHashScene(BoidsHashClassicVelScene, BoidsHashClassicVelPath);
        Debug.Log("M3D: created Boids_hash_classic_vel asset and Boids_HashClassicVel scene.");
    }

    private static void CreateBoidsHashClassicVelAsset(string path)
    {
        CreateBoidsHashClassicAsset(path, false);
        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        System.Collections.Generic.IReadOnlyList<SimPass> passes = asset.Passes;
        for (int i = 0; i < passes.Count; i++)
        {
            if (passes[i] is BoidNeighborForcePass force)
            {
                force.AlignFromVelocity = true;
                break;
            }
        }

        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static void CreateBoidsHashClassicAsset(string path, bool withPoints)
    {
        EffectAsset existing = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        FieldDescriptor hashCount = FieldDescriptor.CreateDefault("hashCount", FieldSemantic.Scalar);
        SetField(hashCount, "resolution", new Vector2Int(30, 30));
        SetField(hashCount, "size", new Vector2(90f, 90f));
        SetField(hashCount, "origin", new Vector3(0f, -1f, 0f));

        DebugFieldQuadSlot hashQuad = DebugFieldQuadSlot.Density("hashCount");
        hashQuad.colorScale = 0.05f;

        int passCount = withPoints ? 9 : 8;
        SimPass[] passes = new SimPass[passCount];
        int index = 0;
        passes[index++] = new BuildSpatialHashPass
        {
            Center = Vector3.zero,
            Extents = new Vector3(45f, 0f, 45f),
            MinCellSize = 3f,
            Wrap = true,
        };
        passes[index++] = new HashCountsToFieldPass { FieldName = "hashCount" };
        passes[index++] = new ClearVelocityPass();
        passes[index++] = new BoidNeighborForcePass { MaxNeighbors = 48, CountCapHits = false };
        if (withPoints)
        {
            passes[index++] = new SwarmPointForcePass();
        }

        passes[index++] = new TeamClassicSteerPass();
        passes[index++] = new IntegratePass();
        passes[index++] = new BoxBoundsPass
        {
            Center = Vector3.zero,
            Extents = new Vector3(45f, 0f, 45f),
            Behaviour = BoundsBehaviour.Wrap,
        };
        passes[index++] = new HeadingToValuePass();

        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        asset.EditorConfigure(
            DataSourceKind.Swarm,
            1f,
            passes,
            new[] { hashCount },
            new[] { hashQuad });

        SwarmSource swarm = (SwarmSource)asset.ResolveSource();
        swarm.Seed = 1;
        swarm.Spawns = new System.Collections.Generic.List<SwarmSource.Spawn>
        {
            new SwarmSource.Spawn
            {
                TeamIndex = 0,
                Count = 3000,
                Center = Vector2.zero,
                Radius = 44f,
                InitialDirection = Vector2.zero,
            },
        };
        asset.SetTeams(new[]
        {
            new TeamProfile
            {
                Name = "Swarm",
                SeparationRadius = 3f,
                AlignmentRadius = 3f,
                CohesionRadius = 3f,
                InterGroupSeparationMultiplier = 4f,
                SeparationWeight = 1.2f,
                AlignmentWeight = 0.8f,
                CohesionWeight = 0.6f,
                Cruise = 6f,
                Turn = 4f,
                MinSpeed = 4f,
                MaxSpeed = 8f,
                MaxForce = 12f,
                ForceGain = 5f,
                Color = Team0Gradient(),
            },
        });
        if (withPoints)
        {
            asset.SetSwarmPoints(new[]
            {
                new SwarmPoint
                {
                    PositionXZ = new Vector2(-20f, 15f),
                    Weight = 0.6f,
                    Radius = 10f,
                    Edge = 0.25f,
                },
                new SwarmPoint
                {
                    PositionXZ = new Vector2(18f, 20f),
                    Weight = 1.5f,
                    Radius = 10f,
                    Edge = 0.25f,
                },
                new SwarmPoint
                {
                    PositionXZ = new Vector2(0f, -22f),
                    Weight = -1.5f,
                    Radius = 12f,
                    Edge = 0.25f,
                },
            });
        }

        SerializedObject so = new SerializedObject(asset);
        so.FindProperty("particleSize").floatValue = 0.5f;
        so.FindProperty("particleValueScale").floatValue = 1f;
        so.ApplyModifiedPropertiesWithoutUndo();
        SetField(asset, "particleGradient", DebugFieldQuadSlot.DefaultFireGradient());

        AssetDatabase.CreateAsset(asset, path);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    [MenuItem("Tools/M3D/Create Boids Hash 2 Teams Effect")]
    public static void CreateBoidsHashTwoTeamsEffect()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        CreateBoidsHashTwoTeamsAsset(BoidsHashTwoTeamsPath);

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogError("M3D: Boids Hash 2 Teams scene cancelled; the asset was still written.");
            return;
        }

        CreateBoidsHashTwoTeamsScene(BoidsHashTwoTeamsScene, BoidsHashTwoTeamsPath);
        Debug.Log("M3D: created Boids_hash_2teams asset and Boids_Hash_2Teams scene.");
    }

    private static void CreateBoidsHashTwoTeamsAsset(string path)
    {
        EffectAsset existing = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        FieldDescriptor hashCount = FieldDescriptor.CreateDefault("hashCount", FieldSemantic.Scalar);
        SetField(hashCount, "resolution", new Vector2Int(30, 30));
        SetField(hashCount, "size", new Vector2(90f, 90f));
        SetField(hashCount, "origin", new Vector3(0f, -1f, 0f));

        DebugFieldQuadSlot hashQuad = DebugFieldQuadSlot.Density("hashCount");
        hashQuad.colorScale = 0.05f;

        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        asset.EditorConfigure(
            DataSourceKind.Swarm,
            1f,
            new SimPass[]
            {
                new BuildSpatialHashPass
                {
                    Center = Vector3.zero,
                    Extents = new Vector3(45f, 0f, 45f),
                    MinCellSize = 3f,
                    Wrap = true,
                },
                new HashCountsToFieldPass { FieldName = "hashCount" },
                new ClearVelocityPass(),
                new BoidNeighborForcePass { MaxNeighbors = 48, CountCapHits = false },
                new TeamHeadingSteerPass(),
                new IntegratePass(),
                new BoxBoundsPass
                {
                    Center = Vector3.zero,
                    Extents = new Vector3(45f, 0f, 45f),
                    Behaviour = BoundsBehaviour.Wrap,
                },
                new HeadingToValuePass(),
            },
            new[] { hashCount },
            new[] { hashQuad });

        SwarmSource swarm = (SwarmSource)asset.ResolveSource();
        swarm.Seed = 1;
        swarm.JitterDegrees = 0f;
        swarm.Spawns = new System.Collections.Generic.List<SwarmSource.Spawn>
        {
            new SwarmSource.Spawn
            {
                TeamIndex = 0,
                Count = 1500,
                Center = new Vector2(-22f, 0f),
                Radius = 12f,
                InitialDirection = new Vector2(1f, 0f),
            },
            new SwarmSource.Spawn
            {
                TeamIndex = 1,
                Count = 1500,
                Center = new Vector2(22f, 0f),
                Radius = 12f,
                InitialDirection = new Vector2(-1f, 0f),
            },
        };
        asset.SetTeams(new[]
        {
            new TeamProfile
            {
                Name = "RedBlue",
                SeparationRadius = 3f,
                AlignmentRadius = 3f,
                CohesionRadius = 3f,
                InterGroupSeparationMultiplier = 4f,
                SeparationWeight = 1.2f,
                AlignmentWeight = 0.8f,
                CohesionWeight = 0.6f,
                Cruise = 6f,
                Turn = 4f,
                Color = RedBlueGradient(),
            },
            new TeamProfile
            {
                Name = "YellowGreen",
                SeparationRadius = 3f,
                AlignmentRadius = 3f,
                CohesionRadius = 3f,
                InterGroupSeparationMultiplier = 4f,
                SeparationWeight = 1.2f,
                AlignmentWeight = 0.8f,
                CohesionWeight = 0.6f,
                Cruise = 6f,
                Turn = 4f,
                Color = YellowGreenGradient(),
            },
        });

        SerializedObject so = new SerializedObject(asset);
        so.FindProperty("particleSize").floatValue = 0.5f;
        so.FindProperty("particleValueScale").floatValue = 1f;
        so.ApplyModifiedPropertiesWithoutUndo();
        SetField(asset, "particleGradient", DebugFieldQuadSlot.DefaultFireGradient());

        AssetDatabase.CreateAsset(asset, path);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static Gradient RedBlueGradient()
    {
        return Team0Gradient();
    }

    private static Gradient YellowGreenGradient()
    {
        return Team1Gradient();
    }

    private static Gradient Team0Gradient()
    {
        return TwoKeyGradient(new Color(0f, 1f, 1f), new Color(0f, 0f, 1f));
    }

    private static Gradient Team1Gradient()
    {
        return TwoKeyGradient(new Color(1f, 0.8666667f, 0.02745098f), new Color(1f, 0.03529412f, 0f));
    }

    private static Gradient TwoKeyGradient(Color low, Color high)
    {
        Gradient gradient = new Gradient();
        gradient.mode = GradientMode.Blend;
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(low, 0f),
                new GradientColorKey(high, 1f),
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(1f, 1f),
            });
        return gradient;
    }

    private static void CreateBoidsHashTwoTeamsScene(string scenePath, string assetPath)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Camera camera = Camera.main;
        if (camera != null)
        {
            camera.orthographic = true;
            camera.orthographicSize = 46f;
            camera.transform.SetPositionAndRotation(new Vector3(0f, 40f, 0f), Quaternion.Euler(90f, 0f, 0f));
        }

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(assetPath);
        GameObject host = new GameObject("M3D Boids Hash 2 Teams");
        SimulationWorld world = host.AddComponent<SimulationWorld>();
        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = asset;
        worldSo.FindProperty("visualEffect").objectReferenceValue = null;
        worldSo.FindProperty("inputRouter").objectReferenceValue = null;
        EnsurePassLibrary(worldSo.FindProperty("passLibrary"));
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, scenePath);
    }

    [MenuItem("Tools/M3D/Create Boids Hash P400c Effect")]
    public static void CreateBoidsHashP400cEffect()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        CreateBoidsHashP400cAsset(BoidsHashP400cPath);

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogError("M3D: Boids Hash P400c scene cancelled; the asset was still written.");
            return;
        }

        CreateBoidsHashP400cScene(BoidsHashP400cScene, BoidsHashP400cPath);
        Debug.Log("M3D: created Boids_hash_P400c asset and Boids_Hash_P400c scene.");
    }

    private static void CreateBoidsHashP400cAsset(string path)
    {
        EffectAsset existing = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        BuildSpatialHashPass hash = new BuildSpatialHashPass { MinCellSize = 3f };
        BoxBoundsPass box = new BoxBoundsPass();
        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        asset.EditorConfigure(
            DataSourceKind.Swarm,
            P400cSimulationSpeed,
            new SimPass[]
            {
                hash,
                new ClearVelocityPass(),
                new BoidNeighborForcePass { MaxNeighbors = 48, CountCapHits = false },
                new TeamHeadingSteerPass(),
                new IntegratePass(),
                box,
                new HeadingToValuePass(),
            });
        ConfigureP400cSource(asset);
        ApplyP400cWorld(hash, box);

        AssetDatabase.CreateAsset(asset, path);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static void CreateBoidsHashP400cScene(string scenePath, string assetPath, string hostName = "M3D Boids Hash P400c")
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Camera camera = Camera.main;
        if (camera == null)
        {
            throw new System.InvalidOperationException("M3D: P400c scene has no main camera.");
        }

        ConfigureP400cCamera(camera);
        camera.gameObject.AddComponent<FPSDisplay>();

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(assetPath);
        GameObject host = new GameObject(hostName);
        SimulationWorld world = host.AddComponent<SimulationWorld>();
        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = asset;
        worldSo.FindProperty("visualEffect").objectReferenceValue = null;
        worldSo.FindProperty("inputRouter").objectReferenceValue = null;
        EnsurePassLibrary(worldSo.FindProperty("passLibrary"));
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, scenePath);
    }

    private const string BoidsHashP400cFieldGatherPath = EffectsFolder + "/Boids_hash_P400c_field_gather.asset";
    private const string BoidsHashP400cFieldScatterPath = EffectsFolder + "/Boids_hash_P400c_field_scatter.asset";
    private const string BoidsHashP400cFieldGatherScene = "Assets/Scenes/Boids_Hash_P400c_FieldGather.unity";
    private const string BoidsHashP400cFieldScatterScene = "Assets/Scenes/Boids_Hash_P400c_FieldScatter.unity";

    [MenuItem("Tools/M3D/Create Boids Hash P400c Field Effects")]
    public static void CreateBoidsHashP400cFieldEffects()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        CreateBoidsHashP400cFieldAsset(BoidsHashP400cFieldGatherPath, FieldCollectMode.Gather);
        CreateBoidsHashP400cFieldAsset(BoidsHashP400cFieldScatterPath, FieldCollectMode.Scatter);

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogError("M3D: Boids Hash P400c field scenes cancelled; the assets were still written.");
            return;
        }

        CreateBoidsHashP400cFieldScene(
            BoidsHashP400cFieldGatherScene, BoidsHashP400cFieldGatherPath, "M3D Boids Hash P400c Field Gather");
        CreateBoidsHashP400cFieldScene(
            BoidsHashP400cFieldScatterScene, BoidsHashP400cFieldScatterPath, "M3D Boids Hash P400c Field Scatter");
        Debug.Log("M3D: created P400c field gather and scatter assets and scenes.");
    }

    private static void CreateBoidsHashP400cFieldAsset(string path, FieldCollectMode mode)
    {
        EffectAsset existing = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        bool gather = mode == FieldCollectMode.Gather;
        BuildSpatialHashPass hash = gather
            ? new BuildSpatialHashPass { MinCellSize = 1f, RefreshInterval = 1 }
            : null;
        FieldNeighborCollectPass collect = new FieldNeighborCollectPass
        {
            Mode = mode,
            Center = Vector3.zero,
            Extents = P400cExtents,
            TexelSize = 1f,
            RefreshInterval = 1,
        };
        BoxBoundsPass box = new BoxBoundsPass();
        SimPass[] passes = gather
            ? new SimPass[]
            {
                hash,
                collect,
                new FieldNeighborConvolvePass(),
                new ClearVelocityPass(),
                new TeamHeadingSteerPass(),
                new IntegratePass(),
                box,
                new HeadingToValuePass(),
            }
            : new SimPass[]
            {
                collect,
                new FieldNeighborConvolvePass(),
                new ClearVelocityPass(),
                new TeamHeadingSteerPass(),
                new IntegratePass(),
                box,
                new HeadingToValuePass(),
            };
        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        asset.EditorConfigure(DataSourceKind.Swarm, P400cSimulationSpeed, passes);
        ConfigureP400cSource(asset);
        if (gather)
        {
            ApplyP400cWorld(hash, box);
            hash.MinCellSize = 1f;
            hash.RefreshInterval = 1;
        }
        else
        {
            box.Center = Vector3.zero;
            box.Extents = P400cExtents;
            box.Behaviour = BoundsBehaviour.Wrap;
        }

        AssetDatabase.CreateAsset(asset, path);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static void CreateBoidsHashP400cFieldScene(string scenePath, string assetPath, string hostName)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Camera camera = Camera.main;
        if (camera == null)
        {
            throw new System.InvalidOperationException("M3D: P400c field scene has no main camera.");
        }

        ConfigureP400cCamera(camera);
        camera.gameObject.AddComponent<FPSDisplay>();

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(assetPath);
        GameObject host = new GameObject(hostName);
        SimulationWorld world = host.AddComponent<SimulationWorld>();
        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = asset;
        worldSo.FindProperty("visualEffect").objectReferenceValue = null;
        worldSo.FindProperty("inputRouter").objectReferenceValue = null;
        EnsurePassLibrary(worldSo.FindProperty("passLibrary"));
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, scenePath);
    }

    /// <summary>
    /// Shared P400c spawn, team recipe and particle look.
    /// A later field builder calls this, then replaces the pass chain and MinCellSize.
    /// Speed, extents and the camera come from <see cref="P400cSimulationSpeed"/>,
    /// <see cref="P400cExtents"/> and <see cref="ConfigureP400cCamera"/>.
    /// </summary>
    private static void ConfigureP400cSource(EffectAsset asset)
    {
        SwarmSource swarm = (SwarmSource)asset.ResolveSource();
        swarm.Seed = 1;
        swarm.JitterDegrees = 0f;
        swarm.Spawns = new System.Collections.Generic.List<SwarmSource.Spawn>
        {
            new SwarmSource.Spawn
            {
                TeamIndex = 0,
                Count = 200000,
                Center = new Vector2(-55f, 0f),
                Radius = 45f,
                InitialDirection = new Vector2(1f, 0f),
            },
            new SwarmSource.Spawn
            {
                TeamIndex = 1,
                Count = 200000,
                Center = new Vector2(55f, 0f),
                Radius = 45f,
                InitialDirection = new Vector2(-1f, 0f),
            },
        };
        asset.SetTeams(new[]
        {
            new TeamProfile
            {
                Name = "RedBlue",
                SeparationRadius = 3f,
                AlignmentRadius = 3f,
                CohesionRadius = 3f,
                InterGroupSeparationMultiplier = 4f,
                SeparationWeight = 1.2f,
                AlignmentWeight = 0.8f,
                CohesionWeight = 0.6f,
                Cruise = 6f,
                Turn = 4f,
                Color = RedBlueGradient(),
            },
            new TeamProfile
            {
                Name = "YellowGreen",
                SeparationRadius = 3f,
                AlignmentRadius = 3f,
                CohesionRadius = 3f,
                InterGroupSeparationMultiplier = 4f,
                SeparationWeight = 1.2f,
                AlignmentWeight = 0.8f,
                CohesionWeight = 0.6f,
                Cruise = 6f,
                Turn = 4f,
                Color = YellowGreenGradient(),
            },
        });

        SerializedObject so = new SerializedObject(asset);
        so.FindProperty("particleSize").floatValue = P400cParticleSize;
        so.FindProperty("particleValueScale").floatValue = P400cParticleValueScale;
        so.ApplyModifiedPropertiesWithoutUndo();
        SetField(asset, "particleGradient", DebugFieldQuadSlot.DefaultFireGradient());
    }

    private static void ApplyP400cWorld(BuildSpatialHashPass hash, BoxBoundsPass box)
    {
        hash.Center = Vector3.zero;
        hash.Extents = P400cExtents;
        hash.Wrap = true;
        box.Center = Vector3.zero;
        box.Extents = P400cExtents;
        box.Behaviour = BoundsBehaviour.Wrap;
    }

    private static void ConfigureP400cCamera(Camera camera)
    {
        camera.orthographic = true;
        camera.orthographicSize = P400cCameraSize;
        camera.transform.SetPositionAndRotation(P400cCameraPosition, Quaternion.Euler(90f, 0f, 0f));
    }

    private const string BoidsHashTwoTeamsFieldPath = EffectsFolder + "/Boids_hash_2teams_field.asset";
    private const string BoidsHashP400cFieldForcePath = EffectsFolder + "/Boids_hash_P400c_field.asset";
    private const string BoidsHashP400cFieldPressK1Path = EffectsFolder + "/Boids_hash_P400c_field_press_K1.asset";
    private const string BoidsHashP400cFieldPressK3Path = EffectsFolder + "/Boids_hash_P400c_field_press_K3.asset";
    private const string BoidsHashTwoTeamsFieldT06Path = EffectsFolder + "/Boids_hash_2teams_field_t06.asset";
    private const string BoidsHashTwoTeamsFieldT05Path = EffectsFolder + "/Boids_hash_2teams_field_t05.asset";
    private const string BoidsHashTwoTeamsFieldPress08Path = EffectsFolder + "/Boids_hash_2teams_field_press08.asset";
    private const string BoidsHashTwoTeamsFieldPress10Path = EffectsFolder + "/Boids_hash_2teams_field_press10.asset";
    private const string BoidsHashTwoTeamsFieldPressG25Path = EffectsFolder + "/Boids_hash_2teams_field_press_g25.asset";
    private const string BoidsHashTwoTeamsFieldPressMixPath = EffectsFolder + "/Boids_hash_2teams_field_press_mix.asset";
    private const string BoidsHashTwoTeamsFieldScene = "Assets/Scenes/Boids_Hash_2Teams_Field.unity";
    private const string BoidsHashP400cFieldForceScene = "Assets/Scenes/Boids_Hash_P400c_Field.unity";
    private const string BoidsHashP400cFieldPressK1Scene = "Assets/Scenes/Boids_Hash_P400c_Field_Press_K1.unity";
    private const string BoidsHashP400cFieldPressK3Scene = "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3.unity";
    private const string BoidsHashTwoTeamsFieldT06Scene = "Assets/Scenes/Boids_Hash_2Teams_Field_T06.unity";
    private const string BoidsHashTwoTeamsFieldT05Scene = "Assets/Scenes/Boids_Hash_2Teams_Field_T05.unity";
    private const string BoidsHashTwoTeamsFieldP08Scene = "Assets/Scenes/Boids_Hash_2Teams_Field_P08.unity";
    private const string BoidsHashTwoTeamsFieldP10Scene = "Assets/Scenes/Boids_Hash_2Teams_Field_P10.unity";
    private const string BoidsHashTwoTeamsFieldPG25Scene = "Assets/Scenes/Boids_Hash_2Teams_Field_P_G25.unity";
    private const string BoidsHashTwoTeamsFieldPMixScene = "Assets/Scenes/Boids_Hash_2Teams_Field_P_MIX.unity";

    [MenuItem("Tools/M3D/Create Boids Hash Field Force Effects")]
    public static void CreateBoidsHashFieldForceEffects()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        CreateBoidsHashTwoTeamsFieldAsset(BoidsHashTwoTeamsFieldPath);
        CreateBoidsHashP400cFieldAsset(BoidsHashP400cFieldForcePath);

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogError("M3D: Boids Hash field force scenes cancelled; the assets were still written.");
            return;
        }

        CreateBoidsHashTwoTeamsFieldScene(BoidsHashTwoTeamsFieldScene, BoidsHashTwoTeamsFieldPath);
        CreateBoidsHashP400cFieldForceScene(BoidsHashP400cFieldForceScene, BoidsHashP400cFieldForcePath);
        Debug.Log("M3D: created Boids hash field force assets and scenes.");
    }

    [MenuItem("Tools/M3D/Create Boids Hash Field Texel Effects")]
    public static void CreateBoidsHashFieldTexelEffects()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        CreateBoidsHashTwoTeamsFieldAsset(BoidsHashTwoTeamsFieldT06Path, 0.6f);
        CreateBoidsHashTwoTeamsFieldAsset(BoidsHashTwoTeamsFieldT05Path, 0.5f);
        CreateBoidsHashTwoTeamsFieldScene(BoidsHashTwoTeamsFieldT06Scene, BoidsHashTwoTeamsFieldT06Path);
        CreateBoidsHashTwoTeamsFieldScene(BoidsHashTwoTeamsFieldT05Scene, BoidsHashTwoTeamsFieldT05Path);
        EnableInBuild(BoidsHashTwoTeamsFieldT06Scene, BoidsHashTwoTeamsFieldT05Scene);
        AssetDatabase.SaveAssets();
        Debug.Log("M3D: created Boids hash field texel assets and scenes.");
    }

    [MenuItem("Tools/M3D/Create Boids Hash Field Pressure Effects")]
    public static void CreateBoidsHashFieldPressureEffects()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        CreateBoidsHashTwoTeamsFieldPressureAsset(BoidsHashTwoTeamsFieldPress08Path, 0.8f, 40f);
        CreateBoidsHashTwoTeamsFieldPressureAsset(BoidsHashTwoTeamsFieldPress10Path, 1.0f, 40f);
        CreateBoidsHashTwoTeamsFieldScene(BoidsHashTwoTeamsFieldP08Scene, BoidsHashTwoTeamsFieldPress08Path);
        CreateBoidsHashTwoTeamsFieldScene(BoidsHashTwoTeamsFieldP10Scene, BoidsHashTwoTeamsFieldPress10Path);
        EnableInBuild(BoidsHashTwoTeamsFieldP08Scene, BoidsHashTwoTeamsFieldP10Scene);
        AssetDatabase.SaveAssets();
        Debug.Log("M3D: created Boids hash field pressure assets and scenes.");
    }

    [MenuItem("Tools/M3D/Create Boids Hash Field Pressure Presets")]
    public static void CreateBoidsHashFieldPressurePresets()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        CreateBoidsHashTwoTeamsFieldPressureAsset(BoidsHashTwoTeamsFieldPressG25Path, 0.8f, 25f);
        CreateBoidsHashTwoTeamsFieldPressureAsset(BoidsHashTwoTeamsFieldPressMixPath, 2.5f, 12f);
        CreateBoidsHashTwoTeamsFieldScene(BoidsHashTwoTeamsFieldPG25Scene, BoidsHashTwoTeamsFieldPressG25Path);
        CreateBoidsHashTwoTeamsFieldScene(BoidsHashTwoTeamsFieldPMixScene, BoidsHashTwoTeamsFieldPressMixPath);
        EnableInBuild(BoidsHashTwoTeamsFieldPG25Scene, BoidsHashTwoTeamsFieldPMixScene);
        AssetDatabase.SaveAssets();
        Debug.Log("M3D: created Boids hash field pressure droplet and mix assets and scenes.");
    }

    [MenuItem("Tools/M3D/Create Boids Hash P400c Pressure Effects")]
    public static void CreateBoidsHashP400cPressureEffects()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        CreateBoidsHashP400cFieldPressureAsset(BoidsHashP400cFieldPressK1Path, refreshInterval: 1);
        CreateBoidsHashP400cFieldPressureAsset(BoidsHashP400cFieldPressK3Path, refreshInterval: 3);
        CreateBoidsHashP400cFieldForceScene(BoidsHashP400cFieldPressK1Scene, BoidsHashP400cFieldPressK1Path);
        CreateBoidsHashP400cFieldForceScene(BoidsHashP400cFieldPressK3Scene, BoidsHashP400cFieldPressK3Path);
        EnableInBuild(BoidsHashP400cFieldPressK1Scene, BoidsHashP400cFieldPressK3Scene);
        AssetDatabase.SaveAssets();
        Debug.Log("M3D: created P400c field pressure K1 and K3 assets and scenes.");
    }

    [MenuItem("Tools/M3D/Create Boids Hash G1 Experiment Effects")]
    public static void CreateBoidsHashG1ExperimentEffects()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        const int perTeam = 200000;
        CreateG1ExperimentAsset(
            EffectsFolder + "/Boids_hash_P400c_field_press_K1_Mb1.asset",
            refreshInterval: 1,
            FieldRepeatReadPattern.OneTexel,
            repeatSpan: 1,
            sorted: false);
        CreateG1ExperimentAsset(
            EffectsFolder + "/Boids_hash_P400c_field_press_K1_Mb2.asset",
            refreshInterval: 1,
            FieldRepeatReadPattern.LinearById,
            repeatSpan: 1,
            sorted: false);
        CreateG1ExperimentAsset(
            EffectsFolder + "/Boids_hash_P400c_field_press_K1_Mb3.asset",
            refreshInterval: 1,
            FieldRepeatReadPattern.Span,
            repeatSpan: 4096,
            sorted: false);
        CreateG1ExperimentAsset(
            EffectsFolder + "/Boids_hash_P400c_field_press_K1_Mb4.asset",
            refreshInterval: 1,
            FieldRepeatReadPattern.Span,
            repeatSpan: 16384,
            sorted: false);
        CreateG1ExperimentAsset(
            EffectsFolder + "/Boids_hash_P400c_field_press_K1_Sorted.asset",
            refreshInterval: 1,
            FieldRepeatReadPattern.Normal,
            repeatSpan: 1,
            sorted: true);
        CreateG1ExperimentAsset(
            EffectsFolder + "/Boids_hash_P400c_field_press_K3_Sorted.asset",
            refreshInterval: 3,
            FieldRepeatReadPattern.Normal,
            repeatSpan: 1,
            sorted: true);

        string[] scenes =
        {
            "Assets/Scenes/Boids_Hash_P400c_Field_Press_K1_Mb1.unity",
            "Assets/Scenes/Boids_Hash_P400c_Field_Press_K1_Mb2.unity",
            "Assets/Scenes/Boids_Hash_P400c_Field_Press_K1_Mb3.unity",
            "Assets/Scenes/Boids_Hash_P400c_Field_Press_K1_Mb4.unity",
            "Assets/Scenes/Boids_Hash_P400c_Field_Press_K1_Sorted.unity",
            "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3_Sorted.unity",
        };
        string[] assets =
        {
            EffectsFolder + "/Boids_hash_P400c_field_press_K1_Mb1.asset",
            EffectsFolder + "/Boids_hash_P400c_field_press_K1_Mb2.asset",
            EffectsFolder + "/Boids_hash_P400c_field_press_K1_Mb3.asset",
            EffectsFolder + "/Boids_hash_P400c_field_press_K1_Mb4.asset",
            EffectsFolder + "/Boids_hash_P400c_field_press_K1_Sorted.asset",
            EffectsFolder + "/Boids_hash_P400c_field_press_K3_Sorted.asset",
        };
        string[] names =
        {
            "M3D Boids Hash P400c Press K1 Mb1",
            "M3D Boids Hash P400c Press K1 Mb2",
            "M3D Boids Hash P400c Press K1 Mb3",
            "M3D Boids Hash P400c Press K1 Mb4",
            "M3D Boids Hash P400c Press K1 Sorted",
            "M3D Boids Hash P400c Press K3 Sorted",
        };
        for (int i = 0; i < scenes.Length; i++)
        {
            CreateScaledScene(scenes[i], assets[i], P400cCameraSize, names[i]);
        }

        EnableInBuild(scenes);
        AssetDatabase.SaveAssets();
        Debug.Log("M3D: created G1 experiment assets and scenes. perTeam=" + perTeam);
    }

    [MenuItem("Tools/M3D/Create Boids Hash G2 Effects")]
    public static void CreateBoidsHashG2Effects()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        CreateG2SmallAsset(EffectsFolder + "/Boids_hash_2teams_field_press_g25_u2.asset", 2, 1);
        CreateG2SmallAsset(EffectsFolder + "/Boids_hash_2teams_field_press_g25_r2.asset", 1, 2);
        CreateG2SmallAsset(EffectsFolder + "/Boids_hash_2teams_field_press_g25_u2r2.asset", 2, 2);
        CreateBoidsHashTwoTeamsFieldScene(
            "Assets/Scenes/Boids_Hash_2Teams_Field_P_G25_U2.unity",
            EffectsFolder + "/Boids_hash_2teams_field_press_g25_u2.asset");
        CreateBoidsHashTwoTeamsFieldScene(
            "Assets/Scenes/Boids_Hash_2Teams_Field_P_G25_R2.unity",
            EffectsFolder + "/Boids_hash_2teams_field_press_g25_r2.asset");
        CreateBoidsHashTwoTeamsFieldScene(
            "Assets/Scenes/Boids_Hash_2Teams_Field_P_G25_U2R2.unity",
            EffectsFolder + "/Boids_hash_2teams_field_press_g25_u2r2.asset");

        CreateG2P400Asset(
            EffectsFolder + "/Boids_hash_P400c_field_press_K3_U2R2.asset",
            refresh: 3, grid: 2, interleave: 2, collectSorted: false, scatterSorted: false);
        CreateG2P400Asset(
            EffectsFolder + "/Boids_hash_P400c_field_press_K3_U2.asset",
            refresh: 3, grid: 2, interleave: 1, collectSorted: false, scatterSorted: false);
        CreateG2P400Asset(
            EffectsFolder + "/Boids_hash_P400c_field_press_K3_R2.asset",
            refresh: 3, grid: 1, interleave: 2, collectSorted: false, scatterSorted: false);
        CreateG2P400Asset(
            EffectsFolder + "/Boids_hash_P400c_field_press_K1_SortedCollect.asset",
            refresh: 1, grid: 1, interleave: 1, collectSorted: true, scatterSorted: false);
        CreateG2P400Asset(
            EffectsFolder + "/Boids_hash_P400c_field_press_K1_SortedScatter.asset",
            refresh: 1, grid: 1, interleave: 1, collectSorted: false, scatterSorted: true);

        string[] p400Scenes =
        {
            "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3_U2R2.unity",
            "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3_U2.unity",
            "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3_R2.unity",
            "Assets/Scenes/Boids_Hash_P400c_Field_Press_K1_SortedCollect.unity",
            "Assets/Scenes/Boids_Hash_P400c_Field_Press_K1_SortedScatter.unity",
        };
        string[] p400Assets =
        {
            EffectsFolder + "/Boids_hash_P400c_field_press_K3_U2R2.asset",
            EffectsFolder + "/Boids_hash_P400c_field_press_K3_U2.asset",
            EffectsFolder + "/Boids_hash_P400c_field_press_K3_R2.asset",
            EffectsFolder + "/Boids_hash_P400c_field_press_K1_SortedCollect.asset",
            EffectsFolder + "/Boids_hash_P400c_field_press_K1_SortedScatter.asset",
        };
        string[] p400Names =
        {
            "M3D Boids Hash P400c Press K3 U2R2",
            "M3D Boids Hash P400c Press K3 U2",
            "M3D Boids Hash P400c Press K3 R2",
            "M3D Boids Hash P400c Press K1 SortedCollect",
            "M3D Boids Hash P400c Press K1 SortedScatter",
        };
        for (int i = 0; i < p400Scenes.Length; i++)
        {
            CreateScaledScene(p400Scenes[i], p400Assets[i], P400cCameraSize, p400Names[i]);
        }

        var scenes = new System.Collections.Generic.List<string>
        {
            "Assets/Scenes/Boids_Hash_2Teams_Field_P_G25_U2.unity",
            "Assets/Scenes/Boids_Hash_2Teams_Field_P_G25_R2.unity",
            "Assets/Scenes/Boids_Hash_2Teams_Field_P_G25_U2R2.unity",
        };
        scenes.AddRange(p400Scenes);
        CreateG2Scaled(0.875f, "306k", scenes);
        CreateG2Scaled(1.125f, "506k", scenes);
        EnableInBuild(scenes.ToArray());
        AssetDatabase.SaveAssets();
        Debug.Log("M3D: created G2 assets and scenes (" + scenes.Count + ").");
    }

    private static void CreateG2Scaled(float scale, string label, System.Collections.Generic.List<string> scenes)
    {
        float world = 224f * scale;
        float extent = world * 0.5f;
        int perTeam = Mathf.RoundToInt(200000f * scale * scale);
        Vector3 extents = new Vector3(extent, 0f, extent);
        string asset = EffectsFolder + "/Boids_hash_P" + label + "_press_K3_U2R2.asset";
        string scene = "Assets/Scenes/Boids_Hash_P" + label + "_Press_K3_U2R2.unity";
        CreateG2PressAsset(
            asset,
            extents,
            refresh: 3,
            grid: 2,
            interleave: 2,
            collectSorted: false,
            scatterSorted: false,
            perTeam: perTeam,
            spawnRadius: 45f * scale,
            centerX: 55f * scale,
            configureLarge: true);
        CreateScaledScene(scene, asset, 112f * scale, "M3D Boids Hash P" + label + " Press K3 U2R2");
        scenes.Add(scene);
    }

    private static void CreateG2SmallAsset(string path, int grid, int interleave)
    {
        CreateG2PressAsset(
            path,
            new Vector3(45f, 0f, 45f),
            refresh: 3,
            grid: grid,
            interleave: interleave,
            collectSorted: false,
            scatterSorted: false,
            perTeam: 0,
            spawnRadius: 0f,
            centerX: 0f,
            configureLarge: false);
    }

    private static void CreateG2P400Asset(
        string path,
        int refresh,
        int grid,
        int interleave,
        bool collectSorted,
        bool scatterSorted)
    {
        CreateG2PressAsset(
            path,
            P400cExtents,
            refresh,
            grid,
            interleave,
            collectSorted,
            scatterSorted,
            perTeam: 0,
            spawnRadius: 0f,
            centerX: 0f,
            configureLarge: true);
    }

    private static void CreateG2PressAsset(
        string path,
        Vector3 extents,
        int refresh,
        int grid,
        int interleave,
        bool collectSorted,
        bool scatterSorted,
        int perTeam,
        float spawnRadius,
        float centerX,
        bool configureLarge)
    {
        EffectAsset existing = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        bool hash = collectSorted || scatterSorted;
        var chain = new System.Collections.Generic.List<SimPass>();
        if (hash)
        {
            chain.Add(new BuildSpatialHashPass
            {
                Center = Vector3.zero,
                Extents = extents,
                MinCellSize = 1f,
                Wrap = true,
                RefreshInterval = refresh,
            });
        }

        chain.Add(new FieldNeighborCollectPass
        {
            Mode = FieldCollectMode.Scatter,
            Center = Vector3.zero,
            Extents = extents,
            TexelSize = 1f,
            RefreshInterval = refresh,
            SortedOrder = collectSorted,
        });
        chain.Add(new FieldNeighborConvolvePass());
        chain.Add(new ClearVelocityPass());
        chain.Add(new FieldNeighborForcePass
        {
            Center = Vector3.zero,
            Extents = extents,
            TexelSize = 1f,
            SortedOrder = false,
        });
        chain.Add(new FieldDensityPressurePass
        {
            Center = Vector3.zero,
            Extents = extents,
            PressureTexel = 0.25f,
            Weight = 0.8f,
            G0 = 25f,
            Jitter = true,
            JitterSeed = 1,
            SortedOrder = false,
            ScatterSorted = scatterSorted,
            GridUpdateInterval = grid,
            ForceInterleave = interleave,
        });
        chain.Add(new TeamHeadingSteerPass());
        chain.Add(new IntegratePass());
        chain.Add(new BoxBoundsPass
        {
            Center = Vector3.zero,
            Extents = extents,
            Behaviour = BoundsBehaviour.Wrap,
        });
        chain.Add(new HeadingToValuePass());
        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        asset.EditorConfigure(DataSourceKind.Swarm, configureLarge ? P400cSimulationSpeed : 1f, chain.ToArray());
        if (configureLarge)
        {
            ConfigureP400cSource(asset);
            if (perTeam > 0)
            {
                ApplyScaledSource(asset, perTeam, spawnRadius, centerX, P400cParticleSize);
            }
        }
        else
        {
            ConfigureTwoTeamsFieldSource(asset);
        }

        AssetDatabase.CreateAsset(asset, path);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    [MenuItem("Tools/M3D/Create Boids Hash G3 Effects")]
    public static void CreateBoidsHashG3Effects()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        CreateG3Field("Hash", hashRefresh: 3, diagnosticUnused: true, conditionalWrap: false, collectSorted: false, scatterSorted: false);
        CreateG3Field("HashCW", hashRefresh: 3, diagnosticUnused: true, conditionalWrap: true, collectSorted: false, scatterSorted: false);
        CreateG3Field("SortC", hashRefresh: 3, diagnosticUnused: false, conditionalWrap: false, collectSorted: true, scatterSorted: false);
        CreateG3Field("SortCP", hashRefresh: 3, diagnosticUnused: false, conditionalWrap: false, collectSorted: true, scatterSorted: true);
        CreateG3Field("SortCP_H6", hashRefresh: 6, diagnosticUnused: false, conditionalWrap: false, collectSorted: true, scatterSorted: true);
        CreateG3Field("SortCP_H12", hashRefresh: 12, diagnosticUnused: false, conditionalWrap: false, collectSorted: true, scatterSorted: true);
        CreateG3Field("SortCP_CW", hashRefresh: 3, diagnosticUnused: false, conditionalWrap: true, collectSorted: true, scatterSorted: true);
        CreateG3Base();
        CreateG3Scaled(0.875f, "306k");
        CreateG3Scaled(1.125f, "506k");

        EnableInBuild(
            "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3_U2R2_Hash.unity",
            "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3_U2R2_HashCW.unity",
            "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3_U2R2_SortC.unity",
            "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3_U2R2_SortCP.unity",
            "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3_U2R2_SortCP_H6.unity",
            "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3_U2R2_SortCP_H12.unity",
            "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3_U2R2_SortCP_CW.unity",
            "Assets/Scenes/Boids_Hash_P400c_BaseCW.unity",
            "Assets/Scenes/Boids_Hash_P306k_Press_K3_U2R2_SortCP.unity",
            "Assets/Scenes/Boids_Hash_P506k_Press_K3_U2R2_SortCP.unity");
        AssetDatabase.SaveAssets();
        Debug.Log("M3D: created G3 assets and scenes.");
    }

    private static void CreateG3Field(
        string suffix,
        int hashRefresh,
        bool diagnosticUnused,
        bool conditionalWrap,
        bool collectSorted,
        bool scatterSorted)
    {
        string asset = EffectsFolder + "/Boids_hash_P400c_field_press_K3_U2R2_" + suffix + ".asset";
        string scene = "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3_U2R2_" + suffix + ".unity";
        CreateG3PressAsset(
            asset, P400cExtents, hashRefresh, diagnosticUnused, conditionalWrap, collectSorted, scatterSorted,
            perTeam: 0, spawnRadius: 0f, centerX: 0f);
        CreateScaledScene(scene, asset, P400cCameraSize, "M3D Boids Hash P400c Press K3 U2R2 " + suffix);
    }

    private static void CreateG3Scaled(float scale, string label)
    {
        float world = 224f * scale;
        float extent = world * 0.5f;
        int perTeam = Mathf.RoundToInt(200000f * scale * scale);
        Vector3 extents = new Vector3(extent, 0f, extent);
        string asset = EffectsFolder + "/Boids_hash_P" + label + "_press_K3_U2R2_SortCP.asset";
        string scene = "Assets/Scenes/Boids_Hash_P" + label + "_Press_K3_U2R2_SortCP.unity";
        CreateG3PressAsset(
            asset, extents, hashRefresh: 3, diagnosticUnused: false, conditionalWrap: false,
            collectSorted: true, scatterSorted: true, perTeam, 45f * scale, 55f * scale);
        CreateScaledScene(scene, asset, 112f * scale, "M3D Boids Hash P" + label + " Press K3 U2R2 SortCP");
    }

    private static void CreateG3Base()
    {
        const string path = EffectsFolder + "/Boids_hash_P400c_BaseCW.asset";
        EffectAsset existing = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        BuildSpatialHashPass hash = new BuildSpatialHashPass
        {
            MinCellSize = 3f,
            UseConditionalWrap = true,
        };
        BoxBoundsPass box = new BoxBoundsPass();
        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        asset.EditorConfigure(
            DataSourceKind.Swarm,
            P400cSimulationSpeed,
            new SimPass[]
            {
                hash,
                new ClearVelocityPass(),
                new BoidNeighborForcePass { MaxNeighbors = 48, CountCapHits = false },
                new TeamHeadingSteerPass(),
                new IntegratePass(),
                box,
                new HeadingToValuePass(),
            });
        ConfigureP400cSource(asset);
        ApplyP400cWorld(hash, box);
        AssetDatabase.CreateAsset(asset, path);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
        CreateBoidsHashP400cScene("Assets/Scenes/Boids_Hash_P400c_BaseCW.unity", path, "M3D Boids Hash P400c BaseCW");
    }

    private static void CreateG3PressAsset(
        string path,
        Vector3 extents,
        int hashRefresh,
        bool diagnosticUnused,
        bool conditionalWrap,
        bool collectSorted,
        bool scatterSorted,
        int perTeam,
        float spawnRadius,
        float centerX)
    {
        EffectAsset existing = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        var chain = new System.Collections.Generic.List<SimPass>
        {
            new BuildSpatialHashPass
            {
                Center = Vector3.zero,
                Extents = extents,
                MinCellSize = 1f,
                Wrap = true,
                RefreshInterval = hashRefresh,
                DiagnosticUnused = diagnosticUnused,
                UseConditionalWrap = conditionalWrap,
            },
            new FieldNeighborCollectPass
            {
                Mode = FieldCollectMode.Scatter,
                Center = Vector3.zero,
                Extents = extents,
                TexelSize = 1f,
                RefreshInterval = 3,
                SortedOrder = collectSorted,
            },
            new FieldNeighborConvolvePass(),
            new ClearVelocityPass(),
            new FieldNeighborForcePass
            {
                Center = Vector3.zero,
                Extents = extents,
                TexelSize = 1f,
                SortedOrder = false,
            },
            new FieldDensityPressurePass
            {
                Center = Vector3.zero,
                Extents = extents,
                PressureTexel = 0.25f,
                Weight = 0.8f,
                G0 = 25f,
                Jitter = true,
                JitterSeed = 1,
                SortedOrder = false,
                ScatterSorted = scatterSorted,
                GridUpdateInterval = 2,
                ForceInterleave = 2,
            },
            new TeamHeadingSteerPass(),
            new IntegratePass(),
            new BoxBoundsPass
            {
                Center = Vector3.zero,
                Extents = extents,
                Behaviour = BoundsBehaviour.Wrap,
            },
            new HeadingToValuePass(),
        };
        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        asset.EditorConfigure(DataSourceKind.Swarm, P400cSimulationSpeed, chain.ToArray());
        ConfigureP400cSource(asset);
        if (perTeam > 0)
        {
            ApplyScaledSource(asset, perTeam, spawnRadius, centerX, P400cParticleSize);
        }

        AssetDatabase.CreateAsset(asset, path);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    [MenuItem("Tools/M3D/Create Boids Hash Final Effects")]
    public static void CreateBoidsHashFinalEffects()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        const float particleSize = 0.25f;
        CreateG4PressAsset(
            EffectsFolder + "/Boids_hash_P400c_field_press_final.asset",
            P400cExtents,
            perTeam: 0,
            spawnRadius: 0f,
            centerX: 0f,
            large: true,
            particleSize);
        CreateScaledScene(
            "Assets/Scenes/Boids_Hash_P400c_Field_Press_Final.unity",
            EffectsFolder + "/Boids_hash_P400c_field_press_final.asset",
            P400cCameraSize,
            "M3D Boids Hash P400c Field Press Final");

        CreateG4PressAsset(
            EffectsFolder + "/Boids_hash_2teams_field_press_final.asset",
            new Vector3(45f, 0f, 45f),
            perTeam: 0,
            spawnRadius: 0f,
            centerX: 0f,
            large: false,
            particleSize);
        CreateG4SmallScene(
            "Assets/Scenes/Boids_Hash_2Teams_Field_P_Final.unity",
            EffectsFolder + "/Boids_hash_2teams_field_press_final.asset");

        CreateG4Scaled(1.0625f, "451k", 225781, particleSize);
        CreateG4Scaled(1.125f, "506k", 253125, particleSize);
        const float scale522 = 8f / 7f;
        CreateG4PressAsset(
            EffectsFolder + "/Boids_hash_P522k_press_final.asset",
            new Vector3(128f, 0f, 128f),
            261224,
            45f * scale522,
            55f * scale522,
            large: true,
            particleSize);
        CreateScaledScene(
            "Assets/Scenes/Boids_Hash_P522k_Press_Final.unity",
            EffectsFolder + "/Boids_hash_P522k_press_final.asset",
            128f,
            "M3D Boids Hash P522k Press Final");

        EnableInBuild(
            "Assets/Scenes/Boids_Hash_P400c_Field_Press_Final.unity",
            "Assets/Scenes/Boids_Hash_2Teams_Field_P_Final.unity",
            "Assets/Scenes/Boids_Hash_P451k_Press_Final.unity",
            "Assets/Scenes/Boids_Hash_P506k_Press_Final.unity",
            "Assets/Scenes/Boids_Hash_P522k_Press_Final.unity");
        AssetDatabase.SaveAssets();
        Debug.Log("M3D: created final assets and scenes.");
    }

    private static void CreateG4Scaled(float scale, string label, int perTeam, float particleSize)
    {
        float extent = 112f * scale;
        CreateG4PressAsset(
            EffectsFolder + "/Boids_hash_P" + label + "_press_final.asset",
            new Vector3(extent, 0f, extent),
            perTeam,
            45f * scale,
            55f * scale,
            large: true,
            particleSize);
        CreateScaledScene(
            "Assets/Scenes/Boids_Hash_P" + label + "_Press_Final.unity",
            EffectsFolder + "/Boids_hash_P" + label + "_press_final.asset",
            112f * scale,
            "M3D Boids Hash P" + label + " Press Final");
    }

    private static void CreateG4PressAsset(
        string path,
        Vector3 extents,
        int perTeam,
        float spawnRadius,
        float centerX,
        bool large,
        float particleSize)
    {
        EffectAsset existing = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        var chain = new System.Collections.Generic.List<SimPass>
        {
            new BuildSpatialHashPass
            {
                Center = Vector3.zero,
                Extents = extents,
                MinCellSize = 1f,
                Wrap = true,
                RefreshInterval = 12,
                DiagnosticUnused = false,
                UseConditionalWrap = false,
            },
            new FieldNeighborCollectPass
            {
                Mode = FieldCollectMode.Scatter,
                Center = Vector3.zero,
                Extents = extents,
                TexelSize = 1f,
                RefreshInterval = 3,
                SortedOrder = true,
            },
            new FieldNeighborConvolvePass(),
            new ClearVelocityPass(),
            new FieldNeighborForcePass
            {
                Center = Vector3.zero,
                Extents = extents,
                TexelSize = 1f,
                SortedOrder = false,
            },
            new FieldDensityPressurePass
            {
                Center = Vector3.zero,
                Extents = extents,
                PressureTexel = 0.25f,
                Weight = 0.8f,
                G0 = 25f,
                Jitter = true,
                JitterSeed = 1,
                SortedOrder = false,
                ScatterSorted = true,
                GridUpdateInterval = 2,
                ForceInterleave = 2,
            },
            new TeamHeadingSteerPass(),
            new IntegratePass(),
            new BoxBoundsPass
            {
                Center = Vector3.zero,
                Extents = extents,
                Behaviour = BoundsBehaviour.Wrap,
            },
            new HeadingToValuePass(),
        };
        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        asset.EditorConfigure(DataSourceKind.Swarm, large ? P400cSimulationSpeed : 1f, chain.ToArray());
        if (large)
        {
            ConfigureP400cSource(asset);
            if (perTeam > 0)
            {
                ApplyScaledSource(asset, perTeam, spawnRadius, centerX, particleSize);
            }
        }
        else
        {
            ConfigureTwoTeamsFieldSource(asset);
        }

        SerializedObject so = new SerializedObject(asset);
        so.FindProperty("particleSize").floatValue = particleSize;
        so.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.CreateAsset(asset, path);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static void CreateG4SmallScene(string scenePath, string assetPath)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Camera camera = Camera.main;
        if (camera != null)
        {
            camera.orthographic = true;
            camera.orthographicSize = 46f;
            camera.transform.SetPositionAndRotation(new Vector3(0f, 40f, 0f), Quaternion.Euler(90f, 0f, 0f));
        }

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(assetPath);
        GameObject host = new GameObject("M3D Boids Hash 2 Teams Field P Final");
        SimulationWorld world = host.AddComponent<SimulationWorld>();
        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = asset;
        worldSo.FindProperty("visualEffect").objectReferenceValue = null;
        worldSo.FindProperty("inputRouter").objectReferenceValue = null;
        EnsurePassLibrary(worldSo.FindProperty("passLibrary"));
        worldSo.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.SaveScene(scene, scenePath);
    }

    private static void CreateG1ExperimentAsset(
        string path,
        int refreshInterval,
        FieldRepeatReadPattern pattern,
        int repeatSpan,
        bool sorted)
    {
        EffectAsset existing = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        FieldNeighborCollectPass collect = new FieldNeighborCollectPass
        {
            Mode = FieldCollectMode.Scatter,
            Center = Vector3.zero,
            Extents = P400cExtents,
            TexelSize = 1f,
            RefreshInterval = refreshInterval,
        };
        BoxBoundsPass box = new BoxBoundsPass
        {
            Center = Vector3.zero,
            Extents = P400cExtents,
            Behaviour = BoundsBehaviour.Wrap,
        };
        var force = new FieldNeighborForcePass
        {
            Center = Vector3.zero,
            Extents = P400cExtents,
            TexelSize = 1f,
            RepeatReadPattern = pattern,
            RepeatSpan = repeatSpan,
            SortedOrder = sorted,
        };
        var pressure = new FieldDensityPressurePass
        {
            Center = Vector3.zero,
            Extents = P400cExtents,
            PressureTexel = 0.25f,
            Weight = 0.8f,
            G0 = 25f,
            Jitter = true,
            JitterSeed = 1,
            SortedOrder = sorted,
        };
        var chain = new System.Collections.Generic.List<SimPass>();
        if (sorted)
        {
            chain.Add(new BuildSpatialHashPass
            {
                Center = Vector3.zero,
                Extents = P400cExtents,
                MinCellSize = 1f,
                Wrap = true,
                RefreshInterval = refreshInterval,
            });
        }

        chain.Add(collect);
        chain.Add(new FieldNeighborConvolvePass());
        chain.Add(new ClearVelocityPass());
        chain.Add(force);
        chain.Add(pressure);
        chain.Add(new TeamHeadingSteerPass());
        chain.Add(new IntegratePass());
        chain.Add(box);
        chain.Add(new HeadingToValuePass());
        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        asset.EditorConfigure(DataSourceKind.Swarm, P400cSimulationSpeed, chain.ToArray());
        ConfigureP400cSource(asset);
        AssetDatabase.CreateAsset(asset, path);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    [MenuItem("Tools/M3D/Create Boids Hash Scaled Effects")]
    public static void CreateBoidsHashScaledEffects()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogError("M3D: scaled effects cancelled.");
            return;
        }

        var scenePaths = new System.Collections.Generic.List<string>();
        float[] scales = { 0.375f, 0.5f, 0.625f, 0.75f, 0.875f };
        string[] scaleLabels = { "56k", "100k", "156k", "225k", "306k" };
        for (int i = 0; i < scales.Length; i++)
        {
            float s = scales[i];
            string label = scaleLabels[i];
            float world = 224f * s;
            float extent = world * 0.5f;
            int perTeam = Mathf.RoundToInt(200000f * s * s);
            float spawnRadius = 45f * s;
            float centerX = 55f * s;
            Vector3 extents = new Vector3(extent, 0f, extent);

            string baseAsset = EffectsFolder + "/Boids_hash_P" + label + "_base.asset";
            string pressAsset = EffectsFolder + "/Boids_hash_P" + label + "_press_K3.asset";
            string baseScene = "Assets/Scenes/Boids_Hash_P" + label + "_Base.unity";
            string pressScene = "Assets/Scenes/Boids_Hash_P" + label + "_Press_K3.unity";

            CreateScaledBaseAsset(baseAsset, extents, perTeam, spawnRadius, centerX);
            CreateScaledPressK3Asset(pressAsset, extents, perTeam, spawnRadius, centerX, particleSize: P400cParticleSize);
            CreateScaledScene(baseScene, baseAsset, extent, "M3D Boids Hash P" + label + " Base");
            CreateScaledScene(pressScene, pressAsset, extent, "M3D Boids Hash P" + label + " Press K3");
            scenePaths.Add(baseScene);
            scenePaths.Add(pressScene);
        }

        int[] fixedNs = { 100000, 200000, 300000 };
        string[] fixedLabels = { "100k", "200k", "300k" };
        for (int i = 0; i < fixedNs.Length; i++)
        {
            int total = fixedNs[i];
            string label = fixedLabels[i];
            string pressAsset = EffectsFolder + "/Boids_hash_W224_" + label + "_press_K3.asset";
            string pressScene = "Assets/Scenes/Boids_Hash_W224_" + label + "_Press_K3.unity";
            CreateScaledPressK3Asset(
                pressAsset,
                P400cExtents,
                total / 2,
                spawnRadius: 45f,
                centerX: 55f,
                particleSize: P400cParticleSize);
            CreateScaledScene(pressScene, pressAsset, P400cCameraSize, "M3D Boids Hash W224 " + label + " Press K3");
            scenePaths.Add(pressScene);
        }

        string size025Asset = EffectsFolder + "/Boids_hash_P400c_field_press_K3_s025.asset";
        string size0125Asset = EffectsFolder + "/Boids_hash_P400c_field_press_K3_s0125.asset";
        string size025Scene = "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3_S025.unity";
        string size0125Scene = "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3_S0125.unity";
        CreateScaledPressK3Asset(
            size025Asset, P400cExtents, 200000, spawnRadius: 45f, centerX: 55f, particleSize: 0.25f);
        CreateScaledPressK3Asset(
            size0125Asset, P400cExtents, 200000, spawnRadius: 45f, centerX: 55f, particleSize: 0.125f);
        CreateScaledScene(size025Scene, size025Asset, P400cCameraSize, "M3D Boids Hash P400c Press K3 S025");
        CreateScaledScene(size0125Scene, size0125Asset, P400cCameraSize, "M3D Boids Hash P400c Press K3 S0125");
        scenePaths.Add(size025Scene);
        scenePaths.Add(size0125Scene);

        EnableInBuild(scenePaths.ToArray());
        AssetDatabase.SaveAssets();
        Debug.Log("M3D: created scaled C/W and particle-size probe assets and scenes (" + scenePaths.Count + ").");
    }

    private static void CreateScaledBaseAsset(
        string path,
        Vector3 extents,
        int perTeam,
        float spawnRadius,
        float centerX)
    {
        EffectAsset existing = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        BuildSpatialHashPass hash = new BuildSpatialHashPass { MinCellSize = 3f };
        BoxBoundsPass box = new BoxBoundsPass();
        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        asset.EditorConfigure(
            DataSourceKind.Swarm,
            P400cSimulationSpeed,
            new SimPass[]
            {
                hash,
                new ClearVelocityPass(),
                new BoidNeighborForcePass { MaxNeighbors = 48, CountCapHits = false },
                new TeamHeadingSteerPass(),
                new IntegratePass(),
                box,
                new HeadingToValuePass(),
            });
        ConfigureP400cSource(asset);
        ApplyScaledSource(asset, perTeam, spawnRadius, centerX, P400cParticleSize);
        hash.Center = Vector3.zero;
        hash.Extents = extents;
        hash.Wrap = true;
        box.Center = Vector3.zero;
        box.Extents = extents;
        box.Behaviour = BoundsBehaviour.Wrap;

        AssetDatabase.CreateAsset(asset, path);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static void CreateScaledPressK3Asset(
        string path,
        Vector3 extents,
        int perTeam,
        float spawnRadius,
        float centerX,
        float particleSize)
    {
        EffectAsset existing = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        FieldNeighborCollectPass collect = new FieldNeighborCollectPass
        {
            Mode = FieldCollectMode.Scatter,
            Center = Vector3.zero,
            Extents = extents,
            TexelSize = 1f,
            RefreshInterval = 3,
        };
        BoxBoundsPass box = new BoxBoundsPass
        {
            Center = Vector3.zero,
            Extents = extents,
            Behaviour = BoundsBehaviour.Wrap,
        };
        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        asset.EditorConfigure(
            DataSourceKind.Swarm,
            P400cSimulationSpeed,
            new SimPass[]
            {
                collect,
                new FieldNeighborConvolvePass(),
                new ClearVelocityPass(),
                new FieldNeighborForcePass
                {
                    Center = Vector3.zero,
                    Extents = extents,
                    TexelSize = 1f,
                },
                new FieldDensityPressurePass
                {
                    Center = Vector3.zero,
                    Extents = extents,
                    PressureTexel = 0.25f,
                    Weight = 0.8f,
                    G0 = 25f,
                    Jitter = true,
                    JitterSeed = 1,
                },
                new TeamHeadingSteerPass(),
                new IntegratePass(),
                box,
                new HeadingToValuePass(),
            });
        ConfigureP400cSource(asset);
        ApplyScaledSource(asset, perTeam, spawnRadius, centerX, particleSize);

        AssetDatabase.CreateAsset(asset, path);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static void ApplyScaledSource(
        EffectAsset asset,
        int perTeam,
        float spawnRadius,
        float centerX,
        float particleSize)
    {
        SwarmSource swarm = (SwarmSource)asset.ResolveSource();
        swarm.Spawns[0].Count = perTeam;
        swarm.Spawns[0].Center = new Vector2(-centerX, 0f);
        swarm.Spawns[0].Radius = spawnRadius;
        swarm.Spawns[1].Count = perTeam;
        swarm.Spawns[1].Center = new Vector2(centerX, 0f);
        swarm.Spawns[1].Radius = spawnRadius;

        SerializedObject so = new SerializedObject(asset);
        so.FindProperty("particleSize").floatValue = particleSize;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void CreateScaledScene(string scenePath, string assetPath, float cameraSize, string hostName)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Camera camera = Camera.main;
        if (camera == null)
        {
            throw new System.InvalidOperationException("M3D: scaled scene has no main camera.");
        }

        ConfigureP400cCamera(camera);
        camera.orthographicSize = cameraSize;
        camera.gameObject.AddComponent<FPSDisplay>();

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(assetPath);
        GameObject host = new GameObject(hostName);
        SimulationWorld world = host.AddComponent<SimulationWorld>();
        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = asset;
        worldSo.FindProperty("visualEffect").objectReferenceValue = null;
        worldSo.FindProperty("inputRouter").objectReferenceValue = null;
        EnsurePassLibrary(worldSo.FindProperty("passLibrary"));
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, scenePath);
    }

    private static void EnableInBuild(params string[] scenePaths)
    {
        var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        for (int i = 0; i < scenePaths.Length; i++)
        {
            string path = scenePaths[i];
            bool found = false;
            for (int s = 0; s < scenes.Count; s++)
            {
                if (scenes[s].path == path)
                {
                    scenes[s] = new EditorBuildSettingsScene(path, true);
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                scenes.Add(new EditorBuildSettingsScene(path, true));
            }
        }

        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private static void CreateBoidsHashTwoTeamsFieldPressureAsset(string path, float weight, float g0 = 40f)
    {
        EffectAsset existing = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        asset.EditorConfigure(
            DataSourceKind.Swarm,
            1f,
            new SimPass[]
            {
                new FieldNeighborCollectPass
                {
                    Mode = FieldCollectMode.Scatter,
                    Center = Vector3.zero,
                    Extents = new Vector3(45f, 0f, 45f),
                    TexelSize = 1f,
                    RefreshInterval = 3,
                },
                new FieldNeighborConvolvePass(),
                new ClearVelocityPass(),
                new FieldNeighborForcePass
                {
                    Center = Vector3.zero,
                    Extents = new Vector3(45f, 0f, 45f),
                    TexelSize = 1f,
                },
                new FieldDensityPressurePass
                {
                    Center = Vector3.zero,
                    Extents = new Vector3(45f, 0f, 45f),
                    PressureTexel = 0.25f,
                    Weight = weight,
                    G0 = g0,
                    Jitter = true,
                    JitterSeed = 1,
                },
                new TeamHeadingSteerPass(),
                new IntegratePass(),
                new BoxBoundsPass
                {
                    Center = Vector3.zero,
                    Extents = new Vector3(45f, 0f, 45f),
                    Behaviour = BoundsBehaviour.Wrap,
                },
                new HeadingToValuePass(),
            });

        ConfigureTwoTeamsFieldSource(asset);
        AssetDatabase.CreateAsset(asset, path);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static void CreateBoidsHashTwoTeamsFieldAsset(string path, float texelSize = 1f)
    {
        EffectAsset existing = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        asset.EditorConfigure(
            DataSourceKind.Swarm,
            1f,
            new SimPass[]
            {
                new FieldNeighborCollectPass
                {
                    Mode = FieldCollectMode.Scatter,
                    Center = Vector3.zero,
                    Extents = new Vector3(45f, 0f, 45f),
                    TexelSize = texelSize,
                    RefreshInterval = 3,
                },
                new FieldNeighborConvolvePass(),
                new ClearVelocityPass(),
                new FieldNeighborForcePass
                {
                    Center = Vector3.zero,
                    Extents = new Vector3(45f, 0f, 45f),
                    TexelSize = texelSize,
                },
                new TeamHeadingSteerPass(),
                new IntegratePass(),
                new BoxBoundsPass
                {
                    Center = Vector3.zero,
                    Extents = new Vector3(45f, 0f, 45f),
                    Behaviour = BoundsBehaviour.Wrap,
                },
                new HeadingToValuePass(),
            });

        ConfigureTwoTeamsFieldSource(asset);
        AssetDatabase.CreateAsset(asset, path);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static void ConfigureTwoTeamsFieldSource(EffectAsset asset)
    {
        SwarmSource swarm = (SwarmSource)asset.ResolveSource();
        swarm.Seed = 1;
        swarm.JitterDegrees = 0f;
        swarm.Spawns = new System.Collections.Generic.List<SwarmSource.Spawn>
        {
            new SwarmSource.Spawn
            {
                TeamIndex = 0,
                Count = 1500,
                Center = new Vector2(-22f, 0f),
                Radius = 12f,
                InitialDirection = new Vector2(1f, 0f),
            },
            new SwarmSource.Spawn
            {
                TeamIndex = 1,
                Count = 1500,
                Center = new Vector2(22f, 0f),
                Radius = 12f,
                InitialDirection = new Vector2(-1f, 0f),
            },
        };
        asset.SetTeams(new[]
        {
            new TeamProfile
            {
                Name = "RedBlue",
                SeparationRadius = 3f,
                AlignmentRadius = 3f,
                CohesionRadius = 3f,
                InterGroupSeparationMultiplier = 4f,
                SeparationWeight = 1.2f,
                AlignmentWeight = 0.8f,
                CohesionWeight = 0.6f,
                Cruise = 6f,
                Turn = 4f,
                Color = RedBlueGradient(),
            },
            new TeamProfile
            {
                Name = "YellowGreen",
                SeparationRadius = 3f,
                AlignmentRadius = 3f,
                CohesionRadius = 3f,
                InterGroupSeparationMultiplier = 4f,
                SeparationWeight = 1.2f,
                AlignmentWeight = 0.8f,
                CohesionWeight = 0.6f,
                Cruise = 6f,
                Turn = 4f,
                Color = YellowGreenGradient(),
            },
        });

        SerializedObject so = new SerializedObject(asset);
        so.FindProperty("particleSize").floatValue = 0.5f;
        so.FindProperty("particleValueScale").floatValue = 1f;
        so.ApplyModifiedPropertiesWithoutUndo();
        SetField(asset, "particleGradient", DebugFieldQuadSlot.DefaultFireGradient());
    }

    /// <summary>
    /// P8.1-B force preset. The gather/scatter overload stays the A microbench and is not modified.
    /// </summary>
    private static void CreateBoidsHashP400cFieldAsset(string path)
    {
        EffectAsset existing = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        FieldNeighborCollectPass collect = new FieldNeighborCollectPass
        {
            Mode = FieldCollectMode.Scatter,
            Center = Vector3.zero,
            Extents = P400cExtents,
            TexelSize = 1f,
            RefreshInterval = 3,
        };
        BoxBoundsPass box = new BoxBoundsPass();
        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        asset.EditorConfigure(
            DataSourceKind.Swarm,
            P400cSimulationSpeed,
            new SimPass[]
            {
                collect,
                new FieldNeighborConvolvePass(),
                new ClearVelocityPass(),
                new FieldNeighborForcePass
                {
                    Center = Vector3.zero,
                    Extents = P400cExtents,
                    TexelSize = 1f,
                },
                new TeamHeadingSteerPass(),
                new IntegratePass(),
                box,
                new HeadingToValuePass(),
            });
        ConfigureP400cSource(asset);
        box.Center = Vector3.zero;
        box.Extents = P400cExtents;
        box.Behaviour = BoundsBehaviour.Wrap;

        AssetDatabase.CreateAsset(asset, path);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static void CreateBoidsHashP400cFieldPressureAsset(string path, int refreshInterval)
    {
        EffectAsset existing = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        FieldNeighborCollectPass collect = new FieldNeighborCollectPass
        {
            Mode = FieldCollectMode.Scatter,
            Center = Vector3.zero,
            Extents = P400cExtents,
            TexelSize = 1f,
            RefreshInterval = refreshInterval,
        };
        BoxBoundsPass box = new BoxBoundsPass
        {
            Center = Vector3.zero,
            Extents = P400cExtents,
            Behaviour = BoundsBehaviour.Wrap,
        };
        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        asset.EditorConfigure(
            DataSourceKind.Swarm,
            P400cSimulationSpeed,
            new SimPass[]
            {
                collect,
                new FieldNeighborConvolvePass(),
                new ClearVelocityPass(),
                new FieldNeighborForcePass
                {
                    Center = Vector3.zero,
                    Extents = P400cExtents,
                    TexelSize = 1f,
                },
                new FieldDensityPressurePass
                {
                    Center = Vector3.zero,
                    Extents = P400cExtents,
                    PressureTexel = 0.25f,
                    Weight = 0.8f,
                    G0 = 25f,
                    Jitter = true,
                    JitterSeed = 1,
                },
                new TeamHeadingSteerPass(),
                new IntegratePass(),
                box,
                new HeadingToValuePass(),
            });
        ConfigureP400cSource(asset);

        AssetDatabase.CreateAsset(asset, path);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static void CreateBoidsHashTwoTeamsFieldScene(string scenePath, string assetPath)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Camera camera = Camera.main;
        if (camera != null)
        {
            camera.orthographic = true;
            camera.orthographicSize = 46f;
            camera.transform.SetPositionAndRotation(new Vector3(0f, 40f, 0f), Quaternion.Euler(90f, 0f, 0f));
        }

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(assetPath);
        GameObject host = new GameObject("M3D Boids Hash 2 Teams Field");
        SimulationWorld world = host.AddComponent<SimulationWorld>();
        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = asset;
        worldSo.FindProperty("visualEffect").objectReferenceValue = null;
        worldSo.FindProperty("inputRouter").objectReferenceValue = null;
        EnsurePassLibrary(worldSo.FindProperty("passLibrary"));
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, scenePath);
    }

    private static void CreateBoidsHashP400cFieldForceScene(string scenePath, string assetPath)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Camera camera = Camera.main;
        if (camera == null)
        {
            throw new System.InvalidOperationException("M3D: P400c field force scene has no main camera.");
        }

        ConfigureP400cCamera(camera);
        camera.gameObject.AddComponent<FPSDisplay>();

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(assetPath);
        GameObject host = new GameObject("M3D Boids Hash P400c Field");
        SimulationWorld world = host.AddComponent<SimulationWorld>();
        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = asset;
        worldSo.FindProperty("visualEffect").objectReferenceValue = null;
        worldSo.FindProperty("inputRouter").objectReferenceValue = null;
        EnsurePassLibrary(worldSo.FindProperty("passLibrary"));
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, scenePath);
    }

    [MenuItem("Tools/M3D/Create Curl Noise 2D Effect")]
    public static void CreateCurlNoise2DEffect()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.LogError("M3D: Curl Noise 2D scene cancelled; the asset was still written.");
            CreateCurlNoise2DAsset(CurlNoise2DPath);
            return;
        }

        CreateCurlNoise2DAssetAndScene();
        Debug.Log("M3D: created CurlNoise2D asset and CurlNoise2D scene.");
    }

    /// <summary>Writes the asset and scene without the save-scene dialog.</summary>
    public static void CreateCurlNoise2DAssetAndScene()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        CreateCurlNoise2DAsset(CurlNoise2DPath);
        CreateCurlNoise2DScene(CurlNoise2DScene, CurlNoise2DPath);
    }

    private static void CreateCurlNoise2DAsset(string path)
    {
        EffectAsset existing = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        asset.EditorConfigure(
            DataSourceKind.Swarm,
            1f,
            new SimPass[]
            {
                new CurlNoise2DPass { Scale = 0.15f, Amplitude = 6f, Speed = 0.2f },
                new IntegratePass(),
                new BoxBoundsPass
                {
                    Center = Vector3.zero,
                    Extents = new Vector3(32f, 0f, 32f),
                    Behaviour = BoundsBehaviour.Wrap,
                },
            });

        SwarmSource swarm = (SwarmSource)asset.ResolveSource();
        swarm.Seed = 1;
        swarm.Spawns = new System.Collections.Generic.List<SwarmSource.Spawn>
        {
            new SwarmSource.Spawn
            {
                TeamIndex = 0,
                Count = 50000,
                Center = Vector2.zero,
                Radius = 30f,
                InitialDirection = Vector2.right,
            },
        };
        asset.SetTeams(new[]
        {
            new TeamProfile
            {
                Name = "Curl",
                Color = Team0Gradient(),
            },
        });

        SerializedObject so = new SerializedObject(asset);
        so.FindProperty("particleSize").floatValue = 0.2f;
        so.FindProperty("particleValueScale").floatValue = 1f;
        so.FindProperty("particleColorSource").enumValueIndex = (int)ParticleColorSource.Direction;
        so.ApplyModifiedPropertiesWithoutUndo();
        SetField(asset, "particleGradient", DebugFieldQuadSlot.DefaultFireGradient());

        AssetDatabase.CreateAsset(asset, path);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static void CreateCurlNoise2DScene(string scenePath, string assetPath)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Camera camera = Camera.main;
        if (camera != null)
        {
            camera.orthographic = true;
            camera.orthographicSize = 36f;
            camera.transform.SetPositionAndRotation(new Vector3(0f, 40f, 0f), Quaternion.Euler(90f, 0f, 0f));
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.05f, 0.06f, 1f);
        }

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(assetPath);
        GameObject host = new GameObject("M3D Curl Noise 2D");
        SimulationWorld world = host.AddComponent<SimulationWorld>();
        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = asset;
        worldSo.FindProperty("visualEffect").objectReferenceValue = null;
        worldSo.FindProperty("inputRouter").objectReferenceValue = null;
        EnsurePassLibrary(worldSo.FindProperty("passLibrary"));
        worldSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, scenePath);
    }

    private static void SetField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null)
        {
            throw new System.InvalidOperationException("M3D: field '" + name + "' was not found.");
        }

        field.SetValue(target, value);
    }

    private static void EnsurePassLibrary(SerializedProperty library)
    {
        library.arraySize = PassLibraryPaths.Length;
        for (int i = 0; i < PassLibraryPaths.Length; i++)
        {
            library.GetArrayElementAtIndex(i).objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<ComputeShader>(PassLibraryPaths[i]);
        }
    }

    private static void CreateEffect(
        string path,
        int cubeResolution,
        float simulationSpeed,
        FieldDescriptor[] fields,
        DebugFieldQuadSlot[] debugQuads,
        params SimPass[] passes)
    {
        CreateEffect(
            path, cubeResolution, simulationSpeed, DataSourceKind.Cube, fields, debugQuads, passes);
    }

    private static void CreateEffect(
        string path,
        int cubeResolution,
        float simulationSpeed,
        DataSourceKind kind,
        FieldDescriptor[] fields,
        DebugFieldQuadSlot[] debugQuads,
        params SimPass[] passes)
    {
        EffectAsset existing = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        asset.EditorConfigure(kind, simulationSpeed, passes, fields, debugQuads);

        SerializedObject so = new SerializedObject(asset);
        so.FindProperty("cubeSource.resolution").intValue = cubeResolution;
        so.ApplyModifiedPropertiesWithoutUndo();

        AssetDatabase.CreateAsset(asset, path);
        EditorUtility.SetDirty(asset);
    }

    private static readonly string[] SeparationSceneVariants =
    {
        "h016-w08-g25",
        "h016-w12-g25",
        "h016-w2-g25",
        "h016-w12-g10",
        "h016-w2-g25-nojit",
        "h016-w2-g5",
        "h020-w2-g5",
        "s0d-sep-ws6-w1p2",
        "s0d-sep-ws12-w2",
        "s0d-sep-ws1p8-w1p2",
        "s0d-sep-ws3-w1p2",
    };

    [MenuItem("Tools/M3D/Create Boids Hash Separation Test Effects")]
    public static void CreateBoidsHashSeparationTestEffects()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        string previous = EditorSceneManager.GetActiveScene().path;
        CreateBoidsHashSeparationVariants(SeparationSceneVariants);
        if (!string.IsNullOrEmpty(previous))
        {
            EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }

        Debug.Log("M3D: created separation calibration and A2 scenes.");
    }

    public static void CreateBoidsHashSeparationVariants(params string[] names)
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Effects");
        }

        string previous = EditorSceneManager.GetActiveScene().path;
        var scenes = new string[names.Length * 2];
        for (int i = 0; i < names.Length; i++)
        {
            string name = names[i];
            ParseSeparationVariant(name, out float texel, out float weight, out float g0, out bool jitter, out float world);
            float half = world * 0.5f;
            var smallExtents = new Vector3(half, 0f, half);
            float scale = world / 90f;
            string smallAsset = EffectsFolder + "/Boids_hash_2teams_sep_" + name + ".asset";
            string largeAsset = EffectsFolder + "/Boids_hash_S20k_sep_" + name + ".asset";
            string smallScene = "Assets/Scenes/Boids_Hash_2Teams_Sep_" + name + ".unity";
            string largeScene = "Assets/Scenes/Boids_Hash_S20k_Sep_" + name + ".unity";
            CreateSeparationSmallAsset(smallAsset, smallExtents, texel, weight, g0, jitter, 9f * scale, 16f * scale);
            CreateSeparationSmallScene(smallScene, smallAsset, half + 1f, "M3D Boids Hash 2 Teams Sep " + name);
            CreateSeparationLargeAsset(largeAsset, texel, weight, g0, jitter);
            CreateScaledScene(largeScene, largeAsset, 65f, "M3D Boids Hash S20k Sep " + name);
            if (name.StartsWith("s0d-", System.StringComparison.Ordinal))
            {
                ApplyStudyTeams(smallAsset, name);
                ApplyStudyTeams(largeAsset, name);
            }

            scenes[i * 2] = smallScene;
            scenes[i * 2 + 1] = largeScene;
        }

        EnableInBuild(scenes);
        AssetDatabase.SaveAssets();
        if (!string.IsNullOrEmpty(previous))
        {
            EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }
    }

    private static void ApplyStudyTeams(string assetPath, string name)
    {
        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(assetPath);
        bool strangers = name.EndsWith("-i1", System.StringComparison.Ordinal);
        string body = strangers ? name.Substring(0, name.Length - 3) : name;
        string[] parts = body.Split('-');
        float separation = float.Parse(
            parts[2].Substring(2).Replace('p', '.'),
            System.Globalization.CultureInfo.InvariantCulture);
        float inter = strangers ? 1f : 4f;
        System.Collections.Generic.IReadOnlyList<TeamProfile> teams = asset.Teams;
        for (int i = 0; i < teams.Count; i++)
        {
            teams[i].SeparationWeight = separation;
            teams[i].InterGroupSeparationMultiplier = inter;
        }

        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static void ParseSeparationVariant(
        string name, out float texel, out float weight, out float g0, out bool jitter, out float world)
    {
        jitter = !name.EndsWith("-nojit", System.StringComparison.Ordinal);
        if (name.StartsWith("s0d-", System.StringComparison.Ordinal))
        {
            texel = 0.16f;
            world = 96f;
            g0 = 5f;
            jitter = true;
            string body = name.EndsWith("-i1", System.StringComparison.Ordinal)
                ? name.Substring(0, name.Length - 3)
                : name;
            string[] study = body.Split('-');
            weight = float.Parse(
                study[3].Substring(1).Replace('p', '.'),
                System.Globalization.CultureInfo.InvariantCulture);
            return;
        }

        string bodyName = jitter ? name : name.Substring(0, name.Length - "-nojit".Length);
        string[] parts = bodyName.Split('-');
        if (parts.Length != 3)
        {
            throw new System.InvalidOperationException("M3D: separation variant " + name);
        }

        switch (parts[0])
        {
            case "h016":
                texel = 0.16f;
                world = 96f;
                break;
            case "h020":
                texel = 0.2f;
                world = 90f;
                break;
            default:
                throw new System.InvalidOperationException("M3D: separation texel " + name);
        }

        switch (parts[1])
        {
            case "w08":
                weight = 0.8f;
                break;
            case "w12":
                weight = 1.2f;
                break;
            case "w2":
                weight = 2f;
                break;
            default:
                throw new System.InvalidOperationException("M3D: separation weight " + name);
        }

        switch (parts[2])
        {
            case "g5":
                g0 = 5f;
                break;
            case "g10":
                g0 = 10f;
                break;
            case "g25":
                g0 = 25f;
                break;
            case "g100":
                g0 = 100f;
                break;
            default:
                throw new System.InvalidOperationException("M3D: separation G0 " + name);
        }
    }

    private static void CreateSeparationSmallAsset(
        string path, Vector3 extents, float texel, float weight, float g0, bool jitter, float radius, float centerX)
    {
        EffectAsset existing = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        asset.EditorConfigure(
            DataSourceKind.Swarm,
            1f,
            new SimPass[]
            {
                new FieldNeighborCollectPass
                {
                    Mode = FieldCollectMode.Scatter,
                    Center = Vector3.zero,
                    Extents = extents,
                    TexelSize = 1f,
                    RefreshInterval = 3,
                },
                new FieldNeighborConvolvePass(),
                new ClearVelocityPass(),
                new FieldNeighborForcePass
                {
                    Center = Vector3.zero,
                    Extents = extents,
                    TexelSize = 1f,
                },
                new FieldDensityPressurePass
                {
                    Center = Vector3.zero,
                    Extents = extents,
                    PressureTexel = texel,
                    Weight = weight,
                    G0 = g0,
                    Jitter = jitter,
                    JitterSeed = 1,
                    GridUpdateInterval = 1,
                    ForceInterleave = 1,
                },
                new TeamHeadingSteerPass(),
                new IntegratePass(),
                new BoxBoundsPass
                {
                    Center = Vector3.zero,
                    Extents = extents,
                    Behaviour = BoundsBehaviour.Wrap,
                },
                new HeadingToValuePass(),
            });
        ConfigureTwoTeamsFieldSource(asset);
        SwarmSource swarm = (SwarmSource)asset.ResolveSource();
        swarm.Spawns[0].Count = 1500;
        swarm.Spawns[1].Count = 1500;
        swarm.Spawns[0].Radius = radius;
        swarm.Spawns[1].Radius = radius;
        swarm.Spawns[0].Center = new Vector2(-centerX, 0f);
        swarm.Spawns[1].Center = new Vector2(centerX, 0f);
        SerializedObject so = new SerializedObject(asset);
        so.FindProperty("particleSize").floatValue = 0.5f;
        so.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.CreateAsset(asset, path);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static void CreateSeparationSmallScene(string scenePath, string assetPath, float cameraSize, string hostName)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Camera camera = Camera.main;
        if (camera == null)
        {
            throw new System.InvalidOperationException("M3D: separation scene has no main camera.");
        }

        camera.orthographic = true;
        camera.orthographicSize = cameraSize;
        camera.transform.SetPositionAndRotation(new Vector3(0f, 40f, 0f), Quaternion.Euler(90f, 0f, 0f));
        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(assetPath);
        GameObject host = new GameObject(hostName);
        SimulationWorld world = host.AddComponent<SimulationWorld>();
        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = asset;
        worldSo.FindProperty("visualEffect").objectReferenceValue = null;
        worldSo.FindProperty("inputRouter").objectReferenceValue = null;
        EnsurePassLibrary(worldSo.FindProperty("passLibrary"));
        worldSo.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.SaveScene(scene, scenePath);
    }

    private static void CreateSeparationLargeAsset(string path, float texel, float weight, float g0, bool jitter)
    {
        var extents = new Vector3(64f, 0f, 64f);
        EffectAsset existing = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        if (existing != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        asset.EditorConfigure(
            DataSourceKind.Swarm,
            P400cSimulationSpeed,
            new SimPass[]
            {
                new BuildSpatialHashPass
                {
                    Center = Vector3.zero,
                    Extents = extents,
                    MinCellSize = 1f,
                    Wrap = true,
                    RefreshInterval = 12,
                    DiagnosticUnused = false,
                    UseConditionalWrap = false,
                },
                new FieldNeighborCollectPass
                {
                    Mode = FieldCollectMode.Scatter,
                    Center = Vector3.zero,
                    Extents = extents,
                    TexelSize = 1f,
                    RefreshInterval = 3,
                    SortedOrder = true,
                },
                new FieldNeighborConvolvePass(),
                new ClearVelocityPass(),
                new FieldNeighborForcePass
                {
                    Center = Vector3.zero,
                    Extents = extents,
                    TexelSize = 1f,
                    SortedOrder = false,
                },
                new FieldDensityPressurePass
                {
                    Center = Vector3.zero,
                    Extents = extents,
                    PressureTexel = texel,
                    Weight = weight,
                    G0 = g0,
                    Jitter = jitter,
                    JitterSeed = 1,
                    SortedOrder = false,
                    ScatterSorted = true,
                    GridUpdateInterval = 1,
                    ForceInterleave = 1,
                },
                new TeamHeadingSteerPass(),
                new IntegratePass(),
                new BoxBoundsPass
                {
                    Center = Vector3.zero,
                    Extents = extents,
                    Behaviour = BoundsBehaviour.Wrap,
                },
                new HeadingToValuePass(),
            });
        ConfigureP400cSource(asset);
        ApplyScaledSource(asset, 10000, 23f, 32f, 0.5f);
        AssetDatabase.CreateAsset(asset, path);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private const string ParticleBlendSource =
        EffectsFolder + "/Boids_hash_S20k_sep_s0d-sep-ws3-w1p2.asset";

    [MenuItem("Tools/M3D/Create Particle Blend Test Effects")]
    public static void CreateParticleBlendTestEffects()
    {
        string previous = EditorSceneManager.GetActiveScene().path;
        string[] scenes =
        {
            CreateParticleBlendVariant("r1_alpha_soft", ParticleBlendMode.Alpha, 0.5f, 1f, 2f),
            CreateParticleBlendVariant("r1_add", ParticleBlendMode.Additive, 0.5f, 1f, 2f),
            CreateParticleBlendVariant("r1_s025", ParticleBlendMode.Alpha, 0.25f, 1f, 2f),
        };
        EnableInBuild(scenes);
        AssetDatabase.SaveAssets();
        if (!string.IsNullOrEmpty(previous))
        {
            EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }

        Debug.Log("M3D: created particle blend test effects.");
    }

    private static string CreateParticleBlendVariant(
        string suffix, ParticleBlendMode mode, float size, float softness, float minPixel)
    {
        string assetPath = EffectsFolder + "/Boids_hash_S20k_sep_s0d-sep-ws3-w1p2_" + suffix + ".asset";
        string scenePath = "Assets/Scenes/Boids_Hash_S20k_Sep_s0d-sep-ws3-w1p2_" + suffix + ".unity";
        CopyEffectAsset(ParticleBlendSource, assetPath);
        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(assetPath);
        asset.SetParticleBlend(mode, softness, minPixel);
        SerializedObject so = new SerializedObject(asset);
        so.FindProperty("particleSize").floatValue = size;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
        CreateScaledScene(scenePath, assetPath, 65f, "M3D Boids Hash S20k Sep s0d-sep-ws3-w1p2 " + suffix);
        return scenePath;
    }

    private static void CopyEffectAsset(string sourcePath, string destPath)
    {
        if (AssetDatabase.LoadAssetAtPath<EffectAsset>(destPath) != null)
        {
            AssetDatabase.DeleteAsset(destPath);
        }

        if (!AssetDatabase.CopyAsset(sourcePath, destPath))
        {
            throw new System.InvalidOperationException("M3D: failed to copy " + sourcePath);
        }
    }

    [MenuItem("Tools/M3D/Create Particle Mix Demo Effects")]
    public static void CreateParticleMixDemoEffects()
    {
        string previous = EditorSceneManager.GetActiveScene().path;
        string[] scenes =
        {
            CreateParticleMixVariant("r1_mix_s05", 0.5f, ParticleMixResolution.Half),
            CreateParticleMixVariant("r1_mix_s10", 1f, ParticleMixResolution.Half),
            CreateParticleMixVariant("r1_mix_s10_full", 1f, ParticleMixResolution.Full),
        };
        EnableInBuild(scenes);
        AssetDatabase.SaveAssets();
        if (!string.IsNullOrEmpty(previous))
        {
            EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }

        Debug.Log("M3D: created particle mix demo effects.");
    }

    [MenuItem("Tools/M3D/Create Particle Trail Demo Effects")]
    public static void CreateParticleTrailDemoEffects()
    {
        string previous = EditorSceneManager.GetActiveScene().path;
        string[] scenes =
        {
            CreateParticleTrailVariant("r1_mix_s05", "r2_trail_s05", 1.5f),
            CreateParticleTrailVariant("r1_mix_s10", "r2_trail_s10", 1.5f),
            CreateParticleTrailVariant("r1_mix_s10", "r2_trail_s10_long", 4f),
        };
        EnableInBuild(scenes);
        AssetDatabase.SaveAssets();
        if (!string.IsNullOrEmpty(previous))
        {
            EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }

        Debug.Log("M3D: created particle trail demo effects.");
    }

    [MenuItem("Tools/M3D/Create Particle Stroke Demo Effects")]
    public static void CreateParticleStrokeDemoEffects()
    {
        string previous = EditorSceneManager.GetActiveScene().path;
        string[] scenes =
        {
            CreateParticleStrokeVariant("r2_trail_s05", "r3_stroke_s05", 1.5f),
            CreateParticleStrokeVariant("r2_trail_s10", "r3_stroke_s10", 1.5f),
            CreateParticleStrokeVariant("r2_trail_s10", "r3_stroke_s10_long", 4f),
        };
        EnableInBuild(scenes);
        AssetDatabase.SaveAssets();
        if (!string.IsNullOrEmpty(previous))
        {
            EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }

        Debug.Log("M3D: created particle stroke demo effects.");
    }

    [MenuItem("Tools/M3D/Create Trail Switch Demo Effects")]
    public static void CreateTrailSwitchDemoEffects()
    {
        string previous = EditorSceneManager.GetActiveScene().path;
        ParticleTrailSettings soft = EnsureTrailPreset(
            "Assets/Settings/Trail/Trail_Soft.asset",
            TrailMode.Soft,
            0.6f,
            0.25f);
        ParticleTrailSettings stroke = EnsureTrailPreset(
            "Assets/Settings/Trail/Trail_Stroke.asset",
            TrailMode.Stroke,
            1f,
            0.125f);
        string[] scenes =
        {
            CreateTrailSwitchVariant("r3_stroke_s05", "r4_switch_s05", soft, stroke),
            CreateTrailSwitchVariant("r3_stroke_s10", "r4_switch_s10", soft, stroke),
        };
        EnableInBuild(scenes);
        AssetDatabase.SaveAssets();
        if (!string.IsNullOrEmpty(previous))
        {
            EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }

        Debug.Log("M3D: created trail switch demo effects.");
    }

    private static ParticleTrailSettings EnsureTrailPreset(
        string path,
        TrailMode mode,
        float intensity,
        float texel)
    {
        string folder = "Assets/Settings/Trail";
        if (!AssetDatabase.IsValidFolder("Assets/Settings"))
        {
            AssetDatabase.CreateFolder("Assets", "Settings");
        }

        if (!AssetDatabase.IsValidFolder(folder))
        {
            AssetDatabase.CreateFolder("Assets/Settings", "Trail");
        }

        ParticleTrailSettings settings = AssetDatabase.LoadAssetAtPath<ParticleTrailSettings>(path);
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<ParticleTrailSettings>();
            AssetDatabase.CreateAsset(settings, path);
        }

        settings.SetTrail(true, mode, 1.5f, intensity, 1f, texel, 1, 0f, 0.25f, 1f, 4f);
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssetIfDirty(settings);
        return settings;
    }

    private static string CreateTrailSwitchVariant(
        string sourceSuffix,
        string suffix,
        ParticleTrailSettings soft,
        ParticleTrailSettings stroke)
    {
        string sourcePath = EffectsFolder + "/Boids_hash_S20k_sep_s0d-sep-ws3-w1p2_" + sourceSuffix + ".asset";
        string assetPath = EffectsFolder + "/Boids_hash_S20k_sep_s0d-sep-ws3-w1p2_" + suffix + ".asset";
        string scenePath = "Assets/Scenes/Boids_Hash_S20k_Sep_s0d-sep-ws3-w1p2_" + suffix + ".unity";
        CopyEffectAsset(sourcePath, assetPath);
        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(assetPath);
        asset.SetTrail(false, asset.TrailLifetime, asset.TrailIntensity, asset.TrailSizeScale,
            asset.TrailTexelSize, asset.TrailSampleStride, asset.TrailPlaneY, asset.TrailMode,
            asset.StrokeWidth, asset.StrokeEdge, asset.StrokeMaxLength);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
        CreateScaledScene(scenePath, assetPath, 65f, "M3D Boids Hash S20k Sep s0d-sep-ws3-w1p2 " + suffix);
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        SimulationWorld world = Object.FindAnyObjectByType<SimulationWorld>();
        var host = new GameObject("ParticleTrailController");
        ParticleTrailController controller = host.AddComponent<ParticleTrailController>();
        SetControllerField(controller, "world", world);
        SetControllerField(controller, "softPreset", soft);
        SetControllerField(controller, "strokePreset", stroke);
        SetControllerField(controller, "startMode", TrailMode.Soft);
        SetControllerField(controller, "showPanel", true);
        EditorUtility.SetDirty(controller);
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), scenePath);
        return scenePath;
    }

    private static void SetControllerField(ParticleTrailController controller, string name, object value)
    {
        typeof(ParticleTrailController).GetField(
            name,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .SetValue(controller, value);
    }

    private static string CreateParticleStrokeVariant(string sourceSuffix, string suffix, float lifetime)
    {
        string sourcePath = EffectsFolder + "/Boids_hash_S20k_sep_s0d-sep-ws3-w1p2_" + sourceSuffix + ".asset";
        string assetPath = EffectsFolder + "/Boids_hash_S20k_sep_s0d-sep-ws3-w1p2_" + suffix + ".asset";
        string scenePath = "Assets/Scenes/Boids_Hash_S20k_Sep_s0d-sep-ws3-w1p2_" + suffix + ".unity";
        CopyEffectAsset(sourcePath, assetPath);
        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(assetPath);
        asset.SetParticleBlend(
            ParticleBlendMode.Mix,
            asset.ParticleSoftness,
            asset.ParticleMinPixelSize,
            3f,
            asset.MixResolution);
        asset.SetTrail(true, lifetime, 1f, 1f, 0.125f, 1, 0f, TrailMode.Stroke, 0.25f, 1f, 4f);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
        CreateScaledScene(scenePath, assetPath, 65f, "M3D Boids Hash S20k Sep s0d-sep-ws3-w1p2 " + suffix);
        return scenePath;
    }

    private static string CreateParticleTrailVariant(string sourceSuffix, string suffix, float lifetime)
    {
        string sourcePath = EffectsFolder + "/Boids_hash_S20k_sep_s0d-sep-ws3-w1p2_" + sourceSuffix + ".asset";
        string assetPath = EffectsFolder + "/Boids_hash_S20k_sep_s0d-sep-ws3-w1p2_" + suffix + ".asset";
        string scenePath = "Assets/Scenes/Boids_Hash_S20k_Sep_s0d-sep-ws3-w1p2_" + suffix + ".unity";
        CopyEffectAsset(sourcePath, assetPath);
        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(assetPath);
        asset.SetTrail(true, lifetime, 0.6f, 1f, 0.25f, 1, 0f);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
        CreateScaledScene(scenePath, assetPath, 65f, "M3D Boids Hash S20k Sep s0d-sep-ws3-w1p2 " + suffix);
        return scenePath;
    }

    private static string CreateParticleMixVariant(string suffix, float size, ParticleMixResolution resolution)
    {
        string assetPath = EffectsFolder + "/Boids_hash_S20k_sep_s0d-sep-ws3-w1p2_" + suffix + ".asset";
        string scenePath = "Assets/Scenes/Boids_Hash_S20k_Sep_s0d-sep-ws3-w1p2_" + suffix + ".unity";
        CopyEffectAsset(ParticleBlendSource, assetPath);
        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(assetPath);
        asset.SetParticleBlend(ParticleBlendMode.Mix, 0f, 0f, 2f, resolution);
        SerializedObject so = new SerializedObject(asset);
        so.FindProperty("particleSize").floatValue = size;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
        CreateScaledScene(scenePath, assetPath, 65f, "M3D Boids Hash S20k Sep s0d-sep-ws3-w1p2 " + suffix);
        return scenePath;
    }

    private static readonly Vector3 InkTideG05ArenaExtents = new Vector3(64f, 0f, 32f);
    private const float InkTideG05ArenaCameraSize = 22.5f;
    private const string InkTideG05SwarmAsset = EffectsFolder + "/InkTide_G05_Swarm.asset";
    private const string InkTideG05SwarmTrailAsset = EffectsFolder + "/InkTide_G05_Swarm_Trail.asset";
    private const string InkTideG05SwarmStrokeAsset = EffectsFolder + "/InkTide_G05_Swarm_Stroke.asset";
    private const string InkTideG05SwarmScene = "Assets/Scenes/InkTide_G05_Swarm.unity";
    private const string InkTideG05SwarmTrailScene = "Assets/Scenes/InkTide_G05_Swarm_Trail.unity";
    private const string InkTideG05SwarmStrokeScene = "Assets/Scenes/InkTide_G05_Swarm_Stroke.unity";
    private const string InkTideG05Fluid128J40Asset = EffectsFolder + "/InkTide_G05_Fluid_128_J40.asset";
    private const string InkTideG05Fluid256Q0Asset = EffectsFolder + "/InkTide_G05_Fluid_256_Q0.asset";
    private const string InkTideG05Fluid256J15Asset = EffectsFolder + "/InkTide_G05_Fluid_256_J15.asset";
    private const string InkTideG05Fluid256J40Asset = EffectsFolder + "/InkTide_G05_Fluid_256_J40.asset";
    private const string InkTideG05Fluid128J40Scene = "Assets/Scenes/InkTide_G05_Fluid_128_J40.unity";
    private const string InkTideG05Fluid256Q0Scene = "Assets/Scenes/InkTide_G05_Fluid_256_Q0.unity";
    private const string InkTideG05Fluid256J15Scene = "Assets/Scenes/InkTide_G05_Fluid_256_J15.unity";
    private const string InkTideG05Fluid256J40Scene = "Assets/Scenes/InkTide_G05_Fluid_256_J40.unity";

    [MenuItem("Tools/M3D/Create Ink Tide G05 Swarm Effects")]
    public static void CreateInkTideG05SwarmEffects()
    {
        string previous = EditorSceneManager.GetActiveScene().path;
        CreateInkTideG05SwarmAsset();
        CreateInkTideG05TrailVariant(
            InkTideG05SwarmTrailAsset,
            EffectsFolder + "/Boids_hash_S20k_sep_s0d-sep-ws3-w1p2_r2_trail_s05.asset");
        CreateInkTideG05TrailVariant(
            InkTideG05SwarmStrokeAsset,
            EffectsFolder + "/Boids_hash_S20k_sep_s0d-sep-ws3-w1p2_r3_stroke_s05.asset");
        CreateScaledScene(InkTideG05SwarmScene, InkTideG05SwarmAsset, InkTideG05ArenaCameraSize, "M3D InkTide G05 Swarm");
        CreateScaledScene(InkTideG05SwarmTrailScene, InkTideG05SwarmTrailAsset, InkTideG05ArenaCameraSize, "M3D InkTide G05 Swarm Trail");
        CreateScaledScene(InkTideG05SwarmStrokeScene, InkTideG05SwarmStrokeAsset, InkTideG05ArenaCameraSize, "M3D InkTide G05 Swarm Stroke");
        EnableInBuild(InkTideG05SwarmScene, InkTideG05SwarmTrailScene, InkTideG05SwarmStrokeScene);
        AssetDatabase.SaveAssets();
        if (!string.IsNullOrEmpty(previous))
        {
            EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }

        Debug.Log("M3D: created Ink Tide G05 swarm effects.");
    }

    [MenuItem("Tools/M3D/Create Ink Tide G05 Fluid Effects")]
    public static void CreateInkTideG05FluidEffects()
    {
        string previous = EditorSceneManager.GetActiveScene().path;
        CreateInkTideG05FluidAsset(InkTideG05Fluid128J40Asset, new Vector2Int(128, 128), new Vector2(32f, 32f), 40, true);
        CreateInkTideG05FluidAsset(InkTideG05Fluid256Q0Asset, new Vector2Int(256, 128), new Vector2(128f, 64f), 15, false);
        CreateInkTideG05FluidAsset(InkTideG05Fluid256J15Asset, new Vector2Int(256, 128), new Vector2(128f, 64f), 15, true);
        CreateInkTideG05FluidAsset(InkTideG05Fluid256J40Asset, new Vector2Int(256, 128), new Vector2(128f, 64f), 40, true);
        CreateInkTideG05FluidScene(InkTideG05Fluid128J40Scene, InkTideG05Fluid128J40Asset, 16f, 2f, "M3D InkTide G05 Fluid 128 J40");
        CreateInkTideG05FluidScene(InkTideG05Fluid256Q0Scene, InkTideG05Fluid256Q0Asset, 22.5f, 4f, "M3D InkTide G05 Fluid 256 Q0");
        CreateInkTideG05FluidScene(InkTideG05Fluid256J15Scene, InkTideG05Fluid256J15Asset, 22.5f, 4f, "M3D InkTide G05 Fluid 256 J15");
        CreateInkTideG05FluidScene(InkTideG05Fluid256J40Scene, InkTideG05Fluid256J40Asset, 22.5f, 4f, "M3D InkTide G05 Fluid 256 J40");
        EnableInBuild(
            InkTideG05Fluid128J40Scene,
            InkTideG05Fluid256Q0Scene,
            InkTideG05Fluid256J15Scene,
            InkTideG05Fluid256J40Scene);
        AssetDatabase.SaveAssets();
        if (!string.IsNullOrEmpty(previous))
        {
            EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }

        Debug.Log("M3D: created Ink Tide G05 fluid effects.");
    }

    private static void CreateInkTideG05SwarmAsset()
    {
        CopyEffectAsset(ParticleBlendSource, InkTideG05SwarmAsset);
        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(InkTideG05SwarmAsset);
        SetInkTideG05ArenaExtents(asset);
        SwarmSource swarm = (SwarmSource)asset.ResolveSource();
        swarm.Spawns = new System.Collections.Generic.List<SwarmSource.Spawn>
        {
            MakeInkTideG05Spawn(-40f, -15f, 1f),
            MakeInkTideG05Spawn(-40f, 15f, 1f),
            MakeInkTideG05Spawn(40f, -15f, -1f),
            MakeInkTideG05Spawn(40f, 15f, -1f),
        };
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static SwarmSource.Spawn MakeInkTideG05Spawn(float x, float z, float dirX)
    {
        return new SwarmSource.Spawn
        {
            TeamIndex = 0,
            Count = 2500,
            Center = new Vector2(x, z),
            Radius = 11.5f,
            InitialDirection = new Vector2(dirX, 0f),
        };
    }

    private static void SetInkTideG05ArenaExtents(EffectAsset asset)
    {
        System.Collections.Generic.IReadOnlyList<SimPass> passes = asset.Passes;
        for (int i = 0; i < passes.Count; i++)
        {
            SimPass pass = passes[i];
            if (pass is BuildSpatialHashPass hash)
            {
                hash.Extents = InkTideG05ArenaExtents;
            }
            else if (pass is FieldNeighborCollectPass collect)
            {
                collect.Extents = InkTideG05ArenaExtents;
            }
            else if (pass is FieldNeighborForcePass force)
            {
                force.Extents = InkTideG05ArenaExtents;
            }
            else if (pass is FieldDensityPressurePass pressure)
            {
                pressure.Extents = InkTideG05ArenaExtents;
            }
            else if (pass is BoxBoundsPass box)
            {
                box.Extents = InkTideG05ArenaExtents;
            }
        }
    }

    private static void CreateInkTideG05TrailVariant(string destPath, string trailSourcePath)
    {
        CopyEffectAsset(InkTideG05SwarmAsset, destPath);
        EffectAsset dest = AssetDatabase.LoadAssetAtPath<EffectAsset>(destPath);
        EffectAsset source = AssetDatabase.LoadAssetAtPath<EffectAsset>(trailSourcePath);
        dest.SetParticleBlend(
            source.ParticleBlendMode,
            source.ParticleSoftness,
            source.ParticleMinPixelSize,
            source.MixGain,
            source.MixResolution);
        dest.SetTrail(
            source.TrailEnabled,
            source.TrailLifetime,
            source.TrailIntensity,
            source.TrailSizeScale,
            source.TrailTexelSize,
            source.TrailSampleStride,
            source.TrailPlaneY,
            source.TrailMode,
            source.StrokeWidth,
            source.StrokeEdge,
            source.StrokeMaxLength);
        EditorUtility.SetDirty(dest);
        AssetDatabase.SaveAssetIfDirty(dest);
    }

    private static void CreateInkTideG05FluidAsset(
        string path,
        Vector2Int resolution,
        Vector2 size,
        int jacobiIterations,
        bool passesEnabled)
    {
        CopyEffectAsset(Fluid2DPath, path);
        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        SerializedObject so = new SerializedObject(asset);
        SerializedProperty fieldsProp = so.FindProperty("fields");
        for (int i = 0; i < fieldsProp.arraySize; i++)
        {
            SerializedProperty field = fieldsProp.GetArrayElementAtIndex(i);
            field.FindPropertyRelative("resolution").vector2IntValue = resolution;
            field.FindPropertyRelative("size").vector2Value = size;
        }

        SerializedProperty quads = so.FindProperty("debugFieldQuads");
        int dyeIndex = -1;
        for (int i = 0; i < quads.arraySize; i++)
        {
            if (quads.GetArrayElementAtIndex(i).FindPropertyRelative("fieldName").stringValue == "dye")
            {
                dyeIndex = i;
                break;
            }
        }

        if (dyeIndex < 0)
        {
            throw new System.InvalidOperationException("M3D: Fluid2D dye debug quad missing.");
        }

        if (dyeIndex != 0)
        {
            quads.MoveArrayElement(dyeIndex, 0);
        }

        quads.arraySize = 1;
        so.ApplyModifiedPropertiesWithoutUndo();

        System.Collections.Generic.IReadOnlyList<SimPass> passes = asset.Passes;
        for (int i = 0; i < passes.Count; i++)
        {
            passes[i].Enabled = passesEnabled;
            if (passes[i] is JacobiPhiPass jacobi)
            {
                jacobi.Iterations = jacobiIterations;
            }
        }

        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static void CreateInkTideG05FluidScene(
        string scenePath,
        string assetPath,
        float cameraSize,
        float touchRadius,
        string hostName)
    {
        CreateScaledScene(scenePath, assetPath, cameraSize, hostName);
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        SimulationWorld world = Object.FindAnyObjectByType<SimulationWorld>();
        Camera camera = Camera.main;
        InputRouter router = world.GetComponent<InputRouter>();
        if (router == null)
        {
            router = world.gameObject.AddComponent<InputRouter>();
        }

        ScriptedTouchStroke stroke = world.GetComponent<ScriptedTouchStroke>();
        if (stroke == null)
        {
            stroke = world.gameObject.AddComponent<ScriptedTouchStroke>();
        }

        stroke.StartUV = new Vector2(0.5f, 0.25f);
        stroke.EndUV = new Vector2(0.5f, 0.75f);
        stroke.Duration = 0.5f;
        stroke.enabled = true;

        SerializedObject routerSo = new SerializedObject(router);
        routerSo.FindProperty("targetCamera").objectReferenceValue = camera;
        routerSo.FindProperty("planeMode").enumValueIndex = (int)InteractionPlaneMode.GroundXZ;
        routerSo.FindProperty("touchRadius").floatValue = touchRadius;
        routerSo.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("inputRouter").objectReferenceValue = router;
        worldSo.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), scenePath);
    }
}
