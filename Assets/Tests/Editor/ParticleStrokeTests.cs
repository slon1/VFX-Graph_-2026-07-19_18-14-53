using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

[TestFixture]
public class ParticleStrokeTests
{
    private const int Side = 32;
    private const float Extent = 2f;
    private const float Texel = 0.125f;
    private const float Width = 0.25f;
    private const float Half = 0.125f;
    private const float Edge = 0.125f;
    private const float CoverTol = 0.02f;
    private const float DecayTol = 2e-3f;

    private readonly List<Object> owned = new List<Object>();
    private readonly List<System.IDisposable> disposables = new List<System.IDisposable>();
    private ParticleSet particles;
    private FieldSet fields;
    private GraphicsBuffer velocities;

    [SetUp]
    public void SetUp()
    {
        M3DTrailUpdate.ResetForTests();
        PrimitiveParticleBinder.ResetTrailWarningForTests();
        particles = new ParticleSet();
        particles.EnsureCapacity(1);
        particles.RegisterAttribute(BuiltinAttributes.Position);
        velocities = particles.RegisterAttribute(BuiltinAttributes.Velocity);
        fields = new FieldSet();
        SetVelocity(Vector3.zero);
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
        Assert.AreEqual(TrailMode.Soft, asset.TrailMode);
        Assert.AreEqual(0.25f, asset.StrokeWidth, 1e-5f);
        Assert.AreEqual(1f, asset.StrokeEdge, 1e-5f);
        Assert.AreEqual(4f, asset.StrokeMaxLength, 1e-5f);
        Assert.IsEmpty(asset.ValidateParticleFields());

        asset.SetTrail(true, 1.5f, 0.6f, 1f, 0.25f, 1, 0f, TrailMode.Stroke, 0f, -1f, 0f);
        IReadOnlyList<string> errors = asset.ValidateParticleFields();
        Assert.That(errors, Does.Contain("strokeWidth must be greater than 0."));
        Assert.That(errors, Does.Contain("strokeEdge must be greater than or equal to 0."));
        Assert.That(errors, Does.Contain("strokeMaxLength must be greater than 0."));
    }

    [Test]
    public void Stationary_IsDisk_WithSoftEdge()
    {
        AssumeGpu();
        PrimitiveParticleBinder binder = CreateStrokeBinder();
        Camera camera = CreateTopCamera(32);
        Vector3 at = TexelCenter(16, 16);
        Place(at);
        SetVelocity(Vector3.zero);
        binder.Execute(Context());
        SetFrame(binder, 0.1f, 1, 0);
        camera.Render();

        float center = SampleWorld(at);
        float outside = SampleWorld(at + new Vector3(Half + Edge + Texel, 0f, 0f));
        float mid = SampleWorld(at + new Vector3(Half, 0f, 0f));
        float edgeWidth = MeasureEdge(at, Vector3.right);
        Debug.Log("M3D_R3 disk center " + center.ToString("G9")
            + " outside " + outside.ToString("G9")
            + " mid " + mid.ToString("G9")
            + " edge " + edgeWidth.ToString("G9"));
        Assert.LessOrEqual(Mathf.Abs(center - 1f), CoverTol);
        Assert.LessOrEqual(outside, CoverTol);
        Assert.LessOrEqual(Mathf.Abs(edgeWidth - Edge), Texel);
    }

    [Test]
    public void Length_FollowsSpeedTimesDt()
    {
        AssumeGpu();
        PrimitiveParticleBinder binder = CreateStrokeBinder();
        Camera camera = CreateTopCamera(32);
        Vector3 head = TexelCenter(20, 16);
        Place(head);
        SetVelocity(new Vector3(2f, 0f, 0f));
        binder.Execute(Context());
        SetFrame(binder, 0.5f, 1, 0);
        camera.Render();

        float length = 1f;
        float minCover = 1f;
        for (int i = 0; i <= 8; i++)
        {
            float x = head.x - length * (i / 8f);
            minCover = Mathf.Min(minCover, SampleWorld(new Vector3(x, 0f, head.z)));
        }

        float pastHead = SampleWorld(head + new Vector3(Half + Edge + Texel, 0f, 0f));
        float pastTail = SampleWorld(head - new Vector3(length + Half + Edge + Texel, 0f, 0f));
        float measured = MeasureSpan(head.z, 0.5f);
        float expected = length + 2f * Half;
        float error = Mathf.Abs(measured - expected);
        Debug.Log("M3D_R3 length cover " + minCover.ToString("G9")
            + " past " + pastHead.ToString("G9") + " " + pastTail.ToString("G9")
            + " span " + measured.ToString("G9") + " err " + error.ToString("G9"));
        Assert.GreaterOrEqual(minCover, 0.95f);
        Assert.LessOrEqual(pastHead, CoverTol);
        Assert.LessOrEqual(pastTail, CoverTol);
        Assert.LessOrEqual(error, Texel);
    }

    [Test]
    public void Direction_HeadStaysAtParticle_AndIsNotMirrored()
    {
        AssumeGpu();
        PrimitiveParticleBinder binder = CreateStrokeBinder();
        Camera camera = CreateTopCamera(64);
        Vector3 head = TexelCenter(20, 20);
        Place(head);
        SetVelocity(new Vector3(2f, 0f, 0f));
        binder.Execute(Context());
        SetFrame(binder, 0.5f, 1, 0);
        camera.Render();
        Vector2 plusX = TrailCentroid();
        Vector2 headTexel = ExpectedTexel(head);
        float headCover = SampleWorld(head);
        Debug.Log("M3D_R3 dirX centroid " + plusX + " head " + headTexel
            + " cover " + headCover.ToString("G9"));
        Assert.GreaterOrEqual(headCover, 0.95f);
        Assert.Less(plusX.x, headTexel.x - 0.5f);
        Assert.LessOrEqual(Mathf.Abs(plusX.y - headTexel.y), 1f);

        M3DTrailUpdate.ResetForTests();
        camera = CreateTopCamera(64);
        Place(head);
        SetVelocity(new Vector3(0f, 0f, 2f));
        binder.Execute(Context());
        SetFrame(binder, 0.5f, 1, 0);
        camera.Render();
        Vector2 plusZ = TrailCentroid();
        Debug.Log("M3D_R3 dirZ centroid " + plusZ + " head " + headTexel);
        Assert.Less(plusZ.y, headTexel.y - 0.5f);
        Assert.LessOrEqual(Mathf.Abs(plusZ.x - headTexel.x), 1f);
        Assert.GreaterOrEqual(SampleWorld(head), 0.95f);
    }

    [Test]
    public void Overlap_TakesChannelMax_AndRepeatsStayPut()
    {
        AssumeGpu();
        PrimitiveParticleBinder binder = CreateStrokeBinder();
        Camera camera = CreateTopCamera(32);
        Vector3 at = TexelCenter(16, 16);
        Place(at);
        SetVelocity(Vector3.zero);
        binder.SetTrail(true, 100f, 1f, 1f, Texel, 1, 0f, TrailMode.Stroke, Width, 1f, 4f);
        binder.Execute(Context());
        SetBlockColor(binder, Color.red);
        SetFrame(binder, 0.05f, 1, 0);
        camera.Render();
        binder.Execute(Context());
        SetBlockColor(binder, Color.blue);
        SetFrame(binder, 0.05f, 2, 0);
        camera.Render();
        Color mixed = SampleColor(at);
        float over = Mathf.Max(mixed.r, Mathf.Max(mixed.g, Mathf.Max(mixed.b, mixed.a))) - 1f;
        Debug.Log("M3D_R3 max " + mixed.r.ToString("G9") + " " + mixed.g.ToString("G9")
            + " " + mixed.b.ToString("G9") + " over " + over.ToString("G9"));
        Assert.LessOrEqual(Mathf.Abs(mixed.r - 1f), CoverTol);
        Assert.LessOrEqual(mixed.g, CoverTol);
        Assert.LessOrEqual(Mathf.Abs(mixed.b - 1f), CoverTol);
        Assert.LessOrEqual(over, CoverTol);

        M3DTrailUpdate.ResetForTests();
        camera = CreateTopCamera(32);
        binder.Execute(Context());
        SetFrame(binder, 0.05f, 1, 0);
        camera.Render();
        float first = SampleWorld(at);
        float maxDelta = 0f;
        for (int i = 0; i < 5; i++)
        {
            binder.Execute(Context());
            SetFrame(binder, 0.05f, 2 + i, 0);
            camera.Render();
            maxDelta = Mathf.Max(maxDelta, Mathf.Abs(SampleWorld(at) - first));
        }

        Debug.Log("M3D_R3 repeat " + maxDelta.ToString("G9"));
        Assert.LessOrEqual(maxDelta, 1e-3f);
    }

    [Test]
    public void Decay_AndFrameRate_Agree()
    {
        AssumeGpu();
        PrimitiveParticleBinder binder = CreateStrokeBinder();
        Camera camera = CreateTopCamera(32);
        Vector3 at = TexelCenter(16, 16);
        Place(at);
        SetVelocity(Vector3.zero);
        binder.Execute(Context());
        SetFrame(binder, 0.2f, 1, 0);
        camera.Render();
        float seeded = SampleWorld(at);
        Place(new Vector3(100f, 0f, 100f));
        binder.Execute(Context());
        SetFrame(binder, 0.1f, 2, 0);
        camera.Render();
        float decayed = SampleWorld(at);
        float expected = seeded * Mathf.Exp(-0.1f / 0.5f);
        float decayError = Mathf.Abs(decayed - expected);
        Debug.Log("M3D_R3 decay " + decayError.ToString("G9"));
        Assert.LessOrEqual(decayError, DecayTol);

        binder.Dispose();
        disposables.Remove(binder);
        float slowHead;
        float slowTail;
        RunPath(1f / 30f, 30, out slowHead, out slowTail);
        float fastHead;
        float fastTail;
        RunPath(1f / 60f, 60, out fastHead, out fastTail);
        float headRel = Relative(fastHead, slowHead);
        float tailRel = Relative(fastTail, slowTail);
        Debug.Log("M3D_R3 rate head " + headRel.ToString("G9") + " tail " + tailRel.ToString("G9")
            + " slow " + slowHead.ToString("G9") + " " + slowTail.ToString("G9")
            + " fast " + fastHead.ToString("G9") + " " + fastTail.ToString("G9"));
        Assert.LessOrEqual(headRel, 0.05f);
        Assert.LessOrEqual(tailRel, 0.05f);
    }

    [Test]
    public void LongStep_HasNoGaps()
    {
        AssumeGpu();
        PrimitiveParticleBinder binder = CreateStrokeBinder();
        Camera camera = CreateTopCamera(32);
        Vector3 head = TexelCenter(22, 16);
        Place(head);
        SetVelocity(new Vector3(4f, 0f, 0f));
        binder.Execute(Context());
        SetFrame(binder, 0.25f, 1, 0);
        camera.Render();
        float minCover = 1f;
        for (int i = 0; i <= 8; i++)
        {
            float x = head.x - 1f * (i / 8f);
            minCover = Mathf.Min(minCover, SampleWorld(new Vector3(x, 0f, head.z)));
        }

        Debug.Log("M3D_R3 gap " + minCover.ToString("G9"));
        Assert.Greater(1f, 4f * Texel);
        Assert.GreaterOrEqual(minCover, 0.95f);
    }

    [Test]
    public void SkippedDt_Pause_Generation_AndModeChange()
    {
        AssumeGpu();
        PrimitiveParticleBinder binder = CreateStrokeBinder();
        Camera camera = CreateTopCamera(32);
        Vector3 head = TexelCenter(22, 16);
        Place(head);
        SetVelocity(new Vector3(2f, 0f, 0f));
        binder.Execute(Context());
        SetFrame(binder, 0.6f, 1, 0);
        camera.Render();
        float skipped = MeasureSpan(head.z, 0.5f);
        float skippedExpected = Mathf.Min(2f * 0.6f, 4f) + 2f * Half;
        float skippedError = Mathf.Abs(skipped - skippedExpected);
        Debug.Log("M3D_R3 skipped " + skipped.ToString("G9") + " err " + skippedError.ToString("G9"));
        Assert.LessOrEqual(skippedError, Texel);

        M3DTrailUpdate.ResetForTests();
        camera = CreateTopCamera(32);
        Place(head);
        binder.SetTrail(true, 0.5f, 1f, 1f, Texel, 1, 0f, TrailMode.Stroke, Width, 1f, 1.5f);
        SetVelocity(new Vector3(20f, 0f, 0f));
        binder.Execute(Context());
        SetFrame(binder, 0.5f, 1, 0);
        camera.Render();
        float capped = MeasureSpan(head.z, 0.5f);
        float capExpected = 1.5f + 2f * Half;
        float capError = Mathf.Abs(capped - capExpected);
        Debug.Log("M3D_R3 cap " + capped.ToString("G9") + " err " + capError.ToString("G9"));
        Assert.LessOrEqual(capError, Texel);

        float frozen = SampleWorld(head);
        int updates = M3DTrailUpdate.UpdateCount;
        SetFrame(binder, 0f, 2, 0);
        camera.Render();
        Assert.AreEqual(updates, M3DTrailUpdate.UpdateCount);
        Assert.LessOrEqual(Mathf.Abs(SampleWorld(head) - frozen), DecayTol);

        Place(TexelCenter(8, 8));
        SetVelocity(Vector3.zero);
        binder.Execute(Context());
        SetFrame(binder, 0.05f, 3, 1);
        camera.Render();
        Assert.Less(SampleWorld(head), CoverTol);

        M3DTrailUpdate.ResetForTests();
        camera = CreateTopCamera(32);
        Place(TexelCenter(16, 16));
        SetVelocity(Vector3.zero);
        binder.SetTrail(true, 0.5f, 1f, 1f, Texel, 1, 0f, TrailMode.Stroke, Width, 1f, 4f);
        binder.Execute(Context());
        SetFrame(binder, 0.1f, 1, 0);
        camera.Render();
        Assert.Greater(SampleWorld(TexelCenter(16, 16)), 0.5f);
        binder.SetTrail(true, 0.5f, 1f, 1f, Texel, 1, 0f, TrailMode.Soft, Width, 1f, 4f);
        Place(new Vector3(100f, 0f, 0f));
        binder.Execute(Context());
        SetFrame(binder, 0.1f, 2, 0);
        camera.Render();
        float cleared = SampleWorld(TexelCenter(16, 16));
        Debug.Log("M3D_R3 mode-clear " + cleared.ToString("G9"));
        Assert.Less(cleared, CoverTol);
    }

    [Test]
    public void WorldEdge_Clips_WithoutWrapLine()
    {
        AssumeGpu();
        PrimitiveParticleBinder binder = CreateStrokeBinder();
        Camera camera = CreateTopCamera(32);
        Vector3 head = new Vector3(-Extent + Texel, 0f, 0f);
        Place(head);
        SetVelocity(new Vector3(2f, 0f, 0f));
        binder.Execute(Context());
        SetFrame(binder, 0.5f, 1, 0);
        camera.Render();
        Color[] pixels = ReadTrail();
        AssertFinite(pixels);
        float far = SampleWorld(new Vector3(Extent - Texel, 0f, 0f));
        Debug.Log("M3D_R3 wrap-far " + far.ToString("G9"));
        Assert.LessOrEqual(far, CoverTol);
        AssertFinite(ReadCamera(camera));
    }

    [Test]
    public void Resolve_CentroidAndEdge()
    {
        AssumeGpu();
        PrimitiveParticleBinder binder = CreateStrokeBinder();
        binder.SetTrail(true, 0.5f, 1f, 1f, Texel, 1, 0f, TrailMode.Stroke, 0.2f, 1f, 4f);
        Camera camera = CreateTopCamera(64);
        Vector3 head = TexelCenter(20, 16);
        float length = 1f;
        Place(head);
        SetVelocity(new Vector3(2f, 0f, 0f));
        binder.Execute(Context());
        SetFrame(binder, 0.5f, 1, 0);
        camera.Render();
        Vector3 mid = head - new Vector3(length * 0.5f, 0f, 0f);
        Vector2 resolved = CameraCentroid(camera);
        Vector2 expected = WorldToPixel(camera, mid);
        float pixelError = Vector2.Distance(resolved, expected);
        float edgePx = MeasureResolvedEdge(camera, mid);
        Debug.Log("M3D_R3 resolve " + pixelError.ToString("G9")
            + " at " + resolved + " expected " + expected
            + " edgePx " + edgePx.ToString("G9"));
        Assert.LessOrEqual(pixelError, 1.5f);
        Assert.LessOrEqual(edgePx, 2f);
    }

    [Test]
    public void StrokeWithoutTrail_DoesNothing()
    {
        AssumeGpu();
        PrimitiveParticleBinder binder = CreateStrokeBinder();
        binder.SetTrail(false, 0.5f, 1f, 1f, Texel, 1, 0f, TrailMode.Stroke, Width, 1f, 4f);
        Camera camera = CreateTopCamera(32);
        SetFrame(binder, 0.1f, 1, 0);
        camera.Render();
        Assert.AreEqual(0, M3DTrailUpdate.UpdateCount);
        Assert.IsFalse(M3DTrailUpdate.HasTexture);
    }

    private void RunPath(float dt, int steps, out float head, out float tail)
    {
        PrimitiveParticleBinder binder = CreateStrokeBinder();
        Camera camera = CreateTopCamera(32);
        Vector3 start = TexelCenter(8, 16);
        float speed = 1.5f;
        SetVelocity(new Vector3(speed, 0f, 0f));
        for (int i = 0; i < steps; i++)
        {
            Vector3 at = start + new Vector3(speed * dt * (i + 1), 0f, 0f);
            Place(at);
            binder.Execute(Context());
            SetFrame(binder, dt, i + 1, 0);
            camera.Render();
        }

        Vector3 end = start + new Vector3(speed * dt * steps, 0f, 0f);
        head = SampleNear(end);
        tail = SampleNear(start);
        M3DTrailUpdate.ResetForTests();
        disposables.Remove(binder);
        binder.Dispose();
    }

    private PrimitiveParticleBinder CreateStrokeBinder()
    {
        var binder = new PrimitiveParticleBinder(
            0.4f,
            Color.white,
            null,
            1f,
            null,
            ParticleColorSource.Value,
            Vector3.forward,
            ParticleBlendMode.Mix,
            0f,
            0f,
            2f,
            ParticleMixResolution.Half);
        binder.Initialize(Context());
        binder.SetTrail(true, 0.5f, 1f, 1f, Texel, 1, 0f, TrailMode.Stroke, Width, 1f, 4f);
        binder.Execute(Context());
        disposables.Add(binder);
        return binder;
    }

    private void SetFrame(PrimitiveParticleBinder binder, float dt, int step, int generation)
    {
        binder.SetTrailFrame(dt, step, generation, Vector3.zero, new Vector3(Extent, 0f, Extent), null);
    }

    private void Place(Vector3 world)
    {
        GraphicsBuffer positions = particles.Get(BuiltinAttributes.Position);
        var data = new Vector3[positions.count];
        data[0] = world;
        positions.SetData(data);
    }

    private void SetVelocity(Vector3 velocity)
    {
        var data = new Vector3[velocities.count];
        data[0] = velocity;
        velocities.SetData(data);
    }

    private static void SetBlockColor(PrimitiveParticleBinder binder, Color color)
    {
        FieldInfo field = typeof(PrimitiveParticleBinder).GetField(
            "props", BindingFlags.Instance | BindingFlags.NonPublic);
        var props = (MaterialPropertyBlock)field.GetValue(binder);
        props.SetColor("_Color", color);
    }

    private SimContext Context()
    {
        return new SimContext(particles, fields, System.Array.Empty<ComputeShader>(), null);
    }

    private Camera CreateTopCamera(int size)
    {
        var host = new GameObject("stroke-camera");
        owned.Add(host);
        Camera camera = host.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = Extent;
        camera.aspect = 1f;
        camera.nearClipPlane = 0.3f;
        camera.farClipPlane = 100f;
        camera.transform.position = new Vector3(0f, 40f, 0f);
        camera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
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

    private float SampleWorld(Vector3 world)
    {
        return SampleColor(world).a;
    }

    private float SampleNear(Vector3 world)
    {
        float best = 0f;
        for (int z = -1; z <= 1; z++)
        {
            for (int x = -1; x <= 1; x++)
            {
                best = Mathf.Max(best, SampleWorld(world + new Vector3(x * Texel, 0f, z * Texel)));
            }
        }

        return best;
    }

    private Color SampleColor(Vector3 world)
    {
        Vector2 texel = ExpectedTexel(world);
        int x = Mathf.Clamp(Mathf.FloorToInt(texel.x), 0, Side - 1);
        int y = Mathf.Clamp(Mathf.FloorToInt(texel.y), 0, Side - 1);
        return ReadTrail()[y * Side + x];
    }

    private float MeasureEdge(Vector3 center, Vector3 axis)
    {
        float previous = SampleWorld(center);
        float start = 0f;
        float end = 0f;
        bool started = false;
        for (int i = 1; i <= 16; i++)
        {
            float distance = i * (Texel * 0.25f);
            float cover = SampleWorld(center + axis * distance);
            if (!started && previous >= 0.9f && cover < 0.9f)
            {
                start = distance - Texel * 0.25f;
                started = true;
            }

            if (started && cover <= 0.1f)
            {
                end = distance;
                break;
            }

            previous = cover;
        }

        return Mathf.Max(0f, end - start);
    }

    private float MeasureSpan(float z, float threshold)
    {
        Color[] pixels = ReadTrail();
        int y = Mathf.Clamp(Mathf.FloorToInt(ExpectedTexel(new Vector3(0f, 0f, z)).y), 0, Side - 1);
        int first = -1;
        int last = -1;
        for (int x = 0; x < Side; x++)
        {
            if (pixels[y * Side + x].a >= threshold)
            {
                if (first < 0)
                {
                    first = x;
                }

                last = x;
            }
        }

        Assert.GreaterOrEqual(first, 0);
        return (last - first + 1) * Texel;
    }

    private float MeasureResolvedEdge(Camera camera, Vector3 mid)
    {
        Color[] pixels = ReadCamera(camera);
        int side = camera.targetTexture.width;
        Vector2 center = WorldToPixel(camera, mid);
        int x = Mathf.Clamp(Mathf.RoundToInt(center.x), 0, side - 1);
        int y = Mathf.Clamp(Mathf.RoundToInt(center.y), 0, side - 1);
        float peak = 0f;
        int peakY = y;
        for (int dy = -8; dy <= 8; dy++)
        {
            int yy = Mathf.Clamp(y + dy, 0, side - 1);
            float alpha = pixels[yy * side + x].a;
            if (alpha > peak)
            {
                peak = alpha;
                peakY = yy;
            }
        }

        Assert.Greater(peak, 0.2f, "resolved stroke peak");
        float low = peak * 0.1f;
        float high = peak * 0.9f;
        int width = 0;
        string profile = "";
        for (int dy = 0; dy <= 8; dy++)
        {
            int yy = Mathf.Clamp(peakY + dy, 0, side - 1);
            float alpha = pixels[yy * side + x].a;
            profile += alpha.ToString("F2") + " ";
            if (alpha > low && alpha < high)
            {
                width++;
            }
            else if (alpha <= low && dy > 0)
            {
                break;
            }
        }

        Debug.Log("M3D_R3 resolve-profile peak " + peak.ToString("G9") + " " + profile);
        return width;
    }

    private static Vector2 WorldToPixel(Camera camera, Vector3 world)
    {
        Vector3 viewport = camera.WorldToViewportPoint(world);
        int side = camera.targetTexture.width;
        return new Vector2(viewport.x * side, (1f - viewport.y) * side);
    }

    private Vector2 TrailCentroid()
    {
        return Centroid(ReadTrail(), Side);
    }

    private Vector2 CameraCentroid(Camera camera)
    {
        return Centroid(ReadCamera(camera), camera.targetTexture.width);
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

    private static void AssertFinite(Color[] pixels)
    {
        for (int i = 0; i < pixels.Length; i++)
        {
            Assert.IsFalse(float.IsNaN(pixels[i].r) || float.IsInfinity(pixels[i].r));
            Assert.IsFalse(float.IsNaN(pixels[i].g) || float.IsInfinity(pixels[i].g));
            Assert.IsFalse(float.IsNaN(pixels[i].b) || float.IsInfinity(pixels[i].b));
            Assert.IsFalse(float.IsNaN(pixels[i].a) || float.IsInfinity(pixels[i].a));
        }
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
