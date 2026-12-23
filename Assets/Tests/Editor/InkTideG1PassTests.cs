using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

[TestFixture]
public class InkTideG1PassTests
{
    private const int Width = 256;
    private const int Height = 128;
    private const float SizeX = 128f;
    private const float SizeZ = 64f;
    private const float Radius = 3f;
    private const float Gain = 3f;
    private const float Pull = 0.8f;
    private const float Tol = 3e-3f;

    [Test]
    public void StraightLine_SplitAndCadence_Match()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        Vector2[] one = RunLine(1, oneFrame: true, decay: false);
        Vector2[] four = RunLine(4, oneFrame: true, decay: false);
        Vector2[] sixteen = RunLine(16, oneFrame: true, decay: false);
        Vector2[] sixteenFrames = RunLine(16, oneFrame: false, decay: false);
        AssertMaxDelta(one, four, Tol, "1 vs 4");
        AssertMaxDelta(one, sixteen, Tol, "1 vs 16");
        AssertMaxDelta(one, sixteenFrames, Tol, "1 vs 16 frames");
    }

    [Test]
    public void Field_MatchesCpuFormula()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        AssertFormula(new Vector3(-8f, 0f, -4f), new Vector3(6f, 0f, 5f), 1f);
        AssertFormula(new Vector3(-8f, 0f, -4f), new Vector3(6f, 0f, 5f), 0.5f);
    }

    [Test]
    public void AxisForce_EdgeZero_LengthCap()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        Vector2[] field = Inject(new[] { Segment(-10f, 0f, 10f, 0f, 1f) });
        float maxLen = 0f;
        float minAxis = 1f;
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                Vector2 p = Texel(x, y);
                Vector2 v = field[y * Width + x];
                float len = v.magnitude;
                if (len > maxLen)
                {
                    maxLen = len;
                }

                float dist = DistToSegment(p, new Vector2(-10f, 0f), new Vector2(10f, 0f));
                if (dist >= Radius && len != 0f)
                {
                    Assert.Fail("texel beyond R is not zero: " + p + " len=" + len);
                }

                if (dist < 0.15f && p.x > -9f && p.x < 9f && len < minAxis)
                {
                    minAxis = len;
                }
            }
        }

        Assert.GreaterOrEqual(minAxis, 0.95f);
        Assert.LessOrEqual(maxLen, 1.001f);
    }

    [Test]
    public void Direction_AxisAndHalfRadius()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        const float axisZ = 0.25f;
        Vector2[] field = Inject(new[] { Segment(-10f, axisZ, 10f, axisZ, 1f) });
        float wantTilt = Mathf.Atan(0.5f * Pull) * Mathf.Rad2Deg;
        CheckDirection(field, new Vector2(0f, axisZ), new Vector2(1f, 0f), 1f);
        Vector2 left = SampleNear(field, new Vector2(0f, axisZ + 0.5f * Radius));
        Vector2 right = SampleNear(field, new Vector2(0f, axisZ - 0.5f * Radius));
        float tiltL = Vector2.Angle(left, Vector2.right);
        float tiltR = Vector2.Angle(right, Vector2.right);
        Assert.AreEqual(wantTilt, tiltL, 1f);
        Assert.AreEqual(wantTilt, tiltR, 1f);
        Assert.Less(left.y, 0f);
        Assert.Greater(right.y, 0f);
    }

    [Test]
    public void OppositeStroke_ReplacesAxis()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        const float axisZ = 0.25f;
        Vector2[] field = Inject(new[]
        {
            Segment(-10f, axisZ, 10f, axisZ, 1f),
            Segment(10f, axisZ, -10f, axisZ, 1f),
        });
        Vector2 axis = SampleNear(field, new Vector2(0f, axisZ));
        Assert.GreaterOrEqual(axis.magnitude, 0.9f);
        Assert.LessOrEqual(Vector2.Angle(axis, Vector2.left), 1f);
    }

    [Test]
    public void ZeroSegments_AndZeroLength_LeaveField()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        using (FieldTestHarness harness = CreateHarness())
        {
            Vector2[] seed = SeedRamp();
            harness.SeedVelocity("current", seed);
            StrokeInjectFieldPass pass = new StrokeInjectFieldPass();
            BindStrokes(harness, Array.Empty<StrokeSegment>());
            pass.Initialize(harness.Context);
            harness.RunPass(pass, 1f / 60f);
            Assert.IsFalse(pass.LastExecuteDispatched);
            AssertMaxDelta(seed, harness.ReadVelocity("current"), 1e-4f, "zero count");

            BindStrokes(harness, new[] { Segment(0f, 0f, 0f, 0f, 1f) });
            harness.RunPass(pass, 1f / 60f);
            AssertMaxDelta(seed, harness.ReadVelocity("current"), Tol, "zero length");
        }
    }

    [Test]
    public void Decay_TwoSeconds_MatchesExp()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        using (FieldTestHarness harness = CreateHarness())
        {
            Vector2[] seed = new Vector2[Width * Height];
            for (int i = 0; i < seed.Length; i++)
            {
                seed[i] = new Vector2(0.8f, -0.3f);
            }

            harness.SeedVelocity("current", seed);
            DecayFieldPass decay = new DecayFieldPass { FieldName = "current", DecayRate = 0.5f };
            decay.Initialize(harness.Context);
            harness.RunPass(decay, 2f);

            Vector2[] got = harness.ReadVelocity("current");
            float expect = Mathf.Exp(-1f);
            float max = 0f;
            for (int i = 0; i < got.Length; i++)
            {
                max = Mathf.Max(max, Mathf.Abs(got[i].x - seed[i].x * expect));
                max = Mathf.Max(max, Mathf.Abs(got[i].y - seed[i].y * expect));
            }

            Assert.LessOrEqual(max, 5e-3f);
        }
    }

    private static void AssertFormula(Vector3 a, Vector3 b, float weight)
    {
        StrokeSegment segment = new StrokeSegment { A = a, B = b, Radius = Radius, Weight = weight };
        Vector2[] gpu = Inject(new[] { segment });
        float max = 0f;
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                Vector2 expect = Cpu(Texel(x, y), segment, Vector2.zero);
                Vector2 got = gpu[y * Width + x];
                max = Mathf.Max(max, (got - expect).magnitude);
            }
        }

        Assert.LessOrEqual(max, Tol);
    }

    private static Vector2[] RunLine(int parts, bool oneFrame, bool decay)
    {
        StrokeSegment[] segments = new StrokeSegment[parts];
        for (int i = 0; i < parts; i++)
        {
            float x0 = -10f + 20f * i / parts;
            float x1 = -10f + 20f * (i + 1) / parts;
            segments[i] = Segment(x0, 0f, x1, 0f, 1f);
        }

        if (oneFrame)
        {
            return Inject(segments);
        }

        using (FieldTestHarness harness = CreateHarness())
        {
            StrokeInjectFieldPass pass = new StrokeInjectFieldPass { Gain = Gain, Pull = Pull };
            pass.Initialize(harness.Context);
            for (int i = 0; i < segments.Length; i++)
            {
                BindStrokes(harness, new[] { segments[i] });
                harness.RunPass(pass, 1f / 60f);
            }

            _ = decay;
            return harness.ReadVelocity("current");
        }
    }

    private static Vector2[] Inject(StrokeSegment[] segments)
    {
        using (FieldTestHarness harness = CreateHarness())
        {
            StrokeInjectFieldPass pass = new StrokeInjectFieldPass { Gain = Gain, Pull = Pull };
            BindStrokes(harness, segments);
            pass.Initialize(harness.Context);
            harness.RunPass(pass, 1f / 60f);
            return harness.ReadVelocity("current");
        }
    }

    private static FieldTestHarness CreateHarness()
    {
        FieldDescriptor descriptor = FieldTestHarness.Descriptor(
            "current",
            FieldSemantic.Velocity,
            GraphicsFormat.R16G16_SFloat,
            new Vector2Int(Width, Height),
            new Vector2(SizeX, SizeZ),
            Color.clear);
        return new FieldTestHarness(
            new[] { descriptor },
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

    private static Vector2[] SeedRamp()
    {
        Vector2[] seed = new Vector2[Width * Height];
        for (int i = 0; i < seed.Length; i++)
        {
            seed[i] = new Vector2(0.2f, 0.1f);
        }

        return seed;
    }

    private static StrokeSegment Segment(float ax, float az, float bx, float bz, float weight)
    {
        return new StrokeSegment
        {
            A = new Vector3(ax, 0f, az),
            B = new Vector3(bx, 0f, bz),
            Radius = Radius,
            Weight = weight,
        };
    }

    private static Vector2 Texel(int x, int y)
    {
        float u = (x + 0.5f) / Width;
        float v = (y + 0.5f) / Height;
        return new Vector2((u - 0.5f) * SizeX, (v - 0.5f) * SizeZ);
    }

    private static Vector2 Cpu(Vector2 p, StrokeSegment stroke, Vector2 v)
    {
        Vector2 a = new Vector2(stroke.A.x, stroke.A.z);
        Vector2 b = new Vector2(stroke.B.x, stroke.B.z);
        Vector2 ab = b - a;
        double L = Math.Sqrt(ab.sqrMagnitude);
        if (L < 1e-5)
        {
            return v;
        }

        Vector2 t = ab / (float)L;
        double s = Vector2.Dot(p - a, t);
        Vector2 n = (p - a) - t * (float)s;
        double nLen = Math.Sqrt(n.sqrMagnitude);
        double R = stroke.Radius;
        if (nLen >= R)
        {
            return v;
        }

        double n2 = nLen * nLen;
        double R2 = R * R;
        double H = Math.Sqrt(Math.Max(R2 - n2, 0d));
        double lo = Clamp(-s, -H, H);
        double hi = Clamp(L - s, -H, H);
        double I = (1d - n2 / R2) * (hi - lo) - (hi * hi * hi - lo * lo * lo) / (3d * R2);
        double E = Math.Exp(-Gain * I / R);
        Vector2 dir = t - Pull * n / (float)R;
        float dirLen = dir.magnitude;
        Vector2 target = dirLen > 1e-6f ? dir / dirLen * stroke.Weight : Vector2.zero;
        return v * (float)E + target * (float)(1d - E);
    }

    private static double Clamp(double x, double lo, double hi)
    {
        return Math.Min(hi, Math.Max(lo, x));
    }

    private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float L2 = ab.sqrMagnitude;
        float t = L2 > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / L2) : 0f;
        return Vector2.Distance(p, a + ab * t);
    }

    private static Vector2 SampleNear(Vector2[] field, Vector2 world)
    {
        int best = 0;
        float bestD = float.MaxValue;
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                float d = (Texel(x, y) - world).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = y * Width + x;
                }
            }
        }

        return field[best];
    }

    private static void CheckDirection(Vector2[] field, Vector2 world, Vector2 want, float maxDeg)
    {
        Vector2 got = SampleNear(field, world);
        Assert.LessOrEqual(Vector2.Angle(got, want), maxDeg);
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
}
