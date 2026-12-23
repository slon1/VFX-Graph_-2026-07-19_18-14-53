using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class InkTideG1Tools
{
    private const string SourceAsset = "Assets/Effects/Boids_hash_S20k_sep_s0d-sep-ws3-w1p2.asset";
    private const string PlayAsset = "Assets/InkTide/Effects/InkTide_G1_Play.asset";
    private const string PerfAsset = "Assets/InkTide/Effects/InkTide_G1_Perf.asset";
    private const string PlayScene = "Assets/InkTide/Scenes/InkTide_G1_Play.unity";
    private const string PerfScene = "Assets/InkTide/Scenes/InkTide_G1_Perf.unity";
    private static readonly Vector3 ArenaExtents = new Vector3(64f, 0f, 32f);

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
    };

    [MenuItem("Tools/InkTide/Create G1 Scenes")]
    public static void CreateG1Scenes()
    {
        EnsureFolder("Assets/InkTide");
        EnsureFolder("Assets/InkTide/Effects");
        EnsureFolder("Assets/InkTide/Scenes");

        string previous = SceneManager.GetActiveScene().path;
        CreateAsset(PlayAsset, play: true);
        CreateAsset(PerfAsset, play: false);
        CreateScene(PlayScene, PlayAsset, play: true);
        CreateScene(PerfScene, PerfAsset, play: false);
        EnableInBuild(PlayScene, PerfScene);
        AssetDatabase.SaveAssets();
        if (!string.IsNullOrEmpty(previous))
        {
            EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }

        Debug.Log("InkTide: created G1 scenes.");
    }

    private static void CreateAsset(string path, bool play)
    {
        if (AssetDatabase.LoadAssetAtPath<EffectAsset>(path) != null)
        {
            AssetDatabase.DeleteAsset(path);
        }

        AssetDatabase.CopyAsset(SourceAsset, path);
        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        FieldDescriptor current = FieldDescriptor.CreateDefault("current", FieldSemantic.Velocity);
        SerializedObject fieldSo = new SerializedObject(asset);
        // FieldDescriptor is written after EditorConfigure via serialized fields below.
        asset.EditorConfigure(
            DataSourceKind.Swarm,
            1f,
            BuildPasses(),
            new[] { current },
            new[] { DebugFieldQuadSlot.Velocity("current") });

        SerializedObject so = new SerializedObject(asset);
        SerializedProperty field = so.FindProperty("fields").GetArrayElementAtIndex(0);
        field.FindPropertyRelative("resolution").vector2IntValue = new Vector2Int(256, 128);
        field.FindPropertyRelative("size").vector2Value = new Vector2(128f, 64f);
        field.FindPropertyRelative("origin").vector3Value = Vector3.zero;
        field.FindPropertyRelative("axisU").vector3Value = Vector3.right;
        field.FindPropertyRelative("axisV").vector3Value = Vector3.forward;
        so.FindProperty("particleSize").floatValue = 0.5f;
        so.ApplyModifiedPropertiesWithoutUndo();

        SwarmSource swarm = (SwarmSource)asset.ResolveSource();
        swarm.Seed = 1;
        swarm.JitterDegrees = 0f;
        if (play)
        {
            swarm.Spawns = new List<SwarmSource.Spawn>
            {
                Spawn(-40f, -12f, 1f, 1250, 8.1f),
                Spawn(-40f, 12f, 1f, 1250, 8.1f),
                Spawn(40f, -12f, -1f, 1250, 8.1f),
                Spawn(40f, 12f, -1f, 1250, 8.1f),
            };
        }
        else
        {
            swarm.Spawns = new List<SwarmSource.Spawn>
            {
                Spawn(-40f, -15f, 1f, 2500, 11.5f),
                Spawn(-40f, 15f, 1f, 2500, 11.5f),
                Spawn(40f, -15f, -1f, 2500, 11.5f),
                Spawn(40f, 15f, -1f, 2500, 11.5f),
            };
        }

        asset.SetSwarmPoints(new[]
        {
            new SwarmPoint
            {
                PositionXZ = Vector2.zero,
                Weight = 0.6f,
                Radius = 10f,
                Edge = 0.25f,
            },
        });

        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
        _ = fieldSo;
    }

    private static SimPass[] BuildPasses()
    {
        return new SimPass[]
        {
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
        if (!play)
        {
            camera.gameObject.AddComponent<FPSDisplay>();
        }

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(assetPath);
        GameObject host = new GameObject(play ? "InkTide G1 Play" : "InkTide G1 Perf");
        SimulationWorld world = host.AddComponent<SimulationWorld>();
        SerializedObject worldSo = new SerializedObject(world);
        worldSo.FindProperty("effect").objectReferenceValue = asset;
        worldSo.FindProperty("visualEffect").objectReferenceValue = null;
        worldSo.FindProperty("inputRouter").objectReferenceValue = null;
        worldSo.FindProperty("useRuntimeCopy").boolValue = true;
        SerializedProperty library = worldSo.FindProperty("passLibrary");
        library.arraySize = PassLibraryPaths.Length;
        for (int i = 0; i < PassLibraryPaths.Length; i++)
        {
            library.GetArrayElementAtIndex(i).objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<ComputeShader>(PassLibraryPaths[i]);
        }

        worldSo.ApplyModifiedPropertiesWithoutUndo();

        if (play)
        {
            InkInput input = host.AddComponent<InkInput>();
            InkTidePanel panel = host.AddComponent<InkTidePanel>();
            LoopRetentionMeter meter = host.AddComponent<LoopRetentionMeter>();
            SerializedObject inputSo = new SerializedObject(input);
            inputSo.FindProperty("world").objectReferenceValue = world;
            inputSo.FindProperty("rayCamera").objectReferenceValue = camera;
            inputSo.FindProperty("panel").objectReferenceValue = panel;
            inputSo.FindProperty("meter").objectReferenceValue = meter;
            inputSo.FindProperty("strokeRadius").floatValue = 3f;
            inputSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject panelSo = new SerializedObject(panel);
            panelSo.FindProperty("world").objectReferenceValue = world;
            panelSo.FindProperty("input").objectReferenceValue = input;
            panelSo.FindProperty("meter").objectReferenceValue = meter;
            panelSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject meterSo = new SerializedObject(meter);
            meterSo.FindProperty("world").objectReferenceValue = world;
            meterSo.FindProperty("input").objectReferenceValue = input;
            meterSo.ApplyModifiedPropertiesWithoutUndo();
        }
        else
        {
            InkPerfLoop loop = host.AddComponent<InkPerfLoop>();
            SerializedObject loopSo = new SerializedObject(loop);
            loopSo.FindProperty("world").objectReferenceValue = world;
            loopSo.ApplyModifiedPropertiesWithoutUndo();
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
