using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[TestFixture]
public class ParticleBlendSceneTests
{
    private const float DeltaTime = 1f / 60f;
    private const int Frames = 30;
    private const string Prefix = "s0d-sep-ws3-w1p2_";

    private static readonly string[] Suffixes = { "r1_alpha_soft", "r1_add", "r1_s025" };

    private readonly List<EffectAsset> copies = new List<EffectAsset>();

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < copies.Count; i++)
        {
            IReadOnlyList<SimPass> passes = copies[i].Passes;
            for (int p = 0; p < passes.Count; p++)
            {
                if (passes[p] is System.IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }

            Object.DestroyImmediate(copies[i]);
        }

        copies.Clear();
    }

    [Test]
    public void Presets_MatchBlendConstants()
    {
        for (int i = 0; i < Suffixes.Length; i++)
        {
            string suffix = Suffixes[i];
            EffectAsset asset = Load(suffix);
            Assert.AreEqual(1f, asset.SimulationSpeed, suffix);
            Assert.AreEqual(10, asset.Passes.Count, suffix);
            Assert.AreEqual(suffix == "r1_s025" ? 0.25f : 0.5f, asset.ParticleSize, 1e-5f, suffix);
            Assert.AreEqual(1f, asset.ParticleSoftness, 1e-5f, suffix);
            Assert.AreEqual(2f, asset.ParticleMinPixelSize, 1e-5f, suffix);
            ParticleBlendMode mode = suffix == "r1_add" ? ParticleBlendMode.Additive : ParticleBlendMode.Alpha;
            Assert.AreEqual(mode, asset.ParticleBlendMode, suffix);
            Assert.AreEqual(2, asset.Teams.Count, suffix);
            for (int t = 0; t < asset.Teams.Count; t++)
            {
                Assert.AreEqual(3f, asset.Teams[t].SeparationWeight, 1e-4f, suffix);
                Assert.AreEqual(4f, asset.Teams[t].InterGroupSeparationMultiplier, 1e-4f, suffix);
                Assert.AreEqual(0.8f, asset.Teams[t].AlignmentWeight, 1e-4f, suffix);
                Assert.AreEqual(0.6f, asset.Teams[t].CohesionWeight, 1e-4f, suffix);
            }

            FieldDensityPressurePass pressure = null;
            for (int p = 0; p < asset.Passes.Count; p++)
            {
                if (asset.Passes[p] is FieldDensityPressurePass found)
                {
                    pressure = found;
                }
            }

            Assert.IsNotNull(pressure, suffix);
            Assert.AreEqual(0.16f, pressure.PressureTexel, 1e-5f, suffix);
            Assert.AreEqual(1.2f, pressure.Weight, 1e-4f, suffix);
            Assert.AreEqual(5f, pressure.G0, 1e-4f, suffix);
            Assert.AreEqual(1, pressure.GridUpdateInterval, suffix);
            Assert.AreEqual(1, pressure.ForceInterleave, suffix);
            Assert.IsEmpty(SpatialHashValidator.Validate(asset.Passes, asset), suffix);
        }
    }

    [Test]
    public void Scenes_AreEnabledAndFrameTheWorld()
    {
        string previous = SceneManager.GetActiveScene().path;
        try
        {
            for (int i = 0; i < Suffixes.Length; i++)
            {
                string scenePath = Scene(Suffixes[i]);
                Assert.IsTrue(IsEnabled(scenePath), Suffixes[i]);
                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                Camera camera = Camera.main;
                Assert.IsNotNull(camera, Suffixes[i]);
                Assert.IsTrue(camera.orthographic, Suffixes[i]);
                Assert.AreEqual(65f, camera.orthographicSize, 1e-4f, Suffixes[i]);
                Assert.IsTrue(scene.IsValid());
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
        for (int i = 0; i < Suffixes.Length; i++)
        {
            AssertFinite(Asset(Suffixes[i]));
        }
    }

    private void AssertFinite(string path)
    {
        EffectAsset asset = Object.Instantiate(LoadPath(path));
        copies.Add(asset);
        ParticleSet particles = new ParticleSet();
        FieldSet fields = new FieldSet();
        CommandBuffer cmd = new CommandBuffer { name = "ParticleBlendThirty" };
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

            Assert.AreEqual(20000, particles.Count, path);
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

    private static EffectAsset Load(string suffix)
    {
        return LoadPath(Asset(suffix));
    }

    private static EffectAsset LoadPath(string path)
    {
        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        Assert.IsNotNull(asset, path);
        return asset;
    }

    private static string Asset(string suffix)
    {
        return "Assets/Effects/Boids_hash_S20k_sep_" + Prefix + suffix + ".asset";
    }

    private static string Scene(string suffix)
    {
        return "Assets/Scenes/Boids_Hash_S20k_Sep_" + Prefix + suffix + ".unity";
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
