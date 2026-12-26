using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class InkTideG4PerfTools
{
    private const string SourceAsset = "Assets/InkTide/Effects/InkTide_G4_Play.asset";
    private const string PerfAsset = "Assets/InkTide/Effects/InkTide_G4_Perf.asset";
    private const string PerfScene = "Assets/InkTide/Scenes/InkTide_G4_Perf.unity";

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

    [MenuItem("Tools/InkTide/Create G4 Perf Scene")]
    public static void CreateG4Perf()
    {
        string previous = SceneManager.GetActiveScene().path;

        CreateAsset();
        CreateScene();
        EnableInBuild(PerfScene);
        AssetDatabase.SaveAssets();

        if (!string.IsNullOrEmpty(previous))
        {
            EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }

        Debug.Log("InkTide: created G4 Perf scene.");
    }

    private static void CreateAsset()
    {
        if (AssetDatabase.LoadAssetAtPath<EffectAsset>(PerfAsset) != null)
        {
            AssetDatabase.DeleteAsset(PerfAsset);
        }

        AssetDatabase.CopyAsset(SourceAsset, PerfAsset);
        AssetDatabase.SaveAssets();
    }

    private static void CreateScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Camera camera = Camera.main;
        camera.orthographic = true;
        camera.orthographicSize = 22.5f;
        camera.transform.SetPositionAndRotation(new Vector3(0f, 40f, 0f), Quaternion.Euler(90f, 0f, 0f));
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.04f, 0.05f, 0.07f, 1f);
        camera.gameObject.AddComponent<FPSDisplay>();

        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(PerfAsset);
        GameObject host = new GameObject("InkTide G4 Perf");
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
        matchSo.FindProperty("perfLoad").boolValue = true;
        matchSo.FindProperty("startEmpty").boolValue = false;
        matchSo.FindProperty("autoStart").boolValue = true;
        matchSo.FindProperty("matchSeconds").floatValue = 300f;
        matchSo.FindProperty("g4Mode").boolValue = true;
        matchSo.FindProperty("beaconRadius").floatValue = 3f;
        matchSo.FindProperty("beaconGrowthTrial").boolValue = false;
        matchSo.FindProperty("fireRepulsionTrial").boolValue = true;
        matchSo.FindProperty("fireRepulsionFieldEnabled").boolValue = true;
        matchSo.FindProperty("fireRepulsionStrength").floatValue = InkMatchController.TrialRepulsionStrength;
        matchSo.FindProperty("fireRepulsionRadius").floatValue = InkMatchController.TrialRepulsionRadius;
        matchSo.FindProperty("fireRepulsionEdge").floatValue = InkMatchController.TrialRepulsionEdge;
        matchSo.ApplyModifiedPropertiesWithoutUndo();

        InkPerfLoop loop = host.AddComponent<InkPerfLoop>();
        InkG4PerfDriver driver = host.AddComponent<InkG4PerfDriver>();
        SerializedObject loopSo = new SerializedObject(loop);
        loopSo.FindProperty("world").objectReferenceValue = world;
        loopSo.FindProperty("center").vector2Value = InkG4PerfDriver.SharedCenter;
        loopSo.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject driverSo = new SerializedObject(driver);
        driverSo.FindProperty("world").objectReferenceValue = world;
        driverSo.FindProperty("fire").objectReferenceValue = fire;
        driverSo.FindProperty("loop").objectReferenceValue = loop;
        driverSo.FindProperty("match").objectReferenceValue = match;
        driverSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, PerfScene);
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
}
