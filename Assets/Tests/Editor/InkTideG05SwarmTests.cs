using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[TestFixture]
public class InkTideG05SwarmTests
{
    private const float DeltaTime = 1f / 60f;
    private const int Frames = 60;
    private const string BaseAsset = "Assets/Effects/Boids_hash_S20k_sep_s0d-sep-ws3-w1p2.asset";
    private const string SwarmAsset = "Assets/Effects/InkTide_G05_Swarm.asset";
    private const string TrailAsset = "Assets/Effects/InkTide_G05_Swarm_Trail.asset";
    private const string StrokeAsset = "Assets/Effects/InkTide_G05_Swarm_Stroke.asset";
    private const string TrailSource = "Assets/Effects/Boids_hash_S20k_sep_s0d-sep-ws3-w1p2_r2_trail_s05.asset";
    private const string StrokeSource = "Assets/Effects/Boids_hash_S20k_sep_s0d-sep-ws3-w1p2_r3_stroke_s05.asset";
    private const string SwarmScene = "Assets/Scenes/InkTide_G05_Swarm.unity";
    private const string TrailScene = "Assets/Scenes/InkTide_G05_Swarm_Trail.unity";
    private const string StrokeScene = "Assets/Scenes/InkTide_G05_Swarm_Stroke.unity";
    private static readonly Vector3 ArenaExtents = new Vector3(64f, 0f, 32f);

    private readonly List<EffectAsset> copies = new List<EffectAsset>();

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < copies.Count; i++)
        {
            DisposePasses(copies[i]);
            Object.DestroyImmediate(copies[i]);
        }

        copies.Clear();
    }

    [Test]
    public void Presets_MatchArenaComposition()
    {
        AssertArena(Load(SwarmAsset), SwarmAsset);
        AssertArena(Load(TrailAsset), TrailAsset);
        AssertArena(Load(StrokeAsset), StrokeAsset);
        AssertTrailCopied(Load(TrailAsset), Load(TrailSource), TrailAsset);
        AssertTrailCopied(Load(StrokeAsset), Load(StrokeSource), StrokeAsset);
        Assert.IsFalse(Load(SwarmAsset).TrailEnabled, SwarmAsset);
    }

    [Test]
    public void Presets_DifferFromBaseOnlyWhereListed()
    {
        EffectAsset basis = Load(BaseAsset);
        AssertSameSimulation(Load(SwarmAsset), basis, SwarmAsset);
        AssertSameSimulation(Load(TrailAsset), basis, TrailAsset);
        AssertSameSimulation(Load(StrokeAsset), basis, StrokeAsset);
        Assert.AreEqual(basis.ParticleSize, Load(SwarmAsset).ParticleSize, 1e-5f);
        Assert.AreEqual(2, Load(SwarmAsset).Teams.Count);
        Assert.AreEqual(basis.Teams[0].SeparationWeight, Load(SwarmAsset).Teams[0].SeparationWeight, 1e-4f);
        Assert.AreEqual(basis.Teams[1].SeparationWeight, Load(SwarmAsset).Teams[1].SeparationWeight, 1e-4f);
        Assert.AreEqual(basis.Teams[0].Cruise, Load(SwarmAsset).Teams[0].Cruise, 1e-4f);
        Assert.AreEqual(basis.Teams[0].Turn, Load(SwarmAsset).Teams[0].Turn, 1e-4f);
    }

    [Test]
    public void Validators_AcceptEveryPresetWithoutWarnings()
    {
        Assert.IsEmpty(SpatialHashValidator.Validate(Load(SwarmAsset).Passes, Load(SwarmAsset)), SwarmAsset);
        Assert.IsEmpty(SpatialHashValidator.Validate(Load(TrailAsset).Passes, Load(TrailAsset)), TrailAsset);
        Assert.IsEmpty(SpatialHashValidator.Validate(Load(StrokeAsset).Passes, Load(StrokeAsset)), StrokeAsset);
    }

    [Test]
    public void Scenes_AreEnabledAndFramed()
    {
        string previous = SceneManager.GetActiveScene().path;
        try
        {
            AssertScene(SwarmScene);
            AssertScene(TrailScene);
            AssertScene(StrokeScene);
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
    public void Chains_SixtyFrames_StayFinite()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        AssertFinite(SwarmAsset);
        AssertFinite(TrailAsset);
        AssertFinite(StrokeAsset);
    }

    private static void AssertArena(EffectAsset asset, string name)
    {
        Assert.AreEqual(0.5f, asset.ParticleSize, 1e-5f, name);
        Assert.AreEqual(10, asset.Passes.Count, name);
        Assert.AreEqual(ArenaExtents, ((BuildSpatialHashPass)asset.Passes[0]).Extents, name);
        Assert.AreEqual(ArenaExtents, ((FieldNeighborCollectPass)asset.Passes[1]).Extents, name);
        Assert.AreEqual(ArenaExtents, ((FieldNeighborForcePass)asset.Passes[4]).Extents, name);
        Assert.AreEqual(ArenaExtents, ((FieldDensityPressurePass)asset.Passes[5]).Extents, name);
        Assert.AreEqual(ArenaExtents, ((BoxBoundsPass)asset.Passes[8]).Extents, name);
        Assert.AreEqual(BoundsBehaviour.Wrap, ((BoxBoundsPass)asset.Passes[8]).Behaviour, name);
        Assert.AreEqual(0.16f, ((FieldDensityPressurePass)asset.Passes[5]).PressureTexel, 1e-5f, name);
        Assert.AreEqual(1.2f, ((FieldDensityPressurePass)asset.Passes[5]).Weight, 1e-4f, name);
        Assert.AreEqual(5f, ((FieldDensityPressurePass)asset.Passes[5]).G0, 1e-4f, name);
        Assert.AreEqual(1, ((FieldDensityPressurePass)asset.Passes[5]).GridUpdateInterval, name);
        Assert.AreEqual(1, ((FieldDensityPressurePass)asset.Passes[5]).ForceInterleave, name);
        Assert.AreEqual(12, ((BuildSpatialHashPass)asset.Passes[0]).RefreshInterval, name);
        Assert.AreEqual(3, ((FieldNeighborCollectPass)asset.Passes[1]).RefreshInterval, name);
        SwarmSource swarm = (SwarmSource)asset.ResolveSource();
        Assert.AreEqual(4, swarm.Spawns.Count, name);
        int total = 0;
        for (int i = 0; i < swarm.Spawns.Count; i++)
        {
            Assert.AreEqual(0, swarm.Spawns[i].TeamIndex, name);
            Assert.AreEqual(2500, swarm.Spawns[i].Count, name);
            Assert.AreEqual(11.5f, swarm.Spawns[i].Radius, 1e-4f, name);
            total += swarm.Spawns[i].Count;
        }

        Assert.AreEqual(10000, total, name);
        Assert.AreEqual(-40f, swarm.Spawns[0].Center.x, 1e-4f, name);
        Assert.AreEqual(-15f, swarm.Spawns[0].Center.y, 1e-4f, name);
        Assert.AreEqual(1f, swarm.Spawns[0].InitialDirection.x, 1e-4f, name);
        Assert.AreEqual(-40f, swarm.Spawns[1].Center.x, 1e-4f, name);
        Assert.AreEqual(15f, swarm.Spawns[1].Center.y, 1e-4f, name);
        Assert.AreEqual(40f, swarm.Spawns[2].Center.x, 1e-4f, name);
        Assert.AreEqual(-15f, swarm.Spawns[2].Center.y, 1e-4f, name);
        Assert.AreEqual(-1f, swarm.Spawns[2].InitialDirection.x, 1e-4f, name);
        Assert.AreEqual(40f, swarm.Spawns[3].Center.x, 1e-4f, name);
        Assert.AreEqual(15f, swarm.Spawns[3].Center.y, 1e-4f, name);
        Assert.AreEqual(2, asset.Teams.Count, name);
        Assert.AreEqual(0, asset.SwarmPoints.Count, name);
        Assert.AreEqual(0, asset.Fields.Count, name);
    }

    private static void AssertSameSimulation(EffectAsset asset, EffectAsset basis, string name)
    {
        Assert.AreEqual(basis.Passes.Count, asset.Passes.Count, name);
        for (int i = 0; i < basis.Passes.Count; i++)
        {
            Assert.AreEqual(basis.Passes[i].GetType(), asset.Passes[i].GetType(), name + " pass " + i);
        }

        FieldDensityPressurePass pressure = (FieldDensityPressurePass)asset.Passes[5];
        FieldDensityPressurePass basePressure = (FieldDensityPressurePass)basis.Passes[5];
        Assert.AreEqual(basePressure.PressureTexel, pressure.PressureTexel, 1e-5f, name);
        Assert.AreEqual(basePressure.Weight, pressure.Weight, 1e-4f, name);
        Assert.AreEqual(basePressure.G0, pressure.G0, 1e-4f, name);
        Assert.AreEqual(basePressure.Jitter, pressure.Jitter, name);
        Assert.AreEqual(basePressure.GridUpdateInterval, pressure.GridUpdateInterval, name);
        Assert.AreEqual(basePressure.ForceInterleave, pressure.ForceInterleave, name);
        Assert.AreEqual(((BuildSpatialHashPass)basis.Passes[0]).RefreshInterval, ((BuildSpatialHashPass)asset.Passes[0]).RefreshInterval, name);
        Assert.AreEqual(((FieldNeighborCollectPass)basis.Passes[1]).TexelSize, ((FieldNeighborCollectPass)asset.Passes[1]).TexelSize, 1e-5f, name);
        Assert.AreNotEqual(((BoxBoundsPass)basis.Passes[8]).Extents, ((BoxBoundsPass)asset.Passes[8]).Extents, name);
    }

    private static void AssertTrailCopied(EffectAsset asset, EffectAsset source, string name)
    {
        Assert.AreEqual(source.ParticleBlendMode, asset.ParticleBlendMode, name);
        Assert.AreEqual(source.ParticleSoftness, asset.ParticleSoftness, 1e-5f, name);
        Assert.AreEqual(source.ParticleMinPixelSize, asset.ParticleMinPixelSize, 1e-5f, name);
        Assert.AreEqual(source.MixGain, asset.MixGain, 1e-5f, name);
        Assert.AreEqual(source.MixResolution, asset.MixResolution, name);
        Assert.AreEqual(source.TrailEnabled, asset.TrailEnabled, name);
        Assert.AreEqual(source.TrailLifetime, asset.TrailLifetime, 1e-5f, name);
        Assert.AreEqual(source.TrailIntensity, asset.TrailIntensity, 1e-5f, name);
        Assert.AreEqual(source.TrailSizeScale, asset.TrailSizeScale, 1e-5f, name);
        Assert.AreEqual(source.TrailTexelSize, asset.TrailTexelSize, 1e-5f, name);
        Assert.AreEqual(source.TrailSampleStride, asset.TrailSampleStride, name);
        Assert.AreEqual(source.TrailPlaneY, asset.TrailPlaneY, 1e-5f, name);
        Assert.AreEqual(source.TrailMode, asset.TrailMode, name);
        Assert.AreEqual(source.StrokeWidth, asset.StrokeWidth, 1e-5f, name);
        Assert.AreEqual(source.StrokeEdge, asset.StrokeEdge, 1e-5f, name);
        Assert.AreEqual(source.StrokeMaxLength, asset.StrokeMaxLength, 1e-5f, name);
    }

    private void AssertFinite(string path)
    {
        EffectAsset asset = Object.Instantiate(Load(path));
        copies.Add(asset);
        ParticleSet particles = new ParticleSet();
        FieldSet fields = new FieldSet();
        CommandBuffer cmd = new CommandBuffer { name = "InkTideG05SwarmSixty" };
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

            Assert.AreEqual(10000, particles.Count, path);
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

    private static void AssertScene(string scenePath)
    {
        Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath), scenePath);
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        Camera camera = Camera.main;
        Assert.IsNotNull(camera, scenePath);
        Assert.IsTrue(camera.orthographic, scenePath);
        Assert.AreEqual(22.5f, camera.orthographicSize, 1e-4f, scenePath);
        Assert.IsNotNull(camera.GetComponent<FPSDisplay>(), scenePath);
        SimulationWorld world = Object.FindAnyObjectByType<SimulationWorld>();
        Assert.IsNotNull(world, scenePath);
        Assert.IsTrue(IsEnabled(scenePath), scenePath);
        Assert.IsNull(Object.FindAnyObjectByType<InputRouter>(), scenePath);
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
        Assert.IsNotNull(asset, path + " — run Tools/M3D/Create Ink Tide G05 Swarm Effects");
        return asset;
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
            if (passes[i] is System.IDisposable disposable)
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
