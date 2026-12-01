using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

[TestFixture]
public class BoidsHashG3ExperimentTests
{
    private const float DeltaTime = 1f / 60f;
    private const int Frames = 30;
    private const string BasePath = "Assets/Effects/Boids_hash_P400c.asset";

    private static readonly string[] Assets =
    {
        "Assets/Effects/Boids_hash_P400c_field_press_K3_U2R2_Hash.asset",
        "Assets/Effects/Boids_hash_P400c_field_press_K3_U2R2_HashCW.asset",
        "Assets/Effects/Boids_hash_P400c_field_press_K3_U2R2_SortC.asset",
        "Assets/Effects/Boids_hash_P400c_field_press_K3_U2R2_SortCP.asset",
        "Assets/Effects/Boids_hash_P400c_field_press_K3_U2R2_SortCP_H6.asset",
        "Assets/Effects/Boids_hash_P400c_field_press_K3_U2R2_SortCP_H12.asset",
        "Assets/Effects/Boids_hash_P400c_field_press_K3_U2R2_SortCP_CW.asset",
        "Assets/Effects/Boids_hash_P400c_BaseCW.asset",
        "Assets/Effects/Boids_hash_P306k_press_K3_U2R2_SortCP.asset",
        "Assets/Effects/Boids_hash_P506k_press_K3_U2R2_SortCP.asset",
    };

    private static readonly string[] Scenes =
    {
        "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3_U2R2_Hash.unity",
        "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3_U2R2_HashCW.unity",
        "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3_U2R2_SortC.unity",
        "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3_U2R2_SortCP.unity",
        "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3_U2R2_SortCP_H6.unity",
        "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3_U2R2_SortCP_H12.unity",
        "Assets/Scenes/Boids_Hash_P400c_Field_Press_K3_U2R2_SortCP_CW.unity",
        "Assets/Scenes/Boids_Hash_P400c_BaseCW.unity",
        "Assets/Scenes/Boids_Hash_P306k_Press_K3_U2R2_SortCP.unity",
        "Assets/Scenes/Boids_Hash_P506k_Press_K3_U2R2_SortCP.unity",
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
    public void Presets_MatchHashFlagsAndIntervals()
    {
        AssertField(Load(Assets[0]), 200000, new Vector3(112f, 0f, 112f), 3, true, false, false, false);
        AssertField(Load(Assets[1]), 200000, new Vector3(112f, 0f, 112f), 3, true, true, false, false);
        AssertField(Load(Assets[2]), 200000, new Vector3(112f, 0f, 112f), 3, false, false, true, false);
        AssertField(Load(Assets[3]), 200000, new Vector3(112f, 0f, 112f), 3, false, false, true, true);
        AssertField(Load(Assets[4]), 200000, new Vector3(112f, 0f, 112f), 6, false, false, true, true);
        AssertField(Load(Assets[5]), 200000, new Vector3(112f, 0f, 112f), 12, false, false, true, true);
        AssertField(Load(Assets[6]), 200000, new Vector3(112f, 0f, 112f), 3, false, true, true, true);
        AssertBase(Load(Assets[7]), Load(BasePath));
        AssertField(Load(Assets[8]), 153125, new Vector3(98f, 0f, 98f), 3, false, false, true, true);
        AssertField(Load(Assets[9]), 253125, new Vector3(126f, 0f, 126f), 3, false, false, true, true);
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
    public void Sort_MatchesUnusedHashBuffersOnTheSameStart()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        Prepared hash = Prepare(Assets[0]);
        Prepared sortC = Prepare(Assets[2]);
        Prepared sortCp = Prepare(Assets[3]);
        try
        {
            CopyStart(hash.Particles, sortC.Particles);
            CopyStart(hash.Particles, sortCp.Particles);
            Execute(hash, 1);
            Execute(sortC, 1);
            Execute(sortCp, 1);
            Assert.AreEqual(ReadAccum(hash.Asset), ReadAccum(sortC.Asset));
            Assert.AreEqual(ReadDensity(hash.Asset), ReadDensity(sortC.Asset));
            Assert.AreEqual(ReadAccum(hash.Asset), ReadAccum(sortCp.Asset));
            Assert.AreEqual(ReadDensity(hash.Asset), ReadDensity(sortCp.Asset));
        }
        finally
        {
            hash.Dispose();
            sortC.Dispose();
            sortCp.Dispose();
        }
    }

    [Test]
    [Timeout(180000)]
    public void Chain400k_ThirtyFrames_StaysFiniteAndConservesN()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        RunChain(Assets[3], 200000);
    }

    [Test]
    [Timeout(180000)]
    public void Chain506k_ThirtyFrames_StaysFiniteAndConservesN()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        RunChain(Assets[9], 253125);
    }

    private static void AssertField(
        EffectAsset asset,
        int perTeam,
        Vector3 extents,
        int hashRefresh,
        bool diagnosticUnused,
        bool conditionalWrap,
        bool collectSorted,
        bool scatterSorted)
    {
        Assert.AreEqual(0.5f, asset.ParticleSize);
        SwarmSource swarm = (SwarmSource)asset.ResolveSource();
        Assert.AreEqual(perTeam, swarm.Spawns[0].Count);
        Assert.AreEqual(perTeam, swarm.Spawns[1].Count);
        BuildSpatialHashPass hash = (BuildSpatialHashPass)asset.Passes[0];
        Assert.AreEqual(1f, hash.MinCellSize);
        Assert.IsTrue(hash.Wrap);
        Assert.AreEqual(extents, hash.Extents);
        Assert.AreEqual(hashRefresh, hash.RefreshInterval);
        Assert.AreEqual(diagnosticUnused, hash.DiagnosticUnused);
        Assert.AreEqual(conditionalWrap, hash.UseConditionalWrap);
        FieldNeighborCollectPass collect = (FieldNeighborCollectPass)asset.Passes[1];
        Assert.AreEqual(FieldCollectMode.Scatter, collect.Mode);
        Assert.AreEqual(3, collect.RefreshInterval);
        Assert.AreEqual(collectSorted, collect.SortedOrder);
        Assert.AreEqual(extents, collect.Extents);
        FieldNeighborForcePass force = (FieldNeighborForcePass)asset.Passes[4];
        Assert.IsFalse(force.SortedOrder);
        FieldDensityPressurePass pressure = (FieldDensityPressurePass)asset.Passes[5];
        Assert.AreEqual(2, pressure.GridUpdateInterval);
        Assert.AreEqual(2, pressure.ForceInterleave);
        Assert.IsFalse(pressure.SortedOrder);
        Assert.AreEqual(scatterSorted, pressure.ScatterSorted);
        Assert.AreEqual(0.5f, asset.ParticleSize);
    }

    private static void AssertBase(EffectAsset wrapped, EffectAsset original)
    {
        Assert.AreEqual(0.5f, wrapped.ParticleSize);
        BuildSpatialHashPass hash = (BuildSpatialHashPass)wrapped.Passes[0];
        BuildSpatialHashPass source = (BuildSpatialHashPass)original.Passes[0];
        Assert.IsTrue(hash.UseConditionalWrap);
        Assert.IsFalse(source.UseConditionalWrap);
        Assert.AreEqual(source.MinCellSize, hash.MinCellSize);
        Assert.AreEqual(source.Extents, hash.Extents);
        Assert.AreEqual(source.Wrap, hash.Wrap);
        Assert.AreEqual(source.RefreshInterval, hash.RefreshInterval);
        BoidNeighborForcePass force = (BoidNeighborForcePass)wrapped.Passes[2];
        BoidNeighborForcePass sourceForce = (BoidNeighborForcePass)original.Passes[2];
        Assert.AreEqual(48, force.MaxNeighbors);
        Assert.AreEqual(sourceForce.MaxNeighbors, force.MaxNeighbors);
        Assert.AreEqual(sourceForce.CountCapHits, force.CountCapHits);
    }

    private static void CopyStart(ParticleSet source, ParticleSet target)
    {
        CopyBuffer(source, target, BuiltinAttributes.Position);
        CopyBuffer(source, target, BuiltinAttributes.Heading);
        CopyBuffer(source, target, BuiltinAttributes.TeamId);
    }

    private static void CopyBuffer(ParticleSet source, ParticleSet target, AttributeId id)
    {
        GraphicsBuffer from = source.Get(id);
        GraphicsBuffer to = target.Get(id);
        byte[] bytes = new byte[from.count * from.stride];
        from.GetData(bytes);
        to.SetData(bytes);
    }

    private static uint[] ReadAccum(EffectAsset asset)
    {
        FieldNeighborCollectPass collect = FindCollect(asset);
        uint[] accum = new uint[collect.Field.Accum.count];
        collect.Field.Accum.GetData(accum);
        return accum;
    }

    private static uint[] ReadDensity(EffectAsset asset)
    {
        FieldDensityPressurePass pressure = FindPressure(asset);
        uint[] density = new uint[pressure.Density.count];
        pressure.Density.GetData(density);
        return density;
    }

    private void RunChain(string path, int perTeam)
    {
        Prepared prepared = Prepare(path);
        try
        {
            Execute(prepared, Frames);
            int count = prepared.Particles.Count;
            Vector3[] position = new Vector3[count];
            prepared.Particles.Get(BuiltinAttributes.Position).GetData(position);
            for (int i = 0; i < count; i++)
            {
                Assert.IsFalse(float.IsNaN(position[i].x) || float.IsNaN(position[i].z), path);
                Assert.IsFalse(float.IsInfinity(position[i].x) || float.IsInfinity(position[i].z), path);
            }

            FieldNeighborCollectPass collect = FindCollect(prepared.Asset);
            FieldDensityPressurePass pressure = FindPressure(prepared.Asset);
            Assert.AreEqual(perTeam * 16384L, SumPressure(pressure, 0), path);
            Assert.AreEqual(perTeam * 16384L, SumPressure(pressure, 1), path);
            Assert.AreEqual(perTeam, SumCollect(collect, 0), 0.1d, path);
            Assert.AreEqual(perTeam, SumCollect(collect, 1), 0.1d, path);
        }
        finally
        {
            prepared.Dispose();
        }
    }

    private Prepared Prepare(string path)
    {
        EffectAsset asset = UnityEngine.Object.Instantiate(Load(path));
        copies.Add(asset);
        ParticleSet particles = new ParticleSet();
        FieldSet fields = new FieldSet();
        CommandBuffer cmd = new CommandBuffer { name = "G3Chain" };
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

            return new Prepared(asset, particles, fields, cmd, teams, context);
        }
        catch
        {
            DisposePasses(asset);
            teams?.Dispose();
            cmd.Release();
            fields.Dispose();
            particles.Dispose();
            throw;
        }
    }

    private static void Execute(Prepared prepared, int frames)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            prepared.Cmd.Clear();
            IReadOnlyList<SimPass> passes = prepared.Asset.Passes;
            for (int i = 0; i < passes.Count; i++)
            {
                passes[i].Execute(prepared.Context, DeltaTime);
            }

            Graphics.ExecuteCommandBuffer(prepared.Cmd);
        }
    }

    private static FieldNeighborCollectPass FindCollect(EffectAsset asset)
    {
        IReadOnlyList<SimPass> passes = asset.Passes;
        for (int i = 0; i < passes.Count; i++)
        {
            if (passes[i] is FieldNeighborCollectPass collect)
            {
                return collect;
            }
        }

        throw new InvalidOperationException("collect pass missing");
    }

    private static FieldDensityPressurePass FindPressure(EffectAsset asset)
    {
        IReadOnlyList<SimPass> passes = asset.Passes;
        for (int i = 0; i < passes.Count; i++)
        {
            if (passes[i] is FieldDensityPressurePass pressure)
            {
                return pressure;
            }
        }

        throw new InvalidOperationException("pressure pass missing");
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

    private sealed class Prepared : IDisposable
    {
        public Prepared(
            EffectAsset asset,
            ParticleSet particles,
            FieldSet fields,
            CommandBuffer cmd,
            GraphicsBuffer teams,
            SimContext context)
        {
            Asset = asset;
            Particles = particles;
            Fields = fields;
            Cmd = cmd;
            Teams = teams;
            Context = context;
        }

        public EffectAsset Asset { get; }
        public ParticleSet Particles { get; }
        public FieldSet Fields { get; }
        public CommandBuffer Cmd { get; }
        public GraphicsBuffer Teams { get; }
        public SimContext Context { get; }

        public void Dispose()
        {
            Teams?.Dispose();
            Cmd?.Release();
            Fields?.Dispose();
            Particles?.Dispose();
        }
    }
}
