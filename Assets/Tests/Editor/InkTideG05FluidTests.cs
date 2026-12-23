using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.VFX;

[TestFixture]
public class InkTideG05FluidTests
{
    private const float DeltaTime = 1f / 60f;
    private const int Frames = 60;
    private const string Fluid128 = "Assets/Effects/InkTide_G05_Fluid_128_J40.asset";
    private const string FluidQ0 = "Assets/Effects/InkTide_G05_Fluid_256_Q0.asset";
    private const string FluidJ15 = "Assets/Effects/InkTide_G05_Fluid_256_J15.asset";
    private const string FluidJ40 = "Assets/Effects/InkTide_G05_Fluid_256_J40.asset";
    private const string Scene128 = "Assets/Scenes/InkTide_G05_Fluid_128_J40.unity";
    private const string SceneQ0 = "Assets/Scenes/InkTide_G05_Fluid_256_Q0.unity";
    private const string SceneJ15 = "Assets/Scenes/InkTide_G05_Fluid_256_J15.unity";
    private const string SceneJ40 = "Assets/Scenes/InkTide_G05_Fluid_256_J40.unity";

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
    };

    [Test]
    public void Presets_MatchFluidComposition()
    {
        AssertFluid(Load(Fluid128), new Vector2Int(128, 128), new Vector2(32f, 32f), 40, true, Fluid128);
        AssertFluid(Load(FluidQ0), new Vector2Int(256, 128), new Vector2(128f, 64f), 15, false, FluidQ0);
        AssertFluid(Load(FluidJ15), new Vector2Int(256, 128), new Vector2(128f, 64f), 15, true, FluidJ15);
        AssertFluid(Load(FluidJ40), new Vector2Int(256, 128), new Vector2(128f, 64f), 40, true, FluidJ40);
    }

    [Test]
    public void Scenes_AreEnabledFramedAndScripted()
    {
        string previous = SceneManager.GetActiveScene().path;
        try
        {
            AssertScene(Scene128, 16f, 2f);
            AssertScene(SceneQ0, 22.5f, 4f);
            AssertScene(SceneJ15, 22.5f, 4f);
            AssertScene(SceneJ40, 22.5f, 4f);
        }
        finally
        {
            if (!string.IsNullOrEmpty(previous))
            {
                EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            }
        }
    }

    [Test]
    public void Worlds_BuildWithoutErrorsOrWarnings()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        AssertWorldClean(Fluid128);
        AssertWorldClean(FluidQ0);
        AssertWorldClean(FluidJ15);
        AssertWorldClean(FluidJ40);
    }

    [Test]
    [Timeout(600000)]
    public void Chains_SixtyFramesWithImpulse_StayFinite()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        AssertFinite(Fluid128, false);
        AssertFinite(FluidQ0, true);
        AssertFinite(FluidJ15, false);
        AssertFinite(FluidJ40, false);
    }

    private static void AssertFluid(
        EffectAsset asset,
        Vector2Int resolution,
        Vector2 size,
        int jacobi,
        bool enabled,
        string name)
    {
        Assert.IsInstanceOf<NoneSource>(asset.ResolveSource(), name);
        Assert.AreEqual(4, asset.Fields.Count, name);
        for (int i = 0; i < asset.Fields.Count; i++)
        {
            FieldDescriptor field = asset.Fields[i];
            Assert.AreEqual(resolution, field.Resolution, name + " " + field.Name);
            Assert.AreEqual(size, field.Size, name + " " + field.Name);
            float texelX = field.Size.x / field.Resolution.x;
            float texelY = field.Size.y / field.Resolution.y;
            Assert.AreEqual(texelX, texelY, 1e-5f, name + " square texel " + field.Name);
        }

        Assert.AreEqual(10, asset.Passes.Count, name);
        Assert.IsInstanceOf<TouchInjectVelocityFieldPass>(asset.Passes[0], name);
        Assert.IsInstanceOf<SeedScalarDiskPass>(asset.Passes[1], name);
        Assert.IsInstanceOf<JacobiPhiPass>(asset.Passes[4], name);
        Assert.AreEqual(jacobi, ((JacobiPhiPass)asset.Passes[4]).Iterations, name);
        for (int i = 0; i < asset.Passes.Count; i++)
        {
            Assert.AreEqual(enabled, asset.Passes[i].Enabled, name + " pass " + i);
        }

        Assert.AreEqual(1, asset.DebugFieldQuads.Count, name);
        Assert.AreEqual("dye", asset.DebugFieldQuads[0].fieldName, name);
    }

    private static void AssertWorldClean(string path)
    {
        GameObject host = new GameObject("InkTideG05FluidWorld");
        host.SetActive(false);
        List<string> problems = new List<string>();
        Application.LogCallback callback = (condition, stack, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Warning || type == LogType.Assert)
            {
                problems.Add(type + ": " + condition);
            }
        };
        Application.logMessageReceived += callback;
        try
        {
            EffectAsset asset = Load(path);
            VisualEffect vfx = host.AddComponent<VisualEffect>();
            SimulationWorld world = host.AddComponent<SimulationWorld>();
            SerializedObject soWorld = new SerializedObject(world);
            soWorld.FindProperty("effect").objectReferenceValue = asset;
            soWorld.FindProperty("visualEffect").objectReferenceValue = vfx;
            SerializedProperty library = soWorld.FindProperty("passLibrary");
            library.arraySize = PassLibraryPaths.Length;
            for (int i = 0; i < PassLibraryPaths.Length; i++)
            {
                ComputeShader shader = AssetDatabase.LoadAssetAtPath<ComputeShader>(PassLibraryPaths[i]);
                Assert.IsNotNull(shader, PassLibraryPaths[i]);
                library.GetArrayElementAtIndex(i).objectReferenceValue = shader;
            }

            soWorld.ApplyModifiedPropertiesWithoutUndo();
            world.Rebuild();
            Assert.IsTrue(world.enabled, path + " Build failure disables SimulationWorld.");
            Assert.IsEmpty(problems, path + " " + string.Join(" | ", problems));
        }
        finally
        {
            Application.logMessageReceived -= callback;
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    private static void AssertFinite(string path, bool expectZero)
    {
        EffectAsset asset = Object.Instantiate(Load(path));
        try
        {
            FieldDescriptor[] descriptors = new FieldDescriptor[asset.Fields.Count];
            for (int i = 0; i < descriptors.Length; i++)
            {
                descriptors[i] = asset.Fields[i];
            }

            using (FieldTestHarness harness = new FieldTestHarness(
                descriptors,
                "Assets/Shaders/GPU/Passes/FieldPasses.compute",
                "Assets/Shaders/GPU/Passes/FluidPasses.compute",
                "Assets/Shaders/GPU/Passes/GrayScottPasses.compute"))
            {
                IReadOnlyList<SimPass> passes = asset.Passes;
                for (int i = 0; i < passes.Count; i++)
                {
                    passes[i].Initialize(harness.Context);
                }

                Vector2 size = asset.Fields[0].Size;
                Vector3 origin = asset.Fields[0].Origin;
                Vector3 axisU = asset.Fields[0].AxisU;
                Vector3 axisV = asset.Fields[0].AxisV;
                Vector3 start = ScriptedTouchStroke.UvToWorld(new Vector2(0.5f, 0.25f), origin, axisU, axisV, size);
                Vector3 end = ScriptedTouchStroke.UvToWorld(new Vector2(0.5f, 0.75f), origin, axisU, axisV, size);
                int strokeFrames = Mathf.RoundToInt(0.5f / DeltaTime);
                Vector3 prev = start;
                for (int frame = 0; frame < Frames; frame++)
                {
                    if (frame < strokeFrames)
                    {
                        ScriptedTouchSample sample = ScriptedTouchStroke.Evaluate(frame * DeltaTime, 0.5f, start, end);
                        Vector3 pos = sample.Position;
                        Vector3 delta = frame == 0 ? Vector3.zero : pos - prev;
                        prev = pos;
                        harness.SetTouches(new[]
                        {
                            new TouchForce
                            {
                                Position = pos,
                                Delta = delta,
                                Radius = size.x > 40f ? 4f : 2f,
                                Strength = 10f,
                            },
                        });
                    }
                    else
                    {
                        harness.SetTouches(System.Array.Empty<TouchForce>());
                    }

                    for (int i = 0; i < passes.Count; i++)
                    {
                        if (passes[i] != null && passes[i].Enabled)
                        {
                            harness.RunPass(passes[i], DeltaTime);
                        }
                    }
                }

                float[] dye = harness.ReadScalar("dye");
                Vector2[] velocity = harness.ReadVelocity("velocity");
                float[] fluidD = harness.ReadScalar("fluidD");
                float[] fluidPhi = harness.ReadScalar("fluidPhi");
                AssertFiniteValues(dye, path + " dye");
                AssertFiniteValues(velocity, path + " velocity");
                AssertFiniteValues(fluidD, path + " fluidD");
                AssertFiniteValues(fluidPhi, path + " fluidPhi");
                if (expectZero)
                {
                    AssertAllZero(dye, path + " dye");
                    AssertAllZero(velocity, path + " velocity");
                    AssertAllZero(fluidD, path + " fluidD");
                    AssertAllZero(fluidPhi, path + " fluidPhi");
                }
            }
        }
        finally
        {
            DisposePasses(asset);
            Object.DestroyImmediate(asset);
        }
    }

    private static void AssertFiniteValues(float[] values, string name)
    {
        for (int i = 0; i < values.Length; i++)
        {
            Assert.IsFalse(float.IsNaN(values[i]) || float.IsInfinity(values[i]), name);
        }
    }

    private static void AssertFiniteValues(Vector2[] values, string name)
    {
        for (int i = 0; i < values.Length; i++)
        {
            Assert.IsFalse(float.IsNaN(values[i].x) || float.IsNaN(values[i].y), name);
            Assert.IsFalse(float.IsInfinity(values[i].x) || float.IsInfinity(values[i].y), name);
        }
    }

    private static void AssertAllZero(float[] values, string name)
    {
        for (int i = 0; i < values.Length; i++)
        {
            Assert.AreEqual(0f, values[i], 1e-6f, name);
        }
    }

    private static void AssertAllZero(Vector2[] values, string name)
    {
        for (int i = 0; i < values.Length; i++)
        {
            Assert.AreEqual(0f, values[i].x, 1e-6f, name);
            Assert.AreEqual(0f, values[i].y, 1e-6f, name);
        }
    }

    private static void AssertScene(string scenePath, float cameraSize, float touchRadius)
    {
        Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath), scenePath);
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        Camera camera = Camera.main;
        Assert.IsNotNull(camera, scenePath);
        Assert.IsTrue(camera.orthographic, scenePath);
        Assert.AreEqual(cameraSize, camera.orthographicSize, 1e-4f, scenePath);
        Assert.IsNotNull(camera.GetComponent<FPSDisplay>(), scenePath);
        SimulationWorld world = Object.FindAnyObjectByType<SimulationWorld>();
        Assert.IsNotNull(world, scenePath);
        InputRouter router = Object.FindAnyObjectByType<InputRouter>();
        Assert.IsNotNull(router, scenePath);
        ScriptedTouchStroke stroke = Object.FindAnyObjectByType<ScriptedTouchStroke>();
        Assert.IsNotNull(stroke, scenePath);
        Assert.AreEqual(new Vector2(0.5f, 0.25f), stroke.StartUV, scenePath);
        Assert.AreEqual(new Vector2(0.5f, 0.75f), stroke.EndUV, scenePath);
        Assert.AreEqual(0.5f, stroke.Duration, 1e-5f, scenePath);
        SerializedObject routerSo = new SerializedObject(router);
        Assert.AreEqual(touchRadius, routerSo.FindProperty("touchRadius").floatValue, 1e-4f, scenePath);
        Assert.AreEqual((int)InteractionPlaneMode.GroundXZ, routerSo.FindProperty("planeMode").enumValueIndex, scenePath);
        Assert.IsTrue(IsEnabled(scenePath), scenePath);
    }

    private static bool IsEnabled(string scenePath)
    {
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        for (int i = 0; i < scenes.Length; i++)
        {
            if (scenes[i].path == scenePath)
            {
                return scenes[i].enabled;
            }
        }

        return false;
    }

    private static EffectAsset Load(string path)
    {
        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        Assert.IsNotNull(asset, path + " — run Tools/M3D/Create Ink Tide G05 Fluid Effects");
        return asset;
    }

    private static void DisposePasses(EffectAsset asset)
    {
        IReadOnlyList<SimPass> passes = asset.Passes;
        for (int i = 0; i < passes.Count; i++)
        {
            if (passes[i] is System.IDisposable disposable)
            {
                disposable.Dispose();
            }
        }
    }
}
