using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

[TestFixture]
public class ParticleStrokeProbeTests
{
    private const float Tolerance = 2e-3f;

    [Test]
    public void BlendOpMax_TakesPerChannelMaximum()
    {
        Assume.That(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null);
        GraphicsFormatUsage usage = GraphicsFormatUsage.Blend | GraphicsFormatUsage.Render;
        Assert.IsTrue(SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat, usage));

        Shader shader = Shader.Find("M3D/TrailMaxProbe");
        Assert.IsNotNull(shader, "TrailMaxProbe shader did not load");
        var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        var target = new RenderTexture(4, 4, 0, GraphicsFormat.R16G16B16A16_SFloat)
        {
            hideFlags = HideFlags.HideAndDontSave,
        };
        target.Create();
        var command = new CommandBuffer { name = "TrailMaxProbe" };
        try
        {
            Color seed = new Color(0.2f, 0.8f, 0.1f, 0.4f);
            Color over = new Color(0.5f, 0.3f, 0.9f, 0.2f);
            material.SetColor("_ProbeColor", over);
            command.SetRenderTarget(target);
            command.ClearRenderTarget(false, true, seed);
            command.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1);
            Graphics.ExecuteCommandBuffer(command);

            Color actual = ReadCenter(target);
            Color expected = new Color(
                Mathf.Max(seed.r, over.r),
                Mathf.Max(seed.g, over.g),
                Mathf.Max(seed.b, over.b),
                Mathf.Max(seed.a, over.a));
            Debug.Log("M3D_R3 max " + actual.r.ToString("G9") + " " + actual.g.ToString("G9")
                + " " + actual.b.ToString("G9") + " " + actual.a.ToString("G9"));
            Assert.LessOrEqual(Mathf.Abs(actual.r - expected.r), Tolerance, "r");
            Assert.LessOrEqual(Mathf.Abs(actual.g - expected.g), Tolerance, "g");
            Assert.LessOrEqual(Mathf.Abs(actual.b - expected.b), Tolerance, "b");
            Assert.LessOrEqual(Mathf.Abs(actual.a - expected.a), Tolerance, "a");
        }
        finally
        {
            command.Release();
            target.Release();
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(material);
        }
    }

    [Test]
    public void Binder_ExposesVelocityBuffer()
    {
        var particles = new ParticleSet();
        var fields = new FieldSet();
        PrimitiveParticleBinder binder = null;
        try
        {
            particles.EnsureCapacity(1);
            particles.RegisterAttribute(BuiltinAttributes.Position);
            GraphicsBuffer velocity = particles.RegisterAttribute(BuiltinAttributes.Velocity);
            var written = new Vector3[] { new Vector3(1.5f, 0f, -0.25f) };
            velocity.SetData(written);
            binder = new PrimitiveParticleBinder(
                0.2f,
                Color.white,
                null,
                1f,
                null,
                ParticleColorSource.Direction,
                Vector3.forward,
                ParticleBlendMode.Mix);
            var context = new SimContext(particles, fields, System.Array.Empty<ComputeShader>(), null);
            binder.Initialize(context);
            binder.Execute(context);

            FieldInfo field = typeof(PrimitiveParticleBinder).GetField(
                "velocitiesBuffer", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            var bound = (GraphicsBuffer)field.GetValue(binder);
            Assert.AreSame(velocity, bound);

            FieldInfo propsField = typeof(PrimitiveParticleBinder).GetField(
                "props", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(propsField);
            var props = (MaterialPropertyBlock)propsField.GetValue(binder);
            Assert.IsTrue(binder.TryCopyDraw(out ParticleMixRegistry.DrawCall draw));
            Assert.AreSame(props, draw.Props);
            Assert.AreSame(velocity, bound);
        }
        finally
        {
            binder?.Dispose();
            particles.Dispose();
            fields.Dispose();
        }
    }

    private static Color ReadCenter(RenderTexture texture)
    {
        AsyncGPUReadbackRequest request = AsyncGPUReadback.Request(texture);
        request.WaitForCompletion();
        Assert.IsFalse(request.hasError, "max probe readback failed");
        Unity.Collections.NativeArray<ushort> raw = request.GetData<ushort>();
        int pixel = (texture.height / 2) * texture.width + (texture.width / 2);
        int texel = pixel * 4;
        return new Color(
            Mathf.HalfToFloat(raw[texel]),
            Mathf.HalfToFloat(raw[texel + 1]),
            Mathf.HalfToFloat(raw[texel + 2]),
            Mathf.HalfToFloat(raw[texel + 3]));
    }
}
