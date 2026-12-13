using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[TestFixture]
public class BoidsHashSeparationSceneTests
{
    private const float DeltaTime = 1f / 60f;
    private const int Frames = 30;

    private static readonly string[] Variants =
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

    private readonly List<EffectAsset> copies = new List<EffectAsset>();

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < copies.Count; i++)
        {
            DisposePasses(copies[i]);
            UnityEngine.Object.DestroyImmediate(copies[i]);
        }

        copies.Clear();
    }

    [Test]
    public void Presets_MatchSeparationConstants()
    {
        for (int i = 0; i < Variants.Length; i++)
        {
            string name = Variants[i];
            bool jitter = !name.EndsWith("-nojit", StringComparison.Ordinal);
            float g0 = name.Contains("-g100") ? 100f : name.Contains("-g25") ? 25f : name.Contains("-g10") ? 10f : 5f;
            float texel = name.StartsWith("h020", StringComparison.Ordinal) ? 0.2f : 0.16f;
            float weight = StudyPressureWeight(name);
            AssertSmall(Load(SmallAsset(name)), weight, g0, jitter, texel, name);
            AssertLarge(Load(LargeAsset(name)), weight, g0, jitter, texel, name);
        }
    }

    [Test]
    public void Validator_AcceptsEveryPresetWithoutWarnings()
    {
        for (int i = 0; i < Variants.Length; i++)
        {
            string name = Variants[i];
            Assert.IsEmpty(SpatialHashValidator.Validate(Load(SmallAsset(name)).Passes, Load(SmallAsset(name))), name);
            Assert.IsEmpty(SpatialHashValidator.Validate(Load(LargeAsset(name)).Passes, Load(LargeAsset(name))), name);
        }
    }

    [Test]
    public void Scenes_AreEnabledAndFrameTheWorld()
    {
        string previous = SceneManager.GetActiveScene().path;
        try
        {
            for (int i = 0; i < Variants.Length; i++)
            {
                string name = Variants[i];
                float smallCamera = name.StartsWith("h020", StringComparison.Ordinal) ? 46f : 49f;
                AssertScene(SmallScene(name), smallCamera);
                AssertScene(LargeScene(name), 65f);
                Assert.IsTrue(IsEnabled(SmallScene(name)), name);
                Assert.IsTrue(IsEnabled(LargeScene(name)), name);
            }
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
    [Timeout(600000)]
    public void Chains_ThirtyFrames_StayFinite()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        for (int i = 0; i < Variants.Length; i++)
        {
            AssertFinite(SmallAsset(Variants[i]), 3000);
            AssertFinite(LargeAsset(Variants[i]), 20000);
        }
    }

    private static void AssertSmall(EffectAsset asset, float weight, float g0, bool jitter, float texel, string name)
    {
        Assert.AreEqual(1f, asset.SimulationSpeed, name);
        Assert.AreEqual(0.5f, asset.ParticleSize, name);
        Assert.AreEqual(9, asset.Passes.Count, name);
        Assert.IsFalse(asset.Passes[0] is BuildSpatialHashPass, name);
        float world = texel == 0.2f ? 90f : 96f;
        float half = world * 0.5f;
        var extents = new Vector3(half, 0f, half);
        FieldNeighborCollectPass collect = (FieldNeighborCollectPass)asset.Passes[0];
        Assert.AreEqual(FieldCollectMode.Scatter, collect.Mode, name);
        Assert.AreEqual(1f, collect.TexelSize, name);
        Assert.AreEqual(3, collect.RefreshInterval, name);
        Assert.IsFalse(collect.SortedOrder, name);
        Assert.AreEqual(extents, collect.Extents, name);
        FieldDensityPressurePass pressure = (FieldDensityPressurePass)asset.Passes[4];
        AssertPressure(pressure, texel, weight, g0, jitter, extents, false, name);
        Assert.AreEqual(extents, ((BoxBoundsPass)asset.Passes[7]).Extents, name);
        Assert.AreEqual(BoundsBehaviour.Wrap, ((BoxBoundsPass)asset.Passes[7]).Behaviour, name);
        SwarmSource swarm = (SwarmSource)asset.ResolveSource();
        Assert.AreEqual(1500, swarm.Spawns[0].Count, name);
        Assert.AreEqual(1500, swarm.Spawns[1].Count, name);
        float scale = world / 90f;
        Assert.AreEqual(9f * scale, swarm.Spawns[0].Radius, 1e-4f, name);
        Assert.AreEqual(-16f * scale, swarm.Spawns[0].Center.x, 1e-4f, name);
        Assert.AreEqual(16f * scale, swarm.Spawns[1].Center.x, 1e-4f, name);
        Assert.AreEqual(1f, swarm.Spawns[0].InitialDirection.x, 1e-4f, name);
        Assert.AreEqual(-1f, swarm.Spawns[1].InitialDirection.x, 1e-4f, name);
        AssertStudyTeams(asset, name);
    }

    private static void AssertLarge(EffectAsset asset, float weight, float g0, bool jitter, float texel, string name)
    {
        Assert.AreEqual(1f, asset.SimulationSpeed, name);
        Assert.AreEqual(0.5f, asset.ParticleSize, name);
        Assert.AreEqual(10, asset.Passes.Count, name);
        var extents = new Vector3(64f, 0f, 64f);
        BuildSpatialHashPass hash = (BuildSpatialHashPass)asset.Passes[0];
        Assert.AreEqual(1f, hash.MinCellSize, name);
        Assert.AreEqual(12, hash.RefreshInterval, name);
        Assert.IsTrue(hash.Wrap, name);
        Assert.IsFalse(hash.UseConditionalWrap, name);
        Assert.AreEqual(extents, hash.Extents, name);
        FieldNeighborCollectPass collect = (FieldNeighborCollectPass)asset.Passes[1];
        Assert.AreEqual(FieldCollectMode.Scatter, collect.Mode, name);
        Assert.IsTrue(collect.SortedOrder, name);
        Assert.AreEqual(3, collect.RefreshInterval, name);
        Assert.AreEqual(1f, collect.TexelSize, name);
        FieldDensityPressurePass pressure = (FieldDensityPressurePass)asset.Passes[5];
        AssertPressure(pressure, texel, weight, g0, jitter, extents, true, name);
        Assert.IsFalse(((FieldNeighborForcePass)asset.Passes[4]).SortedOrder, name);
        SwarmSource swarm = (SwarmSource)asset.ResolveSource();
        Assert.AreEqual(10000, swarm.Spawns[0].Count, name);
        Assert.AreEqual(10000, swarm.Spawns[1].Count, name);
        Assert.AreEqual(23f, swarm.Spawns[0].Radius, 1e-4f, name);
        Assert.AreEqual(-32f, swarm.Spawns[0].Center.x, 1e-4f, name);
        Assert.AreEqual(32f, swarm.Spawns[1].Center.x, 1e-4f, name);
        Assert.AreEqual(1f, swarm.Spawns[0].InitialDirection.x, 1e-4f, name);
        Assert.AreEqual(-1f, swarm.Spawns[1].InitialDirection.x, 1e-4f, name);
        AssertStudyTeams(asset, name);
    }

    private static float StudyPressureWeight(string name)
    {
        if (!name.StartsWith("s0d-", StringComparison.Ordinal))
        {
            return name.Contains("-w2-") ? 2f : name.Contains("-w12-") ? 1.2f : 0.8f;
        }

        string body = name.EndsWith("-i1", StringComparison.Ordinal) ? name.Substring(0, name.Length - 3) : name;
        string token = body.Split('-')[3].Substring(1).Replace('p', '.');
        return float.Parse(token, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static void AssertStudyTeams(EffectAsset asset, string name)
    {
        float separation = 1.2f;
        float inter = 4f;
        if (name.StartsWith("s0d-", StringComparison.Ordinal))
        {
            bool strangers = name.EndsWith("-i1", StringComparison.Ordinal);
            string body = strangers ? name.Substring(0, name.Length - 3) : name;
            string token = body.Split('-')[2].Substring(2).Replace('p', '.');
            separation = float.Parse(token, System.Globalization.CultureInfo.InvariantCulture);
            inter = strangers ? 1f : 4f;
        }

        IReadOnlyList<TeamProfile> teams = asset.Teams;
        Assert.AreEqual(2, teams.Count, name);
        for (int i = 0; i < teams.Count; i++)
        {
            Assert.AreEqual(separation, teams[i].SeparationWeight, 1e-4f, name);
            Assert.AreEqual(inter, teams[i].InterGroupSeparationMultiplier, 1e-4f, name);
            Assert.AreEqual(0.8f, teams[i].AlignmentWeight, 1e-4f, name);
            Assert.AreEqual(0.6f, teams[i].CohesionWeight, 1e-4f, name);
        }
    }

    private static void AssertPressure(
        FieldDensityPressurePass pressure, float texel, float weight, float g0, bool jitter, Vector3 extents, bool scatterSorted, string name)
    {
        Assert.AreEqual(texel, pressure.PressureTexel, 1e-5f, name);
        Assert.AreEqual(weight, pressure.Weight, 1e-4f, name);
        Assert.AreEqual(g0, pressure.G0, 1e-4f, name);
        Assert.AreEqual(jitter, pressure.Jitter, name);
        Assert.AreEqual(1, pressure.JitterSeed, name);
        Assert.AreEqual(1, pressure.GridUpdateInterval, name);
        Assert.AreEqual(1, pressure.ForceInterleave, name);
        Assert.AreEqual(scatterSorted, pressure.ScatterSorted, name);
        Assert.AreEqual(extents, pressure.Extents, name);
    }

    private void AssertFinite(string path, int perTeam)
    {
        EffectAsset asset = Instantiate(path);
        ParticleSet particles = new ParticleSet();
        FieldSet fields = new FieldSet();
        CommandBuffer cmd = new CommandBuffer { name = "SeparationThirty" };
        GraphicsBuffer teams = null;
        try
        {
            SwarmSource swarm = (SwarmSource)asset.ResolveSource();
            swarm.Setup(particles);
            RegisterLikeWorld(particles, asset);
            Graphics.CopyBuffer(
                particles.Get(BuiltinAttributes.RestPosition),
                particles.Get(BuiltinAttributes.Position));
            fields.Allocate(asset.Fields, cmd);
            Graphics.ExecuteCommandBuffer(cmd);
            cmd.Clear();
            teams = new GraphicsBuffer(GraphicsBuffer.Target.Structured, TeamProfile.MaxTeams, TeamParams.Stride);
            TeamParams.Upload(teams, asset.Teams);
            SimContext context = new SimContext(particles, fields, LoadLibrary(), null);
            context.Cmd = cmd;
            context.Teams = teams;
            IReadOnlyList<SimPass> passes = asset.Passes;
            for (int i = 0; i < passes.Count; i++)
            {
                passes[i].Initialize(context);
            }

            for (int frame = 0; frame < Frames; frame++)
            {
                cmd.Clear();
                for (int i = 0; i < passes.Count; i++)
                {
                    passes[i].Execute(context, DeltaTime);
                }

                Graphics.ExecuteCommandBuffer(cmd);
            }

            Assert.AreEqual(perTeam, particles.Count, path);
            Vector3[] position = new Vector3[particles.Count];
            particles.Get(BuiltinAttributes.Position).GetData(position);
            for (int i = 0; i < position.Length; i++)
            {
                Assert.IsFalse(float.IsNaN(position[i].x) || float.IsNaN(position[i].z), path);
                Assert.IsFalse(float.IsInfinity(position[i].x) || float.IsInfinity(position[i].z), path);
            }
        }
        finally
        {
            teams?.Dispose();
            cmd.Release();
            fields.Dispose();
            particles.Dispose();
        }
    }

    private static void AssertScene(string scenePath, float cameraSize)
    {
        Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath), scenePath);
        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        Camera camera = Camera.main;
        Assert.IsNotNull(camera, scenePath);
        Assert.IsTrue(camera.orthographic, scenePath);
        Assert.AreEqual(cameraSize, camera.orthographicSize, 1e-4f, scenePath);
        Assert.IsTrue(scene.IsValid());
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

    private EffectAsset Instantiate(string path)
    {
        EffectAsset asset = UnityEngine.Object.Instantiate(Load(path));
        copies.Add(asset);
        return asset;
    }

    private static EffectAsset Load(string path)
    {
        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        Assert.IsNotNull(asset, path);
        return asset;
    }

    private static string SmallAsset(string name)
    {
        return "Assets/Effects/Boids_hash_2teams_sep_" + name + ".asset";
    }

    private static string LargeAsset(string name)
    {
        return "Assets/Effects/Boids_hash_S20k_sep_" + name + ".asset";
    }

    private static string SmallScene(string name)
    {
        return "Assets/Scenes/Boids_Hash_2Teams_Sep_" + name + ".unity";
    }

    private static string LargeScene(string name)
    {
        return "Assets/Scenes/Boids_Hash_S20k_Sep_" + name + ".unity";
    }

    private static void DisposePasses(EffectAsset asset)
    {
        if (asset == null)
        {
            return;
        }

        IReadOnlyList<SimPass> passes = asset.Passes;
        for (int i = 0; i < passes.Count; i++)
        {
            if (passes[i] is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }
    }

    private static ComputeShader[] LoadLibrary()
    {
        string[] paths =
        {
            "Assets/Shaders/GPU/Passes/SpatialHashPasses.compute",
            "Assets/Shaders/GPU/Passes/DynamicsPasses.compute",
            "Assets/Shaders/GPU/Passes/BoidsPasses.compute",
            "Assets/Shaders/GPU/Passes/FieldNeighborPasses.compute",
            "Assets/Shaders/GPU/Passes/FieldDensityPressure.compute",
        };
        ComputeShader[] shaders = new ComputeShader[paths.Length];
        for (int i = 0; i < paths.Length; i++)
        {
            shaders[i] = AssetDatabase.LoadAssetAtPath<ComputeShader>(paths[i]);
            Assert.IsNotNull(shaders[i], paths[i]);
        }

        return shaders;
    }

    private static void RegisterLikeWorld(ParticleSet particles, EffectAsset asset)
    {
        IReadOnlyList<SimPass> passes = asset.Passes;
        for (int i = 0; i < passes.Count; i++)
        {
            RegisterMissing(particles, passes[i].Reads);
            RegisterMissing(particles, passes[i].Writes);
        }
    }

    private static void RegisterMissing(ParticleSet particles, IReadOnlyList<AttributeId> ids)
    {
        for (int i = 0; i < ids.Count; i++)
        {
            if (!particles.Schema.Has(ids[i]))
            {
                GraphicsBuffer buffer = particles.RegisterAttribute(ids[i]);
                buffer.SetData(new byte[buffer.count * buffer.stride]);
            }
        }
    }
}
