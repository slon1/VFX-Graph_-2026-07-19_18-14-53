using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

[TestFixture]
public class InkTideG1bPassTests
{
    private const int Width = 256;
    private const int Height = 128;
    private const float SizeX = 128f;
    private const float SizeZ = 64f;
    private const float Radius = 3f;
    private const float TargetSpeed = 6f;
    private const float Response = 4f;
    private const float VelocityTol = 3e-3f;
    private const float DyeTol = 3e-3f;

    [Test]
    public void Velocity_ZeroCurrent_KeepsVelocity()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        Vector2[] velocity = FillVelocity(new Vector2(1.5f, -0.7f));
        Vector2[] current = FillVelocity(Vector2.zero);
        Vector2[] got = RunVelocity(current, velocity, 1f / 60f, 1);
        AssertMaxDelta(velocity, got, VelocityTol, "zero current");
    }

    [Test]
    public void Velocity_NearZeroCurrent_KeepsVelocity()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        Vector2[] velocity = FillVelocity(new Vector2(-2f, 0.4f));
        Vector2[] current = FillVelocity(new Vector2(5e-5f, 0f));
        Vector2[] got = RunVelocity(current, velocity, 1f / 60f, 1);
        AssertMaxDelta(velocity, got, VelocityTol, "near-zero current");
    }

    [Test]
    public void Velocity_ConstantCurrent_MatchesFormula()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        Vector2 u0 = new Vector2(0.5f, -1.25f);
        Vector2 c = new Vector2(0.6f, 0.8f);
        float dt = 1f / 60f;
        Vector2[] got = RunVelocity(FillVelocity(c), FillVelocity(u0), dt, 1);
        Vector2 expect = CpuStep(u0, c, dt);
        float max = 0f;
        for (int i = 0; i < got.Length; i++)
        {
            max = Mathf.Max(max, (got[i] - expect).magnitude);
        }

        Assert.LessOrEqual(max, VelocityTol, "formula max=" + max);
        Debug.Log("INK_G1B_VEL formulaMax=" + max.ToString("0.######"));
    }

    [Test]
    public void Velocity_OppositeCurrent_TurnsDirection()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        Vector2[] velocity = FillVelocity(new Vector2(TargetSpeed, 0f));
        Vector2[] current = FillVelocity(new Vector2(-1f, 0f));
        Vector2[] got = RunVelocity(current, velocity, 1f / 30f, 30);
        float minDot = 1f;
        for (int i = 0; i < got.Length; i++)
        {
            minDot = Mathf.Min(minDot, Vector2.Dot(got[i].normalized, Vector2.left));
        }

        Assert.Greater(minDot, 0.9f, "opposite current minDot=" + minDot);
    }

    [Test]
    public void Velocity_ThirtyAndSixtyHz_Match()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        Vector2 u0 = new Vector2(1f, 0.2f);
        Vector2 c = new Vector2(0.3f, -0.4f);
        Vector2[] at60 = RunVelocity(FillVelocity(c), FillVelocity(u0), 1f / 60f, 60);
        Vector2[] at30 = RunVelocity(FillVelocity(c), FillVelocity(u0), 1f / 30f, 30);
        Vector2 cpu60 = CpuIntegrate(u0, c, 1f / 60f, 60, quantize: false);
        Vector2 cpu30 = CpuIntegrate(u0, c, 1f / 30f, 30, quantize: false);
        float gpuDelta = 0f;
        float err60 = 0f;
        float err30 = 0f;
        for (int i = 0; i < at60.Length; i++)
        {
            gpuDelta = Mathf.Max(gpuDelta, (at60[i] - at30[i]).magnitude);
            err60 = Mathf.Max(err60, (at60[i] - cpu60).magnitude);
            err30 = Mathf.Max(err30, (at30[i] - cpu30).magnitude);
        }

        Assert.LessOrEqual((cpu60 - cpu30).magnitude, 1e-5f, "CPU 30 vs 60");
        Assert.LessOrEqual(gpuDelta, 2e-2f, "30 vs 60 GPU max=" + gpuDelta);
        Debug.Log(
            "INK_G1B_VEL cadenceGpu=" + gpuDelta.ToString("0.######") +
            " err60=" + err60.ToString("0.######") +
            " err30=" + err30.ToString("0.######"));
    }

    [Test]
    public void Velocity_LeavesCurrentUnchanged()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        Vector2[] current = FillVelocity(new Vector2(0.2f, 0.9f));
        using (FieldTestHarness harness = CreateVelocityHarness())
        {
            harness.SeedVelocity("current", current);
            harness.SeedVelocity("velocity", FillVelocity(Vector2.zero));
            CurrentToVelocityPass pass = new CurrentToVelocityPass();
            pass.Initialize(harness.Context);
            harness.RunPass(pass, 1f / 60f);
            AssertMaxDelta(current, harness.ReadVelocity("current"), VelocityTol, "current unchanged");
        }
    }

    [Test]
    public void Velocity_MismatchedGeometry_Throws()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        FieldDescriptor current = FieldTestHarness.Descriptor(
            "current", FieldSemantic.Velocity, GraphicsFormat.R16G16_SFloat,
            new Vector2Int(Width, Height), new Vector2(SizeX, SizeZ), Color.clear);
        FieldDescriptor velocity = FieldTestHarness.Descriptor(
            "velocity", FieldSemantic.Velocity, GraphicsFormat.R16G16_SFloat,
            new Vector2Int(128, 64), new Vector2(SizeX, SizeZ), Color.clear);
        using (FieldTestHarness harness = new FieldTestHarness(
                   new[] { current, velocity },
                   "Assets/Shaders/GPU/Passes/FieldPasses.compute"))
        {
            CurrentToVelocityPass pass = new CurrentToVelocityPass();
            Assert.Throws<InvalidOperationException>(() => pass.Initialize(harness.Context));
        }
    }

    [Test]
    public void Dye_CleanStart_IsZero()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        using (FieldTestHarness harness = CreateDyeHarness())
        {
            float[] dye = harness.ReadScalar("dye");
            for (int i = 0; i < dye.Length; i++)
            {
                Assert.AreEqual(0f, dye[i]);
            }
        }
    }

    [Test]
    public void Dye_EmptyPortion_SkipsDispatchAndSwap()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        float[] seed = FillScalar(0.35f);
        using (FieldTestHarness harness = CreateDyeHarness())
        {
            harness.SeedScalar("dye", seed);
            StrokeInjectDyePass pass = new StrokeInjectDyePass();
            BindStrokes(harness, Array.Empty<StrokeSegment>());
            pass.Initialize(harness.Context);
            harness.RunPass(pass, 1f / 60f);
            Assert.IsFalse(pass.LastExecuteDispatched);
            AssertMaxAbs(seed, harness.ReadScalar("dye"), DyeTol, "empty portion");
        }
    }

    [Test]
    public void Dye_StraightLine_SplitMatchesWhole()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        float[] one = InjectDye(new[] { Segment(-10f, 0.25f, 10f, 0.25f, 1f, Radius) });
        float[] four = InjectDye(Split(-10f, 0.25f, 10f, 0.25f, 4, 1f, Radius));
        float[] sixteen = InjectDye(Split(-10f, 0.25f, 10f, 0.25f, 16, 1f, Radius));
        float maxFour = MaxAbs(one, four);
        float maxSixteen = MaxAbs(one, sixteen);
        Assert.LessOrEqual(maxFour, DyeTol, "1 vs 4 max=" + maxFour);
        Assert.LessOrEqual(maxSixteen, DyeTol, "1 vs 16 max=" + maxSixteen);
        Debug.Log("INK_G1B_DYE split4=" + maxFour.ToString("0.######") + " split16=" + maxSixteen.ToString("0.######"));
    }

    [Test]
    public void Dye_InsideOutsideAndRange()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        float[] seed = FillScalar(0.2f);
        StrokeSegment stroke = Segment(-8f, 0.25f, 8f, 0.25f, 1f, Radius);
        float[] dye = InjectDye(new[] { stroke }, seed);
        float minInside = 1f;
        float maxAll = 0f;
        float minAll = 1f;
        int outsideChanged = 0;
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                Vector2 p = Texel(x, y);
                float value = dye[y * Width + x];
                maxAll = Mathf.Max(maxAll, value);
                minAll = Mathf.Min(minAll, value);
                float dist = DistToSegment(p, new Vector2(-8f, 0.25f), new Vector2(8f, 0.25f));
                if (dist < 0.2f && p.x > -7f && p.x < 7f)
                {
                    minInside = Mathf.Min(minInside, value);
                }

                if (dist >= Radius && Mathf.Abs(value - 0.2f) > DyeTol)
                {
                    outsideChanged++;
                }
            }
        }

        Assert.Greater(minInside, 0.9f, "axis density");
        Assert.AreEqual(0, outsideChanged);
        Assert.GreaterOrEqual(minAll, -1e-4f);
        Assert.LessOrEqual(maxAll, 1.001f);
    }

    [Test]
    public void Dye_DegenerateAndNonPositiveRadius_LeaveField()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        float[] seed = FillScalar(0.41f);
        float[] degenerate = InjectDye(new[] { Segment(0f, 0.25f, 0f, 0.25f, 1f, Radius) }, seed);
        float[] zeroRadius = InjectDye(new[] { Segment(-6f, 0.25f, 6f, 0.25f, 1f, 0f) }, seed);
        float[] negativeRadius = InjectDye(new[] { Segment(-6f, 0.25f, 6f, 0.25f, 1f, -2f) }, seed);
        AssertMaxAbs(seed, degenerate, DyeTol, "degenerate");
        AssertMaxAbs(seed, zeroRadius, DyeTol, "R=0");
        AssertMaxAbs(seed, negativeRadius, DyeTol, "R<0");
    }

    [Test]
    public void Dye_WeightZero_AddsNothing_WeightAboveOne_Clamps()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        float[] seed = FillScalar(0.15f);
        float[] zero = InjectDye(new[] { Segment(-8f, 0.25f, 8f, 0.25f, 0f, Radius) }, seed);
        float[] unit = InjectDye(new[] { Segment(-8f, 0.25f, 8f, 0.25f, 1f, Radius) }, seed);
        float[] over = InjectDye(new[] { Segment(-8f, 0.25f, 8f, 0.25f, 1.7f, Radius) }, seed);
        AssertMaxAbs(seed, zero, DyeTol, "weight 0");
        float max = MaxAbs(unit, over);
        Assert.LessOrEqual(max, DyeTol, "weight clamp max=" + max);
        float peak = 0f;
        for (int i = 0; i < over.Length; i++)
        {
            peak = Mathf.Max(peak, over[i]);
        }

        Assert.LessOrEqual(peak, 1.001f);
        Assert.Greater(peak, 0.9f);
    }

    [Test]
    public void Dye_AdvectScalar_ZeroVelocity_Decays()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        float[] seed = FillScalar(0.8f);
        using (FieldTestHarness harness = CreateDyeHarness())
        {
            harness.SeedScalar("dye", seed);
            harness.SeedVelocity("velocity", FillVelocity(Vector2.zero));
            AdvectScalarPass pass = new AdvectScalarPass
            {
                ScalarField = "dye",
                VelocityField = "velocity",
                DissipationRate = 0.5f,
            };
            pass.Initialize(harness.Context);
            harness.RunPass(pass, 2f);
            float[] got = harness.ReadScalar("dye");
            float expect = 0.8f * Mathf.Exp(-1f);
            float max = 0f;
            for (int i = 0; i < got.Length; i++)
            {
                max = Mathf.Max(max, Mathf.Abs(got[i] - expect));
            }

            Assert.LessOrEqual(max, 5e-3f, "dye decay max=" + max);
            Debug.Log("INK_G1B_DYE decayMax=" + max.ToString("0.######"));
        }
    }

    private static Vector2[] RunVelocity(Vector2[] current, Vector2[] velocity, float dt, int steps)
    {
        using (FieldTestHarness harness = CreateVelocityHarness())
        {
            harness.SeedVelocity("current", current);
            harness.SeedVelocity("velocity", velocity);
            CurrentToVelocityPass pass = new CurrentToVelocityPass
            {
                TargetSpeed = TargetSpeed,
                Response = Response,
            };
            pass.Initialize(harness.Context);
            for (int i = 0; i < steps; i++)
            {
                harness.RunPass(pass, dt);
            }

            return harness.ReadVelocity("velocity");
        }
    }

    private static float[] InjectDye(StrokeSegment[] segments, float[] seed = null)
    {
        using (FieldTestHarness harness = CreateDyeHarness())
        {
            if (seed != null)
            {
                harness.SeedScalar("dye", seed);
            }

            StrokeInjectDyePass pass = new StrokeInjectDyePass();
            BindStrokes(harness, segments);
            pass.Initialize(harness.Context);
            harness.RunPass(pass, 1f / 60f);
            return harness.ReadScalar("dye");
        }
    }

    private static FieldTestHarness CreateVelocityHarness()
    {
        return new FieldTestHarness(
            new[]
            {
                FieldTestHarness.Descriptor(
                    "current", FieldSemantic.Velocity, GraphicsFormat.R16G16_SFloat,
                    new Vector2Int(Width, Height), new Vector2(SizeX, SizeZ), Color.clear),
                FieldTestHarness.Descriptor(
                    "velocity", FieldSemantic.Velocity, GraphicsFormat.R16G16_SFloat,
                    new Vector2Int(Width, Height), new Vector2(SizeX, SizeZ), Color.clear),
            },
            "Assets/Shaders/GPU/Passes/FieldPasses.compute");
    }

    private static FieldTestHarness CreateDyeHarness()
    {
        return new FieldTestHarness(
            new[]
            {
                FieldTestHarness.Descriptor(
                    "dye", FieldSemantic.Scalar, GraphicsFormat.R16_SFloat,
                    new Vector2Int(Width, Height), new Vector2(SizeX, SizeZ), Color.clear),
                FieldTestHarness.Descriptor(
                    "velocity", FieldSemantic.Velocity, GraphicsFormat.R16G16_SFloat,
                    new Vector2Int(Width, Height), new Vector2(SizeX, SizeZ), Color.clear),
            },
            "Assets/Shaders/GPU/Passes/StrokeFieldPasses.compute",
            "Assets/Shaders/GPU/Passes/FieldPasses.compute");
    }

    private static void BindStrokes(FieldTestHarness harness, StrokeSegment[] segments)
    {
        StrokeSegment[] payload = segments.Length == 0 ? new StrokeSegment[1] : segments;
        GraphicsBuffer buffer = new GraphicsBuffer(
            GraphicsBuffer.Target.Structured, payload.Length, StrokeSegment.Stride);
        buffer.SetData(payload);
        harness.Context.StrokeBuffer = buffer;
        harness.Context.StrokeCount = segments.Length;
    }

    private static Vector2 CpuStep(Vector2 u, Vector2 c, float dt)
    {
        float len = c.magnitude;
        if (len <= 1e-4f)
        {
            return u;
        }

        float s = Mathf.Clamp01(len);
        float alpha = 1f - Mathf.Exp(-Response * s * dt);
        Vector2 target = TargetSpeed * (c / len);
        return Vector2.Lerp(u, target, alpha);
    }

    private static Vector2 CpuIntegrate(Vector2 u, Vector2 c, float dt, int steps, bool quantize)
    {
        if (quantize)
        {
            u = QuantizeRg16(u);
            c = QuantizeRg16(c);
        }

        for (int i = 0; i < steps; i++)
        {
            u = CpuStep(u, c, dt);
            if (quantize)
            {
                u = QuantizeRg16(u);
            }
        }

        return u;
    }

    private static Vector2 QuantizeRg16(Vector2 value)
    {
        return new Vector2(
            Mathf.HalfToFloat(Mathf.FloatToHalf(value.x)),
            Mathf.HalfToFloat(Mathf.FloatToHalf(value.y)));
    }

    private static Vector2[] FillVelocity(Vector2 value)
    {
        Vector2[] data = new Vector2[Width * Height];
        for (int i = 0; i < data.Length; i++)
        {
            data[i] = value;
        }

        return data;
    }

    private static float[] FillScalar(float value)
    {
        float[] data = new float[Width * Height];
        for (int i = 0; i < data.Length; i++)
        {
            data[i] = value;
        }

        return data;
    }

    private static StrokeSegment[] Split(float ax, float az, float bx, float bz, int parts, float weight, float radius)
    {
        StrokeSegment[] segments = new StrokeSegment[parts];
        for (int i = 0; i < parts; i++)
        {
            float x0 = ax + (bx - ax) * i / parts;
            float z0 = az + (bz - az) * i / parts;
            float x1 = ax + (bx - ax) * (i + 1) / parts;
            float z1 = az + (bz - az) * (i + 1) / parts;
            segments[i] = Segment(x0, z0, x1, z1, weight, radius);
        }

        return segments;
    }

    private static StrokeSegment Segment(float ax, float az, float bx, float bz, float weight, float radius)
    {
        return new StrokeSegment
        {
            A = new Vector3(ax, 0f, az),
            B = new Vector3(bx, 0f, bz),
            Radius = radius,
            Weight = weight,
        };
    }

    private static Vector2 Texel(int x, int y)
    {
        float u = (x + 0.5f) / Width;
        float v = (y + 0.5f) / Height;
        return new Vector2((u - 0.5f) * SizeX, (v - 0.5f) * SizeZ);
    }

    private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float L2 = ab.sqrMagnitude;
        float t = L2 > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / L2) : 0f;
        return Vector2.Distance(p, a + ab * t);
    }

    private static void AssertMaxDelta(Vector2[] a, Vector2[] b, float tol, string label)
    {
        float max = 0f;
        for (int i = 0; i < a.Length; i++)
        {
            max = Mathf.Max(max, (a[i] - b[i]).magnitude);
        }

        Assert.LessOrEqual(max, tol, label + " max=" + max);
    }

    private static void AssertMaxAbs(float[] a, float[] b, float tol, string label)
    {
        Assert.LessOrEqual(MaxAbs(a, b), tol, label + " max=" + MaxAbs(a, b));
    }

    private static float MaxAbs(float[] a, float[] b)
    {
        float max = 0f;
        for (int i = 0; i < a.Length; i++)
        {
            max = Mathf.Max(max, Mathf.Abs(a[i] - b[i]));
        }

        return max;
    }
}
