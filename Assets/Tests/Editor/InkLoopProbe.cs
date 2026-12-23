using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

[TestFixture]
public class InkLoopProbe
{
    private const string PlayAsset = "Assets/InkTide/Effects/InkTide_G1_Play.asset";

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        if (AssetDatabase.LoadAssetAtPath<EffectAsset>(PlayAsset) == null)
        {
            InkTideG1Tools.CreateG1Scenes();
        }
    }

    [Test]
    [Timeout(600000)]
    public void DefaultLoop_Seed1_CapturesAndStaysFinite()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        Result result = Run(8f, 60, 1, stroke: true, w: 6f, pull: 0.8f, lambda: 0.5f, drift: 0f);
        Assert.IsTrue(result.Finite);
        Assert.GreaterOrEqual(result.Captured, 300);
        Debug.Log(
            "INK_PROBE captured=" + result.Captured +
            " share3=" + result.Share3.ToString("0.###", CultureInfo.InvariantCulture) +
            " share4=" + result.Share4.ToString("0.###", CultureInfo.InvariantCulture));
    }

    [Test]
    [Explicit]
    [Timeout(1800000)]
    public void Matrix_WritesCsvAndMarkdown()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        string commit = ReadCommit();
        string folder = Path.Combine("DOC", "MEASURE", "ink-tide", "loop-" + commit);
        Directory.CreateDirectory(folder);

        var rows = new List<Row>();
        AddGroup(rows, "main60", 8f, 60, true, 6f, 0.8f, 0.5f, 0f);
        AddGroup(rows, "main30", 8f, 30, true, 6f, 0.8f, 0.5f, 0f);
        AddGroup(rows, "control60", 8f, 60, false, 6f, 0.8f, 0.5f, 0f);
        AddGroup(rows, "control30", 8f, 30, false, 6f, 0.8f, 0.5f, 0f);
        AddGroup(rows, "r5", 5f, 60, true, 6f, 0.8f, 0.5f, 0f);
        AddGroup(rows, "r12", 12f, 60, true, 6f, 0.8f, 0.5f, 0f);
        AddGroup(rows, "W3", 8f, 60, true, 3f, 0.8f, 0.5f, 0f);
        AddGroup(rows, "W9", 8f, 60, true, 9f, 0.8f, 0.5f, 0f);
        AddGroup(rows, "Pull0", 8f, 60, true, 6f, 0f, 0.5f, 0f);
        AddGroup(rows, "Pull04", 8f, 60, true, 6f, 0.4f, 0.5f, 0f);
        AddGroup(rows, "L03", 8f, 60, true, 6f, 0.8f, 0.3f, 0f);
        AddGroup(rows, "L08", 8f, 60, true, 6f, 0.8f, 0.8f, 0f);
        AddGroup(rows, "drift2", 8f, 60, true, 6f, 0.8f, 0.5f, 2f);

        WriteCsv(Path.Combine(folder, "loop.csv"), rows);
        WriteMd(Path.Combine(folder, "loop.md"), rows, commit);

        float main60 = Median(rows, "main60", true);
        float main30 = Median(rows, "main30", true);
        Debug.Log(
            "INK_PROBE_MATRIX main60=" + main60.ToString("0.###", CultureInfo.InvariantCulture) +
            " main30=" + main30.ToString("0.###", CultureInfo.InvariantCulture));
        if (main60 < 0.70f || main30 < 0.70f)
        {
            Assert.Fail(
                "Loop criterion is below 70%. Matrix is written to " + folder +
                ". Parameters were not tuned.");
        }
    }

    private static void AddGroup(
        List<Row> rows,
        string name,
        float radius,
        int fps,
        bool stroke,
        float w,
        float pull,
        float lambda,
        float drift)
    {
        var captured = new List<int>();
        var share3 = new List<float>();
        var share4 = new List<float>();
        for (int seed = 1; seed <= 5; seed++)
        {
            Result result = Run(radius, fps, seed, stroke, w, pull, lambda, drift);
            captured.Add(result.Captured);
            share3.Add(result.Share3);
            share4.Add(result.Share4);
        }

        rows.Add(new Row
        {
            Name = name,
            Captured = captured,
            Share3 = share3,
            Share4 = share4,
        });
    }

    private static Result Run(
        float radius,
        int fps,
        int seed,
        bool stroke,
        float w,
        float pull,
        float lambda,
        float drift)
    {
        EffectAsset copy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<EffectAsset>(PlayAsset));
        copy.name = "InkLoopProbe";
        SwarmSource swarm = (SwarmSource)copy.ResolveSource();
        swarm.Seed = seed;
        swarm.Spawns = new List<SwarmSource.Spawn>
        {
            new SwarmSource.Spawn
            {
                TeamIndex = 0,
                Count = 1250,
                Center = new Vector2(-24f, 0f),
                Radius = 8.1f,
                InitialDirection = new Vector2(1f, 0f),
            },
        };
        copy.SetSwarmPoints(new[]
        {
            new SwarmPoint
            {
                PositionXZ = new Vector2(30f, 0f),
                Weight = 0.6f,
                Radius = 10f,
                Edge = 0.25f,
            },
        });
        ((DecayFieldPass)copy.Passes[0]).DecayRate = lambda;
        ((StrokeInjectFieldPass)copy.Passes[1]).Pull = pull;
        ((SampleVelocityFieldPass)copy.Passes[8]).Strength = w;
        ((SampleVelocityFieldPass)copy.Passes[11]).Strength = drift;

        ParticleSet particles = new ParticleSet();
        FieldSet fields = new FieldSet();
        CommandBuffer cmd = new CommandBuffer { name = "InkLoopProbe" };
        GraphicsBuffer teams = null;
        GraphicsBuffer points = null;
        GraphicsBuffer strokes = null;
        try
        {
            swarm.Setup(particles);
            Register(particles, copy);
            Graphics.CopyBuffer(
                particles.Get(BuiltinAttributes.RestPosition),
                particles.Get(BuiltinAttributes.Position));
            fields.Allocate(copy.Fields, cmd);
            Graphics.ExecuteCommandBuffer(cmd);
            cmd.Clear();
            teams = new GraphicsBuffer(GraphicsBuffer.Target.Structured, TeamProfile.MaxTeams, TeamParams.Stride);
            TeamParams.Upload(teams, copy.Teams);
            points = new GraphicsBuffer(
                GraphicsBuffer.Target.Structured, SwarmPointParams.Float4Count, sizeof(float) * 4);
            SwarmPointParams.Upload(points, copy.SwarmPoints);
            strokes = new GraphicsBuffer(
                GraphicsBuffer.Target.Structured, SimulationWorld.MaxStrokesPerFrame, StrokeSegment.Stride);
            SimContext context = new SimContext(particles, fields, LoadLibrary(), null);
            context.Cmd = cmd;
            context.Teams = teams;
            context.SwarmPoints = points;
            context.SwarmPointCount = 1;
            context.StrokeBuffer = strokes;
            IReadOnlyList<SimPass> passes = copy.Passes;
            for (int i = 0; i < passes.Count; i++)
            {
                passes[i].Initialize(context);
            }

            float dt = 1f / fps;
            int last = Mathf.RoundToInt(6f * fps);
            float direction = (seed % 2 == 1) ? 1f : -1f;
            Vector2 loopCenter = new Vector2(-12f, 0f);
            Vector3[] at2 = null;
            Vector3[] at5 = null;
            Vector3[] at6 = null;
            Vector2 previous = LoopPath.Point(loopCenter, radius, direction, 1f, 0f);
            for (int frame = 1; frame <= last; frame++)
            {
                float time = frame * dt;
                int strokeCount = 0;
                StrokeSegment[] upload = new StrokeSegment[SimulationWorld.MaxStrokesPerFrame];
                if (stroke && time > 1f && time - dt < 2f)
                {
                    float local = Mathf.Clamp(time - 1f, 0f, 1f);
                    Vector2 point = LoopPath.Point(loopCenter, radius, direction, 1f, local);
                    if (time - dt >= 1f || frame == 1)
                    {
                        upload[0] = new StrokeSegment
                        {
                            A = new Vector3(previous.x, 0f, previous.y),
                            B = new Vector3(point.x, 0f, point.y),
                            Radius = 3f,
                            Weight = 1f,
                        };
                        strokeCount = 1;
                        previous = point;
                    }
                    else
                    {
                        previous = LoopPath.Point(loopCenter, radius, direction, 1f, 0f);
                    }
                }

                if (strokeCount > 0)
                {
                    strokes.SetData(upload, 0, 0, strokeCount);
                }

                context.StrokeCount = strokeCount;
                cmd.Clear();
                for (int i = 0; i < passes.Count; i++)
                {
                    passes[i].Execute(context, dt);
                    if (passes[i].LastExecuteDispatched)
                    {
                        Swap(fields, passes[i]);
                    }
                }

                Graphics.ExecuteCommandBuffer(cmd);
                if (frame == Mathf.RoundToInt(2f * fps))
                {
                    at2 = Read(particles);
                }
                else if (frame == Mathf.RoundToInt(5f * fps))
                {
                    at5 = Read(particles);
                }
                else if (frame == Mathf.RoundToInt(6f * fps))
                {
                    at6 = Read(particles);
                }
            }

            float captureR = radius + 3f;
            int captured = 0;
            int kept3 = 0;
            int kept4 = 0;
            bool finite = true;
            for (int i = 0; i < at2.Length; i++)
            {
                if (!IsFinite(at2[i]) || !IsFinite(at5[i]) || !IsFinite(at6[i]))
                {
                    finite = false;
                }

                if (Inside(at2[i], loopCenter, captureR))
                {
                    captured++;
                    if (Inside(at5[i], loopCenter, captureR))
                    {
                        kept3++;
                    }

                    if (Inside(at6[i], loopCenter, captureR))
                    {
                        kept4++;
                    }
                }
            }

            return new Result
            {
                Finite = finite,
                Captured = captured,
                Share3 = captured > 0 ? (float)kept3 / captured : 0f,
                Share4 = captured > 0 ? (float)kept4 / captured : 0f,
            };
        }
        finally
        {
            strokes?.Dispose();
            points?.Dispose();
            teams?.Dispose();
            cmd.Release();
            fields.Dispose();
            particles.Dispose();
            Object.DestroyImmediate(copy);
        }
    }

    private static void Swap(FieldSet fields, SimPass pass)
    {
        IReadOnlyList<FieldRequest> writes = pass.FieldWrites;
        for (int i = 0; i < writes.Count; i++)
        {
            if (writes[i].Access == FieldAccess.WritePingPong)
            {
                fields.Swap(writes[i].FieldName);
            }
        }
    }

    private static Vector3[] Read(ParticleSet particles)
    {
        Vector3[] position = new Vector3[particles.Count];
        particles.Get(BuiltinAttributes.Position).GetData(position);
        return position;
    }

    private static bool Inside(Vector3 p, Vector2 center, float radius)
    {
        float dx = p.x - center.x;
        float dz = p.z - center.y;
        return dx * dx + dz * dz <= radius * radius;
    }

    private static bool IsFinite(Vector3 p)
    {
        return !(float.IsNaN(p.x) || float.IsNaN(p.z) || float.IsInfinity(p.x) || float.IsInfinity(p.z));
    }

    private static void Register(ParticleSet particles, EffectAsset asset)
    {
        IReadOnlyList<SimPass> passes = asset.Passes;
        for (int i = 0; i < passes.Count; i++)
        {
            RegisterIds(particles, passes[i].Reads);
            RegisterIds(particles, passes[i].Writes);
        }
    }

    private static void RegisterIds(ParticleSet particles, IReadOnlyList<AttributeId> ids)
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

    private static ComputeShader[] LoadLibrary()
    {
        string[] paths =
        {
            "Assets/Shaders/GPU/Passes/FieldPasses.compute",
            "Assets/Shaders/GPU/Passes/DynamicsPasses.compute",
            "Assets/Shaders/GPU/Passes/SpatialHashPasses.compute",
            "Assets/Shaders/GPU/Passes/BoidsPasses.compute",
            "Assets/Shaders/GPU/Passes/FieldNeighborPasses.compute",
            "Assets/Shaders/GPU/Passes/FieldDensityPressure.compute",
            "Assets/Shaders/GPU/Passes/StrokeFieldPasses.compute",
        };
        ComputeShader[] shaders = new ComputeShader[paths.Length];
        for (int i = 0; i < paths.Length; i++)
        {
            shaders[i] = AssetDatabase.LoadAssetAtPath<ComputeShader>(paths[i]);
            Assert.IsNotNull(shaders[i], paths[i]);
        }

        return shaders;
    }

    private static void WriteCsv(string path, List<Row> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine("name,captured_median,captured_min,captured_max,share3_median,share3_min,share3_max,share4_median,share4_min,share4_max");
        for (int i = 0; i < rows.Count; i++)
        {
            Row row = rows[i];
            sb.Append(row.Name).Append(',')
                .Append(MedianInt(row.Captured)).Append(',')
                .Append(MinInt(row.Captured)).Append(',')
                .Append(MaxInt(row.Captured)).Append(',')
                .Append(F(Median(row.Share3))).Append(',')
                .Append(F(Min(row.Share3))).Append(',')
                .Append(F(Max(row.Share3))).Append(',')
                .Append(F(Median(row.Share4))).Append(',')
                .Append(F(Min(row.Share4))).Append(',')
                .Append(F(Max(row.Share4))).AppendLine();
        }

        File.WriteAllText(path, sb.ToString());
    }

    private static void WriteMd(string path, List<Row> rows, string commit)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Ink loop matrix");
        sb.AppendLine();
        sb.AppendLine("Commit `" + commit + "`.");
        sb.AppendLine();
        sb.AppendLine("| Вариант | Захвачено мед/мин/макс | Доля 3 с мед/мин/макс | Доля 4 с мед/мин/макс |");
        sb.AppendLine("| --- | --- | --- | --- |");
        for (int i = 0; i < rows.Count; i++)
        {
            Row row = rows[i];
            sb.Append("| ").Append(row.Name).Append(" | ")
                .Append(MedianInt(row.Captured)).Append(" / ")
                .Append(MinInt(row.Captured)).Append(" / ")
                .Append(MaxInt(row.Captured)).Append(" | ")
                .Append(F(Median(row.Share3))).Append(" / ")
                .Append(F(Min(row.Share3))).Append(" / ")
                .Append(F(Max(row.Share3))).Append(" | ")
                .Append(F(Median(row.Share4))).Append(" / ")
                .Append(F(Min(row.Share4))).Append(" / ")
                .Append(F(Max(row.Share4))).Append(" |")
                .AppendLine();
        }

        File.WriteAllText(path, sb.ToString());
    }

    private static float Median(List<Row> rows, string name, bool share3)
    {
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].Name == name)
            {
                return Median(share3 ? rows[i].Share3 : rows[i].Share4);
            }
        }

        return 0f;
    }

    private static string ReadCommit()
    {
        try
        {
            var start = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "git",
                Arguments = "rev-parse --short HEAD",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using (var process = System.Diagnostics.Process.Start(start))
            {
                string text = process.StandardOutput.ReadToEnd().Trim();
                process.WaitForExit();
                return string.IsNullOrEmpty(text) ? "unknown" : text;
            }
        }
        catch
        {
            return "unknown";
        }
    }

    private static string F(float value)
    {
        return value.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private static float Median(List<float> values)
    {
        var copy = new List<float>(values);
        copy.Sort();
        int n = copy.Count;
        return (n & 1) == 1 ? copy[n / 2] : 0.5f * (copy[n / 2 - 1] + copy[n / 2]);
    }

    private static float Min(List<float> values)
    {
        float m = values[0];
        for (int i = 1; i < values.Count; i++)
        {
            if (values[i] < m)
            {
                m = values[i];
            }
        }

        return m;
    }

    private static float Max(List<float> values)
    {
        float m = values[0];
        for (int i = 1; i < values.Count; i++)
        {
            if (values[i] > m)
            {
                m = values[i];
            }
        }

        return m;
    }

    private static int MedianInt(List<int> values)
    {
        var copy = new List<int>(values);
        copy.Sort();
        return copy[copy.Count / 2];
    }

    private static int MinInt(List<int> values)
    {
        int m = values[0];
        for (int i = 1; i < values.Count; i++)
        {
            if (values[i] < m)
            {
                m = values[i];
            }
        }

        return m;
    }

    private static int MaxInt(List<int> values)
    {
        int m = values[0];
        for (int i = 1; i < values.Count; i++)
        {
            if (values[i] > m)
            {
                m = values[i];
            }
        }

        return m;
    }

    private struct Result
    {
        public bool Finite;
        public int Captured;
        public float Share3;
        public float Share4;
    }

    private sealed class Row
    {
        public string Name;
        public List<int> Captured;
        public List<float> Share3;
        public List<float> Share4;
    }
}
