using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

[TestFixture]
public class ParticleTrailSettingsTests
{
    private readonly List<Object> owned = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        M3DTrailUpdate.Readback = null;
        M3DTrailUpdate.ResetForTests();
        for (int i = 0; i < owned.Count; i++)
        {
            if (owned[i] is GameObject host && host != null)
            {
                SimulationWorld world = host.GetComponent<SimulationWorld>();
                if (world != null)
                {
                    typeof(SimulationWorld).GetMethod(
                        "Teardown",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                        .Invoke(world, null);
                }

                ParticleTrailController controller = host.GetComponent<ParticleTrailController>();
                if (controller != null)
                {
                    typeof(ParticleTrailController).GetMethod(
                        "OnDisable",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                        .Invoke(controller, null);
                }
            }

            if (owned[i] != null)
            {
                Object.DestroyImmediate(owned[i]);
            }
        }

        owned.Clear();
    }

    [Test]
    public void Resolve_UsesSettingsOrLegacyFields_AndDefaultWidthIsQuarter()
    {
        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        owned.Add(asset);
        Assert.AreEqual(0.25f, asset.StrokeWidth, 1e-5f);
        Assert.AreEqual(0.25f, asset.ResolveTrail().StrokeWidth, 1e-5f);
        Assert.IsFalse(asset.ResolveTrail().Enabled);

        asset.SetTrail(true, 2f, 0.4f, 1f, 0.5f, 2, 0.1f, TrailMode.Stroke, 0.3f, 0.5f, 3f);
        TrailParams legacy = asset.ResolveTrail();
        Assert.IsTrue(legacy.Enabled);
        Assert.AreEqual(TrailMode.Stroke, legacy.Mode);
        Assert.AreEqual(2f, legacy.Lifetime, 1e-5f);
        Assert.AreEqual(0.5f, legacy.TexelSize, 1e-5f);

        ParticleTrailSettings settings = ScriptableObject.CreateInstance<ParticleTrailSettings>();
        owned.Add(settings);
        settings.SetTrail(true, TrailMode.Soft, 1.5f, 0.6f, 1f, 0.25f, 1, 0f);
        asset.SetTrailSettings(settings);
        TrailParams resolved = asset.ResolveTrail();
        Assert.AreEqual(TrailMode.Soft, resolved.Mode);
        Assert.AreEqual(0.25f, resolved.TexelSize, 1e-5f);
        Assert.AreEqual(0.6f, resolved.Intensity, 1e-5f);

        Object.DestroyImmediate(settings);
        Assert.AreEqual(TrailMode.Stroke, asset.ResolveTrail().Mode);
        Assert.IsEmpty(asset.ValidateParticleFields());
    }

    [Test]
    public void SettingsValidation_MatchesEffect_AndPrefixWhenReferenced()
    {
        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        ParticleTrailSettings settings = ScriptableObject.CreateInstance<ParticleTrailSettings>();
        owned.Add(asset);
        owned.Add(settings);
        Assert.AreEqual(asset.ValidateParticleFields().Count, settings.Validate().Count);

        settings.SetTrail(true, TrailMode.Soft, 0f, -1f, 0f, 0.01f, 0, 0f, 0f, -1f, 0f);
        asset.SetTrail(true, 0f, -1f, 0f, 0.01f, 0, 0f, TrailMode.Soft, 0f, -1f, 0f);
        CollectionAssert.AreEqual(asset.ValidateParticleFields(), settings.Validate());

        asset.SetTrail(true, 1.5f, 0.6f, 1f, 0.25f, 1, 0f);
        asset.SetTrailSettings(settings);
        IReadOnlyList<string> prefixed = asset.ValidateParticleFields();
        Assert.That(prefixed, Does.Contain("trailSettings: trailLifetime must be greater than 0."));
        Assert.That(prefixed, Does.Not.Contain("trailLifetime must be greater than 0."));
    }

    [Test]
    public void Override_ReachesBinder_AndLeavesAssetsUnchanged()
    {
        Harness harness = CreateHarness(false);
        ParticleTrailSettings settings = ScriptableObject.CreateInstance<ParticleTrailSettings>();
        owned.Add(settings);
        settings.SetTrail(true, TrailMode.Stroke, 1.5f, 1f, 1f, 0.125f, 1, 0f, 0.25f, 1f, 4f);
        harness.Asset.SetTrailSettings(settings);
        string effectBefore = EditorJsonUtility.ToJson(harness.Asset);
        string settingsBefore = EditorJsonUtility.ToJson(settings);

        var overrideParams = new TrailParams(
            true, TrailMode.Stroke, 0.7f, 0.9f, 1f, 0.125f, 1, 0f, 0.4f, 1.5f, 2f);
        harness.World.SetTrailOverride(in overrideParams);
        harness.World.PushTrailFrame();
        Assert.IsTrue(FirstDraw(out ParticleMixRegistry.DrawCall draw));
        Assert.IsTrue(draw.TrailEnabled);
        Assert.AreEqual(TrailMode.Stroke, draw.TrailMode);
        Assert.AreEqual(0.7f, draw.TrailLifetime, 1e-5f);
        Assert.AreEqual(0.4f, draw.StrokeWidth, 1e-5f);

        harness.World.ClearTrailOverride();
        harness.World.PushTrailFrame();
        Assert.IsTrue(FirstDraw(out draw));
        Assert.AreEqual(TrailMode.Stroke, draw.TrailMode);
        Assert.AreEqual(0.125f, draw.TrailTexelSize, 1e-5f);
        Assert.AreEqual(1.5f, draw.TrailLifetime, 1e-5f);
        Assert.AreEqual(effectBefore, EditorJsonUtility.ToJson(harness.Asset));
        Assert.AreEqual(settingsBefore, EditorJsonUtility.ToJson(settings));
    }

    [Test]
    public void DisabledAsset_OverrideRunsClockAndTexture_ClearStopsBoth()
    {
        AssumeGpu();
        Harness harness = CreateHarness(false);
        Camera camera = CreateTopCamera();
        Assert.AreEqual(0, harness.World.TrailStepIndex);
        harness.World.AdvanceTrailStep(0.1f);
        Assert.AreEqual(0, harness.World.TrailStepIndex);
        Assert.AreEqual(0f, harness.World.PendingTrailDt, 1e-5f);

        var overrideParams = new TrailParams(
            true, TrailMode.Soft, 1.5f, 0.6f, 1f, 0.25f, 1, 0f, 0.25f, 1f, 4f);
        harness.World.SetTrailOverride(in overrideParams);
        harness.World.AdvanceTrailStep(0.1f);
        harness.World.AdvanceTrailStep(0.2f);
        Assert.AreEqual(2, harness.World.TrailStepIndex);
        Assert.AreEqual(0.3f, harness.World.PendingTrailDt, 1e-5f);

        harness.World.PushTrailFrame();
        camera.Render();
        Assert.IsTrue(M3DTrailUpdate.HasTexture);
        Assert.Greater(M3DTrailUpdate.UpdateCount, 0);
        int updates = M3DTrailUpdate.UpdateCount;

        harness.World.AdvanceTrailStep(0.1f);
        harness.World.PushTrailFrame();
        camera.Render();
        Assert.Greater(M3DTrailUpdate.UpdateCount, updates);

        harness.World.ClearTrailOverride();
        harness.World.AdvanceTrailStep(0.1f);
        Assert.AreEqual(0f, harness.World.PendingTrailDt, 1e-5f);
        int stopped = harness.World.TrailStepIndex;
        harness.World.AdvanceTrailStep(0.1f);
        Assert.AreEqual(stopped, harness.World.TrailStepIndex);
        harness.World.PushTrailFrame();
        camera.Render();
        Assert.IsFalse(M3DTrailUpdate.HasTexture);
    }

    [Test]
    public void Controller_ToggleSwitchesMode_AndLifetimeDoesNotClear()
    {
        AssumeGpu();
        Harness harness = CreateHarness(false);
        ParticleTrailSettings soft = MakePreset(TrailMode.Soft, 0.6f, 0.25f);
        ParticleTrailSettings stroke = MakePreset(TrailMode.Stroke, 1f, 0.125f);
        ParticleTrailController controller = AddController(harness, soft, stroke);

        Camera camera = CreateTopCamera();
        harness.World.AdvanceTrailStep(0.2f);
        harness.World.PushTrailFrame();
        camera.Render();
        Assert.IsTrue(FirstDraw(out ParticleMixRegistry.DrawCall draw));
        Assert.AreEqual(TrailMode.Soft, draw.TrailMode);
        float painted = ReadPeak();
        Assert.Greater(painted, 0.02f);

        controller.Toggle();
        Assert.AreEqual(TrailMode.Stroke, controller.Mode);
        MoveParticlesAway(harness.World);
        ExecuteBinders(harness.World);
        harness.World.AdvanceTrailStep(0.05f);
        harness.World.PushTrailFrame();
        camera.Render();
        Assert.IsTrue(FirstDraw(out draw));
        Assert.AreEqual(TrailMode.Stroke, draw.TrailMode);
        Assert.Less(ReadPeak(), 0.02f);
        RestoreParticles(harness.World);
        ExecuteBinders(harness.World);

        controller.Toggle();
        Assert.AreEqual(TrailMode.Soft, controller.Mode);
        harness.World.AdvanceTrailStep(0.2f);
        harness.World.PushTrailFrame();
        camera.Render();
        Assert.IsTrue(FirstDraw(out draw));
        Assert.AreEqual(TrailMode.Soft, draw.TrailMode);
        float again = ReadPeak();
        Assert.Greater(again, 0.02f);

        controller.SetLifetime(0.8f);
        harness.World.AdvanceTrailStep(0.05f);
        harness.World.PushTrailFrame();
        camera.Render();
        float kept = ReadPeak();
        Debug.Log("M3D_R4 lifetime-keep " + kept.ToString("G9") + " from " + again.ToString("G9"));
        Assert.Greater(kept, 0.02f);
    }

    [Test]
    public void LifetimeEdit_DecaysWithNewTau_WithoutClear()
    {
        AssumeGpu();
        Harness harness = CreateHarness(false);
        var first = new TrailParams(true, TrailMode.Soft, 0.5f, 0.6f, 1f, 0.25f, 1, 0f, 0.25f, 1f, 4f);
        harness.World.SetTrailOverride(in first);
        Camera camera = CreateTopCamera();
        harness.World.AdvanceTrailStep(1f);
        harness.World.PushTrailFrame();
        camera.Render();
        float seeded = ReadPeak();
        Assert.Greater(seeded, 0.05f);
        MoveParticlesAway(harness.World);
        ExecuteBinders(harness.World);

        var slower = new TrailParams(true, TrailMode.Soft, 2f, 0.6f, 1f, 0.25f, 1, 0f, 0.25f, 1f, 4f);
        harness.World.SetTrailOverride(in slower);
        harness.World.AdvanceTrailStep(0.1f);
        harness.World.PushTrailFrame();
        camera.Render();
        float decayed = ReadPeak();
        float expected = seeded * Mathf.Exp(-0.1f / 2f);
        float error = Mathf.Abs(decayed - expected);
        Debug.Log("M3D_R4 lifetime-decay " + error.ToString("G9")
            + " seeded " + seeded.ToString("G9") + " decayed " + decayed.ToString("G9"));
        Assert.LessOrEqual(error, 2e-3f);
        Assert.Greater(decayed, seeded * 0.5f);
    }

    [Test]
    public void DefaultStrokeWidth_AtTexel0125_DoesNotWarn()
    {
        AssumeGpu();
        bool warned = false;
        Application.LogCallback callback = (message, stack, type) =>
        {
            if (type == LogType.Warning && message == M3DTrailUpdate.StrokeWidthWarning)
            {
                warned = true;
            }
        };
        Application.logMessageReceived += callback;
        try
        {
            Harness harness = CreateHarness(false);
            var stroke = new TrailParams(
                true, TrailMode.Stroke, 1.5f, 1f, 1f, 0.125f, 1, 0f, 0.25f, 1f, 4f);
            harness.World.SetTrailOverride(in stroke);
            Camera camera = CreateTopCamera();
            harness.World.AdvanceTrailStep(0.1f);
            harness.World.PushTrailFrame();
            camera.Render();
            Assert.IsTrue(M3DTrailUpdate.HasTexture);
            Assert.IsFalse(warned);
        }
        finally
        {
            Application.logMessageReceived -= callback;
        }
    }

    [Test]
    public void PushTrailFrame_AllocatesNothing()
    {
        Harness harness = CreateHarness(false);
        var overrideParams = new TrailParams(
            true, TrailMode.Soft, 1.5f, 0.6f, 1f, 0.25f, 1, 0f, 0.25f, 1f, 4f);
        for (int i = 0; i < 8; i++)
        {
            harness.World.PushTrailFrame();
        }

        long before = System.GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            harness.World.PushTrailFrame();
        }

        long without = System.GC.GetAllocatedBytesForCurrentThread() - before;
        harness.World.SetTrailOverride(in overrideParams);
        for (int i = 0; i < 8; i++)
        {
            harness.World.PushTrailFrame();
        }

        before = System.GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            harness.World.PushTrailFrame();
        }

        long withOverride = System.GC.GetAllocatedBytesForCurrentThread() - before;
        Debug.Log("M3D_R4 alloc plain " + without + " override " + withOverride);
        Assert.AreEqual(0, without);
        Assert.AreEqual(0, withOverride);
    }

    [Test]
    public void Controller_OnValidateOutsidePlay_DoesNotOverride_AndWidthFloorRaises()
    {
        Harness harness = CreateHarness(false);
        var controllerHost = new GameObject("trail-settings-controller");
        owned.Add(controllerHost);
        controllerHost.SetActive(false);
        ParticleTrailController controller = controllerHost.AddComponent<ParticleTrailController>();
        SetField(controller, "world", harness.World);
        SetField(controller, "strokePreset", MakePreset(TrailMode.Stroke, 1f, 0.125f));
        SetField(controller, "softPreset", MakePreset(TrailMode.Soft, 0.6f, 0.25f));
        SetField(controller, "trailTexelSize", 0.125f);
        SetField(controller, "strokeWidth", 0.1f);
        typeof(ParticleTrailController).GetMethod(
            "OnValidate",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(controller, null);
        Assert.IsFalse(Application.isPlaying);
        Assert.IsTrue(controller.WidthRaised);
        Assert.AreEqual(0.25f, controller.StrokeWidth, 1e-5f);
        harness.World.PushTrailFrame();
        Assert.IsTrue(FirstDraw(out ParticleMixRegistry.DrawCall draw));
        Assert.IsFalse(draw.TrailEnabled);
    }

    private Harness CreateHarness(bool trailEnabled)
    {
        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        owned.Add(asset);
        var bounds = new BoxBoundsPass();
        bounds.Extents = new Vector3(2f, 0f, 2f);
        asset.EditorConfigure(DataSourceKind.Cube, 1f, new SimPass[] { bounds });
        ((CubeSource)asset.ResolveSource()).Resolution = 2;
        asset.SetParticleBlend(ParticleBlendMode.Mix, 0f, 0f, 2f, ParticleMixResolution.Half);
        asset.SetTrail(trailEnabled, 1.5f, 0.6f, 1f, 0.25f, 1, 0f);
        SerializedObject size = new SerializedObject(asset);
        size.FindProperty("particleSize").floatValue = 0.5f;
        size.ApplyModifiedPropertiesWithoutUndo();

        GameObject host = new GameObject("trail-settings-world");
        owned.Add(host);
        host.SetActive(false);
        SimulationWorld world = host.AddComponent<SimulationWorld>();
        SerializedObject so = new SerializedObject(world);
        so.FindProperty("effect").objectReferenceValue = asset;
        SerializedProperty library = so.FindProperty("passLibrary");
        library.arraySize = 1;
        library.GetArrayElementAtIndex(0).objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/Shaders/GPU/Passes/DynamicsPasses.compute");
        so.ApplyModifiedPropertiesWithoutUndo();
        host.SetActive(true);
        world.Rebuild();
        Assert.IsTrue(world.enabled, "world failed to build");
        ExecuteBinders(world);
        return new Harness { Asset = asset, World = world, Host = host };
    }

    private ParticleTrailController AddController(
        Harness harness,
        ParticleTrailSettings soft,
        ParticleTrailSettings stroke)
    {
        var controllerHost = new GameObject("trail-settings-controller");
        owned.Add(controllerHost);
        controllerHost.SetActive(false);
        ParticleTrailController controller = controllerHost.AddComponent<ParticleTrailController>();
        SetField(controller, "world", harness.World);
        SetField(controller, "softPreset", soft);
        SetField(controller, "strokePreset", stroke);
        SetField(controller, "startMode", TrailMode.Soft);
        controllerHost.SetActive(true);
        typeof(ParticleTrailController).GetMethod(
            "OnEnable",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(controller, null);
        return controller;
    }

    private static void SetField(object target, string name, object value)
    {
        target.GetType().GetField(
            name,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .SetValue(target, value);
    }

    private ParticleTrailSettings MakePreset(TrailMode mode, float intensity, float texel)
    {
        ParticleTrailSettings settings = ScriptableObject.CreateInstance<ParticleTrailSettings>();
        owned.Add(settings);
        settings.SetTrail(true, mode, 1.5f, intensity, 1f, texel, 1, 0f, 0.25f, 1f, 4f);
        return settings;
    }

    private Camera CreateTopCamera()
    {
        var host = new GameObject("trail-settings-camera");
        owned.Add(host);
        Camera camera = host.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 2f;
        camera.aspect = 1f;
        camera.nearClipPlane = 0.3f;
        camera.farClipPlane = 100f;
        camera.transform.position = new Vector3(0f, 40f, 0f);
        camera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.clear;
        camera.cullingMask = 0;
        camera.enabled = false;
        var target = new RenderTexture(32, 32, 24, RenderTextureFormat.ARGBHalf);
        owned.Add(target);
        target.Create();
        camera.targetTexture = target;
        var readback = new RenderTexture(32, 32, 0, GraphicsFormat.R16G16B16A16_SFloat)
        {
            filterMode = FilterMode.Point,
            hideFlags = HideFlags.HideAndDontSave,
        };
        owned.Add(readback);
        readback.Create();
        M3DTrailUpdate.Readback = readback;
        return camera;
    }

    private static bool FirstDraw(out ParticleMixRegistry.DrawCall draw)
    {
        var draws = new List<ParticleMixRegistry.DrawCall>();
        ParticleMixRegistry.CopyDraws(draws);
        if (draws.Count == 0)
        {
            draw = default;
            return false;
        }

        draw = draws[0];
        return true;
    }

    private static float ReadPeak()
    {
        RenderTexture texture = M3DTrailUpdate.Readback;
        AsyncGPUReadbackRequest request = AsyncGPUReadback.Request(texture);
        request.WaitForCompletion();
        Assert.IsFalse(request.hasError);
        Unity.Collections.NativeArray<ushort> raw = request.GetData<ushort>();
        float peak = 0f;
        int count = texture.width * texture.height;
        for (int i = 0; i < count; i++)
        {
            peak = Mathf.Max(peak, Mathf.HalfToFloat(raw[i * 4 + 3]));
        }

        return peak;
    }

    private static void ExecuteBinders(SimulationWorld world)
    {
        var binders = (System.Collections.IList)typeof(SimulationWorld)
            .GetField("binders", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(world);
        var context = (SimContext)typeof(SimulationWorld)
            .GetField("context", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(world);
        for (int i = 0; i < binders.Count; i++)
        {
            if (binders[i] is PrimitiveParticleBinder binder)
            {
                binder.Execute(context);
            }
        }
    }

    private static void MoveParticlesAway(SimulationWorld world)
    {
        var particles = (ParticleSet)typeof(SimulationWorld)
            .GetField("particles", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(world);
        GraphicsBuffer positions = particles.Get(BuiltinAttributes.Position);
        var data = new Vector3[positions.count];
        for (int i = 0; i < data.Length; i++)
        {
            data[i] = new Vector3(100f, 0f, 100f);
        }

        positions.SetData(data);
    }

    private static void RestoreParticles(SimulationWorld world)
    {
        var particles = (ParticleSet)typeof(SimulationWorld)
            .GetField("particles", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(world);
        GraphicsBuffer rest = particles.Get(BuiltinAttributes.RestPosition);
        GraphicsBuffer positions = particles.Get(BuiltinAttributes.Position);
        var data = new Vector3[rest.count];
        rest.GetData(data);
        positions.SetData(data);
    }

    private static void AssumeGpu()
    {
        Assume.That(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null);
    }

    private sealed class Harness
    {
        public EffectAsset Asset;
        public SimulationWorld World;
        public GameObject Host;
    }
}
