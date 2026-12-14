using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

[TestFixture]
public class ParticleBlendTests
{
    private const int RtSize = 64;
    private const float OrthoSize = 1f;

    // Quad of 0.3 px on a 64x64 target with orthographic size 1 (world height 2).
    public const float SubPixelWorldSize = 0.3f * (2f * OrthoSize / RtSize);

    private ParticleSet particles;
    private FieldSet fields;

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
        particles?.Dispose();
        particles = null;
        fields?.Dispose();
        fields = null;
    }

    [Test]
    public void EffectAsset_BlendDefaults_MatchCurrentRender()
    {
        EffectAsset asset = ScriptableObject.CreateInstance<EffectAsset>();
        try
        {
            Assert.AreEqual(ParticleBlendMode.Alpha, asset.ParticleBlendMode);
            Assert.AreEqual(0f, asset.ParticleSoftness);
            Assert.AreEqual(0f, asset.ParticleMinPixelSize);
        }
        finally
        {
            Object.DestroyImmediate(asset);
        }
    }

    [Test]
    public void Initialize_DefaultBlend_SetsSrcAlphaAndHardQuad()
    {
        Assume.That(Shader.Find("M3D/ParticleBillboard") != null);
        PrimitiveParticleBinder binder = new PrimitiveParticleBinder(0.05f, Color.white, null, 1f);
        SimContext context = new SimContext(particles, fields, System.Array.Empty<ComputeShader>(), null);
        binder.Initialize(context);
        try
        {
            Material material = MaterialOf(binder);
            Assert.AreEqual((int)BlendMode.SrcAlpha, material.GetInt("_SrcBlend"));
            Assert.AreEqual((int)BlendMode.OneMinusSrcAlpha, material.GetInt("_DstBlend"));
            Assert.AreEqual(0f, material.GetFloat("_Softness"));
            Assert.AreEqual(0f, material.GetFloat("_MinPixelSize"));
        }
        finally
        {
            binder.Dispose();
        }
    }

    [Test]
    public void Initialize_Additive_SetsDestinationToOne()
    {
        Assume.That(Shader.Find("M3D/ParticleBillboard") != null);
        PrimitiveParticleBinder binder = new PrimitiveParticleBinder(
            0.05f,
            Color.white,
            null,
            1f,
            null,
            ParticleColorSource.Value,
            new Vector3(0f, 0f, 1f),
            ParticleBlendMode.Additive,
            0.25f,
            2f);
        SimContext context = new SimContext(particles, fields, System.Array.Empty<ComputeShader>(), null);
        binder.Initialize(context);
        try
        {
            Material material = MaterialOf(binder);
            Assert.AreEqual((int)BlendMode.SrcAlpha, material.GetInt("_SrcBlend"));
            Assert.AreEqual((int)BlendMode.One, material.GetInt("_DstBlend"));
            Assert.AreEqual(0.25f, material.GetFloat("_Softness"), 1e-6f);
            Assert.AreEqual(2f, material.GetFloat("_MinPixelSize"), 1e-6f);
        }
        finally
        {
            binder.Dispose();
        }
    }

    [Test]
    public void SetBlend_AfterInitialize_UpdatesMaterial()
    {
        Assume.That(Shader.Find("M3D/ParticleBillboard") != null);
        PrimitiveParticleBinder binder = new PrimitiveParticleBinder(0.05f, Color.white, null, 1f);
        SimContext context = new SimContext(particles, fields, System.Array.Empty<ComputeShader>(), null);
        binder.Initialize(context);
        try
        {
            binder.SetBlendMode(ParticleBlendMode.Additive);
            binder.SetSoftness(1f);
            binder.SetMinPixelSize(3f);
            Material material = MaterialOf(binder);
            Assert.AreEqual((int)BlendMode.One, material.GetInt("_DstBlend"));
            Assert.AreEqual(1f, material.GetFloat("_Softness"));
            Assert.AreEqual(3f, material.GetFloat("_MinPixelSize"));
        }
        finally
        {
            binder.Dispose();
        }
    }

    [Test]
    public void BillboardShader_CompilesWithOnePassAndBlendProperties()
    {
        Shader shader = Shader.Find("M3D/ParticleBillboard");
        Assert.IsNotNull(shader);
        Assert.IsTrue(shader.isSupported);
        Assert.AreEqual(1, shader.passCount);
        Assert.GreaterOrEqual(shader.FindPropertyIndex("_SrcBlend"), 0);
        Assert.GreaterOrEqual(shader.FindPropertyIndex("_DstBlend"), 0);
        Assert.GreaterOrEqual(shader.FindPropertyIndex("_Softness"), 0);
        Assert.GreaterOrEqual(shader.FindPropertyIndex("_MinPixelSize"), 0);
    }

    [Test]
    public void SoftnessZero_CenterAndInnerEdge_ShareAlpha()
    {
        Assume.That(SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null);
        Color[] pixels = DrawQuad(1f, 0f, 0f, Color.white);
        int cx = RtSize / 2;
        int cy = RtSize / 2;
        float center = pixels[cy * RtSize + cx].a;
        int edge = PixelNearRadius(1f, 0.7f);
        float edgeAlpha = pixels[edge].a;
        Assert.Greater(center, 0.5f);
        Assert.AreEqual(center, edgeAlpha, 0.02f);
    }

    [Test]
    public void SoftnessOne_CenterEdgeAndOutside_MatchKernel()
    {
        Assume.That(SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null);
        const float size = 1f;
        Color[] pixels = DrawQuad(size, 1f, 0f, Color.white);
        float center = pixels[(RtSize / 2) * RtSize + (RtSize / 2)].a;
        int edge = PixelNearRadius(size, 0.9f);
        float edgeAlpha = pixels[edge].a;
        int outside = PixelNearRadius(size, 1.4f);
        Assert.AreEqual(1f, center, 0.02f);
        Assert.AreEqual(0.036f, edgeAlpha, 0.02f);
        Assert.AreEqual(0f, pixels[outside].a, 1e-4f);
    }

    [Test]
    public void MinPixelSize_SubPixelQuad_CoversAtLeastOnePixel()
    {
        Assume.That(SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null);
        Color[] pixels = DrawQuad(SubPixelWorldSize, 0f, 2f, Color.white);
        float maxAlpha = 0f;
        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i].a > maxAlpha)
            {
                maxAlpha = pixels[i].a;
            }
        }

        Assert.Greater(maxAlpha, 0f);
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
                Vector2 world = PixelCenter(x, y);
                float error = Mathf.Abs(world.magnitude - target);
                if (error < bestError)
                {
                    bestError = error;
                    best = y * RtSize + x;
                }
            }
        }

        return best;
    }

    private static Vector2 PixelCenter(int x, int y)
    {
        float worldHeight = 2f * OrthoSize;
        float wx = ((x + 0.5f) / RtSize) * worldHeight - OrthoSize;
        float wy = ((y + 0.5f) / RtSize) * worldHeight - OrthoSize;
        return new Vector2(wx, wy);
    }

    private static Color[] DrawQuad(float size, float softness, float minPixel, Color color)
    {
        Shader shader = Shader.Find("M3D/ParticleBillboard");
        Assert.IsNotNull(shader);
        Material material = new Material(shader);
        RenderTexture rt = new RenderTexture(RtSize, RtSize, 0, RenderTextureFormat.ARGBHalf)
        {
            name = "M3D_ParticleBlendTest",
            filterMode = FilterMode.Point,
            hideFlags = HideFlags.HideAndDontSave,
        };
        rt.Create();
        GameObject cameraObject = new GameObject("M3D_ParticleBlendCamera");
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
        camera.enabled = false;
        camera.targetTexture = rt;

        GraphicsBuffer positions = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, sizeof(float) * 3);
        GraphicsBuffer values = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, sizeof(float));
        GraphicsBuffer velocities = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, sizeof(float) * 3);
        GraphicsBuffer teams = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, sizeof(uint));
        Texture2D lut = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        CommandBuffer cmd = new CommandBuffer { name = "ParticleBlend" };
        Texture2D readback = new Texture2D(RtSize, RtSize, TextureFormat.RGBAHalf, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
        };
        try
        {
            positions.SetData(new[] { Vector3.zero });
            values.SetData(new[] { 0f });
            velocities.SetData(new[] { Vector3.zero });
            teams.SetData(new[] { 0u });
            lut.SetPixel(0, 0, Color.white);
            lut.Apply(false, true);

            material.SetBuffer("_Positions", positions);
            material.SetBuffer("_Values", values);
            material.SetBuffer("_Velocities", velocities);
            material.SetBuffer("_TeamIds", teams);
            material.SetTexture("_LutTex", lut);
            material.SetFloat("_Size", size);
            material.SetColor("_Color", color);
            material.SetFloat("_Scale", 1f);
            material.SetFloat("_UseLut", 0f);
            material.SetFloat("_UseTeams", 0f);
            material.SetFloat("_TeamCount", 1f);
            material.SetFloat("_UseDirection", 0f);
            material.SetVector("_DirAxis", new Vector4(0f, 0f, 1f, 0f));
            material.SetFloat("_Softness", softness);
            material.SetFloat("_MinPixelSize", minPixel);
            material.SetInt("_SrcBlend", (int)BlendMode.One);
            material.SetInt("_DstBlend", (int)BlendMode.Zero);

            Matrix4x4 gpuProj = GL.GetGPUProjectionMatrix(camera.projectionMatrix, true);
            cmd.SetRenderTarget(rt);
            cmd.ClearRenderTarget(false, true, Color.clear);
            cmd.SetViewProjectionMatrices(camera.worldToCameraMatrix, gpuProj);
            cmd.SetGlobalVector(
                "_ScreenParams",
                new Vector4(RtSize, RtSize, 1f + 1f / RtSize, 1f + 1f / RtSize));
            cmd.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 6, 1);
            Graphics.ExecuteCommandBuffer(cmd);

            RenderTexture.active = rt;
            readback.ReadPixels(new Rect(0f, 0f, RtSize, RtSize), 0, 0);
            readback.Apply(false, false);
            return readback.GetPixels();
        }
        finally
        {
            RenderTexture.active = null;
            cmd.Release();
            positions.Release();
            values.Release();
            velocities.Release();
            teams.Release();
            Object.DestroyImmediate(lut);
            Object.DestroyImmediate(readback);
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(cameraObject);
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }

    private static Material MaterialOf(PrimitiveParticleBinder binder)
    {
        FieldInfo field = typeof(PrimitiveParticleBinder).GetField(
            "material", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field);
        return (Material)field.GetValue(binder);
    }
}
