using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

[TestFixture]
public class ParticleTrailTests
{
    private const int Side = 16;
    private const float Extent = 2f;
    private const float Texel = 0.25f;
    private const float Tolerance = 2e-3f;

    private readonly List<Object> owned = new List<Object>();
    private readonly List<System.IDisposable> disposables = new List<System.IDisposable>();
    private ParticleSet particles;
    private FieldSet fields;

    [SetUp]
    public void SetUp()
    {
        M3DTrailUpdate.ResetForTests();
        PrimitiveParticleBinder.ResetTrailWarningForTests();
        particles = new ParticleSet();
        particles.EnsureCapacity(1);
        particles.RegisterAttribute(BuiltinAttributes.Position);
        fields = new FieldSet();
    }

    [TearDown]
    public void TearDown()
    {
        M3DTrailUpdate.Readback = null;
        M3DTrailUpdate.ResetForTests();
        PrimitiveParticleBinder.ResetTrailWarningForTests();
        for (int i = 0; i < disposables.Count; i++)
        {
            disposables[i].Dispose();
        }

        disposables.Clear();
        for (int i = 0; i < owned.Count; i++)
        {
            if (owned[i] != null)
            {
                Object.DestroyImmediate(owned[i]);
            }
        }

        owned.Clear();
        particles?.Dispose();
        fields?.Dispose();
    }

    [Test]
    public void Defaults_AndValidators()
    {
        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        owned.Add(asset);
        Assert.IsFalse(asset.TrailEnabled);
        Assert.AreEqual(1.5f, asset.TrailLifetime, 1e-5f);
        Assert.AreEqual(0.6f, asset.TrailIntensity, 1e-5f);
        Assert.AreEqual(1f, asset.TrailSizeScale, 1e-5f);
        Assert.AreEqual(0.25f, asset.TrailTexelSize, 1e-5f);
        Assert.AreEqual(1, asset.TrailSampleStride);
        Assert.AreEqual(0f, asset.TrailPlaneY, 1e-5f);
        Assert.IsEmpty(asset.ValidateParticleFields());

        asset.SetTrail(true, 0f, -1f, 0f, 0.01f, 0, 0f);
        IReadOnlyList<string> errors = asset.ValidateParticleFields();
        Assert.That(errors, Does.Contain("trailLifetime must be greater than 0."));
        Assert.That(errors, Does.Contain("trailIntensity must be greater than or equal to 0."));
        Assert.That(errors, Does.Contain("trailSizeScale must be greater than 0."));
        Assert.That(errors, Does.Contain("trailTexelSize must be between 0.05 and 2."));
        Assert.That(errors, Does.Contain("trailSampleStride must be greater than or equal to 1."));
    }

    [Test]
    public void Decay_MatchesExponential_AndZeroDtSkips()
    {
        AssumeGpu();
        PrimitiveParticleBinder binder = CreateTrailBinder(1f);
        Camera camera = CreateTopCamera(32);
        Place(TexelCenter(8, 8));
        binder.Execute(Context());
        SetFrame(binder, 10f, 1, 0);
        camera.Render();
        float seeded = CenterAlpha();
        Debug.Log("M3D_R2 decay-seed " + seeded.ToString("G9"));
        Assert.Greater(seeded, 0.1f);

        Place(new Vector3(100f, 0f, 100f));
        binder.Execute(Context());
        int updates = M3DTrailUpdate.UpdateCount;
        SetFrame(binder, 0.1f, 2, 0);
        camera.Render();
        float decayed = SampleWorld(TexelCenter(8, 8));
        float expected = seeded * Mathf.Exp(-0.1f / 0.5f);
        float error = Mathf.Abs(decayed - expected);
        Debug.Log("M3D_R2 decay-error " + error.ToString("G9"));
        Assert.LessOrEqual(error, Tolerance);
        Assert.Greater(M3DTrailUpdate.UpdateCount, updates);

        float frozen = decayed;
        updates = M3DTrailUpdate.UpdateCount;
        SetFrame(binder, 0f, 3, 0);
        camera.Render();
        Assert.AreEqual(updates, M3DTrailUpdate.UpdateCount);
        Assert.LessOrEqual(Mathf.Abs(SampleWorld(TexelCenter(8, 8)) - frozen), Tolerance);
    }

    [Test]
    public void FrameRate_StationaryParticle_Agrees()
    {
        AssumeGpu();
        float slow = RunStationary(1f / 30f, 90);
        M3DTrailUpdate.ResetForTests();
        float fast = RunStationary(1f / 60f, 180);
        float pair = Relative(slow, fast);
        float weight = Relative(fast, 1f);
        Debug.Log("M3D_R2 framerate slow " + slow.ToString("G9") + " fast " + fast.ToString("G9")
            + " pair " + pair.ToString("G9") + " weight " + weight.ToString("G9"));
        Assert.LessOrEqual(pair, 0.05f);
        Assert.LessOrEqual(weight, 0.10f);
    }

    [Test]
    public void Position_TopDown_MatchesWithinOneTexel_AndResolveWithinOneAndAHalfPixels()
    {
        AssumeGpu();
        Vector3 world = new Vector3(-1f, 0f, 1f);
        PrimitiveParticleBinder binder = CreateTrailBinder(0.4f);
        Camera camera = CreateTopCamera(64);
        Place(world);
        binder.Execute(Context());
        SetFrame(binder, 1f, 1, 0);
        camera.Render();
        Vector2 centroid = TrailCentroid();
        Vector2 expected = ExpectedTexel(world);
        float texelError = Vector2.Distance(centroid, expected);
        Debug.Log("M3D_R2 position-texel " + texelError.ToString("G9")
            + " at " + centroid + " expected " + expected);
        Assert.LessOrEqual(texelError, 1f);

        Vector2 withTrail = CameraCentroid(camera);
        binder.SetTrail(false, 0.5f, 0.6f, 1f, Texel, 1, 0f);
        camera.Render();
        Vector2 without = CameraCentroid(camera);
        float pixelError = Vector2.Distance(withTrail, without);
        Debug.Log("M3D_R2 position-resolve " + pixelError.ToString("G9"));
        Assert.LessOrEqual(pixelError, 1.5f);
    }

    [Test]
    public void MovingParticle_FadesFromHeadToTail()
    {
        AssumeGpu();
        PrimitiveParticleBinder binder = CreateTrailBinder(0.3f);
        Camera camera = CreateTopCamera(32);
        var at = new Vector3[4];
        for (int i = 0; i < at.Length; i++)
        {
            at[i] = TexelCenter(2 + i * 3, 8);
            Place(at[i]);
            binder.Execute(Context());
            SetFrame(binder, 0.2f, i + 1, 0);
            camera.Render();
        }

        var samples = new float[at.Length];
        for (int i = 0; i < at.Length; i++)
        {
            samples[i] = SampleWorld(at[i]);
        }

        float slack = samples[samples.Length - 1] * 0.05f;
        Debug.Log("M3D_R2 path " + string.Join(" ", samples));
        for (int i = 0; i < samples.Length - 1; i++)
        {
            Assert.GreaterOrEqual(samples[i + 1] + slack, samples[i], "head to tail");
        }

        Assert.Greater(samples[samples.Length - 1], samples[0]);
    }

    [Test]
    public void Recreate_Clears_AndTexelChangesSize()
    {
        AssumeGpu();
        PrimitiveParticleBinder binder = CreateTrailBinder(3f);
        Camera camera = CreateTopCamera(32);
        Place(Vector3.zero);
        binder.Execute(Context());
        SetFrame(binder, 1f, 1, 0);
        camera.Render();
        Assert.AreEqual(Side, M3DTrailUpdate.TextureWidth);
        Vector3 covered = TexelCenter(12, 8);
        Assert.Greater(SampleWorld(covered), 0.05f);

        binder.SetTrail(true, 0.5f, 0.6f, 1f, 0.5f, 1, 0f);
        binder.SetSize(0.2f);
        Place(TexelCenter(2, 2));
        binder.Execute(Context());
        SetFrame(binder, 1f, 2, 0);
        camera.Render();
        Assert.AreEqual(Side / 2, M3DTrailUpdate.TextureWidth);
        Assert.Less(SampleWorld(covered), 0.02f);
    }

    [Test]
    public void Pause_DoesNotChangeTrail()
    {
        AssumeGpu();
        PrimitiveParticleBinder binder = CreateTrailBinder(1f);
        Camera camera = CreateTopCamera(32);
        Place(Vector3.zero);
        binder.Execute(Context());
        SetFrame(binder, 0.2f, 1, 0);
        camera.Render();
        float before = CenterAlpha();
        int updates = M3DTrailUpdate.UpdateCount;
        for (int i = 0; i < 4; i++)
        {
            SetFrame(binder, 0f, 2 + i, 0);
            camera.Render();
        }

        Assert.AreEqual(updates, M3DTrailUpdate.UpdateCount);
        Assert.LessOrEqual(Mathf.Abs(CenterAlpha() - before), Tolerance);
    }

    [Test]
    public void AlphaAndAdditive_CreateNoTexture_AndOffRecordsNoUpdate()
    {
        LogAssert.Expect(LogType.Warning, "trails require Mix");
        PrimitiveParticleBinder alpha = CreatePlain(ParticleBlendMode.Alpha);
        alpha.SetTrail(true, 1.5f, 0.6f, 1f, Texel, 1, 0f);
        Assert.IsFalse(M3DTrailUpdate.HasTexture);

        LogAssert.Expect(LogType.Warning, "trails require Mix");
        PrimitiveParticleBinder.ResetTrailWarningForTests();
        PrimitiveParticleBinder additive = CreatePlain(ParticleBlendMode.Additive);
        additive.SetTrail(true, 1.5f, 0.6f, 1f, Texel, 1, 0f);
        Assert.IsFalse(M3DTrailUpdate.HasTexture);

        AssumeGpu();
        PrimitiveParticleBinder mix = CreateTrailBinder(0.4f);
        mix.SetTrail(false, 1.5f, 0.6f, 1f, Texel, 1, 0f);
        Camera camera = CreateTopCamera(32);
        SetFrame(mix, 0.1f, 1, 0);
        camera.Render();
        Assert.AreEqual(0, M3DTrailUpdate.UpdateCount);
        Assert.IsFalse(M3DTrailUpdate.HasTexture);
    }

    [Test]
    public void TwoTrailBinders_UseOneTexture_AndWarnOnce()
    {
        AssumeGpu();
        PrimitiveParticleBinder first = CreateTrailBinder(0.4f);
        PrimitiveParticleBinder second = CreateTrailBinder(0.4f);
        LogAssert.Expect(LogType.Warning, M3DTrailUpdate.ExtraBinderWarning);
        Camera camera = CreateTopCamera(32);
        SetFrame(first, 0.1f, 1, 0);
        SetFrame(second, 0.1f, 1, 0);
        camera.Render();
        Assert.IsTrue(M3DTrailUpdate.HasTexture);
        Assert.AreEqual(1, M3DTrailUpdate.UpdateCount);
    }

    [Test]
    public void WorldEdge_HasNoNaN()
    {
        AssumeGpu();
        PrimitiveParticleBinder binder = CreateTrailBinder(0.4f);
        Camera camera = CreateTopCamera(32);
        Place(new Vector3(-Extent, 0f, Extent));
        binder.Execute(Context());
        SetFrame(binder, 0.2f, 1, 0);
        camera.Render();
        AssertFinite(ReadTrail());
        AssertFinite(ReadCamera(camera));
    }

    [Test]
    public void TwoCameras_UpdateOncePerStep()
    {
        AssumeGpu();
        PrimitiveParticleBinder binder = CreateTrailBinder(0.6f);
        Camera first = CreateTopCamera(32);
        Camera second = CreateTopCamera(32);
        Place(Vector3.zero);
        binder.Execute(Context());
        SetFrame(binder, 0.25f, 1, 0);
        first.Render();
        float once = CenterAlpha();
        second.Render();
        float afterSecond = CenterAlpha();
        Debug.Log("M3D_R2 two-camera delta " + Mathf.Abs(afterSecond - once).ToString("G9"));
        Assert.LessOrEqual(Mathf.Abs(afterSecond - once), Tolerance);
        Assert.AreEqual(1, M3DTrailUpdate.UpdateCount);

        SetFrame(binder, 0.25f, 2, 0);
        first.Render();
        Assert.AreEqual(2, M3DTrailUpdate.UpdateCount);
        Assert.Greater(Mathf.Abs(CenterAlpha() - once), 1e-3f);
    }

    [Test]
    public void SkippedStep_UsesSummedDt_AndClockResets()
    {
        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        owned.Add(asset);
        asset.SetParticleBlend(ParticleBlendMode.Mix, 0f, 0f, 2f, ParticleMixResolution.Half);
        asset.SetTrail(true, 0.5f, 0.6f, 1f, Texel, 1, 0f);
        GameObject host = new GameObject("trail-clock");
        owned.Add(host);
        SimulationWorld world = host.AddComponent<SimulationWorld>();
        SerializedObject serialized = new SerializedObject(world);
        serialized.FindProperty("effect").objectReferenceValue = asset;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        world.AdvanceTrailStep(0.1f);
        world.AdvanceTrailStep(0.2f);
        Assert.AreEqual(0.3f, world.PendingTrailDt, 1e-5f);
        world.ConfirmTrailStep(world.TrailStepIndex, world.TrailGeneration);
        Assert.AreEqual(0f, world.PendingTrailDt, 1e-5f);

        world.AdvanceTrailStep(0.4f);
        world.NextTrailGeneration();
        Assert.AreEqual(0f, world.PendingTrailDt, 1e-5f);
        Assert.AreEqual(0, world.TrailStepIndex);

        asset.SetTrail(false, 0.5f, 0.6f, 1f, Texel, 1, 0f);
        world.AdvanceTrailStep(0.4f);
        asset.SetTrail(true, 0.5f, 0.6f, 1f, Texel, 1, 0f);
        world.AdvanceTrailStep(0.05f);
        Assert.AreEqual(0.05f, world.PendingTrailDt, 1e-5f);

        AssumeGpu();
        PrimitiveParticleBinder binder = CreateTrailBinder(1f);
        Camera camera = CreateTopCamera(32);
        Vector3 origin = TexelCenter(8, 8);
        Place(origin);
        binder.Execute(Context());
        SetFrame(binder, 8f, 1, 0);
        camera.Render();
        float seeded = SampleWorld(origin);
        Place(new Vector3(100f, 0f, 0f));
        binder.Execute(Context());
        SetFrame(binder, 0.3f, 2, 0);
        camera.Render();
        float expected = seeded * Mathf.Exp(-0.3f / 0.5f);
        float error = Mathf.Abs(SampleWorld(origin) - expected);
        Debug.Log("M3D_R2 skipped-error " + error.ToString("G9"));
        Assert.LessOrEqual(error, Tolerance);

        Vector3 parked = TexelCenter(11, 8);
        Place(parked);
        binder.Execute(Context());
        for (int i = 0; i < 40; i++)
        {
            SetFrame(binder, 0.05f, 3 + i, 0);
            camera.Render();
        }

        float steady = SampleWorld(parked);
        float steadyError = Relative(steady, 1f);
        Debug.Log("M3D_R2 steady " + steady.ToString("G9") + " rel " + steadyError.ToString("G9"));
        Assert.LessOrEqual(steadyError, 0.05f);
    }

    [Test]
    public void Generation_ClearsTrail_SizeScaleDoesNot()
    {
        AssumeGpu();
        PrimitiveParticleBinder binder = CreateTrailBinder(3f);
        Camera camera = CreateTopCamera(32);
        Place(Vector3.zero);
        binder.Execute(Context());
        SetFrame(binder, 1f, 1, 0);
        camera.Render();
        Vector3 keptAt = TexelCenter(11, 8);
        float kept = SampleWorld(keptAt);
        Assert.Greater(kept, 0.05f);

        binder.SetTrail(true, 0.5f, 0.6f, 2f, Texel, 1, 0f);
        Place(TexelCenter(2, 8));
        binder.Execute(Context());
        SetFrame(binder, 0.02f, 2, 0);
        camera.Render();
        float afterScale = SampleWorld(keptAt);
        Debug.Log("M3D_R2 scale-keep " + afterScale.ToString("G9") + " from " + kept.ToString("G9"));
        Assert.Greater(afterScale, kept * 0.5f);

        binder.SetSize(0.2f);
        binder.SetTrail(true, 0.5f, 0.6f, 2f, Texel, 1, 0f);
        Place(TexelCenter(2, 2));
        binder.Execute(Context());
        SetFrame(binder, 0.02f, 3, 1);
        camera.Render();
        Assert.Less(SampleWorld(keptAt), 0.02f);
    }

    [Test]
    public void ParallelCamera_AddsNoTrail()
    {
        AssumeGpu();
        PrimitiveParticleBinder binder = CreateTrailBinder(0.6f);
        Camera top = CreateTopCamera(32);
        Place(new Vector3(-1f, 0f, 0.5f));
        binder.Execute(Context());
        SetFrame(binder, 1f, 1, 0);
        top.Render();

        Camera parallel = CreateParallelCamera(32);
        Color[] withTrail = ReadCamera(parallel);
        binder.SetTrail(false, 0.5f, 0.6f, 1f, Texel, 1, 0f);
        Color[] without = ReadCamera(parallel);
        float maxDelta = 0f;
        for (int i = 0; i < withTrail.Length; i++)
        {
            AssertFinite(withTrail[i]);
            maxDelta = Mathf.Max(maxDelta, Mathf.Abs(withTrail[i].a - without[i].a));
            maxDelta = Mathf.Max(maxDelta, Mathf.Abs(withTrail[i].r - without[i].r));
        }

        Debug.Log("M3D_R2 parallel-delta " + maxDelta.ToString("G9"));
        Assert.LessOrEqual(maxDelta, Tolerance);
    }

    private float RunStationary(float dt, int steps)
    {
        PrimitiveParticleBinder binder = CreateTrailBinder(1f);
        Camera camera = CreateTopCamera(32);
        Vector3 at = TexelCenter(8, 8);
        Place(at);
        binder.Execute(Context());
        for (int i = 0; i < steps; i++)
        {
            SetFrame(binder, dt, i + 1, 0);
            camera.Render();
        }

        float center = SampleWorld(at);
        disposables.Remove(binder);
        binder.Dispose();
        return center;
    }

    private PrimitiveParticleBinder CreateTrailBinder(float size)
    {
        PrimitiveParticleBinder binder = CreatePlain(ParticleBlendMode.Mix, size);
        binder.SetTrail(true, 0.5f, 0.6f, 1f, Texel, 1, 0f);
        return binder;
    }

    private PrimitiveParticleBinder CreatePlain(ParticleBlendMode mode, float size = 0.4f)
    {
        var binder = new PrimitiveParticleBinder(
            size,
            Color.white,
            null,
            1f,
            null,
            ParticleColorSource.Value,
            Vector3.forward,
            mode,
            0f,
            0f,
            2f,
            ParticleMixResolution.Half);
        binder.Initialize(Context());
        binder.Execute(Context());
        disposables.Add(binder);
        return binder;
    }

    private void SetFrame(PrimitiveParticleBinder binder, float dt, int step, int generation)
    {
        binder.SetTrailFrame(
            dt,
            step,
            generation,
            Vector3.zero,
            new Vector3(Extent, 0f, Extent),
            null);
    }

    private void Place(Vector3 world)
    {
        GraphicsBuffer positions = particles.Get(BuiltinAttributes.Position);
        var data = new Vector3[positions.count];
        data[0] = world;
        positions.SetData(data);
    }

    private SimContext Context()
    {
        return new SimContext(particles, fields, System.Array.Empty<ComputeShader>(), null);
    }

    private Camera CreateTopCamera(int size)
    {
        return CreateCamera(size, new Vector3(0f, 40f, 0f), Quaternion.Euler(90f, 0f, 0f), Extent);
    }

    private Camera CreateParallelCamera(int size)
    {
        return CreateCamera(size, new Vector3(0f, 0f, -5f), Quaternion.identity, 1f);
    }

    private Camera CreateCamera(int size, Vector3 position, Quaternion rotation, float ortho)
    {
        var host = new GameObject("trail-camera");
        owned.Add(host);
        Camera camera = host.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = ortho;
        camera.aspect = 1f;
        camera.nearClipPlane = 0.3f;
        camera.farClipPlane = 100f;
        camera.transform.position = position;
        camera.transform.rotation = rotation;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.clear;
        camera.cullingMask = 0;
        camera.enabled = false;
        RenderTexture target = new RenderTexture(size, size, 24, RenderTextureFormat.ARGBHalf);
        owned.Add(target);
        target.Create();
        camera.targetTexture = target;
        var readback = new RenderTexture(Side, Side, 0, GraphicsFormat.R16G16B16A16_SFloat)
        {
            filterMode = FilterMode.Point,
            hideFlags = HideFlags.HideAndDontSave,
        };
        owned.Add(readback);
        readback.Create();
        M3DTrailUpdate.Readback = readback;
        return camera;
    }

    private float CenterAlpha()
    {
        Color[] pixels = ReadTrail();
        return pixels[(Side / 2) * Side + (Side / 2)].a;
    }

    private float SampleWorld(Vector3 world)
    {
        Vector2 texel = ExpectedTexel(world);
        int x = Mathf.Clamp(Mathf.FloorToInt(texel.x), 0, Side - 1);
        int y = Mathf.Clamp(Mathf.FloorToInt(texel.y), 0, Side - 1);
        return ReadTrail()[y * Side + x].a;
    }

    private static Vector3 TexelCenter(int x, int y)
    {
        float size = Extent * 2f;
        return new Vector3(
            -Extent + (x + 0.5f) / Side * size,
            0f,
            -Extent + (y + 0.5f) / Side * size);
    }

    private static Vector2 ExpectedTexel(Vector3 world)
    {
        float size = Extent * 2f;
        float u = (world.x + Extent) / size;
        float v = (world.z + Extent) / size;
        return new Vector2(u * Side, v * Side);
    }

    private Vector2 TrailCentroid()
    {
        return Centroid(ReadTrail(), Side);
    }

    private Vector2 CameraCentroid(Camera camera)
    {
        Color[] pixels = ReadCamera(camera);
        int side = camera.targetTexture.width;
        return Centroid(pixels, side);
    }

    private Color[] ReadCamera(Camera camera)
    {
        camera.Render();
        return ReadTexture(camera.targetTexture);
    }

    private Color[] ReadTrail()
    {
        return ReadTexture(M3DTrailUpdate.Readback);
    }

    private static Color[] ReadTexture(RenderTexture texture)
    {
        AsyncGPUReadbackRequest request = AsyncGPUReadback.Request(texture);
        request.WaitForCompletion();
        Assert.IsFalse(request.hasError, "readback failed");
        Unity.Collections.NativeArray<ushort> raw = request.GetData<ushort>();
        int count = texture.width * texture.height;
        var pixels = new Color[count];
        for (int i = 0; i < count; i++)
        {
            pixels[i] = new Color(
                Mathf.HalfToFloat(raw[i * 4]),
                Mathf.HalfToFloat(raw[i * 4 + 1]),
                Mathf.HalfToFloat(raw[i * 4 + 2]),
                Mathf.HalfToFloat(raw[i * 4 + 3]));
        }

        return pixels;
    }

    private static Vector2 Centroid(Color[] pixels, int side)
    {
        double weight = 0d;
        double x = 0d;
        double y = 0d;
        for (int i = 0; i < pixels.Length; i++)
        {
            float alpha = pixels[i].a;
            if (alpha <= 1e-4f)
            {
                continue;
            }

            weight += alpha;
            x += alpha * ((i % side) + 0.5d);
            y += alpha * ((i / side) + 0.5d);
        }

        Assert.Greater(weight, 0d);
        return new Vector2((float)(x / weight), (float)(y / weight));
    }

    private static void AssertFinite(Color[] pixels)
    {
        for (int i = 0; i < pixels.Length; i++)
        {
            AssertFinite(pixels[i]);
        }
    }

    private static void AssertFinite(Color color)
    {
        Assert.IsFalse(float.IsNaN(color.r) || float.IsInfinity(color.r), color.ToString());
        Assert.IsFalse(float.IsNaN(color.g) || float.IsInfinity(color.g), color.ToString());
        Assert.IsFalse(float.IsNaN(color.b) || float.IsInfinity(color.b), color.ToString());
        Assert.IsFalse(float.IsNaN(color.a) || float.IsInfinity(color.a), color.ToString());
    }

    private static float Relative(float value, float reference)
    {
        return Mathf.Abs(value - reference) / Mathf.Max(Mathf.Abs(reference), 1e-4f);
    }

    private static void AssumeGpu()
    {
        Assume.That(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null);
    }
}
