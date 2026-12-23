using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[TestFixture]
public class InkTideG1bProbe
{
    private const string G1aPlayAsset = "Assets/InkTide/Effects/InkTide_G1_Play.asset";
    private const string G1bPlayAsset = "Assets/InkTide/Effects/InkTide_G1b_Play.asset";
    private const string G1aPlayScene = "Assets/InkTide/Scenes/InkTide_G1_Play.unity";
    private const string G1bPlayScene = "Assets/InkTide/Scenes/InkTide_G1b_Play.unity";
    private const string G1bPerfScene = "Assets/InkTide/Scenes/InkTide_G1b_Perf.unity";
    private const float PositionTol = 0.0001f;
    private const float HeadingTol = 0.00001f;
    private const float ArenaX = 128f;
    private const float ArenaZ = 64f;
    private const int Fps = 60;
    private const float LoopRadius = 8f;
    private const float StrokeRadius = 3f;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        if (AssetDatabase.LoadAssetAtPath<EffectAsset>(G1bPlayAsset) == null)
        {
            InkTideG1bTools.CreateG1bScenes();
        }
    }

    [Test]
    public void Scenes_MatchBuiltPresetPassesAndParams()
    {
        string previous = SceneManager.GetActiveScene().path;
        try
        {
            AssertSceneMatchesAsset(G1aPlayScene, G1aPlayAsset, overlay: false);
            AssertSceneMatchesAsset(G1bPlayScene, G1bPlayAsset, overlay: true);
            AssertSceneMatchesAsset(G1bPerfScene, "Assets/InkTide/Effects/InkTide_G1b_Perf.asset", overlay: true);
            AssertG1aPrefix(Load(G1aPlayAsset), Load(G1bPlayAsset));
            AssertG1bFluid(Load(G1bPlayAsset));
        }
        finally
        {
            if (!string.IsNullOrEmpty(previous))
            {
                EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            }
        }
    }

    [Test]
    [Timeout(1800000)]
    public void BuiltPresets_G1aControlThenG1bMatch()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        AssertSceneMatchesAsset(G1aPlayScene, G1aPlayAsset, overlay: false);
        AssertSceneMatchesAsset(G1bPlayScene, G1bPlayAsset, overlay: true);

        Snapshot g1aA = Run(G1aPlayAsset, "G1a-A");
        Snapshot g1aB = Run(G1aPlayAsset, "G1a-B");
        CompareResult control = Compare(g1aA, g1aB, "G1a control");
        Debug.Log(control.Log);
        if (!control.Ok)
        {
            Assert.Fail(
                "G1a control diverged beyond tolerance. " + control.Log +
                " Probe method needs agreement before changing the bound.");
        }

        Snapshot g1b = Run(G1bPlayAsset, "G1b");
        CompareResult mix = Compare(g1aA, g1b, "G1a vs G1b");
        Debug.Log(mix.Log);
        Assert.IsTrue(mix.Ok, mix.Log);
        Assert.Greater(g1aA.Captured.Count, 0, "loop captured no particles");
        Assert.Greater(MaxWrap(g1aA.First.Position, g1aA.After.Position), 0.01f, "particles did not move");
        Assert.IsTrue(g1b.DyeFinite, "G1b dye is not finite");
        Assert.Greater(g1b.DyeMax, 0f, "G1b dye stayed zero after the stroke");
        Debug.Log(
            "INK_G1B_PROBE dyeMax=" + g1b.DyeMax.ToString("0.######", CultureInfo.InvariantCulture) +
            " captured=" + g1b.Captured.Count +
            " kept=" + g1b.Kept.Count);
    }

    [Test]
    public void Restart_ClearsVelocityAndDye_KeepsDyeUnderSwarm()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        string previous = SceneManager.GetActiveScene().path;
        GameObject host = null;
        try
        {
            EditorSceneManager.OpenScene(G1bPlayScene, OpenSceneMode.Single);
            SimulationWorld sceneWorld = Object.FindAnyObjectByType<SimulationWorld>();
            Assert.IsNotNull(sceneWorld);
            Assert.IsTrue(sceneWorld.OverlayDebugFieldQuads);

            host = CreateWorld(G1bPlayAsset, overlay: true, out SimulationWorld world);
            Assert.IsTrue(world.TryGetDebugQuad("dye", out Transform dyeQuad));
            Assert.IsTrue(dyeQuad.gameObject.activeSelf);
            Assert.Less(dyeQuad.position.sqrMagnitude, 1e-4f);
            Assert.IsTrue(world.TryGetDebugQuad("current", out Transform currentQuad));
            Assert.IsFalse(currentQuad.gameObject.activeSelf);

            world.SetDebugFieldVisible("current", true);
            Assert.IsTrue(currentQuad.gameObject.activeSelf);
            Assert.Less((currentQuad.position - dyeQuad.position).sqrMagnitude, 0.01f);

            world.EnqueueStroke(new StrokeSegment
            {
                A = new Vector3(-4f, 0f, 0f),
                B = new Vector3(4f, 0f, 0f),
                Radius = StrokeRadius,
                Weight = 1f,
            });
            StepWorld(world);
            world.SetDebugFieldVisible("current", false);
            world.Rebuild();
            world.SetDebugFieldVisible("current", false);

            Assert.IsTrue(world.TryGetDebugQuad("dye", out dyeQuad));
            Assert.IsTrue(dyeQuad.gameObject.activeSelf);
            Assert.Less(dyeQuad.position.sqrMagnitude, 1e-4f);
            Assert.IsTrue(world.TryGetDebugQuad("current", out currentQuad));
            Assert.IsFalse(currentQuad.gameObject.activeSelf);

            FieldSet fields = GetFields(world);
            Assert.IsTrue(fields.TryGet("dye", out SimField dye));
            Assert.IsTrue(fields.TryGet("velocity", out SimField velocity));
            float[] dyeValues = ReadScalar(dye.Current);
            Vector2[] velocityValues = ReadVelocity(velocity.Current);
            AssertMaxAbs(dyeValues, 0f, 1e-4f, "restart dye");
            AssertMaxSpeed(velocityValues, 1e-4f, "restart velocity");
        }
        finally
        {
            if (host != null)
            {
                SimulationWorldTestCleanup.DestroyHost(host);
            }

            if (!string.IsNullOrEmpty(previous))
            {
                EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            }
        }
    }

    private static Snapshot Run(string assetPath, string label)
    {
        EffectAsset copy = Object.Instantiate(Load(assetPath));
        copy.name = label;
        SwarmSource swarm = (SwarmSource)copy.ResolveSource();
        ParticleSet particles = new ParticleSet();
        FieldSet fields = new FieldSet();
        CommandBuffer cmd = new CommandBuffer { name = label };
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
            context.SwarmPointCount = copy.SwarmPoints.Count;
            context.StrokeBuffer = strokes;
            IReadOnlyList<SimPass> passes = copy.Passes;
            for (int i = 0; i < passes.Count; i++)
            {
                passes[i].Initialize(context);
            }

            float dt = 1f / Fps;
            int first = 1;
            int close = 2 * Fps;
            int after = 5 * Fps;
            Vector2 loopCenter = new Vector2(-40f, -12f);
            Vector2 previous = LoopPath.Point(loopCenter, LoopRadius, 1f, 1f, 0f);
            Snapshot snap = new Snapshot { Label = label };
            for (int frame = 1; frame <= after; frame++)
            {
                float time = frame * dt;
                int strokeCount = 0;
                StrokeSegment[] upload = new StrokeSegment[SimulationWorld.MaxStrokesPerFrame];
                if (time > 1f && time - dt < 2f)
                {
                    float local = Mathf.Clamp(time - 1f, 0f, 1f);
                    Vector2 point = LoopPath.Point(loopCenter, LoopRadius, 1f, 1f, local);
                    upload[0] = new StrokeSegment
                    {
                        A = new Vector3(previous.x, 0f, previous.y),
                        B = new Vector3(point.x, 0f, point.y),
                        Radius = StrokeRadius,
                        Weight = 1f,
                    };
                    strokeCount = 1;
                    previous = point;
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
                if (frame == first)
                {
                    snap.First = Capture(particles);
                }
                else if (frame == close)
                {
                    snap.Close = Capture(particles);
                    snap.Captured = CaptureIds(snap.Close.Position, loopCenter, LoopRadius + StrokeRadius);
                    if (fields.TryGet("dye", out SimField dye))
                    {
                        float[] values = ReadScalar(dye.Current);
                        snap.DyeFinite = AllFinite(values);
                        snap.DyeMax = MaxAbs(values);
                    }
                }
                else if (frame == after)
                {
                    snap.After = Capture(particles);
                    snap.Kept = KeptIds(snap.Captured, snap.After.Position, loopCenter, LoopRadius + StrokeRadius);
                }
            }

            return snap;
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

    private static CompareResult Compare(Snapshot a, Snapshot b, string title)
    {
        float firstPos = MaxWrap(a.First.Position, b.First.Position);
        float closePos = MaxWrap(a.Close.Position, b.Close.Position);
        float afterPos = MaxWrap(a.After.Position, b.After.Position);
        float firstHead = MaxHeading(a.First.Heading, b.First.Heading);
        float closeHead = MaxHeading(a.Close.Heading, b.Close.Heading);
        float afterHead = MaxHeading(a.After.Heading, b.After.Heading);
        bool ids = SameIds(a.Captured, b.Captured) && SameIds(a.Kept, b.Kept);
        bool ok = firstPos <= PositionTol && closePos <= PositionTol && afterPos <= PositionTol &&
                  firstHead <= HeadingTol && closeHead <= HeadingTol && afterHead <= HeadingTol &&
                  ids;
        string log =
            title +
            " firstPos=" + F(firstPos) +
            " closePos=" + F(closePos) +
            " afterPos=" + F(afterPos) +
            " firstHead=" + F(firstHead) +
            " closeHead=" + F(closeHead) +
            " afterHead=" + F(afterHead) +
            " capturedA=" + a.Captured.Count +
            " capturedB=" + b.Captured.Count +
            " keptA=" + a.Kept.Count +
            " keptB=" + b.Kept.Count +
            " ids=" + (ids ? 1 : 0);
        return new CompareResult { Ok = ok, Log = log };
    }

    private static void AssertSceneMatchesAsset(string scenePath, string assetPath, bool overlay)
    {
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        SimulationWorld world = Object.FindAnyObjectByType<SimulationWorld>();
        Assert.IsNotNull(world, scenePath);
        SerializedObject so = new SerializedObject(world);
        EffectAsset assigned = so.FindProperty("effect").objectReferenceValue as EffectAsset;
        Assert.AreSame(Load(assetPath), assigned, scenePath);
        Assert.AreEqual(overlay, so.FindProperty("overlayDebugFieldQuads").boolValue, scenePath);
        AssertPassesEqual(Load(assetPath).Passes, assigned.Passes, scenePath);
    }

    private static void AssertG1aPrefix(EffectAsset g1a, EffectAsset g1b)
    {
        Assert.AreEqual(15, g1a.Passes.Count);
        Assert.Greater(g1b.Passes.Count, g1a.Passes.Count);
        AssertPassesEqual(g1a.Passes, Prefix(g1b.Passes, g1a.Passes.Count), "G1a prefix");
        Assert.AreEqual(0.5f, ((DecayFieldPass)g1b.Passes[0]).DecayRate, 1e-5f);
        Assert.AreEqual(0.8f, FindPass<StrokeInjectFieldPass>(g1b).Pull, 1e-5f);
        Assert.AreEqual(6f, FindPass<SampleVelocityFieldPass>(g1b).Strength, 1e-5f);
    }

    private static void AssertG1bFluid(EffectAsset asset)
    {
        CurrentToVelocityPass feed = FindPass<CurrentToVelocityPass>(asset);
        Assert.AreEqual("current", feed.CurrentField);
        Assert.AreEqual("velocity", feed.VelocityField);
        Assert.AreEqual(6f, feed.TargetSpeed, 1e-5f);
        Assert.AreEqual(4f, feed.Response, 1e-5f);
        Assert.AreEqual(40, FindPass<JacobiPhiPass>(asset).Iterations);
        Assert.AreEqual(0f, FindPass<AdvectVelocityFieldPass>(asset).DissipationRate, 1e-5f);
        AdvectScalarPass dyeAdvect = FindPass<AdvectScalarPass>(asset);
        Assert.AreEqual("dye", dyeAdvect.ScalarField);
        Assert.AreEqual("velocity", dyeAdvect.VelocityField);
        Assert.AreEqual(0.5f, dyeAdvect.DissipationRate, 1e-5f);
        Assert.IsFalse(dyeAdvect.WrapUv);
        Assert.IsNotNull(FindPass<StrokeInjectDyePass>(asset));
        Assert.IsNull(FindPassOrNull<TouchInjectVelocityFieldPass>(asset));
        Assert.IsNull(FindPassOrNull<SeedScalarDiskPass>(asset));
        Assert.AreEqual(5, asset.Fields.Count);
        Assert.AreEqual(new Vector2Int(256, 128), asset.Fields[0].Resolution);
        Assert.AreEqual(new Vector2(128f, 64f), asset.Fields[0].Size);
    }

    private static void AssertPassesEqual(IReadOnlyList<SimPass> a, IReadOnlyList<SimPass> b, string label)
    {
        Assert.AreEqual(a.Count, b.Count, label);
        for (int i = 0; i < a.Count; i++)
        {
            Assert.AreEqual(a[i].GetType(), b[i].GetType(), label + " pass " + i);
            PassWrap left = Wrap(a[i]);
            PassWrap right = Wrap(b[i]);
            try
            {
                Assert.AreEqual(
                    EditorJsonUtility.ToJson(left),
                    EditorJsonUtility.ToJson(right),
                    label + " params " + i + " " + a[i].GetType().Name);
            }
            finally
            {
                Object.DestroyImmediate(left);
                Object.DestroyImmediate(right);
            }
        }
    }

    private static PassWrap Wrap(SimPass pass)
    {
        PassWrap wrap = ScriptableObject.CreateInstance<PassWrap>();
        wrap.Pass = pass;
        return wrap;
    }

    private static IReadOnlyList<SimPass> Prefix(IReadOnlyList<SimPass> passes, int count)
    {
        var list = new List<SimPass>(count);
        for (int i = 0; i < count; i++)
        {
            list.Add(passes[i]);
        }

        return list;
    }

    private static T FindPass<T>(EffectAsset asset) where T : SimPass
    {
        T found = FindPassOrNull<T>(asset);
        Assert.IsNotNull(found, typeof(T).Name);
        return found;
    }

    private static T FindPassOrNull<T>(EffectAsset asset) where T : SimPass
    {
        IReadOnlyList<SimPass> passes = asset.Passes;
        for (int i = 0; i < passes.Count; i++)
        {
            if (passes[i] is T match)
            {
                return match;
            }
        }

        return null;
    }

    private static GameObject CreateWorld(string assetPath, bool overlay, out SimulationWorld world)
    {
        GameObject host = new GameObject("G1bProbeWorld");
        host.SetActive(false);
        world = host.AddComponent<SimulationWorld>();
        SerializedObject so = new SerializedObject(world);
        so.FindProperty("effect").objectReferenceValue = Load(assetPath);
        so.FindProperty("useRuntimeCopy").boolValue = true;
        so.FindProperty("overlayDebugFieldQuads").boolValue = overlay;
        AssignLibrary(so.FindProperty("passLibrary"));
        so.ApplyModifiedPropertiesWithoutUndo();
        host.SetActive(true);
        world.Rebuild();
        return host;
    }

    private static void StepWorld(SimulationWorld world)
    {
        MethodInfo update = typeof(SimulationWorld).GetMethod(
            "Update", BindingFlags.Instance | BindingFlags.NonPublic);
        update.Invoke(world, null);
    }

    private static FieldSet GetFields(SimulationWorld world)
    {
        FieldInfo field = typeof(SimulationWorld).GetField(
            "fields", BindingFlags.Instance | BindingFlags.NonPublic);
        return (FieldSet)field.GetValue(world);
    }

    private static void AssignLibrary(SerializedProperty library)
    {
        ComputeShader[] shaders = LoadLibrary();
        library.arraySize = shaders.Length;
        for (int i = 0; i < shaders.Length; i++)
        {
            library.GetArrayElementAtIndex(i).objectReferenceValue = shaders[i];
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
            "Assets/Shaders/GPU/Passes/FluidPasses.compute",
        };
        ComputeShader[] shaders = new ComputeShader[paths.Length];
        for (int i = 0; i < paths.Length; i++)
        {
            shaders[i] = AssetDatabase.LoadAssetAtPath<ComputeShader>(paths[i]);
            Assert.IsNotNull(shaders[i], paths[i]);
        }

        return shaders;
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

    private static FrameState Capture(ParticleSet particles)
    {
        Vector3[] position = new Vector3[particles.Count];
        Vector3[] heading = new Vector3[particles.Count];
        particles.Get(BuiltinAttributes.Position).GetData(position);
        particles.Get(BuiltinAttributes.Heading).GetData(heading);
        return new FrameState { Position = position, Heading = heading };
    }

    private static List<int> CaptureIds(Vector3[] position, Vector2 center, float radius)
    {
        var ids = new List<int>();
        float r2 = radius * radius;
        for (int i = 0; i < position.Length; i++)
        {
            float dx = position[i].x - center.x;
            float dz = position[i].z - center.y;
            if (dx * dx + dz * dz <= r2)
            {
                ids.Add(i);
            }
        }

        return ids;
    }

    private static List<int> KeptIds(List<int> captured, Vector3[] position, Vector2 center, float radius)
    {
        var ids = new List<int>();
        float r2 = radius * radius;
        for (int i = 0; i < captured.Count; i++)
        {
            int id = captured[i];
            float dx = position[id].x - center.x;
            float dz = position[id].z - center.y;
            if (dx * dx + dz * dz <= r2)
            {
                ids.Add(id);
            }
        }

        return ids;
    }

    private static bool SameIds(List<int> a, List<int> b)
    {
        if (a.Count != b.Count)
        {
            return false;
        }

        for (int i = 0; i < a.Count; i++)
        {
            if (a[i] != b[i])
            {
                return false;
            }
        }

        return true;
    }

    private static float MaxWrap(Vector3[] a, Vector3[] b)
    {
        Assert.AreEqual(a.Length, b.Length);
        float max = 0f;
        for (int i = 0; i < a.Length; i++)
        {
            float dx = WrapDelta(a[i].x - b[i].x, ArenaX);
            float dz = WrapDelta(a[i].z - b[i].z, ArenaZ);
            max = Mathf.Max(max, Mathf.Sqrt(dx * dx + dz * dz));
        }

        return max;
    }

    private static float MaxHeading(Vector3[] a, Vector3[] b)
    {
        Assert.AreEqual(a.Length, b.Length);
        float max = 0f;
        for (int i = 0; i < a.Length; i++)
        {
            max = Mathf.Max(max, (a[i] - b[i]).magnitude);
        }

        return max;
    }

    private static float WrapDelta(float delta, float period)
    {
        float half = period * 0.5f;
        if (delta > half)
        {
            delta -= period;
        }
        else if (delta < -half)
        {
            delta += period;
        }

        return delta;
    }

    private static float[] ReadScalar(RenderTexture rt)
    {
        Color[] pixels = ReadPixels(rt);
        float[] values = new float[pixels.Length];
        for (int i = 0; i < pixels.Length; i++)
        {
            values[i] = pixels[i].r;
        }

        return values;
    }

    private static Vector2[] ReadVelocity(RenderTexture rt)
    {
        Color[] pixels = ReadPixels(rt);
        Vector2[] values = new Vector2[pixels.Length];
        for (int i = 0; i < pixels.Length; i++)
        {
            values[i] = new Vector2(pixels[i].r, pixels[i].g);
        }

        return values;
    }

    private static Color[] ReadPixels(RenderTexture rt)
    {
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBAFloat, false, true);
        tex.ReadPixels(new Rect(0f, 0f, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = previous;
        Color[] pixels = tex.GetPixels();
        Object.DestroyImmediate(tex);
        return pixels;
    }

    private static bool AllFinite(float[] values)
    {
        for (int i = 0; i < values.Length; i++)
        {
            if (float.IsNaN(values[i]) || float.IsInfinity(values[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static float MaxAbs(float[] values)
    {
        float max = 0f;
        for (int i = 0; i < values.Length; i++)
        {
            max = Mathf.Max(max, Mathf.Abs(values[i]));
        }

        return max;
    }

    private static void AssertMaxAbs(float[] values, float expected, float tol, string label)
    {
        float max = 0f;
        for (int i = 0; i < values.Length; i++)
        {
            max = Mathf.Max(max, Mathf.Abs(values[i] - expected));
        }

        Assert.LessOrEqual(max, tol, label + " max=" + max);
    }

    private static void AssertMaxSpeed(Vector2[] values, float tol, string label)
    {
        float max = 0f;
        for (int i = 0; i < values.Length; i++)
        {
            max = Mathf.Max(max, values[i].magnitude);
        }

        Assert.LessOrEqual(max, tol, label + " max=" + max);
    }

    private static EffectAsset Load(string path)
    {
        EffectAsset asset = AssetDatabase.LoadAssetAtPath<EffectAsset>(path);
        Assert.IsNotNull(asset, path);
        return asset;
    }

    private static string F(float value)
    {
        return value.ToString("0.########", CultureInfo.InvariantCulture);
    }

    private sealed class Snapshot
    {
        public string Label;
        public FrameState First;
        public FrameState Close;
        public FrameState After;
        public List<int> Captured = new List<int>();
        public List<int> Kept = new List<int>();
        public bool DyeFinite = true;
        public float DyeMax;
    }

    private struct FrameState
    {
        public Vector3[] Position;
        public Vector3[] Heading;
    }

    private struct CompareResult
    {
        public bool Ok;
        public string Log;
    }

    [System.Serializable]
    private sealed class PassWrap : ScriptableObject
    {
        [SerializeReference] public SimPass Pass;
    }
}
