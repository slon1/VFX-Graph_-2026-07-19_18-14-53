using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// ADR-062 §2.7. Metrics match DOC/MEASURE/p8-field-model README §6 and the model loop:
/// periodic distance on a 90 m world, R = 3, r² &lt; R². K = 1 sets RefreshInterval on the
/// in-memory copy. K = 3 leaves the asset value. The assets themselves are not saved.
/// Shape metrics (rho, thin, width, nearest, stack, cells, axis) are a separate pass and do not enter the §2.7 numbers.
/// </summary>
[TestFixture]
public class BehaviorProbe
{
    private const string FieldPath = "Assets/Effects/Boids_hash_2teams_field.asset";
    private const string WalkPath = "Assets/Effects/Boids_hash_2teams.asset";
    private const float World = 90f;
    private static float probeWorld = World;
    private const float Radius = 3f;
    private const int FlockSize = 30;
    private const string ShapeStem = "shape-9696694";
    private const string TexelSixPath = "Assets/Effects/Boids_hash_2teams_field_t06.asset";
    private const string TexelFivePath = "Assets/Effects/Boids_hash_2teams_field_t05.asset";
    private const string Press08Path = "Assets/Effects/Boids_hash_2teams_field_press08.asset";
    private const string Press10Path = "Assets/Effects/Boids_hash_2teams_field_press10.asset";
    private const string PressG25Path = "Assets/Effects/Boids_hash_2teams_field_press_g25.asset";
    private const string PressMixPath = "Assets/Effects/Boids_hash_2teams_field_press_mix.asset";
    private const string MeasureCode = "153912c";
    private const string PressMeasureCode = "a77f8f8";
    private const string Press2MeasureCode = "8213b0d";
    private const string G2MeasureCode = "8e1560a";

    [Test]
    public void MixedFlocks_ContactIsComplete()
    {
        const int count = 20;
        var position = new Vector2[count];
        var heading = new Vector2[count];
        var team = new int[count];
        for (int i = 0; i < count; i++)
        {
            position[i] = new Vector2(0.01f * i, 0f);
            heading[i] = new Vector2(1f, 0f);
            team[i] = i % 2;
        }

        Metrics metrics = Measure(position, heading, null, team);
        Assert.AreEqual(100.0, metrics.Contact, 1e-6);
    }

    [Test]
    public void SeparatedFlocks_HaveNoContactAndNoEnemy()
    {
        var position = new Vector2[4];
        var heading = new Vector2[4];
        var team = new int[4];
        for (int i = 0; i < 4; i++)
        {
            position[i] = new Vector2(i < 2 ? 0f : 20f, 0f);
            heading[i] = new Vector2(1f, 0f);
            team[i] = i < 2 ? 0 : 1;
        }

        Metrics metrics = Measure(position, heading, null, team);
        Assert.AreEqual(0.0, metrics.Contact, 0.0);
        Assert.AreEqual(0.0, metrics.Enemy, 0.0);
    }

    [Test]
    public void TorusSeam_CountsAsNeighbors()
    {
        var position = new[] { new Vector2(44.8f, 0f), new Vector2(-44.8f, 0f) };
        var heading = new[] { new Vector2(1f, 0f), new Vector2(-1f, 0f) };
        var team = new[] { 0, 1 };
        Metrics metrics = Measure(position, heading, null, team);
        Assert.AreEqual(100.0, metrics.Contact, 1e-6);
        Assert.AreEqual(100.0, metrics.Enemy, 1e-6);
    }

    [Test]
    public void Flocks_CountAComponentOf30_AndSkip29()
    {
        Metrics thirty = Measure(Chain(30), ChainHeading(30), null, ChainTeam(30));
        Metrics twentyNine = Measure(Chain(29), ChainHeading(29), null, ChainTeam(29));
        Assert.AreEqual(1, thirty.Flocks0);
        Assert.AreEqual(0, thirty.Flocks1);
        Assert.AreEqual(1, thirty.Flocks);
        Assert.AreEqual(0, twentyNine.Flocks0);
        Assert.AreEqual(0, twentyNine.Flocks);
    }

    [Test]
    public void Turn_UsesTheAngleBetweenGivenHeadings()
    {
        var position = new[] { Vector2.zero, new Vector2(10f, 0f) };
        var previous = new[] { new Vector2(1f, 0f), new Vector2(1f, 0f) };
        var heading = new[] { new Vector2(0f, 1f), new Vector2(1f, 0f) };
        var team = new[] { 0, 0 };
        Metrics metrics = Measure(position, heading, previous, team);
        double quarter = Math.PI / 4.0;
        Assert.AreEqual(quarter, metrics.Turn, 1e-9);
        Assert.AreEqual(quarter, metrics.TurnSd, 1e-9);
    }

    [Test]
    public void Shape_VogelDisk_ThinMedianStaysRound()
    {
        const int count = 200;
        var position = new Vector2[count];
        var heading = new Vector2[count];
        var team = new int[count];
        double golden = Math.PI * (3.0 - Math.Sqrt(5.0));
        for (int k = 0; k < count; k++)
        {
            double radius = 2.0 * Math.Sqrt((k + 0.5) / count);
            double angle = k * golden;
            position[k] = new Vector2((float)(radius * Math.Cos(angle)), (float)(radius * Math.Sin(angle)));
            heading[k] = new Vector2(1f, 0f);
        }

        ShapeMetrics shape = MeasureShape(position, heading, team);
        Assert.AreEqual(count, shape.NThin);
        Assert.IsTrue(shape.ThinMed.HasValue);
        Assert.GreaterOrEqual(shape.ThinMed.Value, 0.8);
        AssertDefined(shape);
    }

    [Test]
    public void Shape_StraightChain_IsThinAlongX_AndNotAt45Degrees()
    {
        Vector2[] heading = LineHeading(60);
        int[] team = LineTeam(60);
        ShapeMetrics alongX = MeasureShape(Line(60, 0.0), heading, team);
        Assert.AreEqual(60, alongX.NThin);
        Assert.AreEqual(0.0, alongX.ThinMed.Value, 1e-6);
        Assert.AreEqual(1.0, alongX.FracThin.Value, 0.0);
        Assert.AreEqual(1.0, alongX.AxisLine.Value, 0.0);

        ShapeMetrics diagonal = MeasureShape(Line(60, Math.PI / 4.0), heading, team);
        Assert.AreEqual(60, diagonal.NThin);
        Assert.AreEqual(1.0, diagonal.FracThin.Value, 0.0);
        Assert.AreEqual(0.0, diagonal.AxisLine.Value, 0.0);
        AssertDefined(alongX);
        AssertDefined(diagonal);
    }

    [Test]
    public void Shape_LatticeCenter_MatchesHandDensity()
    {
        const int width = 15;
        var position = new Vector2[width * width];
        var heading = new Vector2[width * width];
        var team = new int[width * width];
        int center = 0;
        int cursor = 0;
        for (int ix = -7; ix <= 7; ix++)
        {
            for (int iz = -7; iz <= 7; iz++)
            {
                if (ix == 0 && iz == 0)
                {
                    center = cursor;
                }

                position[cursor] = new Vector2(ix * 0.5f, iz * 0.5f);
                heading[cursor] = new Vector2(1f, 0f);
                cursor++;
            }
        }

        var rho = new double[width * width];
        MeasureShape(position, heading, team, rho);
        Assert.AreEqual(108.0 / (9.0 * Math.PI), rho[center], 1e-9);
    }

    [Test]
    public void Shape_Cells_CountDistinctMeters()
    {
        var piled = new Vector2[100];
        var heading = new Vector2[100];
        var team = new int[100];
        for (int i = 0; i < piled.Length; i++)
        {
            piled[i] = new Vector2(0.2f * (i % 3), 0.2f * (i % 2));
            heading[i] = new Vector2(1f, 0f);
        }

        Assert.AreEqual(1, MeasureShape(piled, heading, team).Cells);

        var grid = new Vector2[100];
        var gridHeading = new Vector2[100];
        var gridTeam = new int[100];
        for (int i = 0; i < 10; i++)
        {
            for (int j = 0; j < 10; j++)
            {
                grid[i * 10 + j] = new Vector2(i, j);
                gridHeading[i * 10 + j] = new Vector2(1f, 0f);
            }
        }

        Assert.AreEqual(100, MeasureShape(grid, gridHeading, gridTeam).Cells);
    }

    [Test]
    public void Shape_TorusSeam_KeepsTheChain()
    {
        Vector2[] plain = Line(60, 0.0);
        var wrapped = new Vector2[plain.Length];
        for (int i = 0; i < plain.Length; i++)
        {
            wrapped[i] = new Vector2((float)WrapAxis(plain[i].x + 44.0), plain[i].y);
        }

        Vector2[] heading = LineHeading(plain.Length);
        int[] team = LineTeam(plain.Length);
        ShapeMetrics open = MeasureShape(plain, heading, team);
        ShapeMetrics seam = MeasureShape(wrapped, heading, team);
        Assert.AreEqual(open.ThinMed.Value, seam.ThinMed.Value, 1e-9);
        Assert.AreEqual(open.NThin, seam.NThin);
    }

    [Test]
    public void Shape_AxisHead_CountsCoursesNearTheWorldAxes()
    {
        Assert.AreEqual(1.0, HeadingsAt(0.0).AxisHead, 0.0);
        Assert.AreEqual(1.0, HeadingsAt(3.0).AxisHead, 0.0);
        Assert.AreEqual(1.0, HeadingsAt(85.0).AxisHead, 0.0);
        Assert.AreEqual(1.0, HeadingsAt(90.0).AxisHead, 0.0);
        Assert.AreEqual(0.0, HeadingsAt(20.0).AxisHead, 0.0);
        Assert.AreEqual(0.0, HeadingsAt(45.0).AxisHead, 0.0);
    }

    [Test]
    public void Shape_TooFewPoints_LeaveThinBlank()
    {
        var onePosition = new[] { Vector2.zero };
        var oneHeading = new[] { new Vector2(1f, 0f) };
        var oneTeam = new[] { 0 };
        ShapeMetrics one = MeasureShape(onePosition, oneHeading, oneTeam);
        Assert.AreEqual(0, one.NThin);
        Assert.IsFalse(one.ThinMed.HasValue);
        Assert.IsFalse(one.FracThin.HasValue);
        Assert.IsFalse(one.AxisLine.HasValue);
        Assert.AreEqual(0.0, one.RhoMed, 0.0);
        Assert.AreEqual(1, one.Cells);
        AssertDefined(one);

        var fewPosition = new Vector2[5];
        var fewHeading = new Vector2[5];
        var fewTeam = new int[5];
        for (int i = 0; i < fewPosition.Length; i++)
        {
            fewPosition[i] = new Vector2(0.2f * i, 0f);
            fewHeading[i] = new Vector2(1f, 0f);
        }

        ShapeMetrics few = MeasureShape(fewPosition, fewHeading, fewTeam);
        Assert.AreEqual(0, few.NThin);
        Assert.IsFalse(few.ThinMed.HasValue);
        Assert.IsFalse(few.FracThin.HasValue);
        Assert.IsFalse(few.AxisLine.HasValue);
        AssertDefined(few);

        var otherTeam = new[] { 1, 1, 1, 1, 1 };
        ShapeMetrics emptyTeam = MeasureShape(fewPosition, fewHeading, otherTeam);
        Assert.AreEqual(0, emptyTeam.NThin);
        Assert.IsFalse(emptyTeam.ThinMed.HasValue);
        AssertDefined(emptyTeam);

        ShapeMetrics six = MeasureShape(Line(6, 0.0), LineHeading(6), LineTeam(6));
        Assert.AreEqual(6, six.NThin);
        Assert.AreEqual(0.0, six.ThinMed.Value, 1e-6);
        Assert.AreEqual(0.0, six.WidthMed.Value, 1e-6);
        AssertDefined(six);

        Assert.IsFalse(one.WidthMed.HasValue);
        Assert.IsFalse(one.NnMed.HasValue);
        Assert.IsFalse(one.NnP05.HasValue);
        Assert.AreEqual(0.0, one.Stack, 0.0);
        Assert.IsFalse(few.WidthMed.HasValue);
        Assert.AreEqual(0.2, few.NnMed.Value, 1e-6);
        Assert.AreEqual(0.0, few.Stack, 0.0);
    }

    [Test]
    public void Shape_WidthNnStack_MatchTheHandChains()
    {
        Vector2[] heading = LineHeading(60);
        int[] team = LineTeam(60);
        Vector2[] chain = Line(60, 0.0);
        ShapeMetrics spaced = MeasureShape(chain, heading, team);
        var chainDistances = new List<double>(chain.Length);
        for (int i = 0; i < chain.Length; i++)
        {
            double best = double.PositiveInfinity;
            for (int j = 0; j < chain.Length; j++)
            {
                if (i == j)
                {
                    continue;
                }

                double dx = MinImage(chain[j].x - chain[i].x);
                double dy = MinImage(chain[j].y - chain[i].y);
                double distance = Math.Sqrt(dx * dx + dy * dy);
                if (distance < best)
                {
                    best = distance;
                }
            }

            chainDistances.Add(best);
        }

        Assert.AreEqual(0.1, spaced.NnMed.Value, 1e-6);
        Assert.AreEqual(ShapePercentile(chainDistances, 5.0), spaced.NnP05.Value, 1e-9);
        Assert.AreEqual(0.1, spaced.NnP05.Value, 1e-6);
        Assert.AreEqual(0.0, spaced.Stack, 0.0);
        Assert.AreEqual(0.0, spaced.WidthMed.Value, 1e-6);
        Assert.AreEqual(spaced.NThin, 60);

        var tight = new Vector2[60];
        for (int i = 0; i < tight.Length; i++)
        {
            tight[i] = new Vector2(0.04f * i, 0f);
        }

        ShapeMetrics piled = MeasureShape(tight, heading, team);
        Assert.AreEqual(1.0, piled.Stack, 0.0);
        Assert.AreEqual(0.04, piled.NnMed.Value, 1e-6);

        const int width = 15;
        var lattice = new Vector2[width * width];
        var latticeHeading = new Vector2[lattice.Length];
        var latticeTeam = new int[lattice.Length];
        int cursor = 0;
        for (int ix = 0; ix < width; ix++)
        {
            for (int iz = 0; iz < width; iz++)
            {
                lattice[cursor] = new Vector2(ix * 0.5f, iz * 0.5f);
                latticeHeading[cursor] = new Vector2(1f, 0f);
                cursor++;
            }
        }

        ShapeMetrics grid = MeasureShape(lattice, latticeHeading, latticeTeam);
        Assert.AreEqual(0.5, grid.NnMed.Value, 1e-9);
        Assert.AreEqual(0.0, grid.Stack, 0.0);

        var eighth = new Vector2[60];
        var across = new Vector2[60];
        for (int i = 0; i < eighth.Length; i++)
        {
            eighth[i] = new Vector2(0.125f * i, 0f);
            across[i] = new Vector2((float)WrapAxis(eighth[i].x + 40.0), 0f);
        }

        ShapeMetrics open = MeasureShape(eighth, heading, team);
        ShapeMetrics seam = MeasureShape(across, heading, team);
        Assert.AreEqual(open.WidthMed.Value, seam.WidthMed.Value, 1e-9);
        Assert.AreEqual(open.NnMed.Value, seam.NnMed.Value, 1e-9);
        Assert.AreEqual(open.NnP05.Value, seam.NnP05.Value, 1e-9);
        Assert.AreEqual(open.Stack, seam.Stack, 1e-9);
        Assert.Greater(across[39].x, 0f);
        Assert.Less(across[41].x, 0f);
    }

    [Test]
    public void Shape_NnP05_MatchesTheHandMixture()
    {
        var position = new Vector2[100];
        var heading = new Vector2[100];
        var team = new int[100];
        for (int i = 0; i < 5; i++)
        {
            float x = -40f + 8f * i;
            position[i * 2] = new Vector2(x, -40f);
            position[i * 2 + 1] = new Vector2(x + 0.02f, -40f);
        }

        for (int i = 0; i < 90; i++)
        {
            position[10 + i] = new Vector2(-20f + 0.2f * i, 0f);
        }

        for (int i = 0; i < heading.Length; i++)
        {
            heading[i] = new Vector2(1f, 0f);
        }

        ShapeMetrics shape = MeasureShape(position, heading, team);
        double close = Math.Abs(MinImage(position[1].x - position[0].x));
        Assert.IsTrue(shape.NnP05.HasValue);
        Assert.GreaterOrEqual(close, 0.02);
        Assert.LessOrEqual(close, 0.2);
        Assert.AreEqual(close, shape.NnP05.Value, 1e-9);
    }

    [Test]
    public void Shape_PairAcrossTheSeam_IsNearest()
    {
        var position = new[] { new Vector2(44f, 0f), new Vector2(-44f, 0f) };
        var heading = new[] { new Vector2(1f, 0f), new Vector2(1f, 0f) };
        var team = new[] { 0, 1 };
        double wrapped = Math.Abs(MinImage(position[1].x - position[0].x));
        double raw = Math.Abs(position[1].x - position[0].x);
        Assert.AreEqual(2.0, wrapped, 1e-9);
        Assert.Greater(raw, 80.0);
        ShapeMetrics shape = MeasureShape(position, heading, team);
        Assert.AreEqual(wrapped, shape.NnMed.Value, 1e-9);
        Assert.AreEqual(wrapped, shape.NnP05.Value, 1e-9);
        Assert.AreEqual(0.0, shape.Stack, 0.0);
        Assert.IsFalse(shape.WidthMed.HasValue);
    }

    [Test]
    public void Shape_Empty_LeavesWidthAndNearestBlank()
    {
        ShapeMetrics empty = MeasureShape(new Vector2[0], new Vector2[0], new int[0]);
        Assert.AreEqual(0, empty.NThin);
        Assert.IsFalse(empty.WidthMed.HasValue);
        Assert.IsFalse(empty.NnMed.HasValue);
        Assert.IsFalse(empty.NnP05.HasValue);
        Assert.AreEqual(0.0, empty.Stack, 0.0);
        Assert.AreEqual(0, empty.Cells);
        AssertDefined(empty);
    }

    [Test]
    public void FlockPng_CornerAndZoom_HaveTheExpectedColors()
    {
        var world = new[]
        {
            new Vector2(-45f, -45f),
            new Vector2(0f, 0f),
        };
        var worldTeam = new[] { 0, 1 };
        byte[] worldPng = RenderWorldPng(world, worldTeam);
        AssertPng(worldPng, 0, 0, new Color32(0xd6, 0x33, 0x6c, 255));
        AssertPng(worldPng, 450, 450, new Color32(0x74, 0xb8, 0x16, 255));
        AssertPng(worldPng, 452, 450, new Color32(0x68, 0x60, 0x58, 255));
        AssertPng(worldPng, 10, 10, new Color32(0x68, 0x60, 0x58, 255));

        var zoom = new[]
        {
            new Vector2(44f, 0f),
            new Vector2(-44f, 0f),
            new Vector2(44.5f, 0f),
        };
        var zoomTeam = new[] { 0, 0, 0 };
        Assert.AreEqual(0, ZoomCenter(zoom, zoomTeam));
        byte[] zoomPng = RenderZoomPng(zoom, zoomTeam);
        AssertPng(zoomPng, 450, 450, new Color32(0xd6, 0x33, 0x6c, 255));
        AssertPng(zoomPng, 600, 450, new Color32(0xd6, 0x33, 0x6c, 255));
        AssertPng(zoomPng, 10, 10, new Color32(0x68, 0x60, 0x58, 255));

        string path = FlockPicturePath("probe-png-path-check.png");
        if (MeasureOutput.WriteToDoc)
        {
            StringAssert.Contains(Path.Combine("DOC", "MEASURE", "p8-field-force"), path);
        }
        else
        {
            StringAssert.Contains(Path.Combine("Temp", "p8-field-force"), path);
            try
            {
                WriteFlockPng("probe-png-path-check.png", worldPng);
                Assert.IsTrue(File.Exists(path));
            }
            finally
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
        }
    }

    [Test]
    [Timeout(180000)]
    public void Smoke_FieldK1_60Fps_Seed1_ToFiveSeconds()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        List<Sample> samples = Run(Variant.FieldK1, 60, 1, 5.0, new[] { 5.0 });
        Assert.AreEqual(1, samples.Count);
        Metrics metrics = samples[0].Metrics;
        AssertFinite(metrics);
        Assert.GreaterOrEqual(metrics.Contact, 0.0);
        Assert.LessOrEqual(metrics.Contact, 100.0);
        Assert.AreEqual(3, AssetCollect().RefreshInterval);
    }

    [Test]
    [Explicit]
    [Timeout(1800000)]
    public void Matrix_FiveSeeds_TwoRates_FourVariants()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        var watch = Stopwatch.StartNew();
        int[] rates = { 30, 60 };
        var variants = new[] { Variant.Uncapped, Variant.Cap48, Variant.FieldK1, Variant.FieldK3 };
        double[] times = { 1.0, 5.0, 15.0 };
        var samples = new List<Sample>();
        for (int r = 0; r < rates.Length; r++)
        {
            for (int v = 0; v < variants.Length; v++)
            {
                for (int seed = 1; seed <= 5; seed++)
                {
                    samples.AddRange(Run(variants[v], rates[r], seed, 15.1, times));
                }
            }
        }

        watch.Stop();
        Assert.AreEqual(3, AssetCollect().RefreshInterval);
        BoidNeighborForcePass walk = AssetWalk();
        Assert.AreEqual(48, walk.MaxNeighbors);

        string dir = MeasureOutput.DirectoryPath();
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "probe-60984cc.csv"), ToCsv(samples), new UTF8Encoding(false));
        File.WriteAllText(
            Path.Combine(dir, "probe-60984cc.md"),
            ToMarkdown(samples, watch.Elapsed.TotalSeconds),
            new UTF8Encoding(false));
        for (int i = 0; i < samples.Count; i++)
        {
            AssertFinite(samples[i].Metrics);
        }
    }

    [Test]
    [Explicit]
    [Timeout(1800000)]
    public void ShapeMatrix_FiveSeeds_TwoRates_FourVariants()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        var watch = Stopwatch.StartNew();
        int[] rates = { 30, 60 };
        var variants = new[] { Variant.Uncapped, Variant.Cap48, Variant.FieldK1, Variant.FieldK3 };
        double[] times = { 2.0, 5.0, 10.0, 15.0 };
        var samples = new List<ShapeSample>();
        for (int r = 0; r < rates.Length; r++)
        {
            for (int v = 0; v < variants.Length; v++)
            {
                for (int seed = 1; seed <= 5; seed++)
                {
                    samples.AddRange(RunShape(variants[v], rates[r], seed, 15.1, times));
                }
            }
        }

        watch.Stop();
        Assert.AreEqual(3, AssetCollect().RefreshInterval);
        Assert.AreEqual(48, AssetWalk().MaxNeighbors);
        string dir = MeasureOutput.DirectoryPath();
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, ShapeStem + ".csv"), ShapeToCsv(samples), new UTF8Encoding(false));
        File.WriteAllText(
            Path.Combine(dir, ShapeStem + ".md"),
            ShapeToMarkdown(samples, watch.Elapsed.TotalSeconds),
            new UTF8Encoding(false));
        for (int i = 0; i < samples.Count; i++)
        {
            AssertDefined(samples[i].Shape);
        }
    }

    [Test]
    [Explicit]
    [Timeout(1800000)]
    public void TexelMatrix_PointSixAndPointFive()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        var watch = Stopwatch.StartNew();
        string[] paths = { TexelSixPath, TexelFivePath };
        string[] labels = { "t06", "t05" };
        var variants = new[] { Variant.FieldK1, Variant.FieldK3 };
        int[] rates = { 30, 60 };
        double[] times = { 1.0, 2.0, 5.0, 10.0, 15.0 };
        var rows = new List<TexelRow>();
        for (int a = 0; a < paths.Length; a++)
        {
            for (int v = 0; v < variants.Length; v++)
            {
                for (int r = 0; r < rates.Length; r++)
                {
                    for (int seed = 1; seed <= 5; seed++)
                    {
                        rows.AddRange(RunTexel(paths[a], labels[a], variants[v], rates[r], seed, 15.1, times));
                    }
                }
            }
        }

        watch.Stop();
        Assert.AreEqual(3, FindCollect(AssetDatabase.LoadAssetAtPath<EffectAsset>(TexelSixPath).Passes).RefreshInterval);
        Assert.AreEqual(3, FindCollect(AssetDatabase.LoadAssetAtPath<EffectAsset>(TexelFivePath).Passes).RefreshInterval);
        string dir = MeasureOutput.DirectoryPath();
        Directory.CreateDirectory(dir);
        File.WriteAllText(
            Path.Combine(dir, "texel-" + MeasureCode + ".csv"),
            TexelToCsv(rows),
            new UTF8Encoding(false));
        File.WriteAllText(
            Path.Combine(dir, "texel-" + MeasureCode + ".md"),
            TexelToMarkdown(rows, watch.Elapsed.TotalSeconds),
            new UTF8Encoding(false));
        for (int i = 0; i < rows.Count; i++)
        {
            AssertFinite(rows[i].Metrics);
            AssertDefined(rows[i].Shape);
        }
    }

    [Test]
    [Explicit]
    [Timeout(600000)]
    public void PressSmoke_OneSeed_UncappedAndPress08K1_ToFiveSeconds()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        string[] kinds = { "uncapped", "press08-K1" };
        double[] times = { 1.0, 2.0, 5.0 };
        var rows = new List<PressRow>();
        string temp = TempMeasureDir();
        Directory.CreateDirectory(temp);
        for (int k = 0; k < kinds.Length; k++)
        {
            rows.AddRange(RunPress(kinds[k], 60, 1, 5.1, times, writePictures: true, picturePrefix: "smoke-"));
            WritePressPartial(kinds[k], rows.FindAll(r => r.Kind == kinds[k]), temp, "smoke-");
        }

        string csvPath = Path.Combine(temp, "smoke-press-" + PressMeasureCode + ".csv");
        string mdPath = Path.Combine(temp, "smoke-press-" + PressMeasureCode + ".md");
        File.WriteAllText(csvPath, PressToCsv(rows), new UTF8Encoding(false));
        File.WriteAllText(mdPath, PressToMarkdown(rows, 0.0, kinds, new[] { 60 }, times), new UTF8Encoding(false));
        string header = File.ReadAllLines(csvPath)[0];
        StringAssert.Contains("widthMed", header);
        StringAssert.Contains("nnMed", header);
        StringAssert.Contains("stack", header);
        StringAssert.Contains("nThin", header);
        StringAssert.Contains("contact", header);
        StringAssert.Contains("rhoMed", header);
        StringAssert.Contains("seedsWithData", File.ReadAllText(mdPath));
        Assert.IsTrue(File.Exists(Path.Combine(temp, "smoke-" + PressMeasureCode + "-uncapped-world-t5.png")));
        Assert.IsFalse(MeasureOutput.WriteToDoc, "smoke must leave DOC write off");
        Assert.IsTrue(temp.IndexOf("Temp", StringComparison.OrdinalIgnoreCase) >= 0);
        for (int i = 0; i < rows.Count; i++)
        {
            AssertFinite(rows[i].Metrics);
            AssertDefined(rows[i].Shape);
        }
    }

    [Test]
    [Explicit]
    [Timeout(3600000)]
    public void PressMatrix_FiveSeeds_TwoRates_SevenVariants()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        var watch = Stopwatch.StartNew();
        string[] kinds =
        {
            "uncapped", "cap48", "field-1m-K1",
            "press08-K1", "press08-K3", "press10-K1", "press10-K3",
        };
        int[] rates = { 30, 60 };
        double[] times = { 1.0, 2.0, 5.0, 10.0, 15.0 };
        var all = new List<PressRow>();
        string temp = TempMeasureDir();
        Directory.CreateDirectory(temp);
        for (int k = 0; k < kinds.Length; k++)
        {
            var variantRows = new List<PressRow>();
            for (int r = 0; r < rates.Length; r++)
            {
                for (int seed = 1; seed <= 5; seed++)
                {
                    bool pictures = seed == 1 && rates[r] == 60 && WantsPressPicture(kinds[k]);
                    variantRows.AddRange(
                        RunPress(kinds[k], rates[r], seed, 15.1, times, writePictures: pictures, picturePrefix: "img-"));
                }
            }

            WritePressPartial(kinds[k], variantRows, temp, "");
            all.AddRange(variantRows);
        }

        watch.Stop();
        Assert.AreEqual(3, AssetCollect().RefreshInterval);
        Assert.AreEqual(3, FindCollect(AssetDatabase.LoadAssetAtPath<EffectAsset>(Press08Path).Passes).RefreshInterval);
        Assert.AreEqual(48, AssetWalk().MaxNeighbors);
        string dir = MeasureOutput.DirectoryPath();
        Directory.CreateDirectory(dir);
        List<PressRow> assembled = LoadPressPartials(temp, kinds);
        if (assembled.Count == 0)
        {
            assembled = all;
        }

        File.WriteAllText(
            Path.Combine(dir, "press-" + PressMeasureCode + ".csv"),
            PressToCsv(assembled),
            new UTF8Encoding(false));
        File.WriteAllText(
            Path.Combine(dir, "press-" + PressMeasureCode + ".md"),
            PressToMarkdown(assembled, watch.Elapsed.TotalSeconds, kinds, rates, times),
            new UTF8Encoding(false));
        for (int i = 0; i < assembled.Count; i++)
        {
            AssertFinite(assembled[i].Metrics);
            AssertDefined(assembled[i].Shape);
        }

        Assert.Pass("seconds=" + watch.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture));
    }

    [Test]
    [Explicit]
    [Timeout(600000)]
    public void Press2Smoke_OneSeed_G25AndMix_ToFiveSeconds()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        string[] kinds = { "press-g25-K1", "press-mix-K1" };
        double[] times = { 1.0, 2.0, 5.0 };
        var rows = new List<PressRow>();
        string temp = TempMeasureDir();
        Directory.CreateDirectory(temp);
        for (int k = 0; k < kinds.Length; k++)
        {
            rows.AddRange(RunPress(kinds[k], 60, 1, 5.1, times, writePictures: true, picturePrefix: "smoke2-"));
            WritePress2Partial(kinds[k], rows.FindAll(r => r.Kind == kinds[k]), temp, "smoke2-");
        }

        string csvPath = Path.Combine(temp, "smoke-press2-" + Press2MeasureCode + ".csv");
        string mdPath = Path.Combine(temp, "smoke-press2-" + Press2MeasureCode + ".md");
        File.WriteAllText(csvPath, PressToCsv(rows), new UTF8Encoding(false));
        File.WriteAllText(mdPath, Press2ToMarkdown(rows, 0.0, kinds, new[] { 60 }, times), new UTF8Encoding(false));
        string header = File.ReadAllLines(csvPath)[0];
        StringAssert.Contains("widthMed", header);
        StringAssert.Contains("nnMed", header);
        StringAssert.Contains("stack", header);
        StringAssert.Contains("nThin", header);
        StringAssert.Contains("contact", header);
        StringAssert.Contains("seedsWithData", File.ReadAllText(mdPath));
        Assert.IsTrue(File.Exists(Path.Combine(temp, "smoke2-" + Press2MeasureCode + "-press-g25-K1-world-t5.png")));
        Assert.IsFalse(MeasureOutput.WriteToDoc, "smoke must leave DOC write off");
        Assert.IsTrue(temp.IndexOf("Temp", StringComparison.OrdinalIgnoreCase) >= 0);
        for (int i = 0; i < rows.Count; i++)
        {
            AssertFinite(rows[i].Metrics);
            AssertDefined(rows[i].Shape);
        }
    }

    [Test]
    [Explicit]
    [Timeout(3600000)]
    public void Press2Matrix_FiveSeeds_TwoRates_FourVariants()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        var watch = Stopwatch.StartNew();
        string[] kinds = { "press-g25-K1", "press-g25-K3", "press-mix-K1", "press-mix-K3" };
        int[] rates = { 30, 60 };
        double[] times = { 1.0, 2.0, 5.0, 10.0, 15.0 };
        var all = new List<PressRow>();
        string temp = TempMeasureDir();
        Directory.CreateDirectory(temp);
        for (int k = 0; k < kinds.Length; k++)
        {
            var variantRows = new List<PressRow>();
            for (int r = 0; r < rates.Length; r++)
            {
                for (int seed = 1; seed <= 5; seed++)
                {
                    bool pictures = seed == 1 && rates[r] == 60 && WantsPress2Picture(kinds[k]);
                    variantRows.AddRange(
                        RunPress(kinds[k], rates[r], seed, 15.1, times, writePictures: pictures, picturePrefix: "img-"));
                }
            }

            WritePress2Partial(kinds[k], variantRows, temp, "");
            all.AddRange(variantRows);
        }

        watch.Stop();
        Assert.AreEqual(3, FindCollect(AssetDatabase.LoadAssetAtPath<EffectAsset>(PressG25Path).Passes).RefreshInterval);
        Assert.AreEqual(3, FindCollect(AssetDatabase.LoadAssetAtPath<EffectAsset>(PressMixPath).Passes).RefreshInterval);
        string dir = MeasureOutput.DirectoryPath();
        Directory.CreateDirectory(dir);
        List<PressRow> assembled = LoadPress2Partials(temp, kinds);
        if (assembled.Count == 0)
        {
            assembled = all;
        }

        File.WriteAllText(
            Path.Combine(dir, "press2-" + Press2MeasureCode + ".csv"),
            PressToCsv(assembled),
            new UTF8Encoding(false));
        File.WriteAllText(
            Path.Combine(dir, "press2-" + Press2MeasureCode + ".md"),
            Press2ToMarkdown(assembled, watch.Elapsed.TotalSeconds, kinds, rates, times),
            new UTF8Encoding(false));
        for (int i = 0; i < assembled.Count; i++)
        {
            AssertFinite(assembled[i].Metrics);
            AssertDefined(assembled[i].Shape);
        }

        Assert.Pass("seconds=" + watch.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture));
    }

    [Test]
    [Explicit]
    [Timeout(600000)]
    public void G2Smoke_OneSeed_K3AndU2R2_ToFiveSeconds()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        SessionState.SetBool(MeasureOutput.SessionKey, false);
        string[] kinds = { "g25-K3", "g25-u2r2-K3" };
        double[] times = { 1.0, 2.0, 5.0 };
        var rows = new List<PressRow>();
        string temp = TempMeasureDir();
        Directory.CreateDirectory(temp);
        for (int k = 0; k < kinds.Length; k++)
        {
            rows.AddRange(RunPress(kinds[k], 60, 1, 5.1, times, writePictures: true, picturePrefix: "smokeg2-"));
            WriteG2Partial(kinds[k], rows.FindAll(r => r.Kind == kinds[k]), temp, "smokeg2-");
        }

        string csvPath = Path.Combine(temp, "smoke-g2-" + G2MeasureCode + ".csv");
        string mdPath = Path.Combine(temp, "smoke-g2-" + G2MeasureCode + ".md");
        File.WriteAllText(csvPath, PressToCsv(rows), new UTF8Encoding(false));
        File.WriteAllText(mdPath, G2ToMarkdown(rows, 0.0, kinds, new[] { 60 }, times), new UTF8Encoding(false));
        string header = File.ReadAllLines(csvPath)[0];
        StringAssert.Contains("widthMed", header);
        StringAssert.Contains("nnMed", header);
        StringAssert.Contains("stack", header);
        StringAssert.Contains("contact", header);
        Assert.IsTrue(File.Exists(Path.Combine(temp, "smokeg2-" + G2MeasureCode + "-g25-K3-world-t5.png")));
        Assert.IsFalse(MeasureOutput.WriteToDoc, "smoke must leave DOC write off");
        Assert.IsTrue(temp.IndexOf("Temp", StringComparison.OrdinalIgnoreCase) >= 0);
        for (int i = 0; i < rows.Count; i++)
        {
            AssertFinite(rows[i].Metrics);
            AssertDefined(rows[i].Shape);
        }
    }

    [Test]
    [Explicit]
    [Timeout(3600000)]
    public void G2Matrix_FiveSeeds_TwoRates_FourVariants()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        SessionState.SetBool(MeasureOutput.SessionKey, true);
        var watch = Stopwatch.StartNew();
        try
        {
            string[] kinds = { "g25-K3", "g25-u2-K3", "g25-r2-K3", "g25-u2r2-K3" };
            int[] rates = { 30, 60 };
            double[] times = { 1.0, 2.0, 5.0, 10.0, 15.0 };
            var all = new List<PressRow>();
            string temp = TempMeasureDir();
            Directory.CreateDirectory(temp);
            for (int k = 0; k < kinds.Length; k++)
            {
                var variantRows = new List<PressRow>();
                for (int r = 0; r < rates.Length; r++)
                {
                    for (int seed = 1; seed <= 5; seed++)
                    {
                        bool pictures = seed == 1 && rates[r] == 60 && WantsG2Picture(kinds[k]);
                        variantRows.AddRange(
                            RunPress(kinds[k], rates[r], seed, 15.1, times, writePictures: pictures, picturePrefix: "img-"));
                    }
                }

                WriteG2Partial(kinds[k], variantRows, temp, "");
                all.AddRange(variantRows);
            }

            watch.Stop();
            EffectAsset droplet = AssetDatabase.LoadAssetAtPath<EffectAsset>(PressG25Path);
            Assert.AreEqual(3, FindCollect(droplet.Passes).RefreshInterval);
            Assert.AreEqual(1, FindPressure(droplet.Passes).GridUpdateInterval);
            Assert.AreEqual(1, FindPressure(droplet.Passes).ForceInterleave);
            string dir = MeasureOutput.DirectoryPath();
            Directory.CreateDirectory(dir);
            List<PressRow> assembled = LoadG2Partials(temp, kinds);
            if (assembled.Count == 0)
            {
                assembled = all;
            }

            File.WriteAllText(
                Path.Combine(dir, "g2-" + G2MeasureCode + ".csv"),
                PressToCsv(assembled),
                new UTF8Encoding(false));
            File.WriteAllText(
                Path.Combine(dir, "g2-" + G2MeasureCode + ".md"),
                G2ToMarkdown(assembled, watch.Elapsed.TotalSeconds, kinds, rates, times),
                new UTF8Encoding(false));
            for (int i = 0; i < assembled.Count; i++)
            {
                AssertFinite(assembled[i].Metrics);
                AssertDefined(assembled[i].Shape);
            }

            Assert.Pass("seconds=" + watch.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture));
        }
        finally
        {
            SessionState.SetBool(MeasureOutput.SessionKey, false);
        }
    }

    /// <summary>
    /// Texel by weight by G0 on the press08 probe. Explicit: 15.1 s times five seeds is not part of EditMode.
    /// Texel 0.16 uses a 96 m world and disks scaled by 96/90. The asset is not saved.
    /// </summary>
    [Test]
    [Explicit]
    [Timeout(28800000)]
    public void SeparationMatrix_FiveSeeds_TwelveVariants()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        AssertSeparationGrid(90f, 0.25f, 360);
        AssertSeparationGrid(90f, 0.125f, 720);
        AssertSeparationGrid(96f, 0.16f, 600);
        AssertSeparationGrid(90f, 1f, 90);
        AssertSeparationGrid(96f, 1f, 96);
        bool previous = SessionState.GetBool(MeasureOutput.SessionKey, false);
        SessionState.SetBool(MeasureOutput.SessionKey, true);
        var watch = Stopwatch.StartNew();
        try
        {
            string hash = SeparationCodeHash();
            string temp = TempMeasureDir();
            Directory.CreateDirectory(temp);
            double[] times = { 1.0, 2.0, 5.0, 10.0, 15.0 };
            var all = new List<PressRow>();
            string[] batch =
            {
                "h025-w08-g25", "h025-w12-g25", "h025-w2-g25", "h025-w12-g100",
                "h016-w08-g25", "h016-w12-g25", "h016-w2-g25", "h016-w12-g100",
                "h0125-w08-g25", "h0125-w12-g25", "h0125-w2-g25", "h0125-w12-g100",
                "uncapped", "cap48",
            };
            for (int k = 0; k < batch.Length; k++)
            {
                bool pictures = batch[k] != "cap48";
                bool t15 = batch[k] != "uncapped" && batch[k] != "cap48";
                all.AddRange(RunSeparationKind(batch[k], 60, hash, temp, "sep-partial-" + hash + "-", pictures, t15, times));
            }

            string[] top = LargestNnMed(all, SeparationKindList(), 60, 4);
            string pictureDir = MeasureOutput.DirectoryPath();
            for (int k = 0; k < SeparationKindList().Length; k++)
            {
                string kind = SeparationKindList()[k];
                if (Array.IndexOf(top, kind) >= 0)
                {
                    continue;
                }

                File.Delete(Path.Combine(pictureDir, "img-sep-" + hash + "-" + kind + "-world-t15.png"));
                File.Delete(Path.Combine(pictureDir, "img-sep-" + hash + "-" + kind + "-zoom-t15.png"));
            }

            string[] finalists = SeparationFinalists(all, 60);
            var fps30 = new List<string> { "h025-w08-g25" };
            for (int i = 0; i < finalists.Length; i++)
            {
                if (finalists[i] != "h025-w08-g25")
                {
                    fps30.Add(finalists[i]);
                }
            }

            for (int i = 0; i < fps30.Count; i++)
            {
                all.AddRange(RunSeparationKind(
                    fps30[i], 30, hash, temp, "sep30-partial-" + hash + "-", false, false, times));
            }

            watch.Stop();
            string dir = MeasureOutput.DirectoryPath();
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "sep-" + hash + ".csv"), PressToCsv(all), new UTF8Encoding(false));
            File.WriteAllText(
                Path.Combine(dir, "sep-" + hash + ".md"),
                SeparationToMarkdown(all, watch.Elapsed.TotalSeconds, hash, top, finalists),
                new UTF8Encoding(false));
            EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(Press08Path);
            SwarmSource swarm = (SwarmSource)asset.ResolveSource();
            Assert.AreEqual(12f, swarm.Spawns[0].Radius, 1e-4f);
            Assert.AreEqual(-22f, swarm.Spawns[0].Center.x, 1e-4f);
            Assert.AreEqual(0.25f, FindPressure(asset.Passes).PressureTexel, 1e-5f);
            Assert.AreEqual(40f, FindPressure(asset.Passes).G0, 1e-4f);
            Assert.Pass(
                "seconds=" + watch.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) +
                " hash=" + hash +
                " top=" + string.Join(",", top) +
                " finalists=" + string.Join(",", finalists));
        }
        finally
        {
            probeWorld = World;
            SessionState.SetBool(MeasureOutput.SessionKey, previous);
        }
    }

    /// <summary>
    /// S0.c: eight G0 values at h 0.16 and 0.2, plus two jitter-off repeats. Explicit.
    /// Comparison rows stay in sep-19d8346.csv and are not simulated again.
    /// </summary>
    [Test]
    [Explicit]
    [Timeout(28800000)]
    public void SeparationMatrix2_FiveSeeds_TenVariants()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        AssertSeparationGrid(90f, 0.2f, 450);
        AssertSeparationGrid(96f, 0.16f, 600);
        bool previous = SessionState.GetBool(MeasureOutput.SessionKey, false);
        SessionState.SetBool(MeasureOutput.SessionKey, true);
        var watch = Stopwatch.StartNew();
        try
        {
            RunSeparation2(watch);
        }
        finally
        {
            probeWorld = World;
            SessionState.SetBool(MeasureOutput.SessionKey, previous);
        }
    }

    private static List<Sample> Run(Variant variant, int fps, int seed, double seconds, double[] times)
    {
        bool field = variant == Variant.FieldK1 || variant == Variant.FieldK3;
        string path = field ? FieldPath : WalkPath;
        EffectAsset copy = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<EffectAsset>(path));
        copy.name = "BehaviorProbe_" + variant + "_" + fps + "_" + seed;
        if (variant == Variant.FieldK1)
        {
            FindCollect(copy.Passes).RefreshInterval = 1;
        }
        else if (variant == Variant.FieldK3)
        {
            Assert.AreEqual(3, FindCollect(copy.Passes).RefreshInterval);
        }
        else if (variant == Variant.Uncapped)
        {
            FindWalk(copy.Passes).MaxNeighbors = 0;
        }

        ParticleSet particles = new ParticleSet();
        FieldSet fields = new FieldSet();
        CommandBuffer cmd = new CommandBuffer { name = "BehaviorProbe" };
        GraphicsBuffer teams = null;
        try
        {
            SwarmSource swarm = (SwarmSource)copy.ResolveSource();
            swarm.Seed = seed;
            swarm.Setup(particles);
            RegisterLikeWorld(particles, copy);
            Graphics.CopyBuffer(
                particles.Get(BuiltinAttributes.RestPosition),
                particles.Get(BuiltinAttributes.Position));
            fields.Allocate(copy.Fields, cmd);
            Graphics.ExecuteCommandBuffer(cmd);
            cmd.Clear();
            teams = new GraphicsBuffer(
                GraphicsBuffer.Target.Structured, TeamProfile.MaxTeams, TeamParams.Stride);
            TeamParams.Upload(teams, copy.Teams);
            SimContext context = new SimContext(particles, fields, LoadLibrary(), null);
            context.Cmd = cmd;
            context.Teams = teams;
            IReadOnlyList<SimPass> passes = copy.Passes;
            for (int i = 0; i < passes.Count; i++)
            {
                passes[i].Initialize(context);
            }

            int last = (int)Math.Round(seconds * fps, MidpointRounding.AwayFromZero);
            var wanted = new HashSet<int>();
            for (int i = 0; i < times.Length; i++)
            {
                int frame = (int)Math.Round(times[i] * fps, MidpointRounding.AwayFromZero);
                wanted.Add(frame);
                if (frame > 0)
                {
                    wanted.Add(frame - 1);
                }
            }

            var captured = new Dictionary<int, Shot>();
            float dt = copy.SimulationSpeed / fps;
            for (int frame = 1; frame <= last; frame++)
            {
                cmd.Clear();
                for (int i = 0; i < passes.Count; i++)
                {
                    passes[i].Execute(context, dt);
                }

                Graphics.ExecuteCommandBuffer(cmd);
                if (wanted.Contains(frame))
                {
                    captured[frame] = Capture(particles);
                }
            }

            var samples = new List<Sample>();
            for (int i = 0; i < times.Length; i++)
            {
                int frame = (int)Math.Round(times[i] * fps, MidpointRounding.AwayFromZero);
                Shot now = captured[frame];
                Shot before = captured[frame - 1];
                samples.Add(new Sample
                {
                    Fps = fps,
                    Seed = seed,
                    Variant = variant,
                    Time = times[i],
                    Metrics = Measure(now.Position, now.Heading, before.Heading, now.Team),
                });
            }

            return samples;
        }
        finally
        {
            teams?.Dispose();
            cmd.Release();
            fields.Dispose();
            particles.Dispose();
            IReadOnlyList<SimPass> passes = copy.Passes;
            for (int i = 0; i < passes.Count; i++)
            {
                if (passes[i] is IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }

            UnityEngine.Object.DestroyImmediate(copy);
        }
    }

    internal static Metrics Measure(Vector2[] position, Vector2[] heading, Vector2[] previous, int[] team)
    {
        int count = position.Length;
        double radius2 = Radius * Radius;
        int contact = 0;
        long enemy = 0;
        long pairs = 0;
        double polSum = 0.0;
        int polCount = 0;
        var parent = new int[count];
        for (int i = 0; i < count; i++)
        {
            parent[i] = i;
        }

        for (int i = 0; i < count; i++)
        {
            bool hasEnemy = false;
            double headingX = 0.0;
            double headingY = 0.0;
            int own = 0;
            for (int j = 0; j < count; j++)
            {
                if (j == i)
                {
                    continue;
                }

                double dx = MinImage(position[j].x - position[i].x);
                double dy = MinImage(position[j].y - position[i].y);
                if (dx * dx + dy * dy >= radius2)
                {
                    continue;
                }

                pairs++;
                if (team[j] != team[i])
                {
                    enemy++;
                    hasEnemy = true;
                    continue;
                }

                Link(parent, i, j);
                headingX += heading[j].x;
                headingY += heading[j].y;
                own++;
            }

            if (hasEnemy)
            {
                contact++;
            }

            if (own > 0)
            {
                polSum += Math.Sqrt(headingX * headingX + headingY * headingY) / own;
                polCount++;
            }
        }

        var size = new int[count];
        for (int i = 0; i < count; i++)
        {
            size[Find(parent, i)]++;
        }

        int flocks0 = 0;
        int flocks1 = 0;
        for (int i = 0; i < count; i++)
        {
            if (Find(parent, i) != i || size[i] < FlockSize)
            {
                continue;
            }

            if (team[i] == 0)
            {
                flocks0++;
            }
            else if (team[i] == 1)
            {
                flocks1++;
            }
        }

        double turn = 0.0;
        double turnSd = 0.0;
        if (previous != null)
        {
            double sum = 0.0;
            double square = 0.0;
            for (int i = 0; i < count; i++)
            {
                double cross = previous[i].x * heading[i].y - previous[i].y * heading[i].x;
                double dot = previous[i].x * heading[i].x + previous[i].y * heading[i].y;
                double angle = Math.Abs(Math.Atan2(cross, dot));
                sum += angle;
                square += angle * angle;
            }

            turn = sum / count;
            turnSd = Math.Sqrt(Math.Max(0.0, square / count - turn * turn));
        }

        return new Metrics
        {
            Contact = 100.0 * contact / count,
            Enemy = pairs == 0 ? 0.0 : 100.0 * enemy / pairs,
            Flocks0 = flocks0,
            Flocks1 = flocks1,
            Flocks = flocks0 + flocks1,
            Pol = polCount == 0 ? 0.0 : polSum / polCount,
            Turn = turn,
            TurnSd = turnSd,
        };
    }

    private static double MinImage(double delta)
    {
        return delta - probeWorld * Math.Round(delta / probeWorld, MidpointRounding.AwayFromZero);
    }

    private static int Find(int[] parent, int index)
    {
        while (parent[index] != index)
        {
            parent[index] = parent[parent[index]];
            index = parent[index];
        }

        return index;
    }

    private static void Link(int[] parent, int left, int right)
    {
        int a = Find(parent, left);
        int b = Find(parent, right);
        if (a != b)
        {
            parent[a] = b;
        }
    }

    private static Vector2[] Chain(int count)
    {
        var position = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            position[i] = new Vector2(i, 0f);
        }

        return position;
    }

    private static Vector2[] ChainHeading(int count)
    {
        var heading = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            heading[i] = new Vector2(1f, 0f);
        }

        return heading;
    }

    private static int[] ChainTeam(int count)
    {
        return new int[count];
    }

    private static Shot Capture(ParticleSet particles)
    {
        int count = particles.Count;
        var position = new Vector3[count];
        var heading = new Vector3[count];
        var team = new uint[count];
        particles.Get(BuiltinAttributes.Position).GetData(position);
        particles.Get(BuiltinAttributes.Heading).GetData(heading);
        particles.Get(BuiltinAttributes.TeamId).GetData(team);
        var shot = new Shot
        {
            Position = new Vector2[count],
            Heading = new Vector2[count],
            Team = new int[count],
        };
        for (int i = 0; i < count; i++)
        {
            shot.Position[i] = new Vector2(position[i].x, position[i].z);
            shot.Heading[i] = new Vector2(heading[i].x, heading[i].z);
            shot.Team[i] = (int)team[i];
        }

        return shot;
    }

    private static string ToCsv(List<Sample> samples)
    {
        var text = new StringBuilder();
        text.AppendLine("fps,seed,variant,t,contact,enemy,flocks0,flocks1,flocks,pol,turn,turnSd");
        for (int i = 0; i < samples.Count; i++)
        {
            Sample sample = samples[i];
            Metrics metrics = sample.Metrics;
            text.Append(sample.Fps.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(sample.Seed.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(Name(sample.Variant));
            text.Append(',').Append(sample.Time.ToString("0.#", CultureInfo.InvariantCulture));
            text.Append(',').Append(Num(metrics.Contact));
            text.Append(',').Append(Num(metrics.Enemy));
            text.Append(',').Append(metrics.Flocks0.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(metrics.Flocks1.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(metrics.Flocks.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(Num(metrics.Pol));
            text.Append(',').Append(Num(metrics.Turn));
            text.Append(',').Append(Num(metrics.TurnSd));
            text.AppendLine();
        }

        return text.ToString();
    }

    private static string ToMarkdown(List<Sample> samples, double seconds)
    {
        var text = new StringBuilder();
        text.AppendLine("# Зонд поведения");
        text.AppendLine();
        text.AppendLine(
            "Длительность прогона 15,1 с. K = 1 выставляет `RefreshInterval = 1` на экземпляре. " +
            "K = 3 оставляет значение ассета. Полная матрица заняла " +
            seconds.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " с.");
        text.AppendLine();
        text.AppendLine("Сводка по 5 seed: среднее, минимум, максимум.");
        text.AppendLine();
        text.AppendLine("| вариант | FPS | t, с | contact | enemy | flocks | pol | turn | turnSd |");
        text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- |");
        var variants = new[] { Variant.Uncapped, Variant.Cap48, Variant.FieldK1, Variant.FieldK3 };
        int[] rates = { 30, 60 };
        double[] stamps = { 1.0, 5.0, 15.0 };
        for (int v = 0; v < variants.Length; v++)
        {
            for (int r = 0; r < rates.Length; r++)
            {
                for (int s = 0; s < stamps.Length; s++)
                {
                    AppendSummary(text, samples, variants[v], rates[r], stamps[s]);
                }
            }
        }

        text.AppendLine();
        text.AppendLine("Строки по seed лежат в CSV.");
        text.AppendLine();
        text.AppendLine("Шум курса к эталону без капа при том же FPS, среднее `turn`.");
        text.AppendLine();
        text.AppendLine("| вариант | FPS | t, с | turn | эталон | отношение |");
        text.AppendLine("| --- | --- | --- | --- | --- | --- |");
        for (int v = 0; v < variants.Length; v++)
        {
            if (variants[v] == Variant.Uncapped)
            {
                continue;
            }

            for (int r = 0; r < rates.Length; r++)
            {
                for (int s = 0; s < stamps.Length; s++)
                {
                    double turn = Mean(samples, variants[v], rates[r], stamps[s], static m => m.Turn);
                    double reference = Mean(samples, Variant.Uncapped, rates[r], stamps[s], static m => m.Turn);
                    text.Append("| ").Append(Name(variants[v]));
                    text.Append(" | ").Append(rates[r].ToString(CultureInfo.InvariantCulture));
                    text.Append(" | ").Append(stamps[s].ToString("0.#", CultureInfo.InvariantCulture));
                    text.Append(" | ").Append(Comma(turn));
                    text.Append(" | ").Append(Comma(reference));
                    text.Append(" | ").Append(reference == 0.0 ? "" : Comma(turn / reference));
                    text.AppendLine(" |");
                }
            }
        }

        text.AppendLine();
        text.AppendLine("Таблица гейта ADR-062 §2.7, t = 5 с, среднее по 5 seed. Вердикта нет.");
        text.AppendLine();
        text.AppendLine("| условие | число |");
        text.AppendLine("| --- | --- |");
        AppendGate(text, samples, Variant.FieldK1, 30, "contact");
        AppendGate(text, samples, Variant.FieldK1, 60, "contact");
        AppendGate(text, samples, Variant.FieldK1, 30, "enemy");
        AppendGate(text, samples, Variant.FieldK1, 60, "enemy");
        AppendGate(text, samples, Variant.FieldK1, 30, "flocks");
        AppendGate(text, samples, Variant.FieldK1, 60, "flocks");
        AppendGate(text, samples, Variant.Cap48, 30, "contact");
        AppendGate(text, samples, Variant.Cap48, 60, "contact");
        text.AppendLine();
        text.AppendLine("Те же величины для K = 3 и для эталона без капа.");
        text.AppendLine();
        text.AppendLine("| условие | число |");
        text.AppendLine("| --- | --- |");
        AppendGate(text, samples, Variant.FieldK3, 30, "contact");
        AppendGate(text, samples, Variant.FieldK3, 60, "contact");
        AppendGate(text, samples, Variant.FieldK3, 30, "enemy");
        AppendGate(text, samples, Variant.FieldK3, 60, "enemy");
        AppendGate(text, samples, Variant.FieldK3, 30, "flocks");
        AppendGate(text, samples, Variant.FieldK3, 60, "flocks");
        AppendGate(text, samples, Variant.Uncapped, 30, "contact");
        AppendGate(text, samples, Variant.Uncapped, 60, "contact");
        return text.ToString();
    }

    private static void AppendSummary(StringBuilder text, List<Sample> samples, Variant variant, int fps, double time)
    {
        text.Append("| ").Append(Name(variant));
        text.Append(" | ").Append(fps.ToString(CultureInfo.InvariantCulture));
        text.Append(" | ").Append(time.ToString("0.#", CultureInfo.InvariantCulture));
        text.Append(" | ").Append(Band(samples, variant, fps, time, static m => m.Contact));
        text.Append(" | ").Append(Band(samples, variant, fps, time, static m => m.Enemy));
        text.Append(" | ").Append(Band(samples, variant, fps, time, static m => m.Flocks));
        text.Append(" | ").Append(Band(samples, variant, fps, time, static m => m.Pol));
        text.Append(" | ").Append(Band(samples, variant, fps, time, static m => m.Turn));
        text.Append(" | ").Append(Band(samples, variant, fps, time, static m => m.TurnSd));
        text.AppendLine(" |");
    }

    private static string Band(
        List<Sample> samples, Variant variant, int fps, double time, Func<Metrics, double> pick)
    {
        double min = double.PositiveInfinity;
        double max = double.NegativeInfinity;
        double sum = 0.0;
        int count = 0;
        for (int i = 0; i < samples.Count; i++)
        {
            Sample sample = samples[i];
            if (sample.Variant != variant || sample.Fps != fps || Math.Abs(sample.Time - time) > 1e-6)
            {
                continue;
            }

            double value = pick(sample.Metrics);
            sum += value;
            if (value < min)
            {
                min = value;
            }

            if (value > max)
            {
                max = value;
            }

            count++;
        }

        if (count == 0)
        {
            return "";
        }

        return Comma(sum / count) + " (" + Comma(min) + "…" + Comma(max) + ")";
    }

    private static double Mean(
        List<Sample> samples, Variant variant, int fps, double time, Func<Metrics, double> pick)
    {
        double sum = 0.0;
        int count = 0;
        for (int i = 0; i < samples.Count; i++)
        {
            Sample sample = samples[i];
            if (sample.Variant != variant || sample.Fps != fps || Math.Abs(sample.Time - time) > 1e-6)
            {
                continue;
            }

            sum += pick(sample.Metrics);
            count++;
        }

        return count == 0 ? double.NaN : sum / count;
    }

    private static void AppendGate(StringBuilder text, List<Sample> samples, Variant variant, int fps, string metric)
    {
        Func<Metrics, double> pick = metric == "contact"
            ? static m => m.Contact
            : metric == "enemy"
                ? static m => m.Enemy
                : static m => m.Flocks;
        text.Append("| ").Append(Name(variant)).Append(" ").Append(fps.ToString(CultureInfo.InvariantCulture));
        text.Append(" FPS ").Append(metric);
        text.Append(" | ").Append(Comma(Mean(samples, variant, fps, 5.0, pick)));
        text.AppendLine(" |");
    }

    private static string Name(Variant variant)
    {
        switch (variant)
        {
            case Variant.Uncapped:
                return "uncapped";
            case Variant.Cap48:
                return "cap48";
            case Variant.FieldK1:
                return "field-K1";
            default:
                return "field-K3";
        }
    }

    private static string Num(double value)
    {
        return value.ToString("G8", CultureInfo.InvariantCulture);
    }

    private static string Comma(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return "";
        }

        return value.ToString("G6", CultureInfo.InvariantCulture).Replace('.', ',');
    }

    private static void AssertFinite(Metrics metrics)
    {
        AssertFinite(metrics.Contact, "contact");
        AssertFinite(metrics.Enemy, "enemy");
        AssertFinite(metrics.Pol, "pol");
        AssertFinite(metrics.Turn, "turn");
        AssertFinite(metrics.TurnSd, "turnSd");
    }

    private static void AssertFinite(double value, string label)
    {
        Assert.IsFalse(double.IsNaN(value) || double.IsInfinity(value), label);
    }

    private static FieldNeighborCollectPass AssetCollect()
    {
        return FindCollect(AssetDatabase.LoadAssetAtPath<EffectAsset>(FieldPath).Passes);
    }

    private static BoidNeighborForcePass AssetWalk()
    {
        return FindWalk(AssetDatabase.LoadAssetAtPath<EffectAsset>(WalkPath).Passes);
    }

    private static FieldNeighborCollectPass FindCollect(IReadOnlyList<SimPass> passes)
    {
        for (int i = 0; i < passes.Count; i++)
        {
            if (passes[i] is FieldNeighborCollectPass collect)
            {
                return collect;
            }
        }

        Assert.Fail("collect pass missing");
        return null;
    }

    private static FieldDensityPressurePass FindPressure(IReadOnlyList<SimPass> passes)
    {
        for (int i = 0; i < passes.Count; i++)
        {
            if (passes[i] is FieldDensityPressurePass pressure)
            {
                return pressure;
            }
        }

        Assert.Fail("pressure pass missing");
        return null;
    }

    private static FieldNeighborForcePass FindFieldForce(IReadOnlyList<SimPass> passes)
    {
        for (int i = 0; i < passes.Count; i++)
        {
            if (passes[i] is FieldNeighborForcePass force)
            {
                return force;
            }
        }

        Assert.Fail("field force pass missing");
        return null;
    }

    private static BoxBoundsPass FindBox(IReadOnlyList<SimPass> passes)
    {
        for (int i = 0; i < passes.Count; i++)
        {
            if (passes[i] is BoxBoundsPass box)
            {
                return box;
            }
        }

        Assert.Fail("box bounds pass missing");
        return null;
    }

    private static BoidNeighborForcePass FindWalk(IReadOnlyList<SimPass> passes)
    {
        for (int i = 0; i < passes.Count; i++)
        {
            if (passes[i] is BoidNeighborForcePass force)
            {
                return force;
            }
        }

        Assert.Fail("walk pass missing");
        return null;
    }

    private static ComputeShader[] LoadLibrary()
    {
        string[] paths =
        {
            "Assets/Shaders/GPU/Passes/SpatialHashPasses.compute",
            "Assets/Shaders/GPU/Passes/HashDebugPasses.compute",
            "Assets/Shaders/GPU/Passes/DynamicsPasses.compute",
            "Assets/Shaders/GPU/Passes/BoidsPasses.compute",
            "Assets/Shaders/GPU/Passes/FieldNeighborPasses.compute",
            "Assets/Shaders/GPU/Passes/FieldDensityPressure.compute",
        };
        var shaders = new ComputeShader[paths.Length];
        for (int i = 0; i < paths.Length; i++)
        {
            shaders[i] = AssetDatabase.LoadAssetAtPath<ComputeShader>(paths[i]);
            Assert.IsNotNull(shaders[i], paths[i]);
        }

        return shaders;
    }

    private static void RegisterLikeWorld(ParticleSet particles, EffectAsset asset)
    {
        IReadOnlyList<SimPass> passes = asset.Passes;
        for (int i = 0; i < passes.Count; i++)
        {
            RegisterMissing(particles, passes[i].Reads);
            RegisterMissing(particles, passes[i].Writes);
        }
    }

    private static void RegisterMissing(ParticleSet particles, IReadOnlyList<AttributeId> ids)
    {
        if (ids == null)
        {
            return;
        }

        for (int i = 0; i < ids.Count; i++)
        {
            if (!particles.Schema.Has(ids[i]))
            {
                GraphicsBuffer buffer = particles.RegisterAttribute(ids[i]);
                buffer.SetData(new byte[buffer.count * buffer.stride]);
            }
        }
    }

    private static List<ShapeSample> RunShape(Variant variant, int fps, int seed, double seconds, double[] times)
    {
        bool field = variant == Variant.FieldK1 || variant == Variant.FieldK3;
        string path = field ? FieldPath : WalkPath;
        EffectAsset copy = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<EffectAsset>(path));
        copy.name = "BehaviorProbeShape_" + variant + "_" + fps + "_" + seed;
        if (variant == Variant.FieldK1)
        {
            FindCollect(copy.Passes).RefreshInterval = 1;
        }
        else if (variant == Variant.FieldK3)
        {
            Assert.AreEqual(3, FindCollect(copy.Passes).RefreshInterval);
        }
        else if (variant == Variant.Uncapped)
        {
            FindWalk(copy.Passes).MaxNeighbors = 0;
        }

        ParticleSet particles = new ParticleSet();
        FieldSet fields = new FieldSet();
        CommandBuffer cmd = new CommandBuffer { name = "BehaviorProbeShape" };
        GraphicsBuffer teams = null;
        try
        {
            SwarmSource swarm = (SwarmSource)copy.ResolveSource();
            swarm.Seed = seed;
            swarm.Setup(particles);
            RegisterLikeWorld(particles, copy);
            Graphics.CopyBuffer(
                particles.Get(BuiltinAttributes.RestPosition),
                particles.Get(BuiltinAttributes.Position));
            fields.Allocate(copy.Fields, cmd);
            Graphics.ExecuteCommandBuffer(cmd);
            cmd.Clear();
            teams = new GraphicsBuffer(
                GraphicsBuffer.Target.Structured, TeamProfile.MaxTeams, TeamParams.Stride);
            TeamParams.Upload(teams, copy.Teams);
            SimContext context = new SimContext(particles, fields, LoadLibrary(), null);
            context.Cmd = cmd;
            context.Teams = teams;
            IReadOnlyList<SimPass> passes = copy.Passes;
            for (int i = 0; i < passes.Count; i++)
            {
                passes[i].Initialize(context);
            }

            int last = (int)Math.Round(seconds * fps, MidpointRounding.AwayFromZero);
            var wanted = new HashSet<int>();
            for (int i = 0; i < times.Length; i++)
            {
                wanted.Add((int)Math.Round(times[i] * fps, MidpointRounding.AwayFromZero));
            }

            var captured = new Dictionary<int, Shot>();
            float dt = copy.SimulationSpeed / fps;
            for (int frame = 1; frame <= last; frame++)
            {
                cmd.Clear();
                for (int i = 0; i < passes.Count; i++)
                {
                    passes[i].Execute(context, dt);
                }

                Graphics.ExecuteCommandBuffer(cmd);
                if (wanted.Contains(frame))
                {
                    captured[frame] = Capture(particles);
                }
            }

            var samples = new List<ShapeSample>();
            for (int i = 0; i < times.Length; i++)
            {
                int frame = (int)Math.Round(times[i] * fps, MidpointRounding.AwayFromZero);
                Shot now = captured[frame];
                samples.Add(new ShapeSample
                {
                    Fps = fps,
                    Seed = seed,
                    Variant = variant,
                    Time = times[i],
                    Shape = MeasureShape(now.Position, now.Heading, now.Team),
                });
            }

            return samples;
        }
        finally
        {
            teams?.Dispose();
            cmd.Release();
            fields.Dispose();
            particles.Dispose();
            IReadOnlyList<SimPass> passes = copy.Passes;
            for (int i = 0; i < passes.Count; i++)
            {
                if (passes[i] is IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }

            UnityEngine.Object.DestroyImmediate(copy);
        }
    }

    private const int PictureSize = 900;

    internal static string FlockPicturePath(string fileName)
    {
        return Path.Combine(MeasureOutput.DirectoryPath(), fileName);
    }

    internal static void WriteFlockPng(string fileName, byte[] png)
    {
        string path = FlockPicturePath(fileName);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, png);
    }

    internal static byte[] RenderWorldPng(Vector2[] position, int[] team)
    {
        return RenderPng(position, team, zoom: false);
    }

    internal static byte[] RenderZoomPng(Vector2[] position, int[] team)
    {
        return RenderPng(position, team, zoom: true);
    }

    internal static int ZoomCenter(Vector2[] position, int[] team)
    {
        int count = position.Length;
        int best = 0;
        int bestCount = -1;
        double radius2 = Radius * Radius;
        for (int i = 0; i < count; i++)
        {
            int own = 0;
            for (int j = 0; j < count; j++)
            {
                if (j == i || team[j] != team[i])
                {
                    continue;
                }

                double dx = MinImage(position[j].x - position[i].x);
                double dy = MinImage(position[j].y - position[i].y);
                if (dx * dx + dy * dy < radius2)
                {
                    own++;
                }
            }

            if (own > bestCount || (own == bestCount && i < best))
            {
                best = i;
                bestCount = own;
            }
        }

        return best;
    }

    private static byte[] RenderPng(Vector2[] position, int[] team, bool zoom)
    {
        var pixels = new Color32[PictureSize * PictureSize];
        var background = new Color32(0x68, 0x60, 0x58, 255);
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = background;
        }

        int dot = zoom ? 7 : 3;
        int center = zoom && position.Length > 0 ? ZoomCenter(position, team) : 0;
        for (int i = 0; i < position.Length; i++)
        {
            if (!TeamColor(team[i], out Color32 color))
            {
                continue;
            }

            double x = position[i].x;
            double y = position[i].y;
            if (zoom)
            {
                x = MinImage(position[i].x - position[center].x);
                y = MinImage(position[i].y - position[center].y);
            }

            int px = PicturePixel(x, zoom);
            int py = PicturePixel(y, zoom);
            Stamp(pixels, px, py, dot, color);
        }

        var texture = new Texture2D(PictureSize, PictureSize, TextureFormat.RGBA32, false);
        try
        {
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture.EncodeToPNG();
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(texture);
        }
    }

    private static int PicturePixel(double world, bool zoom)
    {
        if (zoom)
        {
            return (int)Math.Floor((world + 6.0) * (PictureSize / 12.0));
        }

        return (int)Math.Floor((world + probeWorld * 0.5) * (PictureSize / probeWorld));
    }

    private static bool TeamColor(int team, out Color32 color)
    {
        if (team == 0)
        {
            color = new Color32(0xd6, 0x33, 0x6c, 255);
            return true;
        }

        if (team == 1)
        {
            color = new Color32(0x74, 0xb8, 0x16, 255);
            return true;
        }

        color = default;
        return false;
    }

    private static void Stamp(Color32[] pixels, int cx, int cy, int dot, Color32 color)
    {
        int half = dot / 2;
        for (int y = cy - half; y <= cy + half; y++)
        {
            if ((uint)y >= PictureSize)
            {
                continue;
            }

            for (int x = cx - half; x <= cx + half; x++)
            {
                if ((uint)x >= PictureSize)
                {
                    continue;
                }

                pixels[x + y * PictureSize] = color;
            }
        }
    }

    private static void AssertPng(byte[] png, int x, int y, Color32 expected)
    {
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            Assert.IsTrue(texture.LoadImage(png));
            Assert.AreEqual(PictureSize, texture.width);
            Assert.AreEqual(PictureSize, texture.height);
            Color32[] pixels = texture.GetPixels32();
            Color32 pixel = pixels[x + y * PictureSize];
            Assert.AreEqual(expected.r, pixel.r, "r " + x + "," + y);
            Assert.AreEqual(expected.g, pixel.g, "g " + x + "," + y);
            Assert.AreEqual(expected.b, pixel.b, "b " + x + "," + y);
            Assert.AreEqual(expected.a, pixel.a, "a " + x + "," + y);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(texture);
        }
    }

    internal static ShapeMetrics MeasureShape(
        Vector2[] position, Vector2[] heading, int[] team, double[] rhoOut = null)
    {
        int count = position.Length;
        if (count == 0)
        {
            return new ShapeMetrics();
        }

        double radius2 = Radius * Radius;
        double area = Math.PI * radius2;
        var rho = new List<double>(count);
        var thin = new List<double>();
        var width = new List<double>();
        var nearest = new List<double>(count);
        int stacked = 0;
        int lineCount = 0;
        int lineHits = 0;
        int headHits = 0;
        var cells = new HashSet<long>();
        var dxs = new List<double>(64);
        var dys = new List<double>(64);
        for (int i = 0; i < count; i++)
        {
            dxs.Clear();
            dys.Clear();
            double nearest2 = double.PositiveInfinity;
            for (int j = 0; j < count; j++)
            {
                if (j == i)
                {
                    continue;
                }

                double dx = MinImage(position[j].x - position[i].x);
                double dy = MinImage(position[j].y - position[i].y);
                double distance2 = dx * dx + dy * dy;
                if (distance2 < nearest2)
                {
                    nearest2 = distance2;
                }

                if (team[j] != team[i] || distance2 >= radius2)
                {
                    continue;
                }

                dxs.Add(dx);
                dys.Add(dy);
            }

            if (count > 1)
            {
                double distance = Math.Sqrt(nearest2);
                nearest.Add(distance);
                if (distance < 0.05)
                {
                    stacked++;
                }
            }

            double density = dxs.Count / area;
            rho.Add(density);
            if (rhoOut != null)
            {
                rhoOut[i] = density;
            }

            int sample = dxs.Count + 1;
            if (sample >= 6)
            {
                double sumX = 0.0;
                double sumY = 0.0;
                for (int k = 0; k < dxs.Count; k++)
                {
                    sumX += dxs[k];
                    sumY += dys[k];
                }

                double meanX = sumX / sample;
                double meanY = sumY / sample;
                double cxx = meanX * meanX;
                double cyy = meanY * meanY;
                double cxy = meanX * meanY;
                for (int k = 0; k < dxs.Count; k++)
                {
                    double ex = dxs[k] - meanX;
                    double ey = dys[k] - meanY;
                    cxx += ex * ex;
                    cyy += ey * ey;
                    cxy += ex * ey;
                }

                double inv = 1.0 / (sample - 1);
                cxx *= inv;
                cyy *= inv;
                cxy *= inv;
                double diff = cxx - cyy;
                double disc = Math.Sqrt(Math.Max(0.0, diff * diff + 4.0 * cxy * cxy));
                double lMax = (cxx + cyy + disc) * 0.5;
                double lMin = (cxx + cyy - disc) * 0.5;
                if (lMin < 0.0)
                {
                    lMin = 0.0;
                }

                double value = lMax <= 1e-12 ? 1.0 : Math.Sqrt(lMin / lMax);
                thin.Add(value);
                width.Add(Math.Sqrt(lMin));
                if (value < 0.25)
                {
                    PrincipalAxis(cxx, cyy, cxy, lMax, out double axisX, out double axisY);
                    lineCount++;
                    if (NearWorldAxis(axisX, axisY, 10.0))
                    {
                        lineHits++;
                    }
                }
            }

            if (NearWorldAxis(heading[i].x, heading[i].y, 5.0))
            {
                headHits++;
            }

            int cellX = (int)Math.Floor(position[i].x + 45.0);
            int cellZ = (int)Math.Floor(position[i].y + 45.0);
            cells.Add(((long)cellX << 32) | (uint)cellZ);
        }

        return new ShapeMetrics
        {
            RhoMed = ShapePercentile(rho, 50.0),
            RhoP90 = ShapePercentile(rho, 90.0),
            ThinMed = thin.Count == 0 ? (double?)null : ShapePercentile(thin, 50.0),
            FracThin = thin.Count == 0 ? (double?)null : (double)lineCount / thin.Count,
            WidthMed = width.Count == 0 ? (double?)null : ShapePercentile(width, 50.0),
            NnMed = nearest.Count == 0 ? (double?)null : ShapePercentile(nearest, 50.0),
            NnP05 = nearest.Count == 0 ? (double?)null : ShapePercentile(nearest, 5.0),
            Stack = count == 0 ? 0.0 : (double)stacked / count,
            NThin = thin.Count,
            Cells = cells.Count,
            AxisHead = count == 0 ? 0.0 : (double)headHits / count,
            AxisLine = lineCount == 0 ? (double?)null : (double)lineHits / lineCount,
        };
    }

    private static void PrincipalAxis(
        double cxx, double cyy, double cxy, double lMax, out double axisX, out double axisY)
    {
        if (Math.Abs(cxy) <= 1e-15)
        {
            if (cxx >= cyy)
            {
                axisX = 1.0;
                axisY = 0.0;
            }
            else
            {
                axisX = 0.0;
                axisY = 1.0;
            }

            return;
        }

        axisX = cxy;
        axisY = lMax - cxx;
    }

    private static bool NearWorldAxis(double axisX, double axisY, double limitDegrees)
    {
        double degrees = Math.Atan2(axisY, axisX) * (180.0 / Math.PI);
        double folded = Math.Abs(degrees) % 90.0;
        double distance = Math.Min(folded, 90.0 - folded);
        return distance <= limitDegrees;
    }

    private static double ShapePercentile(List<double> values, double percentile)
    {
        var sorted = new List<double>(values);
        sorted.Sort();
        if (sorted.Count == 1)
        {
            return sorted[0];
        }

        double rank = percentile / 100.0 * (sorted.Count - 1);
        int low = (int)Math.Floor(rank);
        int high = (int)Math.Ceiling(rank);
        double t = rank - low;
        return sorted[low] * (1.0 - t) + sorted[high] * t;
    }

    private static double WrapAxis(double value)
    {
        double half = probeWorld * 0.5;
        double local = value + half;
        double wrapped = local - probeWorld * Math.Floor(local / probeWorld);
        return wrapped - half;
    }

    private static Vector2[] Line(int count, double angle)
    {
        var position = new Vector2[count];
        float along = (float)Math.Cos(angle);
        float across = (float)Math.Sin(angle);
        if (Math.Abs(angle - Math.PI / 4.0) < 1e-12)
        {
            float step = 0.1f * (float)Math.Sqrt(0.5);
            along = step;
            across = step;
            for (int i = 0; i < count; i++)
            {
                position[i] = new Vector2(along * i, across * i);
            }

            return position;
        }

        for (int i = 0; i < count; i++)
        {
            float distance = 0.1f * i;
            position[i] = new Vector2(distance * along, distance * across);
        }

        return position;
    }

    private static Vector2[] LineHeading(int count)
    {
        var heading = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            heading[i] = new Vector2(1f, 0f);
        }

        return heading;
    }

    private static int[] LineTeam(int count)
    {
        return new int[count];
    }

    private static ShapeMetrics HeadingsAt(params double[] degrees)
    {
        var position = new Vector2[degrees.Length];
        var heading = new Vector2[degrees.Length];
        var team = new int[degrees.Length];
        for (int i = 0; i < degrees.Length; i++)
        {
            position[i] = new Vector2(i * 10f, 0f);
            double radians = degrees[i] * Math.PI / 180.0;
            heading[i] = new Vector2((float)Math.Cos(radians), (float)Math.Sin(radians));
        }

        return MeasureShape(position, heading, team);
    }

    private static string ShapeToCsv(List<ShapeSample> samples)
    {
        var text = new StringBuilder();
        text.AppendLine("fps,seed,variant,t,rhoMed,rhoP90,thinMed,fracThin,nThin,cells,axisHead,axisLine");
        for (int i = 0; i < samples.Count; i++)
        {
            ShapeSample sample = samples[i];
            ShapeMetrics shape = sample.Shape;
            text.Append(sample.Fps.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(sample.Seed.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(Name(sample.Variant));
            text.Append(',').Append(sample.Time.ToString("0.#", CultureInfo.InvariantCulture));
            text.Append(',').Append(Num(shape.RhoMed));
            text.Append(',').Append(Num(shape.RhoP90));
            text.Append(',').Append(NumOpt(shape.ThinMed));
            text.Append(',').Append(NumOpt(shape.FracThin));
            text.Append(',').Append(shape.NThin.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(shape.Cells.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(Num(shape.AxisHead));
            text.Append(',').Append(NumOpt(shape.AxisLine));
            text.AppendLine();
        }

        return text.ToString();
    }

    private static string ShapeToMarkdown(List<ShapeSample> samples, double seconds)
    {
        var text = new StringBuilder();
        text.AppendLine("# Метрики формы");
        text.AppendLine();
        text.AppendLine(
            "Длительность прогона 15,1 с. K = 1 выставляет `RefreshInterval = 1` на экземпляре. " +
            "K = 3 оставляет значение ассета. Полная матрица заняла " +
            seconds.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " с.");
        text.AppendLine();
        text.AppendLine(
            "Сводка по seed, у которых метрика определена. `seedsWithData` — их число. " +
            "Пустая сводка — прочерк. `nThin` и `cells` определены всегда.");
        text.AppendLine();
        text.AppendLine("| вариант | FPS | t, с | метрика | среднее | минимум | максимум | seedsWithData |");
        text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- |");
        var variants = new[] { Variant.Uncapped, Variant.Cap48, Variant.FieldK1, Variant.FieldK3 };
        int[] rates = { 30, 60 };
        double[] stamps = { 2.0, 5.0, 10.0, 15.0 };
        string[] metrics = { "rhoMed", "rhoP90", "thinMed", "fracThin", "nThin", "cells", "axisHead", "axisLine" };
        for (int v = 0; v < variants.Length; v++)
        {
            for (int r = 0; r < rates.Length; r++)
            {
                for (int s = 0; s < stamps.Length; s++)
                {
                    for (int m = 0; m < metrics.Length; m++)
                    {
                        AppendShapeSummary(text, samples, variants[v], rates[r], stamps[s], metrics[m]);
                    }
                }
            }
        }

        text.AppendLine();
        text.AppendLine("Строки по seed лежат в CSV. Вердикта нет.");
        return text.ToString();
    }

    private static void AppendShapeSummary(
        StringBuilder text, List<ShapeSample> samples, Variant variant, int fps, double time, string metric)
    {
        double min = double.PositiveInfinity;
        double max = double.NegativeInfinity;
        double sum = 0.0;
        int count = 0;
        for (int i = 0; i < samples.Count; i++)
        {
            ShapeSample sample = samples[i];
            if (sample.Variant != variant || sample.Fps != fps || Math.Abs(sample.Time - time) > 1e-6)
            {
                continue;
            }

            if (!TryShape(sample.Shape, metric, out double value))
            {
                continue;
            }

            sum += value;
            if (value < min)
            {
                min = value;
            }

            if (value > max)
            {
                max = value;
            }

            count++;
        }

        text.Append("| ").Append(Name(variant));
        text.Append(" | ").Append(fps.ToString(CultureInfo.InvariantCulture));
        text.Append(" | ").Append(time.ToString("0.#", CultureInfo.InvariantCulture));
        text.Append(" | ").Append(metric);
        if (count == 0)
        {
            text.Append(" | — | — | — | 0 |");
        }
        else
        {
            text.Append(" | ").Append(Comma(sum / count));
            text.Append(" | ").Append(Comma(min));
            text.Append(" | ").Append(Comma(max));
            text.Append(" | ").Append(count.ToString(CultureInfo.InvariantCulture));
            text.Append(" |");
        }

        text.AppendLine();
    }

    private static bool TryShape(ShapeMetrics shape, string metric, out double value)
    {
        switch (metric)
        {
            case "rhoMed":
                value = shape.RhoMed;
                return true;
            case "rhoP90":
                value = shape.RhoP90;
                return true;
            case "thinMed":
                value = shape.ThinMed ?? 0.0;
                return shape.ThinMed.HasValue;
            case "fracThin":
                value = shape.FracThin ?? 0.0;
                return shape.FracThin.HasValue;
            case "nThin":
                value = shape.NThin;
                return true;
            case "cells":
                value = shape.Cells;
                return true;
            case "axisHead":
                value = shape.AxisHead;
                return true;
            default:
                value = shape.AxisLine ?? 0.0;
                return shape.AxisLine.HasValue;
        }
    }

    private static string NumOpt(double? value)
    {
        return value.HasValue ? Num(value.Value) : "";
    }

    private static void AssertDefined(ShapeMetrics shape)
    {
        AssertFinite(shape.RhoMed, "rhoMed");
        AssertFinite(shape.RhoP90, "rhoP90");
        AssertFinite(shape.AxisHead, "axisHead");
        Assert.GreaterOrEqual(shape.NThin, 0);
        Assert.GreaterOrEqual(shape.Cells, 0);
        if (shape.ThinMed.HasValue)
        {
            AssertFinite(shape.ThinMed.Value, "thinMed");
        }

        if (shape.FracThin.HasValue)
        {
            AssertFinite(shape.FracThin.Value, "fracThin");
        }

        if (shape.AxisLine.HasValue)
        {
            AssertFinite(shape.AxisLine.Value, "axisLine");
        }

        Assert.GreaterOrEqual(shape.Stack, 0.0);
        Assert.LessOrEqual(shape.Stack, 1.0);
        if (shape.WidthMed.HasValue)
        {
            AssertFinite(shape.WidthMed.Value, "widthMed");
        }

        if (shape.NnMed.HasValue)
        {
            AssertFinite(shape.NnMed.Value, "nnMed");
            Assert.GreaterOrEqual(shape.NnMed.Value, 0.0);
        }

        if (shape.NnP05.HasValue)
        {
            AssertFinite(shape.NnP05.Value, "nnP05");
            Assert.GreaterOrEqual(shape.NnP05.Value, 0.0);
        }
    }

    private static List<TexelRow> RunTexel(
        string path, string label, Variant variant, int fps, int seed, double seconds, double[] times)
    {
        EffectAsset copy = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<EffectAsset>(path));
        copy.name = "BehaviorProbeTexel_" + label + "_" + variant + "_" + fps + "_" + seed;
        if (variant == Variant.FieldK1)
        {
            FindCollect(copy.Passes).RefreshInterval = 1;
        }
        else
        {
            Assert.AreEqual(3, FindCollect(copy.Passes).RefreshInterval);
        }

        ParticleSet particles = new ParticleSet();
        FieldSet fields = new FieldSet();
        CommandBuffer cmd = new CommandBuffer { name = "BehaviorProbeTexel" };
        GraphicsBuffer teams = null;
        try
        {
            SwarmSource swarm = (SwarmSource)copy.ResolveSource();
            swarm.Seed = seed;
            swarm.Setup(particles);
            RegisterLikeWorld(particles, copy);
            Graphics.CopyBuffer(
                particles.Get(BuiltinAttributes.RestPosition),
                particles.Get(BuiltinAttributes.Position));
            fields.Allocate(copy.Fields, cmd);
            Graphics.ExecuteCommandBuffer(cmd);
            cmd.Clear();
            teams = new GraphicsBuffer(
                GraphicsBuffer.Target.Structured, TeamProfile.MaxTeams, TeamParams.Stride);
            TeamParams.Upload(teams, copy.Teams);
            SimContext context = new SimContext(particles, fields, LoadLibrary(), null);
            context.Cmd = cmd;
            context.Teams = teams;
            IReadOnlyList<SimPass> passes = copy.Passes;
            for (int i = 0; i < passes.Count; i++)
            {
                passes[i].Initialize(context);
            }

            int last = (int)Math.Round(seconds * fps, MidpointRounding.AwayFromZero);
            var wanted = new HashSet<int>();
            for (int i = 0; i < times.Length; i++)
            {
                int frame = (int)Math.Round(times[i] * fps, MidpointRounding.AwayFromZero);
                wanted.Add(frame);
                if (frame > 0)
                {
                    wanted.Add(frame - 1);
                }
            }

            var captured = new Dictionary<int, Shot>();
            float dt = copy.SimulationSpeed / fps;
            for (int frame = 1; frame <= last; frame++)
            {
                cmd.Clear();
                for (int i = 0; i < passes.Count; i++)
                {
                    passes[i].Execute(context, dt);
                }

                Graphics.ExecuteCommandBuffer(cmd);
                if (wanted.Contains(frame))
                {
                    captured[frame] = Capture(particles);
                }
            }

            var rows = new List<TexelRow>();
            for (int i = 0; i < times.Length; i++)
            {
                int frame = (int)Math.Round(times[i] * fps, MidpointRounding.AwayFromZero);
                Shot now = captured[frame];
                Shot before = captured[frame - 1];
                rows.Add(new TexelRow
                {
                    Texel = label,
                    Fps = fps,
                    Seed = seed,
                    Variant = variant,
                    Time = times[i],
                    Metrics = Measure(now.Position, now.Heading, before.Heading, now.Team),
                    Shape = MeasureShape(now.Position, now.Heading, now.Team),
                });
            }

            return rows;
        }
        finally
        {
            teams?.Dispose();
            cmd.Release();
            fields.Dispose();
            particles.Dispose();
            IReadOnlyList<SimPass> passes = copy.Passes;
            for (int i = 0; i < passes.Count; i++)
            {
                if (passes[i] is IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }

            UnityEngine.Object.DestroyImmediate(copy);
        }
    }

    private static string TexelToCsv(List<TexelRow> rows)
    {
        var text = new StringBuilder();
        text.AppendLine(
            "texel,fps,seed,variant,t,contact,enemy,flocks0,flocks1,flocks,pol,turn,turnSd," +
            "rhoMed,rhoP90,thinMed,fracThin,nThin,cells,axisHead,axisLine");
        for (int i = 0; i < rows.Count; i++)
        {
            TexelRow row = rows[i];
            Metrics metrics = row.Metrics;
            ShapeMetrics shape = row.Shape;
            text.Append(row.Texel);
            text.Append(',').Append(row.Fps.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(row.Seed.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(Name(row.Variant));
            text.Append(',').Append(row.Time.ToString("0.#", CultureInfo.InvariantCulture));
            text.Append(',').Append(Num(metrics.Contact));
            text.Append(',').Append(Num(metrics.Enemy));
            text.Append(',').Append(metrics.Flocks0.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(metrics.Flocks1.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(metrics.Flocks.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(Num(metrics.Pol));
            text.Append(',').Append(Num(metrics.Turn));
            text.Append(',').Append(Num(metrics.TurnSd));
            text.Append(',').Append(Num(shape.RhoMed));
            text.Append(',').Append(Num(shape.RhoP90));
            text.Append(',').Append(NumOpt(shape.ThinMed));
            text.Append(',').Append(NumOpt(shape.FracThin));
            text.Append(',').Append(shape.NThin.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(shape.Cells.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(Num(shape.AxisHead));
            text.Append(',').Append(NumOpt(shape.AxisLine));
            text.AppendLine();
        }

        return text.ToString();
    }

    private static string TexelToMarkdown(List<TexelRow> rows, double seconds)
    {
        var text = new StringBuilder();
        text.AppendLine("# Тексель 0,6 и 0,5 м");
        text.AppendLine();
        text.AppendLine(
            "Длительность прогона 15,1 с. K = 1 выставляет `RefreshInterval = 1` на экземпляре. " +
            "K = 3 оставляет значение ассета. Снимки uncapped, cap48 и поле при текселе 1 м не перезапускались. " +
            "Матрица заняла " +
            seconds.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " с.");
        text.AppendLine();
        text.AppendLine("Сводка по 5 seed: среднее, минимум, максимум. Строки по seed лежат в CSV. Вердикта нет.");
        text.AppendLine();
        text.AppendLine("| тексель | вариант | FPS | t, с | метрика | среднее | минимум | максимум |");
        text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- |");
        string[] labels = { "t06", "t05" };
        var variants = new[] { Variant.FieldK1, Variant.FieldK3 };
        int[] rates = { 30, 60 };
        double[] stamps = { 1.0, 2.0, 5.0, 10.0, 15.0 };
        string[] metrics =
        {
            "contact", "enemy", "flocks", "pol", "turn", "turnSd",
            "rhoMed", "rhoP90", "thinMed", "fracThin", "cells", "axisHead", "axisLine", "nThin",
        };
        for (int a = 0; a < labels.Length; a++)
        {
            for (int v = 0; v < variants.Length; v++)
            {
                for (int r = 0; r < rates.Length; r++)
                {
                    for (int s = 0; s < stamps.Length; s++)
                    {
                        for (int m = 0; m < metrics.Length; m++)
                        {
                            AppendTexelSummary(text, rows, labels[a], variants[v], rates[r], stamps[s], metrics[m]);
                        }
                    }
                }
            }
        }

        return text.ToString();
    }

    private static void AppendTexelSummary(
        StringBuilder text,
        List<TexelRow> rows,
        string label,
        Variant variant,
        int fps,
        double time,
        string metric)
    {
        double min = double.PositiveInfinity;
        double max = double.NegativeInfinity;
        double sum = 0.0;
        int count = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            TexelRow row = rows[i];
            if (row.Texel != label || row.Variant != variant || row.Fps != fps || Math.Abs(row.Time - time) > 1e-6)
            {
                continue;
            }

            if (!TryTexel(row, metric, out double value))
            {
                continue;
            }

            sum += value;
            if (value < min)
            {
                min = value;
            }

            if (value > max)
            {
                max = value;
            }

            count++;
        }

        text.Append("| ").Append(label);
        text.Append(" | ").Append(Name(variant));
        text.Append(" | ").Append(fps.ToString(CultureInfo.InvariantCulture));
        text.Append(" | ").Append(time.ToString("0.#", CultureInfo.InvariantCulture));
        text.Append(" | ").Append(metric);
        if (count == 0)
        {
            text.AppendLine(" | — | — | — |");
            return;
        }

        text.Append(" | ").Append(Comma(sum / count));
        text.Append(" | ").Append(Comma(min));
        text.Append(" | ").Append(Comma(max));
        text.AppendLine(" |");
    }

    private static bool TryTexel(TexelRow row, string metric, out double value)
    {
        Metrics behavior = row.Metrics;
        ShapeMetrics shape = row.Shape;
        switch (metric)
        {
            case "contact":
                value = behavior.Contact;
                return true;
            case "enemy":
                value = behavior.Enemy;
                return true;
            case "flocks":
                value = behavior.Flocks;
                return true;
            case "pol":
                value = behavior.Pol;
                return true;
            case "turn":
                value = behavior.Turn;
                return true;
            case "turnSd":
                value = behavior.TurnSd;
                return true;
            case "rhoMed":
                value = shape.RhoMed;
                return true;
            case "rhoP90":
                value = shape.RhoP90;
                return true;
            case "thinMed":
                value = shape.ThinMed ?? 0.0;
                return shape.ThinMed.HasValue;
            case "fracThin":
                value = shape.FracThin ?? 0.0;
                return shape.FracThin.HasValue;
            case "cells":
                value = shape.Cells;
                return true;
            case "axisHead":
                value = shape.AxisHead;
                return true;
            case "axisLine":
                value = shape.AxisLine ?? 0.0;
                return shape.AxisLine.HasValue;
            case "nThin":
                value = shape.NThin;
                return true;
            default:
                value = 0.0;
                return false;
        }
    }

    private enum Variant
    {
        Uncapped,
        Cap48,
        FieldK1,
        FieldK3,
    }

    private struct Shot
    {
        public Vector2[] Position;
        public Vector2[] Heading;
        public int[] Team;
    }

    internal struct Metrics
    {
        public double Contact;
        public double Enemy;
        public int Flocks0;
        public int Flocks1;
        public int Flocks;
        public double Pol;
        public double Turn;
        public double TurnSd;
    }

    private struct Sample
    {
        public int Fps;
        public int Seed;
        public Variant Variant;
        public double Time;
        public Metrics Metrics;
    }

    internal struct ShapeMetrics
    {
        public double RhoMed;
        public double RhoP90;
        public double? ThinMed;
        public double? FracThin;
        public double? WidthMed;
        public double? NnMed;
        public double? NnP05;
        public double Stack;
        public int NThin;
        public int Cells;
        public double AxisHead;
        public double? AxisLine;
    }

    private struct ShapeSample
    {
        public int Fps;
        public int Seed;
        public Variant Variant;
        public double Time;
        public ShapeMetrics Shape;
    }

    private struct TexelRow
    {
        public string Texel;
        public int Fps;
        public int Seed;
        public Variant Variant;
        public double Time;
        public Metrics Metrics;
        public ShapeMetrics Shape;
    }

    private struct PressRow
    {
        public string Kind;
        public int Fps;
        public int Seed;
        public double Time;
        public Metrics Metrics;
        public ShapeMetrics Shape;
    }

    private static bool WantsPressPicture(string kind)
    {
        return kind == "uncapped"
            || kind == "field-1m-K1"
            || kind == "press08-K1"
            || kind == "press10-K1"
            || kind == "press08-K3";
    }

    private static bool WantsPress2Picture(string kind)
    {
        return kind == "press-g25-K1" || kind == "press-mix-K1";
    }

    private static bool WantsG2Picture(string kind)
    {
        return kind == "g25-K3" || kind == "g25-u2r2-K3";
    }

    private static bool IsG2Kind(string kind)
    {
        return kind == "g25-K3" || kind == "g25-u2-K3" || kind == "g25-r2-K3" || kind == "g25-u2r2-K3";
    }

    private static string TempMeasureDir()
    {
        return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "p8-field-force"));
    }

    private static List<PressRow> RunPress(
        string kind, int fps, int seed, double seconds, double[] times, bool writePictures, string picturePrefix,
        string pictureCode = null, bool writeT15 = true)
    {
        string path = PressAssetPath(kind);
        EffectAsset copy = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<EffectAsset>(path));
        Assert.IsNotNull(copy, path);
        copy.name = "BehaviorProbePress_" + kind + "_" + fps + "_" + seed;
        ApplyPressKind(copy, kind);
        ParticleSet particles = new ParticleSet();
        FieldSet fields = new FieldSet();
        CommandBuffer cmd = new CommandBuffer { name = "BehaviorProbePress" };
        GraphicsBuffer teams = null;
        float savedWorld = probeWorld;
        try
        {
            probeWorld = TrySeparation(kind, out _, out _, out _, out float separationWorld)
                ? separationWorld
                : World;
            SwarmSource swarm = (SwarmSource)copy.ResolveSource();
            swarm.Seed = seed;
            swarm.Setup(particles);
            RegisterLikeWorld(particles, copy);
            Graphics.CopyBuffer(
                particles.Get(BuiltinAttributes.RestPosition),
                particles.Get(BuiltinAttributes.Position));
            fields.Allocate(copy.Fields, cmd);
            Graphics.ExecuteCommandBuffer(cmd);
            cmd.Clear();
            teams = new GraphicsBuffer(
                GraphicsBuffer.Target.Structured, TeamProfile.MaxTeams, TeamParams.Stride);
            TeamParams.Upload(teams, copy.Teams);
            SimContext context = new SimContext(particles, fields, LoadLibrary(), null);
            context.Cmd = cmd;
            context.Teams = teams;
            IReadOnlyList<SimPass> passes = copy.Passes;
            for (int i = 0; i < passes.Count; i++)
            {
                passes[i].Initialize(context);
            }

            int last = (int)Math.Round(seconds * fps, MidpointRounding.AwayFromZero);
            var wanted = new HashSet<int>();
            for (int i = 0; i < times.Length; i++)
            {
                int frame = (int)Math.Round(times[i] * fps, MidpointRounding.AwayFromZero);
                wanted.Add(frame);
                if (frame > 0)
                {
                    wanted.Add(frame - 1);
                }
            }

            var captured = new Dictionary<int, Shot>();
            float dt = copy.SimulationSpeed / fps;
            for (int frame = 1; frame <= last; frame++)
            {
                cmd.Clear();
                for (int i = 0; i < passes.Count; i++)
                {
                    passes[i].Execute(context, dt);
                }

                Graphics.ExecuteCommandBuffer(cmd);
                if (wanted.Contains(frame))
                {
                    captured[frame] = Capture(particles);
                }
            }

            var rows = new List<PressRow>();
            for (int i = 0; i < times.Length; i++)
            {
                int frame = (int)Math.Round(times[i] * fps, MidpointRounding.AwayFromZero);
                Shot now = captured[frame];
                Shot before = captured[frame - 1];
                rows.Add(new PressRow
                {
                    Kind = kind,
                    Fps = fps,
                    Seed = seed,
                    Time = times[i],
                    Metrics = Measure(now.Position, now.Heading, before.Heading, now.Team),
                    Shape = MeasureShape(now.Position, now.Heading, now.Team),
                });
                if (writePictures && (Math.Abs(times[i] - 10.0) < 1e-6 || Math.Abs(times[i] - 15.0) < 1e-6
                    || Math.Abs(times[i] - 5.0) < 1e-6))
                {
                    string stamp = times[i].ToString("0", CultureInfo.InvariantCulture);
                    bool g2Kind = IsG2Kind(kind);
                    bool smokePictures = picturePrefix == "smoke-" || picturePrefix == "smoke2-" || picturePrefix == "smokeg2-";
                    if (smokePictures && Math.Abs(times[i] - 5.0) > 1e-6)
                    {
                        continue;
                    }

                    if (!smokePictures && Math.Abs(times[i] - 5.0) < 1e-6)
                    {
                        continue;
                    }

                    if (!writeT15 && Math.Abs(times[i] - 15.0) < 1e-6)
                    {
                        continue;
                    }

                    string code = pictureCode
                        ?? (g2Kind
                            ? G2MeasureCode
                            : kind.StartsWith("press-g25", StringComparison.Ordinal)
                                || kind.StartsWith("press-mix", StringComparison.Ordinal)
                                ? Press2MeasureCode
                                : PressMeasureCode);
                    string stem = picturePrefix + code + "-" + kind + "-";
                    WriteFlockPng(stem + "world-t" + stamp + ".png", RenderWorldPng(now.Position, now.Team));
                    WriteFlockPng(stem + "zoom-t" + stamp + ".png", RenderZoomPng(now.Position, now.Team));
                }
            }

            return rows;
        }
        finally
        {
            probeWorld = savedWorld;
            teams?.Dispose();
            cmd.Release();
            fields.Dispose();
            particles.Dispose();
            IReadOnlyList<SimPass> passes = copy.Passes;
            for (int i = 0; i < passes.Count; i++)
            {
                if (passes[i] is IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }

            UnityEngine.Object.DestroyImmediate(copy);
        }
    }

    private static string PressAssetPath(string kind)
    {
        if (kind == "uncapped" || kind == "cap48")
        {
            return WalkPath;
        }

        if (kind == "field-1m-K1")
        {
            return FieldPath;
        }

        if (kind.StartsWith("press08", StringComparison.Ordinal))
        {
            return Press08Path;
        }

        if (kind.StartsWith("press10", StringComparison.Ordinal))
        {
            return Press10Path;
        }

        if (kind.StartsWith("press-g25", StringComparison.Ordinal) || IsG2Kind(kind))
        {
            return PressG25Path;
        }

        if (kind.StartsWith("press-mix", StringComparison.Ordinal))
        {
            return PressMixPath;
        }

        if (TrySeparation(kind, out _, out _, out _, out _))
        {
            return Press08Path;
        }

        throw new ArgumentException("unknown press kind: " + kind);
    }

    private static void ApplyPressKind(EffectAsset copy, string kind)
    {
        if (kind == "uncapped")
        {
            FindWalk(copy.Passes).MaxNeighbors = 0;
            return;
        }

        if (kind == "cap48")
        {
            Assert.AreEqual(48, FindWalk(copy.Passes).MaxNeighbors);
            return;
        }

        if (IsG2Kind(kind))
        {
            FieldNeighborCollectPass field = FindCollect(copy.Passes);
            Assert.AreEqual(3, field.RefreshInterval);
            FieldDensityPressurePass pressure = FindPressure(copy.Passes);
            pressure.GridUpdateInterval = kind.Contains("u2") ? 2 : 1;
            pressure.ForceInterleave = kind.Contains("r2") ? 2 : 1;
            return;
        }

        if (TrySeparation(kind, out _, out _, out _, out _))
        {
            ApplySeparation(copy, kind);
            return;
        }

        FieldNeighborCollectPass collect = FindCollect(copy.Passes);
        if (kind.EndsWith("-K1", StringComparison.Ordinal))
        {
            collect.RefreshInterval = 1;
            return;
        }

        Assert.AreEqual(3, collect.RefreshInterval);
    }

    /// <summary>
    /// S0.d: separation weight, pressure weight, and the stranger multiplier. Explicit.
    /// </summary>
    [Test]
    [Explicit]
    [Timeout(28800000)]
    public void SeparationMatrix3_FiveSeeds_EighteenVariants()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        AssertSeparationGrid(96f, 0.16f, 600);
        bool previous = SessionState.GetBool(MeasureOutput.SessionKey, false);
        SessionState.SetBool(MeasureOutput.SessionKey, true);
        var watch = Stopwatch.StartNew();
        try
        {
            RunSeparation3(watch);
        }
        finally
        {
            probeWorld = World;
            SessionState.SetBool(MeasureOutput.SessionKey, previous);
        }
    }

    private static void RunSeparation3(Stopwatch watch)
    {
        string hash = SeparationCodeHash();
        string temp = TempMeasureDir();
        Directory.CreateDirectory(temp);
        double[] times = { 1.0, 2.0, 5.0, 10.0, 15.0 };
        string[] batch = WeightStudyKinds();
        var all = new List<PressRow>();
        for (int k = 0; k < batch.Length; k++)
        {
            all.AddRange(RunSeparationKind(
                batch[k], 60, hash, temp, "sep3-partial-" + hash + "-", true, true, times, "img-sep3-"));
        }

        string[] shown = PickWeightPictures(all, batch);
        string pictureDir = MeasureOutput.DirectoryPath();
        for (int k = 0; k < batch.Length; k++)
        {
            if (Array.IndexOf(shown, batch[k]) >= 0)
            {
                continue;
            }

            File.Delete(Path.Combine(pictureDir, "img-sep3-" + hash + "-" + batch[k] + "-world-t15.png"));
            File.Delete(Path.Combine(pictureDir, "img-sep3-" + hash + "-" + batch[k] + "-zoom-t15.png"));
        }

        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "DOC", "MEASURE", "p8-field-force"));
        List<PressRow> prior = LoadCombinedPressCsv(Path.Combine(root, "sep-19d8346.csv"));
        prior.AddRange(LoadCombinedPressCsv(Path.Combine(root, "sep2-e06cdbf.csv")));
        watch.Stop();
        string dir = MeasureOutput.DirectoryPath();
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "sep3-" + hash + ".csv"), PressToCsv(all), new UTF8Encoding(false));
        string best = BestGroup2(all);
        File.WriteAllText(
            Path.Combine(dir, "sep3-" + hash + ".md"),
            Separation3ToMarkdown(all, prior, watch.Elapsed.TotalSeconds, hash, shown, best),
            new UTF8Encoding(false));
        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(Press08Path);
        Assert.AreEqual(1.2f, asset.Teams[0].SeparationWeight, 1e-4f);
        Assert.AreEqual(4f, asset.Teams[0].InterGroupSeparationMultiplier, 1e-4f);
        Assert.Pass(
            "seconds=" + watch.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) +
            " hash=" + hash +
            " best=" + best +
            " shown=" + string.Join(",", shown));
    }

    private static string[] WeightStudyKinds()
    {
        string[] sep = { "1p2", "1p8", "2p1", "3", "4p2", "6", "12" };
        string[] pressure = { "w2", "w1p2" };
        var names = new List<string> { "s0d-off-ws1p2-w0", "s0d-off-ws1p8-w0" };
        for (int i = 0; i < sep.Length; i++)
        {
            for (int j = 0; j < pressure.Length; j++)
            {
                names.Add("s0d-sep-ws" + sep[i] + "-" + pressure[j]);
            }
        }

        names.Add("s0d-sep-ws3-w2-i1");
        names.Add("s0d-sep-ws12-w2-i1");
        return names.ToArray();
    }

    private static string[] PickWeightPictures(List<PressRow> rows, string[] kinds)
    {
        var both = new List<string>();
        var stackOnly = new List<string>();
        var rest = new List<string>();
        for (int i = 0; i < kinds.Length; i++)
        {
            double stack = MeanKind(rows, kinds[i], 60, 10.0, "stack");
            double rho = MeanKind(rows, kinds[i], 60, 10.0, "rhoMed");
            if (stack <= 0.05 && rho <= 6.5)
            {
                both.Add(kinds[i]);
            }
            else if (stack <= 0.05)
            {
                stackOnly.Add(kinds[i]);
            }
            else
            {
                rest.Add(kinds[i]);
            }
        }

        both.Sort((a, b) => TurnOf(rows, a).CompareTo(TurnOf(rows, b)));
        stackOnly.Sort((a, b) => TurnOf(rows, a).CompareTo(TurnOf(rows, b)));
        rest.Sort((a, b) => MeanKind(rows, a, 60, 10.0, "stack").CompareTo(MeanKind(rows, b, 60, 10.0, "stack")));
        var picked = new List<string>();
        TakeNames(picked, both, 3);
        TakeNames(picked, stackOnly, 3);
        TakeNames(picked, rest, 3);
        return picked.ToArray();
    }

    private static void TakeNames(List<string> picked, List<string> source, int limit)
    {
        for (int i = 0; i < source.Count && picked.Count < limit; i++)
        {
            picked.Add(source[i]);
        }
    }

    private static double TurnOf(List<PressRow> rows, string kind)
    {
        double turn = MeanKind(rows, kind, 60, 15.0, "turn");
        return double.IsNaN(turn) ? double.PositiveInfinity : turn;
    }

    private static string BestGroup2(List<PressRow> rows)
    {
        var both = new List<string>();
        var all = new List<string>();
        string[] kinds = WeightStudyKinds();
        for (int i = 0; i < kinds.Length; i++)
        {
            if (!kinds[i].StartsWith("s0d-sep-", StringComparison.Ordinal) || kinds[i].EndsWith("-i1", StringComparison.Ordinal))
            {
                continue;
            }

            all.Add(kinds[i]);
            double stack = MeanKind(rows, kinds[i], 60, 10.0, "stack");
            double rho = MeanKind(rows, kinds[i], 60, 10.0, "rhoMed");
            if (stack <= 0.05 && rho <= 6.5)
            {
                both.Add(kinds[i]);
            }
        }

        if (both.Count > 0)
        {
            both.Sort((a, b) => TurnOf(rows, a).CompareTo(TurnOf(rows, b)));
            return both[0];
        }

        all.Sort((a, b) => MeanKind(rows, a, 60, 10.0, "stack").CompareTo(MeanKind(rows, b, 60, 10.0, "stack")));
        return all[0];
    }

    private static string Separation3ToMarkdown(
        List<PressRow> rows, List<PressRow> prior, double seconds, string hash, string[] shown, string best)
    {
        var text = new StringBuilder();
        text.AppendLine("# S0.d, веса разделения и давление h016-w2-g5");
        text.AppendLine();
        text.AppendLine(
            "Длительность 15,1 с, 60 кадр/с, seed 1…5. Мир 96 м, диски R 9,6, центры ±17,07, 2×1500. " +
            "Давление h = 0,16, G0 = 5, интервалы 1/1, Jitter включён. " +
            "Матрица заняла " + seconds.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') +
            " с. Хеш кода `" + hash + "`. Строки сравнения без перезапуска.");
        text.AppendLine();
        text.AppendLine(
            "Веса на экземпляре `EffectAsset.Teams`: `SeparationWeight` → `Weights.x` полевой силы, " +
            "`InterGroupSeparationMultiplier` → `Radii.w` (потенциал поля `phi = своя + Radii.w·чужая` и `WeightedRho` давления). " +
            "`FieldEps` = 0,001, `FieldRt` = R / тексель сбора = 3 / 1 = 3. " +
            "Знаменатель потенциала в коде `R² + FieldEps`, в ADR-065 §2.6 записан `R²`. Обе команды получают один и тот же вес.");
        text.AppendLine();
        double uncappedRho = MeanKind(prior, "uncapped", 60, 10.0, "rhoMed");
        double off12 = MeanKind(rows, "s0d-off-ws1p2-w0", 60, 10.0, "rhoMed");
        double off18 = MeanKind(rows, "s0d-off-ws1p8-w0", 60, 10.0, "rhoMed");
        text.Append("Ожидание §2.6 по `rhoMed` на t = 10 с, `uncapped` ").Append(Comma(uncappedRho)).Append(": ");
        text.Append("`ws1p2` ").Append(Comma(off12)).Append(off12 > uncappedRho ? " выше" : " не выше");
        text.Append(", `ws1p8` ").Append(Comma(off18)).Append(", разница ").Append(Comma(off18 - uncappedRho)).AppendLine(".");
        text.AppendLine();
        text.AppendLine(
            "| вариант | stack | nnP05 | nnMed | widthMed | cells | rhoMed | contact | enemy | flocks5 | flocks10 | turn | turn×FPS | порог |");
        text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
        string[] fresh = QuietNames(rows);
        for (int i = 0; i < fresh.Length; i++)
        {
            AppendWeightRow(text, rows, fresh[i], false);
        }

        string[] compared = { "cap48", "uncapped", "h016-w2-g5", "h020-w2-g5" };
        for (int i = 0; i < compared.Length; i++)
        {
            AppendWeightRow(text, prior, compared[i], true);
        }

        text.AppendLine();
        text.Append("t15: ");
        for (int i = 0; i < shown.Length; i++)
        {
            if (i > 0)
            {
                text.Append(", ");
            }

            text.Append(shown[i]);
            if (!PassesWeightGate(rows, shown[i]))
            {
                text.Append(" (порог не пройден)");
            }
        }

        text.AppendLine(".");
        text.Append("Лучший группы 2: ").Append(best).AppendLine(".");
        text.AppendLine("Контроль владельца: `s0d-sep-ws12-w2`. Вердикта нет.");
        return text.ToString();
    }

    private static bool PassesWeightGate(List<PressRow> rows, string kind)
    {
        return MeanKind(rows, kind, 60, 10.0, "stack") <= 0.05
            && MeanKind(rows, kind, 60, 10.0, "rhoMed") <= 6.5;
    }

    private static void AppendWeightRow(StringBuilder text, List<PressRow> rows, string kind, bool prior)
    {
        text.Append("| ").Append(kind);
        if (prior)
        {
            text.Append(" (ранее)");
        }

        text.Append(" | ").Append(Comma(MeanKind(rows, kind, 60, 10.0, "stack")));
        text.Append(" | ").Append(Comma(MeanKind(rows, kind, 60, 10.0, "nnP05")));
        text.Append(" | ").Append(Comma(MeanKind(rows, kind, 60, 10.0, "nnMed")));
        text.Append(" | ").Append(Comma(MeanKind(rows, kind, 60, 10.0, "widthMed")));
        text.Append(" | ").Append(Comma(MeanKind(rows, kind, 60, 10.0, "cells")));
        text.Append(" | ").Append(Comma(MeanKind(rows, kind, 60, 10.0, "rhoMed")));
        text.Append(" | ").Append(Comma(MeanKind(rows, kind, 60, 5.0, "contact")));
        text.Append(" | ").Append(Comma(MeanKind(rows, kind, 60, 5.0, "enemy")));
        text.Append(" | ").Append(Comma(MeanKind(rows, kind, 60, 5.0, "flocks")));
        text.Append(" | ").Append(Comma(MeanKind(rows, kind, 60, 10.0, "flocks")));
        double turn = MeanKind(rows, kind, 60, 15.0, "turn");
        text.Append(" | ").Append(Comma(turn));
        text.Append(" | ").Append(Comma(turn * 60.0));
        text.Append(" | ").Append(PassesWeightGate(rows, kind) ? "да" : "нет");
        text.AppendLine(" |");
    }

    private static void RunSeparation2(Stopwatch watch)
    {
        string hash = SeparationCodeHash();
        string temp = TempMeasureDir();
        Directory.CreateDirectory(temp);
        double[] times = { 1.0, 2.0, 5.0, 10.0, 15.0 };
        string[] batch =
        {
            "h016-w12-g5", "h016-w12-g10", "h016-w2-g5", "h016-w2-g10",
            "h020-w12-g5", "h020-w12-g10", "h020-w2-g5", "h020-w2-g10",
            "h016-w2-g25-nojit", "h016-w12-g25-nojit",
        };
        var all = new List<PressRow>();
        for (int k = 0; k < batch.Length; k++)
        {
            all.AddRange(RunSeparationKind(
                batch[k], 60, hash, temp, "sep2-partial-" + hash + "-", true, true, times, "img-sep2-"));
        }

        string[] quiet = QuietestTurn(all, batch, 3);
        string pictureDir = MeasureOutput.DirectoryPath();
        for (int k = 0; k < batch.Length; k++)
        {
            if (Array.IndexOf(quiet, batch[k]) >= 0)
            {
                continue;
            }

            File.Delete(Path.Combine(pictureDir, "img-sep2-" + hash + "-" + batch[k] + "-world-t15.png"));
            File.Delete(Path.Combine(pictureDir, "img-sep2-" + hash + "-" + batch[k] + "-zoom-t15.png"));
        }

        string previousCsv = Path.GetFullPath(Path.Combine(
            Application.dataPath, "..", "DOC", "MEASURE", "p8-field-force", "sep-19d8346.csv"));
        List<PressRow> prior = LoadCombinedPressCsv(previousCsv);
        watch.Stop();
        string dir = MeasureOutput.DirectoryPath();
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "sep2-" + hash + ".csv"), PressToCsv(all), new UTF8Encoding(false));
        File.WriteAllText(
            Path.Combine(dir, "sep2-" + hash + ".md"),
            Separation2ToMarkdown(all, prior, watch.Elapsed.TotalSeconds, hash, quiet),
            new UTF8Encoding(false));
        Assert.Pass(
            "seconds=" + watch.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) +
            " hash=" + hash +
            " quiet=" + string.Join(",", quiet));
    }

    private static string[] QuietestTurn(List<PressRow> rows, string[] kinds, int count)
    {
        var eligible = new List<string>();
        for (int i = 0; i < kinds.Length; i++)
        {
            double stack = MeanKind(rows, kinds[i], 60, 10.0, "stack");
            if (stack <= 0.05)
            {
                eligible.Add(kinds[i]);
            }
        }

        eligible.Sort((a, b) =>
        {
            double left = MeanKind(rows, a, 60, 15.0, "turn");
            double right = MeanKind(rows, b, 60, 15.0, "turn");
            if (double.IsNaN(left))
            {
                left = double.PositiveInfinity;
            }

            if (double.IsNaN(right))
            {
                right = double.PositiveInfinity;
            }

            return left.CompareTo(right);
        });
        int n = Math.Min(count, eligible.Count);
        var picked = new string[n];
        for (int i = 0; i < n; i++)
        {
            picked[i] = eligible[i];
        }

        return picked;
    }

    private static List<PressRow> LoadCombinedPressCsv(string path)
    {
        var rows = new List<PressRow>();
        string[] lines = File.ReadAllLines(path);
        for (int i = 1; i < lines.Length; i++)
        {
            if (TryParsePressCsvLine(lines[i], out PressRow row))
            {
                rows.Add(row);
            }
        }

        return rows;
    }

    private static string Separation2ToMarkdown(
        List<PressRow> rows, List<PressRow> prior, double seconds, string hash, string[] quiet)
    {
        var text = new StringBuilder();
        text.AppendLine("# S0.c, G0 5 и 10, тексели 0,16 и 0,2, два прогона без Jitter");
        text.AppendLine();
        text.AppendLine(
            "Длительность 15,1 с, 60 кадр/с, seed 1…5. h = 0,2 на мире 90 м (450 ячеек). " +
            "h = 0,16 на мире 96 м, диски × 96/90. Интервалы 1/1, `RefreshInterval` 3. " +
            "Матрица заняла " + seconds.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') +
            " с. Хеш кода `" + hash + "`. Строки сравнения взяты из sep-19d8346.csv без перезапуска.");
        text.AppendLine();
        text.AppendLine(
            "| вариант | stack | nnP05 | nnMed | widthMed | cells | rhoMed | contact | enemy | flocks | turn | turnSd | turn/droplet | turn/cap48 | turn×FPS | ориентир §5 |");
        text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
        double dropletTurn = MeanKind(prior, "h025-w08-g25", 60, 15.0, "turn");
        double capTurn = MeanKind(prior, "cap48", 60, 15.0, "turn");
        string[] fresh = QuietNames(rows);
        for (int i = 0; i < fresh.Length; i++)
        {
            AppendSeparation2Gate(text, rows, fresh[i], dropletTurn, capTurn, false);
        }

        string[] compared = { "h025-w08-g25", "uncapped", "cap48", "h016-w2-g25", "h016-w12-g25" };
        for (int i = 0; i < compared.Length; i++)
        {
            AppendSeparation2Gate(text, prior, compared[i], dropletTurn, capTurn, true);
        }

        text.AppendLine();
        text.Append("Три наименьших `turn` при `stack` ≤ 0,05 (t15): ");
        text.AppendLine(quiet.Length == 0 ? "нет таких." : string.Join(", ", quiet) + ".");
        text.AppendLine();
        text.AppendLine("Ориентир — вторая редакция ADR-065 §5. Вердикта нет.");
        return text.ToString();
    }

    private static string[] QuietNames(List<PressRow> rows)
    {
        var names = new List<string>();
        for (int i = 0; i < rows.Count; i++)
        {
            if (!names.Contains(rows[i].Kind))
            {
                names.Add(rows[i].Kind);
            }
        }

        return names.ToArray();
    }

    private static void AppendSeparation2Gate(
        StringBuilder text, List<PressRow> rows, string kind, double dropletTurn, double capTurn, bool prior)
    {
        double stack = MeanKind(rows, kind, 60, 10.0, "stack");
        double nnP05 = MeanKind(rows, kind, 60, 10.0, "nnP05");
        double nnMed = MeanKind(rows, kind, 60, 10.0, "nnMed");
        double width = MeanKind(rows, kind, 60, 10.0, "widthMed");
        double cells = MeanKind(rows, kind, 60, 10.0, "cells");
        double rho = MeanKind(rows, kind, 60, 10.0, "rhoMed");
        double contact = MeanKind(rows, kind, 60, 5.0, "contact");
        double enemy = MeanKind(rows, kind, 60, 5.0, "enemy");
        double flocks = MeanKind(rows, kind, 60, 5.0, "flocks");
        double turn = MeanKind(rows, kind, 60, 15.0, "turn");
        double turnSd = MeanKind(rows, kind, 60, 15.0, "turnSd");
        bool gate = stack <= 0.05 && nnP05 >= 0.05 && nnMed >= 0.20
            && contact <= 15.0 && enemy <= 2.0 && flocks <= 8.0;
        text.Append("| ").Append(kind);
        if (prior)
        {
            text.Append(" (sep-19d8346)");
        }

        text.Append(" | ").Append(Comma(stack));
        text.Append(" | ").Append(Comma(nnP05));
        text.Append(" | ").Append(Comma(nnMed));
        text.Append(" | ").Append(Comma(width));
        text.Append(" | ").Append(Comma(cells));
        text.Append(" | ").Append(Comma(rho));
        text.Append(" | ").Append(Comma(contact));
        text.Append(" | ").Append(Comma(enemy));
        text.Append(" | ").Append(Comma(flocks));
        text.Append(" | ").Append(Comma(turn));
        text.Append(" | ").Append(Comma(turnSd));
        text.Append(" | ").Append(dropletTurn == 0.0 || double.IsNaN(dropletTurn) ? "" : Comma(turn / dropletTurn));
        text.Append(" | ").Append(capTurn == 0.0 || double.IsNaN(capTurn) ? "" : Comma(turn / capTurn));
        text.Append(" | ").Append(Comma(turn * 60.0));
        text.Append(" | ").Append(gate ? "да" : "нет");
        text.AppendLine(" |");
    }

    private static string[] SeparationKindList()
    {
        return new[]
        {
            "h025-w08-g25", "h025-w12-g25", "h025-w2-g25", "h025-w12-g100",
            "h016-w08-g25", "h016-w12-g25", "h016-w2-g25", "h016-w12-g100",
            "h0125-w08-g25", "h0125-w12-g25", "h0125-w2-g25", "h0125-w12-g100",
        };
    }

    private static bool TrySeparation(string kind, out float texel, out float weight, out float g0, out float world)
    {
        texel = 0.25f;
        weight = 0.8f;
        g0 = 25f;
        world = 90f;
        if (kind.StartsWith("s0d-", StringComparison.Ordinal))
        {
            return ParseWeightStudy(kind, out texel, out weight, out g0, out world);
        }

        switch (kind)
        {
            case "h025-w08-g25":
                return true;
            case "h025-w12-g25":
                weight = 1.2f;
                return true;
            case "h025-w2-g25":
                weight = 2f;
                return true;
            case "h025-w12-g100":
                weight = 1.2f;
                g0 = 100f;
                return true;
            case "h016-w08-g25":
                texel = 0.16f;
                world = 96f;
                return true;
            case "h016-w12-g25":
                texel = 0.16f;
                weight = 1.2f;
                world = 96f;
                return true;
            case "h016-w2-g25":
                texel = 0.16f;
                weight = 2f;
                world = 96f;
                return true;
            case "h016-w12-g100":
                texel = 0.16f;
                weight = 1.2f;
                g0 = 100f;
                world = 96f;
                return true;
            case "h0125-w08-g25":
                texel = 0.125f;
                return true;
            case "h0125-w12-g25":
                texel = 0.125f;
                weight = 1.2f;
                return true;
            case "h0125-w2-g25":
                texel = 0.125f;
                weight = 2f;
                return true;
            case "h0125-w12-g100":
                texel = 0.125f;
                weight = 1.2f;
                g0 = 100f;
                return true;
            case "h016-w12-g5":
                texel = 0.16f;
                weight = 1.2f;
                g0 = 5f;
                world = 96f;
                return true;
            case "h016-w12-g10":
                texel = 0.16f;
                weight = 1.2f;
                g0 = 10f;
                world = 96f;
                return true;
            case "h016-w2-g5":
                texel = 0.16f;
                weight = 2f;
                g0 = 5f;
                world = 96f;
                return true;
            case "h016-w2-g10":
                texel = 0.16f;
                weight = 2f;
                g0 = 10f;
                world = 96f;
                return true;
            case "h020-w12-g5":
                texel = 0.2f;
                weight = 1.2f;
                g0 = 5f;
                return true;
            case "h020-w12-g10":
                texel = 0.2f;
                weight = 1.2f;
                g0 = 10f;
                return true;
            case "h020-w2-g5":
                texel = 0.2f;
                weight = 2f;
                g0 = 5f;
                return true;
            case "h020-w2-g10":
                texel = 0.2f;
                weight = 2f;
                g0 = 10f;
                return true;
            case "h016-w2-g25-nojit":
                texel = 0.16f;
                weight = 2f;
                world = 96f;
                return true;
            case "h016-w12-g25-nojit":
                texel = 0.16f;
                weight = 1.2f;
                world = 96f;
                return true;
            default:
                return false;
        }
    }

    private static void ApplySeparation(EffectAsset copy, string kind)
    {
        Assert.IsTrue(TrySeparation(kind, out float texel, out float weight, out float g0, out float world));
        float half = world * 0.5f;
        var extents = new Vector3(half, 0f, half);
        FieldNeighborCollectPass collect = FindCollect(copy.Passes);
        Assert.AreEqual(3, collect.RefreshInterval);
        Assert.AreEqual(1f, collect.TexelSize, 1e-5f);
        collect.Extents = extents;
        FindFieldForce(copy.Passes).Extents = extents;
        FieldDensityPressurePass pressure = FindPressure(copy.Passes);
        pressure.Extents = extents;
        pressure.PressureTexel = texel;
        pressure.Weight = weight;
        pressure.G0 = g0;
        pressure.GridUpdateInterval = 1;
        pressure.ForceInterleave = 1;
        pressure.Jitter = !kind.EndsWith("-nojit", StringComparison.Ordinal);
        pressure.JitterSeed = 1;
        FindBox(copy.Passes).Extents = extents;
        float scale = world / 90f;
        SwarmSource swarm = (SwarmSource)copy.ResolveSource();
        Assert.AreEqual(2, swarm.Spawns.Count);
        swarm.Spawns[0].Radius = 9f * scale;
        swarm.Spawns[1].Radius = 9f * scale;
        swarm.Spawns[0].Center = new Vector2(-16f * scale, 0f);
        swarm.Spawns[1].Center = new Vector2(16f * scale, 0f);
        Assert.AreEqual(1500, swarm.Spawns[0].Count);
        Assert.AreEqual(1500, swarm.Spawns[1].Count);
        if (kind.StartsWith("s0d-", StringComparison.Ordinal))
        {
            ApplyWeightStudyTeams(copy, kind);
        }
    }

    private static bool ParseWeightStudy(string kind, out float texel, out float weight, out float g0, out float world)
    {
        texel = 0.16f;
        g0 = 5f;
        world = 96f;
        weight = 0f;
        string body = kind;
        if (body.EndsWith("-i1", StringComparison.Ordinal))
        {
            body = body.Substring(0, body.Length - 3);
        }

        string[] parts = body.Split('-');
        if (parts.Length != 4 || parts[0] != "s0d" || (parts[1] != "off" && parts[1] != "sep"))
        {
            return false;
        }

        if (!parts[2].StartsWith("ws", StringComparison.Ordinal) || !parts[3].StartsWith("w", StringComparison.Ordinal))
        {
            return false;
        }

        weight = DecodeStudyToken(parts[3].Substring(1));
        return true;
    }

    private static void ApplyWeightStudyTeams(EffectAsset copy, string kind)
    {
        bool strangers = kind.EndsWith("-i1", StringComparison.Ordinal);
        string body = strangers ? kind.Substring(0, kind.Length - 3) : kind;
        string[] parts = body.Split('-');
        float separation = DecodeStudyToken(parts[2].Substring(2));
        float inter = strangers ? 1f : 4f;
        IReadOnlyList<TeamProfile> teams = copy.Teams;
        Assert.AreEqual(2, teams.Count, kind);
        for (int i = 0; i < teams.Count; i++)
        {
            TeamProfile profile = teams[i];
            Assert.AreEqual(0.8f, profile.AlignmentWeight, 1e-4f, kind);
            Assert.AreEqual(0.6f, profile.CohesionWeight, 1e-4f, kind);
            Assert.AreEqual(3f, profile.SeparationRadius, 1e-4f, kind);
            Assert.AreEqual(3f, profile.AlignmentRadius, 1e-4f, kind);
            Assert.AreEqual(3f, profile.CohesionRadius, 1e-4f, kind);
            profile.SeparationWeight = separation;
            profile.InterGroupSeparationMultiplier = inter;
        }
    }

    private static float DecodeStudyToken(string token)
    {
        return float.Parse(token.Replace('p', '.'), CultureInfo.InvariantCulture);
    }

    private static void AssertSeparationGrid(float world, float texel, int cells)
    {
        SpatialHashLayout layout = SpatialHashSet.ComputeLayout(
            Vector3.zero, new Vector3(world * 0.5f, 0f, world * 0.5f), texel);
        Assert.AreEqual(cells, layout.Resolution.x, texel + " on " + world);
        Assert.AreEqual(cells, layout.Resolution.y);
        Assert.AreEqual(texel, layout.CellSize.x, 1e-5f);
    }

    private static List<PressRow> RunSeparationKind(
        string kind, int fps, string hash, string temp, string stem, bool pictures, bool writeT15, double[] times,
        string picturePrefix = "img-sep-")
    {
        List<PressRow> loaded = LoadPressPartialsWithStem(temp, new[] { kind }, stem);
        if (loaded.Count >= 25)
        {
            UnityEngine.Debug.Log("sep resume " + kind + " fps " + fps + " rows " + loaded.Count);
            return loaded;
        }

        UnityEngine.Debug.Log("sep run " + kind + " fps " + fps);
        var rows = new List<PressRow>();
        for (int seed = 1; seed <= 5; seed++)
        {
            rows.AddRange(RunPress(
                kind, fps, seed, 15.1, times, pictures && seed == 1, picturePrefix, hash, writeT15));
        }

        Directory.CreateDirectory(temp);
        File.WriteAllText(Path.Combine(temp, stem + kind + ".csv"), PressToCsv(rows), new UTF8Encoding(false));
        return rows;
    }

    private static double MeanKind(List<PressRow> rows, string kind, int fps, double time, string metric)
    {
        double sum = 0.0;
        int count = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            PressRow row = rows[i];
            if (row.Kind != kind || row.Fps != fps || Math.Abs(row.Time - time) > 1e-6)
            {
                continue;
            }

            if (!TryPress(row, metric, out double value))
            {
                continue;
            }

            sum += value;
            count++;
        }

        return count == 0 ? double.NaN : sum / count;
    }

    private static string[] LargestNnMed(List<PressRow> rows, string[] kinds, int fps, int count)
    {
        var ranked = new List<string>(kinds);
        ranked.Sort((a, b) =>
        {
            double left = MeanKind(rows, a, fps, 10.0, "nnMed");
            double right = MeanKind(rows, b, fps, 10.0, "nnMed");
            if (double.IsNaN(left))
            {
                left = double.NegativeInfinity;
            }

            if (double.IsNaN(right))
            {
                right = double.NegativeInfinity;
            }

            return right.CompareTo(left);
        });
        var top = new string[count];
        for (int i = 0; i < count; i++)
        {
            top[i] = ranked[i];
        }

        return top;
    }

    private static string[] SeparationFinalists(List<PressRow> rows, int fps)
    {
        string[] kinds = SeparationKindList();
        double dropletTurn = MeanKind(rows, "h025-w08-g25", fps, 15.0, "turn");
        var passed = new List<string>();
        for (int i = 0; i < kinds.Length; i++)
        {
            double flocks = MeanKind(rows, kinds[i], fps, 5.0, "flocks");
            double enemy = MeanKind(rows, kinds[i], fps, 5.0, "enemy");
            double turn = MeanKind(rows, kinds[i], fps, 15.0, "turn");
            if (flocks <= 8.0 && enemy <= 2.0 && turn <= 2.0 * dropletTurn)
            {
                passed.Add(kinds[i]);
            }
        }

        if (passed.Count == 0)
        {
            string best = kinds[0];
            double bestStack = double.PositiveInfinity;
            for (int i = 0; i < kinds.Length; i++)
            {
                double stack = MeanKind(rows, kinds[i], fps, 10.0, "stack");
                if (stack < bestStack)
                {
                    bestStack = stack;
                    best = kinds[i];
                }
            }

            return new[] { best };
        }

        string[] ranked = LargestNnMed(rows, passed.ToArray(), fps, Math.Min(2, passed.Count));
        return ranked;
    }

    private static string SeparationToMarkdown(
        List<PressRow> rows, double seconds, string hash, string[] top, string[] finalists)
    {
        var text = new StringBuilder();
        text.AppendLine("# Развёртка текселя и давления, малая сцена");
        text.AppendLine();
        text.AppendLine(
            "Длительность 15,1 с. Основа `Boids_hash_2teams_field_press08`, параметры на экземпляре. " +
            "Мир 90 м, диски R 9 м, центры ±16: тексели 0,25 (360) и 0,125 (720). " +
            "Тексель 0,16: мир 96 м (600), диски × 96/90, радиус 9,6 м, центры ±17,0667 м, по-прежнему 2 × 1500. " +
            "Плотность спавна около 5,89 на м² при R 9 и около 5,18 при R 9,6. " +
            "`GridUpdateInterval` 1, `ForceInterleave` 1, Jitter, `JitterSeed` 1. Грубое поле 1 м, `RefreshInterval` 3. " +
            "Матрица заняла " + seconds.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " с. " +
            "Хеш кода `" + hash + "`.");
        text.AppendLine();
        text.AppendLine(
            "Сводка по seed, у которых метрика определена. `seedsWithData` — их число. Пустая сводка — прочерк.");
        text.AppendLine();
        text.AppendLine("| вариант | FPS | t, с | метрика | среднее | минимум | максимум | seedsWithData |");
        text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- |");
        string[] metrics =
        {
            "contact", "enemy", "flocks", "pol", "turn", "turnSd",
            "rhoMed", "rhoP90", "thinMed", "fracThin", "cells", "axisHead", "axisLine",
            "nThin", "widthMed", "nnMed", "nnP05", "stack",
        };
        string[] kinds = SeparationKindList();
        var listed = new List<string>(kinds) { "uncapped", "cap48" };
        int[] rates = { 60, 30 };
        double[] stamps = { 1.0, 2.0, 5.0, 10.0, 15.0 };
        for (int k = 0; k < listed.Count; k++)
        {
            for (int r = 0; r < rates.Length; r++)
            {
                for (int s = 0; s < stamps.Length; s++)
                {
                    for (int m = 0; m < metrics.Length; m++)
                    {
                        AppendPressSummary(text, rows, listed[k], rates[r], stamps[s], metrics[m]);
                    }
                }
            }
        }

        text.AppendLine();
        text.AppendLine(
            "Ориентир ADR-065 §5 на 60 кадр/с: `stack`, `nnP05`, `nnMed`, `widthMed`, `cells` при t = 10 с; " +
            "`contact`, `enemy`, `flocks` при t = 5 с; `turn`, `turnSd` при t = 15 с. " +
            "`turn/droplet` — отношение к `h025-w08-g25`. Столбец «ориентир» сравнивает числа с порогами §5.");
        text.AppendLine();
        text.AppendLine(
            "| вариант | stack | nnP05 | nnMed | widthMed | cells | contact | enemy | flocks | turn | turnSd | turn/droplet | ориентир |");
        text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
        double dropletTurn = MeanKind(rows, "h025-w08-g25", 60, 15.0, "turn");
        for (int i = 0; i < kinds.Length; i++)
        {
            AppendSeparationGate(text, rows, kinds[i], dropletTurn);
        }

        text.AppendLine();
        text.Append("Четыре наибольших `nnMed` при t = 10 с, 60 кадр/с: ");
        text.AppendLine(string.Join(", ", top) + ".");
        text.Append("Финалисты: ");
        text.AppendLine(string.Join(", ", finalists) + ".");
        text.AppendLine();
        text.AppendLine("Строки по seed лежат в CSV. Вердикта нет.");
        return text.ToString();
    }

    private static void AppendSeparationGate(StringBuilder text, List<PressRow> rows, string kind, double dropletTurn)
    {
        double stack = MeanKind(rows, kind, 60, 10.0, "stack");
        double nnP05 = MeanKind(rows, kind, 60, 10.0, "nnP05");
        double nnMed = MeanKind(rows, kind, 60, 10.0, "nnMed");
        double width = MeanKind(rows, kind, 60, 10.0, "widthMed");
        double cells = MeanKind(rows, kind, 60, 10.0, "cells");
        double contact = MeanKind(rows, kind, 60, 5.0, "contact");
        double enemy = MeanKind(rows, kind, 60, 5.0, "enemy");
        double flocks = MeanKind(rows, kind, 60, 5.0, "flocks");
        double turn = MeanKind(rows, kind, 60, 15.0, "turn");
        double turnSd = MeanKind(rows, kind, 60, 15.0, "turnSd");
        bool gate = stack <= 0.02 && nnP05 >= 0.10 && nnMed >= 0.30
            && contact <= 15.0 && enemy <= 2.0 && flocks <= 8.0;
        text.Append("| ").Append(kind);
        text.Append(" | ").Append(Comma(stack));
        text.Append(" | ").Append(Comma(nnP05));
        text.Append(" | ").Append(Comma(nnMed));
        text.Append(" | ").Append(Comma(width));
        text.Append(" | ").Append(Comma(cells));
        text.Append(" | ").Append(Comma(contact));
        text.Append(" | ").Append(Comma(enemy));
        text.Append(" | ").Append(Comma(flocks));
        text.Append(" | ").Append(Comma(turn));
        text.Append(" | ").Append(Comma(turnSd));
        text.Append(" | ").Append(dropletTurn == 0.0 || double.IsNaN(dropletTurn) ? "" : Comma(turn / dropletTurn));
        text.Append(" | ").Append(gate ? "да" : "нет");
        text.AppendLine(" |");
    }

    private static string SeparationCodeHash()
    {
        try
        {
            var start = new ProcessStartInfo
            {
                FileName = "git",
                Arguments = "rev-parse --short=7 HEAD",
                WorkingDirectory = Path.GetFullPath(Path.Combine(Application.dataPath, "..")),
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using (Process process = Process.Start(start))
            {
                string hash = process.StandardOutput.ReadToEnd().Trim();
                process.WaitForExit();
                if (process.ExitCode == 0 && hash.Length >= 7)
                {
                    return hash.Substring(0, 7);
                }
            }
        }
        catch (Exception)
        {
        }

        return "unknown";
    }

    private static void WritePressPartial(string kind, List<PressRow> rows, string dir, string prefix)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, prefix + "press-partial-" + PressMeasureCode + "-" + kind + ".csv");
        File.WriteAllText(path, PressToCsv(rows), new UTF8Encoding(false));
    }

    private static void WriteG2Partial(string kind, List<PressRow> rows, string dir, string prefix)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, prefix + "g2-partial-" + G2MeasureCode + "-" + kind + ".csv");
        File.WriteAllText(path, PressToCsv(rows), new UTF8Encoding(false));
    }

    private static List<PressRow> LoadG2Partials(string dir, string[] kinds)
    {
        return LoadPressPartialsWithStem(dir, kinds, "g2-partial-" + G2MeasureCode + "-");
    }

    private static string G2ToMarkdown(
        List<PressRow> rows, double seconds, string[] kinds, int[] rates, double[] stamps)
    {
        var text = new StringBuilder();
        text.AppendLine("# Давление с пониженной частотой, малая сцена");
        text.AppendLine();
        text.AppendLine(
            "Длительность прогона 15,1 с. База — прежний droplet `press_g25`, K = 3. " +
            "`u2` ставит `GridUpdateInterval = 2`, `r2` ставит `ForceInterleave = 2`, на копии в памяти. " +
            "Матрица заняла " +
            seconds.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " с. " +
            "Прежний droplet: [press2-8213b0d.md](press2-8213b0d.md).");
        text.AppendLine();
        text.AppendLine(
            "Сводка по seed, у которых метрика определена. `seedsWithData` — их число. " +
            "Пустая сводка — прочерк.");
        text.AppendLine();
        text.AppendLine("| вариант | FPS | t, с | метрика | среднее | минимум | максимум | seedsWithData |");
        text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- |");
        string[] metrics =
        {
            "contact", "enemy", "flocks", "pol", "turn", "turnSd",
            "rhoMed", "rhoP90", "thinMed", "fracThin", "cells", "axisHead", "axisLine",
            "nThin", "widthMed", "nnMed", "nnP05", "stack",
        };
        for (int k = 0; k < kinds.Length; k++)
        {
            for (int r = 0; r < rates.Length; r++)
            {
                for (int s = 0; s < stamps.Length; s++)
                {
                    for (int m = 0; m < metrics.Length; m++)
                    {
                        AppendPressSummary(text, rows, kinds[k], rates[r], stamps[s], metrics[m]);
                    }
                }
            }
        }

        text.AppendLine();
        text.AppendLine("Гейт Б при t = 5 с (`contact`, `enemy`, `flocks`), без вердикта.");
        text.AppendLine();
        text.AppendLine("| вариант | FPS | contact | enemy | flocks |");
        text.AppendLine("| --- | --- | --- | --- | --- |");
        for (int k = 0; k < kinds.Length; k++)
        {
            for (int r = 0; r < rates.Length; r++)
            {
                AppendPressGate(text, rows, kinds[k], rates[r]);
            }
        }

        text.AppendLine();
        text.AppendLine(
            "Модель numpy, 5 seed, 15 с (`upd2` — сетка давления раз в 2 кадра, `rr2` — сила для половины частиц). " +
            "В `model-shape-check/README.md` раздела 2026-11-19 нет; числа ниже — цитата ТЗ G2: " +
            "толщина 0,70–0,74 м, расстояние до соседа 0,098–0,104 м, эталон 0,38 / 0,099; " +
            "доля чужих рядом 0,03% → 0,38–0,47%.");
        text.AppendLine();
        text.AppendLine("Строки по seed лежат в CSV. Вердикта нет.");
        return text.ToString();
    }

    private static void WritePress2Partial(string kind, List<PressRow> rows, string dir, string prefix)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, prefix + "press2-partial-" + Press2MeasureCode + "-" + kind + ".csv");
        File.WriteAllText(path, PressToCsv(rows), new UTF8Encoding(false));
    }

    private static List<PressRow> LoadPressPartials(string dir, string[] kinds)
    {
        return LoadPressPartialsWithStem(dir, kinds, "press-partial-" + PressMeasureCode + "-");
    }

    private static List<PressRow> LoadPress2Partials(string dir, string[] kinds)
    {
        return LoadPressPartialsWithStem(dir, kinds, "press2-partial-" + Press2MeasureCode + "-");
    }

    private static List<PressRow> LoadPressPartialsWithStem(string dir, string[] kinds, string stem)
    {
        var rows = new List<PressRow>();
        for (int k = 0; k < kinds.Length; k++)
        {
            string path = Path.Combine(dir, stem + kinds[k] + ".csv");
            if (!File.Exists(path))
            {
                continue;
            }

            string[] lines = File.ReadAllLines(path);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i]))
                {
                    continue;
                }

                if (TryParsePressCsvLine(lines[i], out PressRow row))
                {
                    rows.Add(row);
                }
            }
        }

        return rows;
    }

    private static bool TryParsePressCsvLine(string line, out PressRow row)
    {
        row = default;
        string[] parts = line.Split(',');
        if (parts.Length < 24)
        {
            return false;
        }

        row = new PressRow
        {
            Kind = parts[0],
            Fps = int.Parse(parts[1], CultureInfo.InvariantCulture),
            Seed = int.Parse(parts[2], CultureInfo.InvariantCulture),
            Time = double.Parse(parts[3], CultureInfo.InvariantCulture),
            Metrics = new Metrics
            {
                Contact = ParseOpt(parts[4]),
                Enemy = ParseOpt(parts[5]),
                Flocks0 = int.Parse(parts[6], CultureInfo.InvariantCulture),
                Flocks1 = int.Parse(parts[7], CultureInfo.InvariantCulture),
                Flocks = int.Parse(parts[8], CultureInfo.InvariantCulture),
                Pol = ParseOpt(parts[9]),
                Turn = ParseOpt(parts[10]),
                TurnSd = ParseOpt(parts[11]),
            },
            Shape = new ShapeMetrics
            {
                RhoMed = ParseOpt(parts[12]),
                RhoP90 = ParseOpt(parts[13]),
                ThinMed = ParseOptNullable(parts[14]),
                FracThin = ParseOptNullable(parts[15]),
                NThin = int.Parse(parts[16], CultureInfo.InvariantCulture),
                Cells = int.Parse(parts[17], CultureInfo.InvariantCulture),
                AxisHead = ParseOpt(parts[18]),
                AxisLine = ParseOptNullable(parts[19]),
                WidthMed = ParseOptNullable(parts[20]),
                NnMed = ParseOptNullable(parts[21]),
                NnP05 = ParseOptNullable(parts[22]),
                Stack = ParseOpt(parts[23]),
            },
        };
        return true;
    }

    private static double ParseOpt(string text)
    {
        return string.IsNullOrEmpty(text) ? double.NaN : double.Parse(text, CultureInfo.InvariantCulture);
    }

    private static double? ParseOptNullable(string text)
    {
        return string.IsNullOrEmpty(text)
            ? (double?)null
            : double.Parse(text, CultureInfo.InvariantCulture);
    }

    private static string PressToCsv(List<PressRow> rows)
    {
        var text = new StringBuilder();
        text.AppendLine(
            "variant,fps,seed,t,contact,enemy,flocks0,flocks1,flocks,pol,turn,turnSd," +
            "rhoMed,rhoP90,thinMed,fracThin,nThin,cells,axisHead,axisLine,widthMed,nnMed,nnP05,stack");
        for (int i = 0; i < rows.Count; i++)
        {
            PressRow row = rows[i];
            Metrics metrics = row.Metrics;
            ShapeMetrics shape = row.Shape;
            text.Append(row.Kind);
            text.Append(',').Append(row.Fps.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(row.Seed.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(row.Time.ToString("0.#", CultureInfo.InvariantCulture));
            text.Append(',').Append(Num(metrics.Contact));
            text.Append(',').Append(Num(metrics.Enemy));
            text.Append(',').Append(metrics.Flocks0.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(metrics.Flocks1.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(metrics.Flocks.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(Num(metrics.Pol));
            text.Append(',').Append(Num(metrics.Turn));
            text.Append(',').Append(Num(metrics.TurnSd));
            text.Append(',').Append(Num(shape.RhoMed));
            text.Append(',').Append(Num(shape.RhoP90));
            text.Append(',').Append(NumOpt(shape.ThinMed));
            text.Append(',').Append(NumOpt(shape.FracThin));
            text.Append(',').Append(shape.NThin.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(shape.Cells.ToString(CultureInfo.InvariantCulture));
            text.Append(',').Append(Num(shape.AxisHead));
            text.Append(',').Append(NumOpt(shape.AxisLine));
            text.Append(',').Append(NumOpt(shape.WidthMed));
            text.Append(',').Append(NumOpt(shape.NnMed));
            text.Append(',').Append(NumOpt(shape.NnP05));
            text.Append(',').Append(Num(shape.Stack));
            text.AppendLine();
        }

        return text.ToString();
    }

    private static string PressToMarkdown(
        List<PressRow> rows, double seconds, string[] kinds, int[] rates, double[] stamps)
    {
        var text = new StringBuilder();
        text.AppendLine("# Давление плотности");
        text.AppendLine();
        text.AppendLine(
            "Длительность прогона 15,1 с. K = 1 выставляет `RefreshInterval = 1` на экземпляре грубого поля. " +
            "K = 3 оставляет значение ассета. Давление каждый кадр. Матрица заняла " +
            seconds.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " с.");
        text.AppendLine();
        text.AppendLine(
            "Сводка по seed, у которых метрика определена. `seedsWithData` — их число. " +
            "Пустая сводка — прочерк.");
        text.AppendLine();
        text.AppendLine("| вариант | FPS | t, с | метрика | среднее | минимум | максимум | seedsWithData |");
        text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- |");
        string[] metrics =
        {
            "contact", "enemy", "flocks", "pol", "turn", "turnSd",
            "rhoMed", "rhoP90", "thinMed", "fracThin", "cells", "axisHead", "axisLine",
            "nThin", "widthMed", "nnMed", "nnP05", "stack",
        };
        for (int k = 0; k < kinds.Length; k++)
        {
            for (int r = 0; r < rates.Length; r++)
            {
                for (int s = 0; s < stamps.Length; s++)
                {
                    for (int m = 0; m < metrics.Length; m++)
                    {
                        AppendPressSummary(text, rows, kinds[k], rates[r], stamps[s], metrics[m]);
                    }
                }
            }
        }

        text.AppendLine();
        text.AppendLine("Гейт Б при t = 5 с (`contact`, `enemy`, `flocks`), без вердикта.");
        text.AppendLine();
        text.AppendLine("| вариант | FPS | contact | enemy | flocks |");
        text.AppendLine("| --- | --- | --- | --- | --- |");
        string[] gateKinds = { "press08-K1", "press08-K3", "press10-K1", "press10-K3" };
        for (int k = 0; k < gateKinds.Length; k++)
        {
            for (int r = 0; r < rates.Length; r++)
            {
                AppendPressGate(text, rows, gateKinds[k], rates[r]);
            }
        }

        text.AppendLine();
        text.AppendLine("Строки по seed лежат в CSV. Вердикта нет.");
        return text.ToString();
    }

    private static string Press2ToMarkdown(
        List<PressRow> rows, double seconds, string[] kinds, int[] rates, double[] stamps)
    {
        var text = new StringBuilder();
        text.AppendLine("# Давление плотности — droplet и mix");
        text.AppendLine();
        text.AppendLine(
            "Длительность прогона 15,1 с. K = 1 выставляет `RefreshInterval = 1` на экземпляре грубого поля. " +
            "K = 3 оставляет значение ассета. Давление каждый кадр. Матрица заняла " +
            seconds.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " с. " +
            "Прежние варианты: [press-a77f8f8.md](press-a77f8f8.md).");
        text.AppendLine();
        text.AppendLine(
            "Сводка по seed, у которых метрика определена. `seedsWithData` — их число. " +
            "Пустая сводка — прочерк.");
        text.AppendLine();
        text.AppendLine("| вариант | FPS | t, с | метрика | среднее | минимум | максимум | seedsWithData |");
        text.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- |");
        string[] metrics =
        {
            "contact", "enemy", "flocks", "pol", "turn", "turnSd",
            "rhoMed", "rhoP90", "thinMed", "fracThin", "cells", "axisHead", "axisLine",
            "nThin", "widthMed", "nnMed", "nnP05", "stack",
        };
        for (int k = 0; k < kinds.Length; k++)
        {
            for (int r = 0; r < rates.Length; r++)
            {
                for (int s = 0; s < stamps.Length; s++)
                {
                    for (int m = 0; m < metrics.Length; m++)
                    {
                        AppendPressSummary(text, rows, kinds[k], rates[r], stamps[s], metrics[m]);
                    }
                }
            }
        }

        text.AppendLine();
        text.AppendLine("Гейт Б при t = 5 с (`contact`, `enemy`, `flocks`), без вердикта.");
        text.AppendLine();
        text.AppendLine("| вариант | FPS | contact | enemy | flocks |");
        text.AppendLine("| --- | --- | --- | --- | --- |");
        string[] gateKinds = { "press-g25-K1", "press-g25-K3" };
        for (int k = 0; k < gateKinds.Length; k++)
        {
            for (int r = 0; r < rates.Length; r++)
            {
                AppendPressGate(text, rows, gateKinds[k], rates[r]);
            }
        }

        text.AppendLine();
        text.AppendLine(
            "Для `press-mix-K1` / `press-mix-K3` гейт не применяется (ADR-063 §3); числа зонда — в сводке выше.");
        text.AppendLine();
        text.AppendLine("Строки по seed лежат в CSV. Вердикта нет.");
        return text.ToString();
    }

    private static void AppendPressGate(StringBuilder text, List<PressRow> rows, string kind, int fps)
    {
        text.Append("| ").Append(kind);
        text.Append(" | ").Append(fps.ToString(CultureInfo.InvariantCulture));
        text.Append(" | ").Append(Comma(MeanPress(rows, kind, fps, 5.0, "contact")));
        text.Append(" | ").Append(Comma(MeanPress(rows, kind, fps, 5.0, "enemy")));
        text.Append(" | ").Append(Comma(MeanPress(rows, kind, fps, 5.0, "flocks")));
        text.AppendLine(" |");
    }

    private static double MeanPress(List<PressRow> rows, string kind, int fps, double time, string metric)
    {
        double sum = 0.0;
        int count = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            PressRow row = rows[i];
            if (row.Kind != kind || row.Fps != fps || Math.Abs(row.Time - time) > 1e-6)
            {
                continue;
            }

            if (!TryPress(row, metric, out double value))
            {
                continue;
            }

            sum += value;
            count++;
        }

        return count == 0 ? double.NaN : sum / count;
    }

    private static void AppendPressSummary(
        StringBuilder text, List<PressRow> rows, string kind, int fps, double time, string metric)
    {
        double min = double.PositiveInfinity;
        double max = double.NegativeInfinity;
        double sum = 0.0;
        int count = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            PressRow row = rows[i];
            if (row.Kind != kind || row.Fps != fps || Math.Abs(row.Time - time) > 1e-6)
            {
                continue;
            }

            if (!TryPress(row, metric, out double value))
            {
                continue;
            }

            sum += value;
            if (value < min)
            {
                min = value;
            }

            if (value > max)
            {
                max = value;
            }

            count++;
        }

        text.Append("| ").Append(kind);
        text.Append(" | ").Append(fps.ToString(CultureInfo.InvariantCulture));
        text.Append(" | ").Append(time.ToString("0.#", CultureInfo.InvariantCulture));
        text.Append(" | ").Append(metric);
        if (count == 0)
        {
            text.Append(" | — | — | — | 0 |");
        }
        else
        {
            text.Append(" | ").Append(Comma(sum / count));
            text.Append(" | ").Append(Comma(min));
            text.Append(" | ").Append(Comma(max));
            text.Append(" | ").Append(count.ToString(CultureInfo.InvariantCulture));
            text.Append(" |");
        }

        text.AppendLine();
    }

    private static bool TryPress(PressRow row, string metric, out double value)
    {
        Metrics behavior = row.Metrics;
        ShapeMetrics shape = row.Shape;
        switch (metric)
        {
            case "contact":
                value = behavior.Contact;
                return true;
            case "enemy":
                value = behavior.Enemy;
                return true;
            case "flocks":
                value = behavior.Flocks;
                return true;
            case "pol":
                value = behavior.Pol;
                return true;
            case "turn":
                value = behavior.Turn;
                return true;
            case "turnSd":
                value = behavior.TurnSd;
                return true;
            case "rhoMed":
                value = shape.RhoMed;
                return true;
            case "rhoP90":
                value = shape.RhoP90;
                return true;
            case "thinMed":
                value = shape.ThinMed ?? 0.0;
                return shape.ThinMed.HasValue;
            case "fracThin":
                value = shape.FracThin ?? 0.0;
                return shape.FracThin.HasValue;
            case "cells":
                value = shape.Cells;
                return true;
            case "axisHead":
                value = shape.AxisHead;
                return true;
            case "axisLine":
                value = shape.AxisLine ?? 0.0;
                return shape.AxisLine.HasValue;
            case "nThin":
                value = shape.NThin;
                return true;
            case "widthMed":
                value = shape.WidthMed ?? 0.0;
                return shape.WidthMed.HasValue;
            case "nnMed":
                value = shape.NnMed ?? 0.0;
                return shape.NnMed.HasValue;
            case "nnP05":
                value = shape.NnP05 ?? 0.0;
                return shape.NnP05.HasValue;
            case "stack":
                value = shape.Stack;
                return true;
            default:
                value = 0.0;
                return false;
        }
    }
}
