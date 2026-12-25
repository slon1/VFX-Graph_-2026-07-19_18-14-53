using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.SceneManagement;

public static class InkTideG3Tools
{
    private const string SourceAsset = "Assets/Effects/Boids_hash_S20k_sep_s0d-sep-ws3-w1p2.asset";
    private const string PlayAsset = "Assets/InkTide/Effects/InkTide_G3_Play.asset";
    private const string PerfAsset = "Assets/InkTide/Effects/InkTide_G3_Perf.asset";
    private const string PlayScene = "Assets/InkTide/Scenes/InkTide_G3_Play.unity";
    private const string PerfScene = "Assets/InkTide/Scenes/InkTide_G3_Perf.unity";
    private static readonly Vector3 ArenaExtents = new Vector3(64f, 0f, 32f);
    private static readonly Vector2Int FieldResolution = new Vector2Int(256, 128);
    private static readonly Vector2 FieldSize = new Vector2(128f, 64f);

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

    [MenuItem("Tools/InkTide/Create G3 Scenes")]
    public static void CreateG3Scenes()
    {
        EnsureFolder("Assets/InkTide");
        EnsureFolder("Assets/InkTide/Effects");
        EnsureFolder("Assets/InkTide/Scenes");

        string previous = SceneManager.GetActiveScene().path;
        CreateAsset(PlayAsset, play: true);
        CreateAsset(PerfAsset, play: false);
        CreateScene(PlayScene, PlayAsset, play: true);
        CreateScene(PerfScene, PerfAsset, play: false);
        EnableInBuild(
            PlayScene,
            PerfScene,
            "Assets/InkTide/Scenes/InkTide_G2_Play.unity",
            "Assets/InkTide/Scenes/InkTide_G2_Perf.unity");
        AssetDatabase.SaveAssets();
        if (!string.IsNullOrEmpty(previous))
        {
            EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }

        Debug.Log("InkTide: created G3 scenes.");
    }

    private static void CreateAsset(string path, bool play)
    {
        if (AssetDatabase.LoadAssetAtPath<EffectAsset>(path) != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        AssetDatabase.CopyAsset(SourceAsset, path);
        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        FieldDescriptor current = MakeField("current", FieldSemantic.Velocity, GraphicsFormat.R16G16_SFloat);
        FieldDescriptor velocity = MakeField("velocity", FieldSemantic.Velocity, GraphicsFormat.R16G16_SFloat);
        FieldDescriptor fluidD = MakeField("fluidD", FieldSemantic.Scalar, GraphicsFormat.R32_SFloat);
        FieldDescriptor fluidPhi = MakeField("fluidPhi", FieldSemantic.Scalar, GraphicsFormat.R32_SFloat);
        FieldDescriptor dye = MakeField("dye", FieldSemantic.Scalar, GraphicsFormat.R16_SFloat);

        DebugFieldQuadSlot dyeQuad = DebugFieldQuadSlot.Density("dye");
        DebugFieldQuadSlot[] quads = play
            ? new[] { dyeQuad, DebugFieldQuadSlot.Velocity("current") }
            : new[] { dyeQuad };

        asset.EditorConfigure(
            DataSourceKind.Swarm,
            1f,
            BuildPasses(),
            new[] { current, velocity, fluidD, fluidPhi, dye },
            quads);
        asset.SetSkipDeadTeam(true);

        SerializedObject so = new SerializedObject(asset);
        SerializedProperty fields = so.FindProperty("fields");
        for (int i = 0; i < fields.arraySize; i++)
        {
            SerializedProperty field = fields.GetArrayElementAtIndex(i);
            field.FindPropertyRelative("resolution").vector2IntValue = FieldResolution;
            field.FindPropertyRelative("size").vector2Value = FieldSize;
            field.FindPropertyRelative("origin").vector3Value = Vector3.zero;
            field.FindPropertyRelative("axisU").vector3Value = Vector3.right;
            field.FindPropertyRelative("axisV").vector3Value = Vector3.forward;
        }

        so.FindProperty("particleSize").floatValue = 0.5f;
        so.FindProperty("skipDeadTeam").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();

        SwarmSource swarm = (SwarmSource)asset.ResolveSource();
        swarm.Seed = 1;
        swarm.JitterDegrees = 0f;
        swarm.Spawns = new List<SwarmSource.Spawn>
        {
            Spawn(-40f, -12f, 1f, 2500, 8.1f),
            Spawn(-40f, 12f, 1f, 2500, 8.1f),
            Spawn(40f, -12f, -1f, 2500, 8.1f),
            Spawn(40f, 12f, -1f, 2500, 8.1f),
        };

        asset.SetSwarmPoints(new[]
        {
            new SwarmPoint
            {
                PositionXZ = Vector2.zero,
                Weight = 0.6f,
                Radius = 80f,
                Edge = 0.25f,
            },
        });

        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    private static FieldDescriptor MakeField(string name, FieldSemantic semantic, GraphicsFormat format)
    {
        FieldDescriptor descriptor = FieldDescriptor.CreateDefault(name, semantic);
        SetField(descriptor, "format", format);
        SetField(descriptor, "resolution", FieldResolution);
        SetField(descriptor, "size", FieldSize);
        SetField(descriptor, "origin", Vector3.zero);
        SetField(descriptor, "axisU", Vector3.right);
        SetField(descriptor, "axisV", Vector3.forward);
        return descriptor;
    }

    private static void SetField(FieldDescriptor descriptor, string name, object value)
    {
        System.Reflection.FieldInfo field = typeof(FieldDescriptor).GetField(
            name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        field.SetValue(descriptor, value);
    }

    private static SimPass[] BuildPasses()
    {
        return new SimPass[]
        {
            new PoolSpawnPass(),
            new DecayFieldPass { FieldName = "current", DecayRate = 0.5f },
            new StrokeInjectFieldPass { FieldName = "current", Gain = 3f, Pull = 0.8f },
            new BuildSpatialHashPass
            {
                Center = Vector3.zero,
                Extents = ArenaExtents,
                MinCellSize = 1f,
                Wrap = true,
                RefreshInterval = 12,
            },
            new FieldNeighborCollectPass
            {
                Mode = FieldCollectMode.Scatter,
                Center = Vector3.zero,
                Extents = ArenaExtents,
                TexelSize = 1f,
                RefreshInterval = 3,
                SortedOrder = true,
            },
            new FieldNeighborConvolvePass(),
            new ClearVelocityPass(),
            new FieldNeighborForcePass
            {
                Center = Vector3.zero,
                Extents = ArenaExtents,
                TexelSize = 1f,
                SortedOrder = false,
            },
            new FieldDensityPressurePass
            {
                Center = Vector3.zero,
                Extents = ArenaExtents,
                PressureTexel = 0.16f,
                Weight = 1.2f,
                G0 = 5f,
                Jitter = true,
                JitterSeed = 1,
                SortedOrder = false,
                ScatterSorted = true,
                GridUpdateInterval = 1,
                ForceInterleave = 1,
            },
            new SampleVelocityFieldPass { VelocityFieldName = "current", Strength = 6f },
            new SwarmPointForcePass(),
            new TeamHeadingSteerPass(),
            new SampleVelocityFieldPass { VelocityFieldName = "current", Strength = 0f },
            new IntegratePass(),
            new BoxBoundsPass
            {
                Center = Vector3.zero,
                Extents = ArenaExtents,
                Behaviour = BoundsBehaviour.Wrap,
            },
            new HeadingToValuePass(),
            new ZoneApplyPass(),
            new CurrentToVelocityPass
            {
                CurrentField = "current",
                VelocityField = "velocity",
                TargetSpeed = 6f,
                Response = 4f,
            },
            new DivergenceFieldPass { VelocityField = "velocity", DivergenceField = "fluidD" },
            new ZeroMeanScalarPass { ScalarField = "fluidD" },
            new JacobiPhiPass { PhiField = "fluidPhi", DivergenceField = "fluidD", Iterations = 40 },
            new SubtractPhiGradientPass { VelocityField = "velocity", PhiField = "fluidPhi" },
            new SolidWallVelocityPass { VelocityField = "velocity" },
            new AdvectVelocityFieldPass { FieldName = "velocity", DissipationRate = 0f },
            new SolidWallVelocityPass { VelocityField = "velocity" },
            new StrokeInjectDyePass { FieldName = "dye" },
            new AdvectScalarPass
            {
                ScalarField = "dye",
                VelocityField = "velocity",
                DissipationRate = 0.5f,
                WrapUv = false,
            },
        };
    }

    private static SwarmSource.Spawn Spawn(float x, float z, float dirX, int count, float radius)
    {
        return new SwarmSource.Spawn
        {
            TeamIndex = 0,
            Count = count,
            Center = new Vector2(x, z),
            Radius = radius,
            InitialDirection = new Vector2(dirX, 0f),
        };
    }

    private static void CreateScene(string scenePath, string assetPath, bool play)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Camera camera = Camera.main;
        camera.orthographic = true;
        camera.orthographicSize = 22.5f;
        camera.transform.SetPositionAndRotation(new Vector3(0f, 40f, 0f), Quaternion.Euler(90f, 0f, 0f));
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.04f, 0.05f, 0.07f, 1f);
        FPSDisplay fps = camera.gameObject.AddComponent<FPSDisplay>();
        if (play)
        {
            SerializedObject fpsSo = new SerializedObject(fps);
            fpsSo.FindProperty("warmupSeconds").floatValue = 0f;
            fpsSo.FindProperty("measureSeconds").floatValue = 300f;
            fpsSo.ApplyModifiedPropertiesWithoutUndo();
        }

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(assetPath);
        GameObject host = new GameObject(play ? "InkTide G3 Play" : "InkTide G3 Perf");
        SimulationWorld world = host.AddComponent<SimulationWorld>();
        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = asset;
        worldSo.FindProperty("visualEffect").objectReferenceValue = null;
        worldSo.FindProperty("inputRouter").objectReferenceValue = null;
        worldSo.FindProperty("useRuntimeCopy").boolValue = true;
        worldSo.FindProperty("overlayDebugFieldQuads").boolValue = true;
        SerializedProperty library = worldSo.FindProperty("passLibrary");
        library.arraySize = PassLibraryPaths.Length;
        for (int i = 0; i < PassLibraryPaths.Length; i++)
        {
            library.GetArrayElementAtIndex(i).objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<ComputeShader>(PassLibraryPaths[i]);
        }

        worldSo.ApplyModifiedPropertiesWithoutUndo();

        InkFireController fire = host.AddComponent<InkFireController>();
        InkMatchController match = host.AddComponent<InkMatchController>();
        InkBeaconVisual beacon = host.AddComponent<InkBeaconVisual>();

        SerializedObject fireSo = new SerializedObject(fire);
        fireSo.FindProperty("world").objectReferenceValue = world;
        fireSo.FindProperty("rayCamera").objectReferenceValue = camera;
        fireSo.FindProperty("startLive").intValue = 10000;
        fireSo.FindProperty("match").objectReferenceValue = match;
        fireSo.FindProperty("refillEnabled").boolValue = false;
        fireSo.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject matchSo = new SerializedObject(match);
        matchSo.FindProperty("world").objectReferenceValue = world;
        matchSo.FindProperty("fire").objectReferenceValue = fire;
        matchSo.FindProperty("beacon").objectReferenceValue = beacon;
        matchSo.FindProperty("perfLoad").boolValue = !play;
        matchSo.FindProperty("startEmpty").boolValue = play;
        matchSo.FindProperty("autoStart").boolValue = !play;
        matchSo.FindProperty("matchSeconds").floatValue = 300f;
        matchSo.ApplyModifiedPropertiesWithoutUndo();

        if (play)
        {
            InkInput input = host.AddComponent<InkInput>();
            InkTidePanel panel = host.AddComponent<InkTidePanel>();
            LoopRetentionMeter meter = host.AddComponent<LoopRetentionMeter>();
            InkG3PairCompare pair = host.AddComponent<InkG3PairCompare>();
            host.AddComponent<InkG3LaunchBootstrap>();
            pair.enabled = false;
            panel.enabled = false;

            SerializedObject inputSo = new SerializedObject(input);
            inputSo.FindProperty("world").objectReferenceValue = world;
            inputSo.FindProperty("rayCamera").objectReferenceValue = camera;
            inputSo.FindProperty("panel").objectReferenceValue = panel;
            inputSo.FindProperty("meter").objectReferenceValue = meter;
            inputSo.FindProperty("match").objectReferenceValue = match;
            inputSo.FindProperty("strokeRadius").floatValue = 3f;
            inputSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject panelSo = new SerializedObject(panel);
            panelSo.FindProperty("world").objectReferenceValue = world;
            panelSo.FindProperty("input").objectReferenceValue = input;
            panelSo.FindProperty("meter").objectReferenceValue = meter;
            panelSo.FindProperty("showCurrentToggle").boolValue = false;
            panelSo.FindProperty("fire").objectReferenceValue = fire;
            panelSo.FindProperty("hidePlayDiagnostics").boolValue = true;
            panelSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject meterSo = new SerializedObject(meter);
            meterSo.FindProperty("world").objectReferenceValue = world;
            meterSo.FindProperty("input").objectReferenceValue = input;
            meterSo.ApplyModifiedPropertiesWithoutUndo();
            meter.enabled = false;

            fireSo = new SerializedObject(fire);
            fireSo.FindProperty("input").objectReferenceValue = input;
            fireSo.FindProperty("panel").objectReferenceValue = panel;
            fireSo.FindProperty("meter").objectReferenceValue = meter;
            fireSo.ApplyModifiedPropertiesWithoutUndo();

            matchSo = new SerializedObject(match);
            matchSo.FindProperty("input").objectReferenceValue = input;
            matchSo.FindProperty("meter").objectReferenceValue = meter;
            matchSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject pairSo = new SerializedObject(pair);
            pairSo.FindProperty("world").objectReferenceValue = world;
            pairSo.FindProperty("match").objectReferenceValue = match;
            pairSo.FindProperty("fire").objectReferenceValue = fire;
            pairSo.FindProperty("input").objectReferenceValue = input;
            pairSo.ApplyModifiedPropertiesWithoutUndo();
        }
        else
        {
            InkPerfLoop loop = host.AddComponent<InkPerfLoop>();
            InkG3PerfDriver driver = host.AddComponent<InkG3PerfDriver>();
            SerializedObject loopSo = new SerializedObject(loop);
            loopSo.FindProperty("world").objectReferenceValue = world;
            loopSo.FindProperty("center").vector2Value = InkG3PerfDriver.SharedCenter;
            loopSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject driverSo = new SerializedObject(driver);
            driverSo.FindProperty("world").objectReferenceValue = world;
            driverSo.FindProperty("fire").objectReferenceValue = fire;
            driverSo.FindProperty("loop").objectReferenceValue = loop;
            driverSo.FindProperty("match").objectReferenceValue = match;
            driverSo.FindProperty("startLive").intValue = 10000;
            driverSo.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorSceneManager.SaveScene(scene, scenePath);
    }

    private static void EnableInBuild(params string[] scenePaths)
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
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

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }

        int slash = path.LastIndexOf('/');
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
}
