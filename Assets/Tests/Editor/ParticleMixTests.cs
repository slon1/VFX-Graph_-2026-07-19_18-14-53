using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[TestFixture]
public class ParticleMixTests
{
    private const int RtSize = 64;
    private const float OrthoSize = 1f;

    private ParticleSet particles;
    private FieldSet fields;
    private readonly List<Object> owned = new List<Object>();
    private readonly List<System.IDisposable> disposables = new List<System.IDisposable>();

    [SetUp]
    public void SetUp()
    {
        particles = new ParticleSet();
        particles.EnsureCapacity(4);
        particles.RegisterAttribute(BuiltinAttributes.Position);
        fields = new FieldSet();
    }

    [TearDown]
    public void TearDown()
    {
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
        particles = null;
        fields?.Dispose();
        fields = null;
        RenderTexture.active = null;
    }

    [Test]
    public void Resolve_MatchesCpu_IncludingZeroAlpha()
    {
        Assume.That(Shader.Find("M3D/ParticleMixResolve") != null);
        const float gain = 2f;
        Color[] source =
        {
            new Color(0f, 0f, 0f, 0f),
            new Color(1f, 0f, 0f, 1f),
            new Color(0.25f, 0f, 0f, 0.5f),
            new Color(0f, 0.5f, 0.5f, 0.25f),
        };
        Color[] got = DrawResolve(source, gain);
        for (int i = 0; i < source.Length; i++)
        {
            Color expected = CpuResolve(source[i], gain);
            Assert.AreEqual(expected.r, got[i].r, 2e-3f, "r " + i);
            Assert.AreEqual(expected.g, got[i].g, 2e-3f, "g " + i);
            Assert.AreEqual(expected.b, got[i].b, 2e-3f, "b " + i);
            Assert.AreEqual(expected.a, got[i].a, 2e-3f, "a " + i);
            Assert.IsFalse(float.IsNaN(got[i].r) || float.IsInfinity(got[i].r), i.ToString());
        }

        Assert.AreEqual(0f, got[0].a, 2e-3f);
    }

    [Test]
    public void AccumKernel_RedParticle_CenterEdgeOutside()
    {
        Assume.That(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null);
        Color[] pixels = DrawAccum(new[] { Vector3.zero }, new[] { 0u }, Color.red, 1f, null);
        float center = pixels[(RtSize / 2) * RtSize + (RtSize / 2)].a;
        int edge = PixelNearRadius(1f, 0.9f);
        int outside = PixelNearRadius(1f, 1.4f);
        Assert.AreEqual(1f, center, 0.02f);
        Assert.AreEqual(0.036f, pixels[edge].a, 0.02f);
        Assert.AreEqual(0f, pixels[outside].a, 1e-4f);
    }

    [Test]
    public void Resolve_EqualWeights_AveragesRedAndBlue()
    {
        Color[] accum = DrawTeamAccum(new[] { 0u, 1u }, Color.red, 1f, Color.blue, 1f);
        Color resolved = ResolveCenter(accum, 2f);
        Assert.AreEqual(0.5f, resolved.r, 0.01f);
        Assert.AreEqual(0f, resolved.g, 0.01f);
        Assert.AreEqual(0.5f, resolved.b, 0.01f);
    }

    [Test]
    public void Resolve_UnequalAlpha_WeightsTheAverage()
    {
        Color[] accum = DrawTeamAccum(new[] { 0u, 1u }, Color.red, 0.75f, Color.blue, 0.25f);
        Color resolved = ResolveCenter(accum, 2f);
        Assert.AreEqual(0.75f, resolved.r, 0.01f);
        Assert.AreEqual(0f, resolved.g, 0.01f);
        Assert.AreEqual(0.25f, resolved.b, 0.01f);
    }

    [Test]
    public void Accum_ReverseIndexOrder_MatchesWithinRelativeTolerance()
    {
        Color[] forward = DrawTeamAccum(new[] { 0u, 1u }, Color.red, 1f, Color.blue, 1f);
        Color[] reverse = DrawTeamAccum(new[] { 1u, 0u }, Color.red, 1f, Color.blue, 1f);
        Assert.AreEqual(forward.Length, reverse.Length);
        for (int i = 0; i < forward.Length; i++)
        {
            AssertRelative(forward[i].r, reverse[i].r);
            AssertRelative(forward[i].g, reverse[i].g);
            AssertRelative(forward[i].b, reverse[i].b);
            AssertRelative(forward[i].a, reverse[i].a);
        }
    }

    [Test]
    public void Registry_MixRegisters_AlphaAndAdditiveDoNot()
    {
        int before = ParticleMixRegistry.Count;
        PrimitiveParticleBinder mix = CreateBinder(ParticleBlendMode.Mix);
        PrimitiveParticleBinder alpha = CreateBinder(ParticleBlendMode.Alpha);
        PrimitiveParticleBinder additive = CreateBinder(ParticleBlendMode.Additive);
        Assert.AreEqual(before + 1, ParticleMixRegistry.Count);
        var draws = new List<ParticleMixRegistry.DrawCall>();
        ParticleMixRegistry.CopyDraws(draws);
        int ours = 0;
        for (int i = 0; i < draws.Count; i++)
        {
            if (draws[i].AccumMaterial != null && draws[i].AccumMaterial.name == "M3D_ParticleMixAccum")
            {
                ours++;
            }
        }

        Assert.GreaterOrEqual(ours, 1);
        mix.Dispose();
        alpha.Dispose();
        additive.Dispose();
        Assert.AreEqual(before, ParticleMixRegistry.Count);
    }

    [Test]
    public void Registry_TwoMixBinders_BothCopy()
    {
        int before = ParticleMixRegistry.Count;
        PrimitiveParticleBinder first = CreateBinder(ParticleBlendMode.Mix);
        PrimitiveParticleBinder second = CreateBinder(ParticleBlendMode.Mix);
        var draws = new List<ParticleMixRegistry.DrawCall>();
        ParticleMixRegistry.CopyDraws(draws);
        Assert.GreaterOrEqual(draws.Count, before + 2);
        first.Dispose();
        second.Dispose();
        Assert.AreEqual(before, ParticleMixRegistry.Count);
    }

    [Test]
    public void Defaults_MixGainAndResolution_AndValidatorRejectsNonPositiveGain()
    {
        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        owned.Add(asset);
        Assert.AreEqual(2f, asset.MixGain);
        Assert.AreEqual(ParticleMixResolution.Half, asset.MixResolution);
        Assert.IsEmpty(asset.ValidateParticleFields());
        asset.SetParticleBlend(ParticleBlendMode.Mix, 0f, 0f, 0f, ParticleMixResolution.Full);
        Assert.IsNotEmpty(asset.ValidateParticleFields());
        asset.SetParticleBlend(ParticleBlendMode.Mix, 0f, 0f, 2f, ParticleMixResolution.Half);
        Assert.IsEmpty(asset.ValidateParticleFields());
    }

    [Test]
    public void Float16_SupportsBlendAndRender()
    {
        GraphicsFormatUsage usage = GraphicsFormatUsage.Blend | GraphicsFormatUsage.Render;
        Assert.IsTrue(SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat, usage));
    }

    [Test]
    public void Feature_DrawsRegisteredBinder()
    {
        Assume.That(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null);
        GraphicsBuffer positions = particles.Get(BuiltinAttributes.Position);
        var zeros = new Vector3[positions.count];
        positions.SetData(zeros);
        PrimitiveParticleBinder binder = CreateBinder(ParticleBlendMode.Mix);
        try
        {
            InvalidateRenderers();
            RenderTexture rt = NewTarget(RtSize);
            GameObject cameraObject = new GameObject("M3D_MixFeatureCamera");
            owned.Add(cameraObject);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = OrthoSize;
            camera.aspect = 1f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 20f;
            camera.transform.position = new Vector3(0f, 0f, -5f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.targetTexture = rt;
            camera.enabled = false;
            camera.Render();
            Color[] pixels = Read(rt);
            float maxAlpha = 0f;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].a > maxAlpha)
                {
                    maxAlpha = pixels[i].a;
                }
            }

            Assert.Greater(maxAlpha, 0.2f);
            Assert.Greater(M3DParticleMixFeature.LastRecordedPassCount, 0);
        }
        finally
        {
            binder.Dispose();
        }
    }

    [Test]
    public void Feature_PositionMatchesAlphaPath()
    {
        Assume.That(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null);
        InvalidateRenderers();
        AssertPosition(new Vector3(-0.5f, 0.5f, 0f), "upper-left");
        AssertPosition(new Vector3(0.5f, -0.5f, 0f), "lower-right");
    }

    [Test]
    public void Feature_MinPixelCoversFourAccumPixels()
    {
        Assume.That(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null);
        InvalidateRenderers();
        string half = MeasureMinPixel(ParticleMixResolution.Half);
        string full = MeasureMinPixel(ParticleMixResolution.Full);
        Debug.Log("M3D_R1FIX minpixel " + half + " | " + full);
        Assert.That(half, Does.Contain("count=4 span=2x2"), half);
        Assert.That(full, Does.Contain("count=4 span=2x2"), full);
    }

    [Test]
    public void EmptyRegistry_RecordsNoPass()
    {
        Assume.That(M3DParticleMixFeature.Float16BlendSupported || FeatureCreated());
        InvalidateRenderers();
        int leftover = ParticleMixRegistry.Count;
        Assert.AreEqual(0, leftover, "registry must be empty before the camera render");
        RenderTexture rt = NewTarget(16);
        GameObject cameraObject = new GameObject("M3D_MixEmptyCamera");
        owned.Add(cameraObject);
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 1f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.targetTexture = rt;
        camera.enabled = false;
        M3DParticleMixFeature.ResetRecordedCountForTests();
        camera.Render();
        Assert.AreEqual(0, M3DParticleMixFeature.LastRecordedPassCount);
    }

    private void AssertPosition(Vector3 world, string label)
    {
        const float particleSize = 0.2f;
        ParticleSet one = new ParticleSet();
        one.EnsureCapacity(1);
        GraphicsBuffer positionBuffer = one.RegisterAttribute(BuiltinAttributes.Position);
        positionBuffer.SetData(new[] { world });
        var readBack = new Vector3[1];
        positionBuffer.GetData(readBack);
        Assert.AreEqual(world.x, readBack[0].x, 1e-5f, "position x");
        Assert.AreEqual(world.y, readBack[0].y, 1e-5f, "position y");
        FieldSet localFields = new FieldSet();
        RenderTexture rt = new RenderTexture(RtSize, RtSize, 24, RenderTextureFormat.ARGBHalf)
        {
            name = "M3D_MixPosition",
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Point,
        };
        rt.Create();
        owned.Add(rt);
        GameObject cameraObject = new GameObject("M3D_MixPositionCamera");
        owned.Add(cameraObject);
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = OrthoSize;
        camera.aspect = 1f;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 20f;
        camera.transform.position = new Vector3(0f, 0f, -5f);
        camera.transform.rotation = Quaternion.identity;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.clear;
        camera.targetTexture = rt;
        camera.allowMSAA = false;
        camera.cullingMask = 0;
        camera.enabled = false;
        PrimitiveParticleBinder alpha = null;
        PrimitiveParticleBinder mix = null;
        try
        {
            alpha = new PrimitiveParticleBinder(
                particleSize, Color.white, null, 1f, null, ParticleColorSource.Value, Vector3.forward,
                ParticleBlendMode.Alpha, 1f, 0f);
            SimContext context = new SimContext(one, localFields, System.Array.Empty<ComputeShader>(), null);
            alpha.Initialize(context);
            alpha.Execute(context);
            DrawBinder(alpha, camera, rt, 1, positionBuffer);
            Color[] alphaPixels = Read(rt);
            Vector2 alphaCenter = Centroid(alphaPixels, label + " alpha");
            Vector2 expected = ExpectedPixel(world);
            float alphaError = Vector2.Distance(alphaCenter, expected);
            Assert.LessOrEqual(
                alphaError,
                3f,
                label + " alpha centroid " + alphaCenter + " expected " + expected + " " + Footprint(alphaPixels));

            mix = new PrimitiveParticleBinder(
                particleSize, Color.white, null, 1f, null, ParticleColorSource.Value, Vector3.forward,
                ParticleBlendMode.Mix, 1f, 0f, 2f, ParticleMixResolution.Full);
            mix.Initialize(context);
            mix.Execute(context);
            camera.Render();
            Color[] mixPixels = Read(rt);
            Vector2 mixCenter = Centroid(mixPixels, label + " mix");
            float distance = Vector2.Distance(alphaCenter, mixCenter);
            Debug.Log(
                "M3D_R1FIX position " + label +
                " distance=" + distance.ToString("F4", System.Globalization.CultureInfo.InvariantCulture) +
                " alpha=" + alphaCenter.ToString("F2") +
                " mix=" + mixCenter.ToString("F2") +
                " expected=" + expected.ToString("F2"));
            Assert.LessOrEqual(distance, 1.5f, label);
        }
        finally
        {
            RenderTexture.active = null;
            alpha?.Dispose();
            mix?.Dispose();
            one.Dispose();
            localFields.Dispose();
        }
    }

    private string MeasureMinPixel(ParticleMixResolution resolution)
    {
        int accum = resolution == ParticleMixResolution.Full ? RtSize : RtSize / 2;
        float pixelWorld = 2f * OrthoSize / accum;
        float particleSize = 0.3f * pixelWorld;
        ParticleSet one = new ParticleSet();
        one.EnsureCapacity(1);
        GraphicsBuffer positions = one.RegisterAttribute(BuiltinAttributes.Position);
        positions.SetData(new[] { Vector3.zero });
        FieldSet localFields = new FieldSet();
        RenderTexture cameraTarget = new RenderTexture(RtSize, RtSize, 24, RenderTextureFormat.ARGBHalf)
        {
            name = "M3D_MixMinPixelCamera",
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Point,
        };
        cameraTarget.Create();
        owned.Add(cameraTarget);
        RenderTexture readback = new RenderTexture(accum, accum, 0, RenderTextureFormat.ARGBHalf)
        {
            name = "M3D_MixMinPixelAccum",
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Point,
        };
        readback.Create();
        owned.Add(readback);
        GameObject cameraObject = new GameObject("M3D_MixMinPixelCamera");
        owned.Add(cameraObject);
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = OrthoSize;
        camera.aspect = 1f;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 20f;
        camera.transform.position = new Vector3(0f, 0f, -5f);
        camera.transform.rotation = Quaternion.identity;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.clear;
        camera.targetTexture = cameraTarget;
        camera.allowMSAA = false;
        camera.cullingMask = 0;
        camera.enabled = false;
        PrimitiveParticleBinder mix = null;
        try
        {
            mix = new PrimitiveParticleBinder(
                particleSize, Color.white, null, 1f, null, ParticleColorSource.Value, Vector3.forward,
                ParticleBlendMode.Mix, 0f, 2f, 2f, resolution);
            SimContext context = new SimContext(one, localFields, System.Array.Empty<ComputeShader>(), null);
            mix.Initialize(context);
            mix.Execute(context);
            M3DParticleMixFeature.AccumReadback = readback;
            camera.Render();
            string footprint = CountAccum(Read(readback), accum, out int count, out int spanX, out int spanY);
            return resolution + " count=" + count + " span=" + spanX + "x" + spanY + " " + footprint;
        }
        finally
        {
            M3DParticleMixFeature.AccumReadback = null;
            RenderTexture.active = null;
            mix?.Dispose();
            one.Dispose();
            localFields.Dispose();
        }
    }

    private static string CountAccum(Color[] pixels, int size, out int count, out int spanX, out int spanY)
    {
        count = 0;
        int minX = size;
        int minY = size;
        int maxX = -1;
        int maxY = -1;
        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i].a <= 0f)
            {
                continue;
            }

            int x = i % size;
            int y = i / size;
            count++;
            if (x < minX) minX = x;
            if (y < minY) minY = y;
            if (x > maxX) maxX = x;
            if (y > maxY) maxY = y;
        }

        spanX = count == 0 ? 0 : maxX - minX + 1;
        spanY = count == 0 ? 0 : maxY - minY + 1;
        return "bounds=(" + minX + "," + minY + ")-(" + maxX + "," + maxY + ")";
    }

    private static Vector2 ExpectedPixel(Vector3 world)
    {
        // GetGPUProjectionMatrix(..., renderIntoTexture: true) flips Y on this target.
        float x = (world.x / OrthoSize * 0.5f + 0.5f) * RtSize;
        float y = (-world.y / OrthoSize * 0.5f + 0.5f) * RtSize;
        return new Vector2(x, y);
    }

    private static void DrawBinder(
        PrimitiveParticleBinder binder, Camera camera, RenderTexture rt, int instanceCount, GraphicsBuffer positions)
    {
        Material material = (Material)typeof(PrimitiveParticleBinder).GetField(
            "material", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(binder);
        material.SetBuffer("_Positions", positions);
        material.SetFloat("_Size", 0.2f);
        material.SetColor("_Color", Color.white);
        material.SetFloat("_Scale", 1f);
        material.SetFloat("_UseLut", 0f);
        material.SetFloat("_UseTeams", 0f);
        material.SetFloat("_UseDirection", 0f);
        material.SetFloat("_Softness", 1f);
        material.SetFloat("_MinPixelSize", 0f);
        material.SetInt("_SrcBlend", (int)BlendMode.One);
        material.SetInt("_DstBlend", (int)BlendMode.Zero);
        CommandBuffer cmd = new CommandBuffer { name = "AlphaPosition" };
        try
        {
            Matrix4x4 gpuProj = GL.GetGPUProjectionMatrix(camera.projectionMatrix, true);
            cmd.SetRenderTarget(rt);
            cmd.ClearRenderTarget(false, true, Color.clear);
            cmd.SetViewProjectionMatrices(camera.worldToCameraMatrix, gpuProj);
            cmd.SetGlobalVector("_ScreenParams", new Vector4(RtSize, RtSize, 1f + 1f / RtSize, 1f + 1f / RtSize));
            cmd.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 6, instanceCount);
            Graphics.ExecuteCommandBuffer(cmd);
        }
        finally
        {
            cmd.Release();
        }
    }

    private static string Footprint(Color[] pixels)
    {
        int count = 0;
        int minX = RtSize;
        int minY = RtSize;
        int maxX = -1;
        int maxY = -1;
        float maxAlpha = 0f;
        int peakX = -1;
        int peakY = -1;
        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i].a <= 1e-4f)
            {
                continue;
            }

            int x = i % RtSize;
            int y = i / RtSize;
            count++;
            if (x < minX) minX = x;
            if (y < minY) minY = y;
            if (x > maxX) maxX = x;
            if (y > maxY) maxY = y;
            if (pixels[i].a > maxAlpha)
            {
                maxAlpha = pixels[i].a;
                peakX = x;
                peakY = y;
            }
        }

        return "pixels=" + count + " bounds=(" + minX + "," + minY + ")-(" + maxX + "," + maxY + ") peak=(" +
            peakX + "," + peakY + ") a=" + maxAlpha.ToString("F3");
    }

    private static Vector2 Centroid(Color[] pixels, string label)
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

            int px = i % RtSize;
            int py = i / RtSize;
            weight += alpha;
            x += alpha * (px + 0.5d);
            y += alpha * (py + 0.5d);
        }

        Assert.Greater(weight, 0d, label + " has no alpha");
        return new Vector2((float)(x / weight), (float)(y / weight));
    }

    private static bool FeatureCreated()
    {
        return Shader.Find("M3D/ParticleMixResolve") != null;
    }

    private static void InvalidateRenderers()
    {
        string[] paths =
        {
            "Assets/Settings/PC_Renderer.asset",
            "Assets/Settings/Mobile_Renderer.asset",
        };
        for (int i = 0; i < paths.Length; i++)
        {
            UniversalRendererData data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(paths[i]);
            if (data != null)
            {
                data.SetDirty();
            }
        }
    }

    private PrimitiveParticleBinder CreateBinder(ParticleBlendMode mode)
    {
        var binder = new PrimitiveParticleBinder(
            0.2f,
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
        SimContext context = new SimContext(particles, fields, System.Array.Empty<ComputeShader>(), null);
        binder.Initialize(context);
        binder.Execute(context);
        disposables.Add(binder);
        return binder;
    }

    private static void AssertRelative(float left, float right)
    {
        float denom = Mathf.Max(Mathf.Abs(left), 1e-4f);
        Assert.Less(Mathf.Abs(left - right) / denom, 1e-3f);
    }

    private static Color CpuResolve(Color acc, float gain)
    {
        float alphaWeight = Mathf.Max(acc.a, 1e-4f);
        return new Color(acc.r / alphaWeight, acc.g / alphaWeight, acc.b / alphaWeight, 1f - Mathf.Exp(-gain * acc.a));
    }

    private Color ResolveCenter(Color[] accum, float gain)
    {
        Texture2D texture = new Texture2D(RtSize, RtSize, TextureFormat.RGBAHalf, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };
        owned.Add(texture);
        texture.SetPixels(accum);
        texture.Apply(false, false);
        Color[] resolved = DrawResolveTexture(texture, gain, RtSize);
        return resolved[(RtSize / 2) * RtSize + (RtSize / 2)];
    }

    private Color[] DrawResolve(Color[] pixels, float gain)
    {
        Texture2D texture = new Texture2D(pixels.Length, 1, TextureFormat.RGBAHalf, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
        };
        owned.Add(texture);
        texture.SetPixels(pixels);
        texture.Apply(false, false);
        return DrawResolveTexture(texture, gain, pixels.Length);
    }

    private Color[] DrawResolveTexture(Texture2D texture, float gain, int width)
    {
        Shader shader = Shader.Find("M3D/ParticleMixResolve");
        Assert.IsNotNull(shader);
        Material material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        owned.Add(material);
        material.SetFloat("_MixGain", gain);
        material.SetTexture("_AccumTex", texture);
        RenderTexture rt = NewTarget(width, texture.height);
        CommandBuffer cmd = new CommandBuffer { name = "MixResolve" };
        try
        {
            cmd.SetRenderTarget(rt);
            cmd.ClearRenderTarget(false, true, Color.clear);
            cmd.DrawProcedural(Matrix4x4.identity, material, 1, MeshTopology.Triangles, 3, 1);
            Graphics.ExecuteCommandBuffer(cmd);
            return Read(rt);
        }
        finally
        {
            cmd.Release();
        }
    }

    private Color[] DrawTeamAccum(uint[] teams, Color first, float firstAlpha, Color second, float secondAlpha)
    {
        Texture2D lut = new Texture2D(1, 2, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
        };
        owned.Add(lut);
        Color a = first;
        a.a = firstAlpha;
        Color b = second;
        b.a = secondAlpha;
        lut.SetPixel(0, 0, a);
        lut.SetPixel(0, 1, b);
        lut.Apply(false, true);
        return DrawAccum(new[] { Vector3.zero, Vector3.zero }, teams, Color.white, 1f, lut);
    }

    private Color[] DrawAccum(Vector3[] positions, uint[] teams, Color color, float size, Texture2D lut)
    {
        Shader shader = Shader.Find("M3D/ParticleMixAccum");
        Assert.IsNotNull(shader);
        Material material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        owned.Add(material);
        GraphicsBuffer positionBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, positions.Length, sizeof(float) * 3);
        GraphicsBuffer valueBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, sizeof(float));
        GraphicsBuffer velocityBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, sizeof(float) * 3);
        GraphicsBuffer teamBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, teams.Length, sizeof(uint));
        disposables.Add(positionBuffer);
        disposables.Add(valueBuffer);
        disposables.Add(velocityBuffer);
        disposables.Add(teamBuffer);
        if (lut == null)
        {
            lut = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            owned.Add(lut);
            lut.SetPixel(0, 0, Color.white);
            lut.Apply(false, true);
        }

        positionBuffer.SetData(positions);
        valueBuffer.SetData(new[] { 0f });
        velocityBuffer.SetData(new[] { Vector3.zero });
        teamBuffer.SetData(teams);
        material.SetBuffer("_Positions", positionBuffer);
        material.SetBuffer("_Values", valueBuffer);
        material.SetBuffer("_Velocities", velocityBuffer);
        material.SetBuffer("_TeamIds", teamBuffer);
        material.SetTexture("_LutTex", lut);
        material.SetFloat("_Size", size);
        material.SetColor("_Color", color);
        material.SetFloat("_Scale", 1f);
        material.SetFloat("_UseLut", 0f);
        material.SetFloat("_UseTeams", lut.height > 1 ? 1f : 0f);
        material.SetFloat("_TeamCount", lut.height);
        material.SetFloat("_UseDirection", 0f);
        material.SetVector("_DirAxis", new Vector4(0f, 0f, 1f, 0f));
        material.SetFloat("_MinPixelSize", 0f);

        RenderTexture rt = NewTarget(RtSize);
        GameObject cameraObject = new GameObject("M3D_MixAccumCamera");
        owned.Add(cameraObject);
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = OrthoSize;
        camera.aspect = 1f;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 20f;
        camera.transform.position = new Vector3(0f, 0f, -5f);
        camera.enabled = false;
        CommandBuffer cmd = new CommandBuffer { name = "MixAccum" };
        try
        {
            Matrix4x4 gpuProj = GL.GetGPUProjectionMatrix(camera.projectionMatrix, true);
            cmd.SetRenderTarget(rt);
            cmd.ClearRenderTarget(false, true, Color.clear);
            cmd.SetViewProjectionMatrices(camera.worldToCameraMatrix, gpuProj);
            cmd.SetGlobalVector("_ScreenParams", new Vector4(RtSize, RtSize, 1f + 1f / RtSize, 1f + 1f / RtSize));
            cmd.SetGlobalVector("_MixTargetSize", new Vector4(RtSize, RtSize, 1f / RtSize, 1f / RtSize));
            cmd.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 6, positions.Length);
            Graphics.ExecuteCommandBuffer(cmd);
            return Read(rt);
        }
        finally
        {
            cmd.Release();
        }
    }

    private RenderTexture NewTarget(int width, int height = 0)
    {
        if (height <= 0)
        {
            height = width;
        }

        RenderTexture rt = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf)
        {
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Point,
        };
        rt.Create();
        owned.Add(rt);
        return rt;
    }

    private static Color[] Read(RenderTexture rt)
    {
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        Texture2D readback = new Texture2D(rt.width, rt.height, TextureFormat.RGBAHalf, false);
        readback.ReadPixels(new Rect(0f, 0f, rt.width, rt.height), 0, 0);
        readback.Apply(false, false);
        Color[] pixels = readback.GetPixels();
        Object.DestroyImmediate(readback);
        RenderTexture.active = previous;
        return pixels;
    }

    private static int PixelNearRadius(float size, float radius)
    {
        int best = 0;
        float bestError = float.MaxValue;
        float target = radius * 0.5f * size;
        for (int y = 0; y < RtSize; y++)
        {
            for (int x = 0; x < RtSize; x++)
            {
                float wx = ((x + 0.5f) / RtSize) * 2f * OrthoSize - OrthoSize;
                float wy = ((y + 0.5f) / RtSize) * 2f * OrthoSize - OrthoSize;
                float error = Mathf.Abs(new Vector2(wx, wy).magnitude - target);
                if (error < bestError)
                {
                    bestError = error;
                    best = y * RtSize + x;
                }
            }
        }

        return best;
    }
}
