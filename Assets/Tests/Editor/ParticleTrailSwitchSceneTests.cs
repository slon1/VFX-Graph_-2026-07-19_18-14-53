using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[TestFixture]
public class ParticleTrailSwitchSceneTests
{
    private static readonly string[] Suffixes = { "r4_switch_s05", "r4_switch_s10" };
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
    public void Presets_AndScenes_MatchSwitchSetup()
    {
        ParticleTrailSettings soft = AssetDatabase.LoadAssetAtPath<ParticleTrailSettings>(
            "Assets/Settings/Trail/Trail_Soft.asset");
        ParticleTrailSettings stroke = AssetDatabase.LoadAssetAtPath<ParticleTrailSettings>(
            "Assets/Settings/Trail/Trail_Stroke.asset");
        Assert.IsNotNull(soft);
        Assert.IsNotNull(stroke);
        Assert.AreEqual(TrailMode.Soft, soft.TrailMode);
        Assert.IsTrue(soft.TrailEnabled);
        Assert.AreEqual(0.25f, soft.TrailTexelSize, 1e-5f);
        Assert.AreEqual(TrailMode.Stroke, stroke.TrailMode);
        Assert.AreEqual(0.125f, stroke.TrailTexelSize, 1e-5f);
        Assert.AreEqual(0.25f, stroke.StrokeWidth, 1e-5f);

        string previous = SceneManager.GetActiveScene().path;
        try
        {
            for (int i = 0; i < Suffixes.Length; i++)
            {
                string suffix = Suffixes[i];
                EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(
                    "Assets/Effects/Boids_hash_S20k_sep_s0d-sep-ws3-w1p2_" + suffix + ".asset");
                Assert.IsNotNull(asset, suffix);
                Assert.IsFalse(asset.TrailEnabled, suffix);
                string scenePath = "Assets/Scenes/Boids_Hash_S20k_Sep_s0d-sep-ws3-w1p2_" + suffix + ".unity";
                Assert.IsTrue(IsEnabled(scenePath), suffix);
                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                ParticleTrailController controller = Object.FindAnyObjectByType<ParticleTrailController>();
                Assert.IsNotNull(controller, suffix);
                SerializedObject controllerSo = new SerializedObject(controller);
                Assert.AreEqual(soft, controllerSo.FindProperty("softPreset").objectReferenceValue, suffix);
                Assert.AreEqual(stroke, controllerSo.FindProperty("strokePreset").objectReferenceValue, suffix);
                SimulationWorld world = Object.FindAnyObjectByType<SimulationWorld>();
                Assert.IsNotNull(world, suffix);
                Assert.IsFalse(world.LogMixStats, suffix);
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
            AssertFinite("Assets/Effects/Boids_hash_S20k_sep_s0d-sep-ws3-w1p2_" + Suffixes[i] + ".asset");
        }
    }

    private void AssertFinite(string path)
    {
        EffectAsset source = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        Assert.IsNotNull(source, path);
        EffectAsset asset = Object.Instantiate(source);
        copies.Add(asset);
        ParticleSet particles = new ParticleSet();
        FieldSet fields = new FieldSet();
        CommandBuffer cmd = new CommandBuffer { name = "ParticleTrailSwitchThirty" };
        GraphicsBuffer teams = null;
        try
        {
            SwarmSource swarm = (SwarmSource)asset.ResolveSource();
            swarm.Setup(particles);
            IReadOnlyList<SimPass> passes = asset.Passes;
            for (int i = 0; i < passes.Count; i++)
            {
                RegisterMissing(particles, passes[i].Reads);
                RegisterMissing(particles, passes[i].Writes);
            }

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
            for (int i = 0; i < passes.Count; i++)
            {
                passes[i].Initialize(context);
            }

            for (int frame = 0; frame < 30; frame++)
            {
                cmd.Clear();
                for (int i = 0; i < passes.Count; i++)
                {
                    passes[i].Execute(context, 1f / 60f);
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
            if (scenes[i].path == scenePath)
            {
                return scenes[i].enabled;
            }
        }

        return false;
    }
}
