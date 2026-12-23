using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[TestFixture]
public class InkTideG1WorldTests
{
    private const string PlayAsset = "Assets/InkTide/Effects/InkTide_G1_Play.asset";
    private const string PerfAsset = "Assets/InkTide/Effects/InkTide_G1_Perf.asset";
    private const string PlayScene = "Assets/InkTide/Scenes/InkTide_G1_Play.unity";
    private const string PerfScene = "Assets/InkTide/Scenes/InkTide_G1_Perf.unity";

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        if (AssetDatabase.LoadAssetAtPath<EffectAsset>(PlayAsset) == null)
        {
            InkTideG1Tools.CreateG1Scenes();
        }
    }

    [Test]
    public void Queue_OrderSplitRebuildAndAlloc()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(PlayAsset, out SimulationWorld world);
        try
        {
            for (int i = 0; i < 5; i++)
            {
                world.EnqueueStroke(Seg(i));
            }

            Assert.AreEqual(5, world.PendingStrokeCount);
            Step(world);
            Assert.AreEqual(0, world.PendingStrokeCount);

            for (int i = 0; i < 100; i++)
            {
                world.EnqueueStroke(Seg(i));
            }

            Assert.AreEqual(100, world.PendingStrokeCount);
            Step(world);
            Assert.AreEqual(36, world.PendingStrokeCount);
            Step(world);
            Assert.AreEqual(0, world.PendingStrokeCount);

            world.EnqueueStroke(Seg(1));
            world.Rebuild();
            Assert.AreEqual(0, world.PendingStrokeCount);

            for (int i = 0; i < 8; i++)
            {
                world.EnqueueStroke(Seg(i));
                Step(world);
            }

            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++)
            {
                world.EnqueueStroke(Seg(i));
                Step(world);
            }

            long allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0, allocated);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void RuntimeCopy_KeepsSourceAndRebuild()
    {
        EffectAsset asset = Load(PlayAsset);
        string before = EditorJsonUtility.ToJson(asset);
        GameObject host = new GameObject("G1Copy");
        host.SetActive(false);
        try
        {
            SimulationWorld world = host.AddComponent<SimulationWorld>();
            SerializedObject so = new SerializedObject(world);
            so.FindProperty("effect").objectReferenceValue = asset;
            so.FindProperty("useRuntimeCopy").boolValue = true;
            AssignLibrary(so.FindProperty("passLibrary"));
            so.ApplyModifiedPropertiesWithoutUndo();

            EffectAsset copyBefore = world.Effect;
            Assert.AreNotSame(asset, copyBefore);
            Assert.AreEqual(asset.name, copyBefore.name);
            FindDecay(copyBefore).DecayRate = 0.3f;
            copyBefore.Teams[0].Cruise = 5f;
            copyBefore.SetSwarmPoints(new[]
            {
                new SwarmPoint { PositionXZ = new Vector2(4f, 1f), Weight = 0.4f, Radius = 10f, Edge = 0.25f },
            });
            Assert.AreEqual(before, EditorJsonUtility.ToJson(asset));

            host.SetActive(true);
            world.Rebuild();
            Assert.AreSame(copyBefore, world.Effect);
            Assert.AreEqual(0.3f, FindDecay(world.Effect).DecayRate, 1e-5f);
            Assert.AreEqual(5f, world.Effect.Teams[0].Cruise, 1e-5f);
            Assert.AreEqual(4f, world.Effect.SwarmPoints[0].PositionXZ.x, 1e-5f);
            Assert.AreEqual(before, EditorJsonUtility.ToJson(asset));
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }

        GameObject plainHost = new GameObject("G1Plain");
        plainHost.SetActive(false);
        try
        {
            SimulationWorld plain = plainHost.AddComponent<SimulationWorld>();
            SerializedObject so = new SerializedObject(plain);
            so.FindProperty("effect").objectReferenceValue = asset;
            so.FindProperty("useRuntimeCopy").boolValue = false;
            AssignLibrary(so.FindProperty("passLibrary"));
            so.ApplyModifiedPropertiesWithoutUndo();
            Assert.AreSame(asset, plain.Effect);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(plainHost);
        }
    }

    [Test]
    public void Scenes_CompositionValidatorsAndSixtyFrames()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        AssertAsset(Load(PlayAsset), 5000, 8.1f, 12f);
        AssertAsset(Load(PerfAsset), 10000, 11.5f, 15f);
        Assert.IsEmpty(SpatialHashValidator.Validate(Load(PlayAsset).Passes, Load(PlayAsset)));
        Assert.IsEmpty(SpatialHashValidator.Validate(Load(PerfAsset).Passes, Load(PerfAsset)));
        Assert.IsEmpty(SwarmPointValidator.Validate(Load(PlayAsset).Passes, Load(PlayAsset)));
        Assert.IsEmpty(SwarmPointValidator.Validate(Load(PerfAsset).Passes, Load(PerfAsset)));

        string previous = SceneManager.GetActiveScene().path;
        try
        {
            AssertScene(PlayScene, fps: false);
            AssertScene(PerfScene, fps: true);
        }
        finally
        {
            if (!string.IsNullOrEmpty(previous))
            {
                EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            }
        }

        AssertFinite(PlayAsset);
        AssertFinite(PerfAsset);
    }

    [Test]
    public void ParticleBuffer_BeforeBuildIsFalse()
    {
        GameObject host = new GameObject("G1Buf");
        host.SetActive(false);
        try
        {
            SimulationWorld world = host.AddComponent<SimulationWorld>();
            Assert.IsFalse(world.TryGetParticleBuffer(BuiltinAttributes.Position, out _));
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }

    private static void AssertAsset(EffectAsset asset, int particles, float radius, float z)
    {
        Assert.AreEqual(15, asset.Passes.Count);
        Assert.AreEqual(1, asset.Fields.Count);
        Assert.AreEqual("current", asset.Fields[0].Name);
        Assert.AreEqual(new Vector2Int(256, 128), asset.Fields[0].Resolution);
        Assert.AreEqual(new Vector2(128f, 64f), asset.Fields[0].Size);
        Assert.AreEqual(0.5f, asset.ParticleSize, 1e-5f);
        Assert.AreEqual(2, asset.Teams.Count);
        Assert.AreEqual(1, asset.SwarmPoints.Count);
        Assert.AreEqual(0.6f, asset.SwarmPoints[0].Weight, 1e-4f);
        SwarmSource swarm = (SwarmSource)asset.ResolveSource();
        int total = 0;
        for (int i = 0; i < swarm.Spawns.Count; i++)
        {
            Assert.AreEqual(0, swarm.Spawns[i].TeamIndex);
            Assert.AreEqual(radius, swarm.Spawns[i].Radius, 1e-4f);
            total += swarm.Spawns[i].Count;
        }

        Assert.AreEqual(particles, total);
        Assert.AreEqual(-z, swarm.Spawns[0].Center.y, 1e-4f);
        Assert.IsInstanceOf<DecayFieldPass>(asset.Passes[0]);
        Assert.IsInstanceOf<StrokeInjectFieldPass>(asset.Passes[1]);
        Assert.IsInstanceOf<SampleVelocityFieldPass>(asset.Passes[8]);
        Assert.AreEqual(6f, ((SampleVelocityFieldPass)asset.Passes[8]).Strength, 1e-4f);
        Assert.AreEqual(0f, ((SampleVelocityFieldPass)asset.Passes[11]).Strength, 1e-4f);
        Assert.AreEqual(new Vector3(64f, 0f, 32f), ((BoxBoundsPass)asset.Passes[13]).Extents);
    }

    private static void AssertScene(string path, bool fps)
    {
        Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(path), path);
        EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        Camera camera = Camera.main;
        Assert.IsNotNull(camera, path);
        Assert.AreEqual(22.5f, camera.orthographicSize, 1e-4f, path);
        Assert.AreEqual(fps, camera.GetComponent<FPSDisplay>() != null, path);
        SimulationWorld world = Object.FindAnyObjectByType<SimulationWorld>();
        Assert.IsNotNull(world, path);
        Assert.IsTrue(world.UseRuntimeCopy, path);
        Assert.IsNull(Object.FindAnyObjectByType<InputRouter>(), path);
        Assert.IsTrue(IsEnabled(path), path);
    }

    private static void AssertFinite(string path)
    {
        GameObject host = CreateWorld(path, out SimulationWorld world);
        try
        {
            for (int i = 0; i < 60; i++)
            {
                Step(world);
            }

            Assert.IsTrue(world.TryGetParticleBuffer(BuiltinAttributes.Position, out GraphicsBuffer buffer));
            Vector3[] position = new Vector3[buffer.count];
            buffer.GetData(position);
            for (int i = 0; i < position.Length; i++)
            {
                Assert.IsFalse(float.IsNaN(position[i].x) || float.IsInfinity(position[i].x), path);
                Assert.IsFalse(float.IsNaN(position[i].z) || float.IsInfinity(position[i].z), path);
            }
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    private static GameObject CreateWorld(string assetPath, out SimulationWorld world)
    {
        GameObject host = new GameObject("G1World");
        host.SetActive(false);
        world = host.AddComponent<SimulationWorld>();
        SerializedObject so = new SerializedObject(world);
        so.FindProperty("effect").objectReferenceValue = Load(assetPath);
        so.FindProperty("useRuntimeCopy").boolValue = true;
        AssignLibrary(so.FindProperty("passLibrary"));
        so.ApplyModifiedPropertiesWithoutUndo();
        host.SetActive(true);
        world.Rebuild();
        Assert.IsTrue(world.enabled);
        return host;
    }

    private static void AssignLibrary(SerializedProperty library)
    {
        string[] paths =
        {
            "Assets/Shaders/GPU/Passes/FieldPasses.compute",
            "Assets/Shaders/GPU/Passes/DynamicsPasses.compute",
            "Assets/Shaders/GPU/Passes/SpatialHashPasses.compute",
            "Assets/Shaders/GPU/Passes/BoidsPasses.compute",
            "Assets/Shaders/GPU/Passes/FieldNeighborPasses.compute",
            "Assets/Shaders/GPU/Passes/FieldDensityPressure.compute",
            "Assets/Shaders/GPU/Passes/StrokeFieldPasses.compute",
        };
        library.arraySize = paths.Length;
        for (int i = 0; i < paths.Length; i++)
        {
            library.GetArrayElementAtIndex(i).objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<ComputeShader>(paths[i]);
        }
    }

    private static void Step(SimulationWorld world)
    {
        MethodInfo update = typeof(SimulationWorld).GetMethod(
            "Update", BindingFlags.Instance | BindingFlags.NonPublic);
        update.Invoke(world, null);
    }

    private static StrokeSegment Seg(int i)
    {
        return new StrokeSegment
        {
            A = new Vector3(i, 0f, 0f),
            B = new Vector3(i + 0.5f, 0f, 0f),
            Radius = 3f,
            Weight = 1f,
        };
    }

    private static DecayFieldPass FindDecay(EffectAsset asset)
    {
        return (DecayFieldPass)asset.Passes[0];
    }

    private static EffectAsset Load(string path)
    {
        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        Assert.IsNotNull(asset, path);
        return asset;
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
}
