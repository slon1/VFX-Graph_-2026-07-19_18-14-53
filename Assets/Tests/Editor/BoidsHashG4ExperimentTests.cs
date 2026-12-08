using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

[TestFixture]
public class BoidsHashG4ExperimentTests
{
    private const float DeltaTime = 1f / 60f;
    private const int Frames = 30;
    private const string ReferencePath = "Assets/Effects/Boids_hash_2teams_field_press_g25_u2r2.asset";
    private const string SmallPath = "Assets/Effects/Boids_hash_2teams_field_press_final.asset";
    private const string P400Path = "Assets/Effects/Boids_hash_P400c_field_press_final.asset";
    private const string P522Path = "Assets/Effects/Boids_hash_P522k_press_final.asset";

    private static readonly string[] Assets =
    {
        P400Path,
        SmallPath,
        "Assets/Effects/Boids_hash_P451k_press_final.asset",
        "Assets/Effects/Boids_hash_P506k_press_final.asset",
        P522Path,
    };

    private static readonly string[] Scenes =
    {
        "Assets/Scenes/Boids_Hash_P400c_Field_Press_Final.unity",
        "Assets/Scenes/Boids_Hash_2Teams_Field_P_Final.unity",
        "Assets/Scenes/Boids_Hash_P451k_Press_Final.unity",
        "Assets/Scenes/Boids_Hash_P506k_Press_Final.unity",
        "Assets/Scenes/Boids_Hash_P522k_Press_Final.unity",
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
    public void Presets_MatchFinalChain()
    {
        AssertFinal(Load(Assets[0]), 200000, new Vector3(112f, 0f, 112f));
        AssertFinal(Load(Assets[1]), 1500, new Vector3(45f, 0f, 45f));
        AssertFinal(Load(Assets[2]), 225781, new Vector3(119f, 0f, 119f));
        AssertFinal(Load(Assets[3]), 253125, new Vector3(126f, 0f, 126f));
        AssertFinal(Load(Assets[4]), 261224, new Vector3(128f, 0f, 128f));
    }

    [Test]
    public void Validator_AcceptsEveryPresetWithoutWarnings()
    {
        for (int i = 0; i < Assets.Length; i++)
        {
            EffectAsset asset = Load(Assets[i]);
            IReadOnlyList<string> warnings = SpatialHashValidator.Validate(asset.Passes, asset);
            Assert.IsEmpty(warnings, Assets[i]);
        }
    }

    [Test]
    public void Scenes_AreEnabledInTheBuild()
    {
        for (int i = 0; i < Scenes.Length; i++)
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(Scenes[i]), Scenes[i]);
            Assert.IsTrue(IsEnabled(Scenes[i]), Scenes[i]);
        }
    }

    [Test]
    [Timeout(180000)]
    public void Chain400k_ThirtyFrames_StaysFiniteAndConservesN()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        RunChain(P400Path, 200000);
    }

    [Test]
    [Timeout(180000)]
    public void Chain522k_ThirtyFrames_StaysFiniteAndConservesN()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        RunChain(P522Path, 261224);
    }

    [Test]
    [Timeout(180000)]
    public void SmallFinal_MatchesG25U2R2PositionsAfterSixtyFrames()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        EffectAsset finalAsset = Instantiate(SmallPath);
        EffectAsset reference = Instantiate(ReferencePath);
        Vector3[] finalPositions = RunPositions(finalAsset, 60);
        Vector3[] referencePositions = RunPositions(reference, 60);
        Assert.AreEqual(referencePositions.Length, finalPositions.Length);
        for (int i = 0; i < finalPositions.Length; i++)
        {
            Assert.AreEqual(referencePositions[i].x, finalPositions[i].x, 1e-6f, "x " + i);
            Assert.AreEqual(referencePositions[i].y, finalPositions[i].y, 1e-6f, "y " + i);
            Assert.AreEqual(referencePositions[i].z, finalPositions[i].z, 1e-6f, "z " + i);
        }
    }

    [Test]
    [Timeout(180000)]
    public void SmallFinal_TwoRunsOnSameInstance_MatchPositionsWithinOneMicro()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        EffectAsset asset = Instantiate(SmallPath);
        Vector3[] first = RunPositions(asset, Frames);
        Vector3[] second = RunPositions(asset, Frames);
        for (int i = 0; i < first.Length; i++)
        {
            Assert.AreEqual(first[i].x, second[i].x, 1e-6f, "x " + i);
            Assert.AreEqual(first[i].y, second[i].y, 1e-6f, "y " + i);
            Assert.AreEqual(first[i].z, second[i].z, 1e-6f, "z " + i);
        }
    }

    private static void AssertFinal(EffectAsset asset, int perTeam, Vector3 extents)
    {
        Assert.AreEqual(0.25f, asset.ParticleSize);
        Assert.AreEqual(10, asset.Passes.Count);
        SwarmSource swarm = (SwarmSource)asset.ResolveSource();
        Assert.AreEqual(1, swarm.Seed);
        Assert.AreEqual(perTeam, swarm.Spawns[0].Count);
        Assert.AreEqual(perTeam, swarm.Spawns[1].Count);
        BuildSpatialHashPass hash = (BuildSpatialHashPass)asset.Passes[0];
        Assert.AreEqual(1f, hash.MinCellSize);
        Assert.IsTrue(hash.Wrap);
        Assert.AreEqual(extents, hash.Extents);
        Assert.AreEqual(12, hash.RefreshInterval);
        Assert.IsFalse(hash.DiagnosticUnused);
        Assert.IsFalse(hash.UseConditionalWrap);
        FieldNeighborCollectPass collect = (FieldNeighborCollectPass)asset.Passes[1];
        Assert.AreEqual(FieldCollectMode.Scatter, collect.Mode);
        Assert.AreEqual(1f, collect.TexelSize);
        Assert.AreEqual(3, collect.RefreshInterval);
        Assert.IsTrue(collect.SortedOrder);
        Assert.AreEqual(extents, collect.Extents);
        Assert.IsInstanceOf<FieldNeighborConvolvePass>(asset.Passes[2]);
        Assert.IsInstanceOf<ClearVelocityPass>(asset.Passes[3]);
        FieldNeighborForcePass force = (FieldNeighborForcePass)asset.Passes[4];
        Assert.IsFalse(force.SortedOrder);
        Assert.AreEqual(extents, force.Extents);
        FieldDensityPressurePass pressure = (FieldDensityPressurePass)asset.Passes[5];
        Assert.AreEqual(0.8f, pressure.Weight);
        Assert.AreEqual(25f, pressure.G0);
        Assert.AreEqual(0.25f, pressure.PressureTexel);
        Assert.IsTrue(pressure.Jitter);
        Assert.AreEqual(1, pressure.JitterSeed);
        Assert.AreEqual(2, pressure.GridUpdateInterval);
        Assert.AreEqual(2, pressure.ForceInterleave);
        Assert.IsFalse(pressure.SortedOrder);
        Assert.IsTrue(pressure.ScatterSorted);
        Assert.IsInstanceOf<TeamHeadingSteerPass>(asset.Passes[6]);
        Assert.IsInstanceOf<IntegratePass>(asset.Passes[7]);
        BoxBoundsPass box = (BoxBoundsPass)asset.Passes[8];
        Assert.AreEqual(BoundsBehaviour.Wrap, box.Behaviour);
        Assert.AreEqual(extents, box.Extents);
        Assert.IsInstanceOf<HeadingToValuePass>(asset.Passes[9]);
    }

    private void RunChain(string path, int perTeam)
    {
        EffectAsset asset = Instantiate(path);
        ParticleSet particles = new ParticleSet();
        FieldSet fields = new FieldSet();
        CommandBuffer cmd = new CommandBuffer { name = "G4Chain" };
        GraphicsBuffer teams = null;
        try
        {
            Setup(asset, particles, fields, cmd, out teams, out SimContext context);
            for (int frame = 0; frame < Frames; frame++)
            {
                cmd.Clear();
                IReadOnlyList<SimPass> passes = asset.Passes;
                for (int i = 0; i < passes.Count; i++)
                {
                    passes[i].Execute(context, DeltaTime);
                }

                Graphics.ExecuteCommandBuffer(cmd);
            }

            int count = particles.Count;
            Vector3[] position = new Vector3[count];
            particles.Get(BuiltinAttributes.Position).GetData(position);
            for (int i = 0; i < count; i++)
            {
                Assert.IsFalse(float.IsNaN(position[i].x) || float.IsNaN(position[i].z), path);
                Assert.IsFalse(float.IsInfinity(position[i].x) || float.IsInfinity(position[i].z), path);
            }

            FieldNeighborCollectPass collect = (FieldNeighborCollectPass)asset.Passes[1];
            FieldDensityPressurePass pressure = (FieldDensityPressurePass)asset.Passes[5];
            Assert.AreEqual(perTeam * 16384L, SumPressure(pressure, 0), path);
            Assert.AreEqual(perTeam * 16384L, SumPressure(pressure, 1), path);
            Assert.AreEqual(perTeam, SumCollect(collect, 0), 0.1d, path);
            Assert.AreEqual(perTeam, SumCollect(collect, 1), 0.1d, path);
        }
        finally
        {
            DisposePasses(asset);
            teams?.Dispose();
            cmd.Release();
            fields.Dispose();
            particles.Dispose();
        }
    }

    private Vector3[] RunPositions(EffectAsset asset, int frames)
    {
        ParticleSet particles = new ParticleSet();
        FieldSet fields = new FieldSet();
        CommandBuffer cmd = new CommandBuffer { name = "G4Positions" };
        GraphicsBuffer teams = null;
        try
        {
            Setup(asset, particles, fields, cmd, out teams, out SimContext context);
            for (int frame = 0; frame < frames; frame++)
            {
                cmd.Clear();
                IReadOnlyList<SimPass> passes = asset.Passes;
                for (int i = 0; i < passes.Count; i++)
                {
                    passes[i].Execute(context, DeltaTime);
                }

                Graphics.ExecuteCommandBuffer(cmd);
            }

            Vector3[] position = new Vector3[particles.Count];
            particles.Get(BuiltinAttributes.Position).GetData(position);
            return position;
        }
        finally
        {
            DisposePasses(asset);
            teams?.Dispose();
            cmd.Release();
            fields.Dispose();
            particles.Dispose();
        }
    }

    private static void Setup(
        EffectAsset asset,
        ParticleSet particles,
        FieldSet fields,
        CommandBuffer cmd,
        out GraphicsBuffer teams,
        out SimContext context)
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
        context = new SimContext(particles, fields, LoadLibrary(), null);
        context.Cmd = cmd;
        context.Teams = teams;
        IReadOnlyList<SimPass> passes = asset.Passes;
        for (int i = 0; i < passes.Count; i++)
        {
            passes[i].Initialize(context);
        }
    }

    private static long SumPressure(FieldDensityPressurePass pressure, int team)
    {
        uint[] bits = new uint[pressure.Density.count];
        pressure.Density.GetData(bits);
        long sum = 0;
        for (int cell = 0; cell < bits.Length / 2; cell++)
        {
            sum += bits[cell * 2 + team];
        }

        return sum;
    }

    private static double SumCollect(FieldNeighborCollectPass collect, int team)
    {
        int channels = FieldNeighborSet.ChannelsPerTexel;
        uint[] bits = new uint[collect.Field.Layout.CellCount * channels];
        collect.Field.Accum.GetData(bits);
        double sum = 0d;
        for (int i = team * 3; i < bits.Length; i += channels)
        {
            sum += unchecked((int)bits[i]) / (double)FieldNeighborSet.FixedPointScale;
        }

        return sum;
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

    private static bool IsEnabled(string scenePath)
    {
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        for (int i = 0; i < scenes.Length; i++)
        {
            if (scenes[i].path == scenePath && scenes[i].enabled)
            {
                return true;
            }
        }

        return false;
    }
}
