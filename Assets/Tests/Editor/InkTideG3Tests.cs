using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

[TestFixture]
public class InkTideG3Tests
{
    private const string PlayAsset = "Assets/InkTide/Effects/InkTide_G3_Play.asset";
    private const string PerfAsset = "Assets/InkTide/Effects/InkTide_G3_Perf.asset";
    private const string PlayScene = "Assets/InkTide/Scenes/InkTide_G3_Play.unity";
    private const string PerfScene = "Assets/InkTide/Scenes/InkTide_G3_Perf.unity";
    private const string G2PlayScene = "Assets/InkTide/Scenes/InkTide_G2_Play.unity";

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        if (AssetDatabase.LoadAssetAtPath<EffectAsset>(PlayAsset) == null
            || AssetDatabase.LoadAssetAtPath<SceneAsset>(PlayScene) == null)
        {
            InkTideG3Tools.CreateG3Scenes();
        }
    }

    [Test]
    public void Core_NineZonesAndFireKeepsEightSlots()
    {
        Assert.AreEqual(9, DeadSlot.MaxZones);
        Assert.AreEqual(8, DeadSlot.MaxFireSlots);
        Assert.AreEqual(8, DeadSlot.BeaconSlot);
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(PlayAsset, out SimulationWorld world);
        InkFireController fire = host.AddComponent<InkFireController>();
        try
        {
            for (int i = 0; i < 8; i++)
            {
                Assert.IsTrue(fire.TryPlace(new Vector2(i, 0f)));
            }

            Assert.IsFalse(fire.TryPlace(new Vector2(9f, 0f)));
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Core_PauseDoesNotAdvanceStep()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(PlayAsset, out SimulationWorld world);
        try
        {
            world.Paused = true;
            int step = world.SimulationStep;
            float time = world.SimulationTime;
            Step(world);
            Assert.AreEqual(step, world.SimulationStep);
            Assert.AreEqual(time, world.SimulationTime);
            world.Paused = false;
            Step(world);
            Assert.AreEqual(step + 1, world.SimulationStep);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Core_EnqueueStrokeReportsQueueFull()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(PlayAsset, out SimulationWorld world);
        try
        {
            var segment = new StrokeSegment
            {
                A = Vector3.zero,
                B = Vector3.right,
                Radius = 3f,
                Weight = 1f,
            };
            for (int i = 0; i < SimulationWorld.StrokeQueueCapacity; i++)
            {
                Assert.IsTrue(world.EnqueueStroke(segment));
            }

            Assert.IsFalse(world.EnqueueStroke(segment));
            Assert.AreEqual(SimulationWorld.StrokeQueueCapacity, world.PendingStrokeCount);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Core_DiskCountTwoAndSpawnClaimed()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(PlayAsset, out SimulationWorld world);
        PauseMotion(world);
        try
        {
            world.DispatchMarkDead(0, 1);
            Assert.IsTrue(world.TryEnqueuePoolSpawn(InkMatchController.MakeWave(true, 1)));
            Step(world);
            Assert.AreEqual(1, world.LastSpawnRequestId);
            Assert.AreEqual(500, Mathf.Min(world.ReadSpawnClaimed(), world.LastSpawnAccepted));
            Assert.Greater(world.SimulationStep, 0);
            Vector3[] pos = ReadPositions(world);
            uint[] teams = ReadTeams(world);
            int live = 0;
            for (int i = 0; i < teams.Length; i++)
            {
                if (teams[i] != 0u)
                {
                    continue;
                }

                live++;
                Assert.Less(pos[i].x, 0f);
            }

            Assert.AreEqual(500, live);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Core_BeaconSlotNineAndFirePriority()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(PlayAsset, out SimulationWorld world);
        PauseMotion(world);
        try
        {
            Freeze(world, 0, Vector3.zero, 0u);
            world.ResetZoneSlot(0);
            world.ResetZoneSlot(DeadSlot.BeaconSlot);
            world.SetZones(new[]
            {
                Kill(Vector2.zero, 5f, 0, true, 1),
                Kill(Vector2.zero, 3f, DeadSlot.BeaconSlot, false, 1000),
            }, 2);
            Step(world);
            ZoneCounter[] counters = ReadCounters(world);
            Assert.AreEqual(9, counters.Length);
            Assert.AreEqual(1u, counters[0].Total);
            Assert.AreEqual(0u, counters[DeadSlot.BeaconSlot].Total);
            Assert.AreEqual(7u, ReadTeams(world)[0]);

            world.ResetZoneSlot(DeadSlot.BeaconSlot);
            Freeze(world, 1, new Vector3(1f, 0f, 0f), 0u);
            world.SetZones(new[] { Kill(Vector2.zero, 3f, DeadSlot.BeaconSlot, false, 1000) }, 1);
            Step(world);
            counters = ReadCounters(world);
            Assert.AreEqual(1u, counters[DeadSlot.BeaconSlot].Total);
            Step(world);
            counters = ReadCounters(world);
            Assert.AreEqual(1u, counters[DeadSlot.BeaconSlot].Total);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Rules_BonusFormulaAndWaveSchedule()
    {
        Assert.AreEqual(0, InkMatchController.FlashBonus(19));
        Assert.AreEqual(1, InkMatchController.FlashBonus(20));
        Assert.AreEqual(10, InkMatchController.FlashBonus(200));
        Assert.AreEqual(10, InkMatchController.FlashBonus(400));
        Assert.AreEqual(1f, InkMatchController.WaveTime(0));
        Assert.AreEqual(16f, InkMatchController.WaveTime(1));
        Assert.AreEqual(286f, InkMatchController.WaveTime(19));
        PoolSpawnRequest left = InkMatchController.MakeWave(true, 1);
        PoolSpawnRequest right = InkMatchController.MakeWave(false, 2);
        Assert.AreEqual(2, left.DiskCount);
        Assert.AreEqual(2, right.DiskCount);
        Assert.Less(left.Disk0.x, 0f);
        Assert.Greater(right.Disk0.x, 0f);
    }

    [Test]
    public void Scenes_AreInBuildAndKeepG2()
    {
        Assert.IsTrue(IsEnabled(PlayScene), PlayScene);
        Assert.IsTrue(IsEnabled(PerfScene), PerfScene);
        Assert.IsTrue(IsEnabled(G2PlayScene), G2PlayScene);
        EffectAsset play = AssetDatabase.LoadAssetAtPath<EffectAsset>(PlayAsset);
        EffectAsset perf = AssetDatabase.LoadAssetAtPath<EffectAsset>(PerfAsset);
        Assert.IsNotNull(play);
        Assert.IsNotNull(perf);
        Assert.AreEqual(10000, CountParticles(play));
        Assert.AreEqual(10000, CountParticles(perf));
        Assert.AreEqual(80f, play.SwarmPoints[0].Radius);
        Assert.AreEqual(0.6f, play.SwarmPoints[0].Weight);
        Assert.IsInstanceOf<PoolSpawnPass>(play.Passes[0]);
    }

    [Test]
    public void Match_StaleSnapshotKeepsOneHp_FinalStepZeroIsDefeat()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(PlayAsset, out SimulationWorld world);
        InkMatchController match = host.AddComponent<InkMatchController>();
        try
        {
            match.BeginMatch(true);
            Step(world);
            Assert.GreaterOrEqual(world.SimulationStep, 1);

            match.StopAndAwaitCounters();
            Assert.AreEqual(InkMatchController.Phase.AwaitResult, match.CurrentPhase);
            Assert.AreEqual(world.SimulationStep, match.FinalStep);
            Assert.AreEqual(100, match.Health);

            var stale = new ZoneCounter[DeadSlot.MaxZones];
            stale[DeadSlot.BeaconSlot].Total = 99;
            match.ApplyCounterSnapshot(new ZoneReadbackResult
            {
                Success = true,
                Generation = world.WorldGeneration,
                Step = match.FinalStep - 1,
                Counters = stale,
            });
            Assert.AreEqual(1, match.Health);
            Assert.AreEqual(InkMatchController.Phase.AwaitResult, match.CurrentPhase);
            Assert.AreNotEqual("Победа", match.ResultText);

            var final = new ZoneCounter[DeadSlot.MaxZones];
            final[DeadSlot.BeaconSlot].Total = 100;
            match.ApplyCounterSnapshot(new ZoneReadbackResult
            {
                Success = true,
                Generation = world.WorldGeneration,
                Step = match.FinalStep,
                Counters = final,
            });
            Assert.AreEqual(0, match.Health);
            Assert.AreEqual(InkMatchController.Phase.Result, match.CurrentPhase);
            Assert.AreEqual("Поражение", match.ResultText);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Match_StrokeSpendAndQueueOverflowDoesNotAbortCost()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(PlayAsset, out SimulationWorld world);
        InkMatchController match = host.AddComponent<InkMatchController>();
        try
        {
            match.BeginMatch(true);
            float before = match.Ink;
            match.HandleStrokeSegment(0, Vector3.zero, new Vector3(4f, 0f, 0f), 3f);
            Assert.AreEqual(before - 2f, match.Ink, 0.001f);

            var segment = new StrokeSegment { A = Vector3.zero, B = Vector3.right, Radius = 3f, Weight = 1f };
            while (world.PendingStrokeCount < SimulationWorld.StrokeQueueCapacity)
            {
                world.EnqueueStroke(segment);
            }

            float ink = match.Ink;
            match.HandleStrokeSegment(1, Vector3.zero, new Vector3(2f, 0f, 0f), 3f);
            Assert.AreEqual(ink, match.Ink, 0.001f);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Match_StrokePresetThroughInputFeed_RadiusCostGateShortageAndReplay()
    {
        Assume.That(SystemInfo.supportsComputeShaders);

        // Basic preset is the default of a fresh match; the segment goes
        // through InkInput (Feed -> recognizer -> OnStrokeMoved -> match -> queue).
        GameObject basicHost = CreateWorld(PlayAsset, out SimulationWorld basicWorld);
        InkMatchController basicMatch = basicHost.AddComponent<InkMatchController>();
        InkInput basicInput = basicHost.AddComponent<InkInput>();
        GameObject basicCamHost = CreateStrokeTestCamera(out Camera basicCam);
        try
        {
            WireStrokeInput(basicInput, basicWorld, basicMatch, basicCam);
            Assert.AreEqual(InkMatchController.StrokePreset.Basic, basicMatch.Preset);
            Assert.AreEqual(3f, basicInput.StrokeRadius, 0.001f);
            basicMatch.BeginMatch(true);
            GestureStroke(basicInput, basicCam, Vector3.zero, new Vector3(4f, 0f, 0f), 0f);
            Assert.AreEqual(1, basicWorld.PendingStrokeCount);
            StrokeSegment basicSegment = PeekQueuedStroke(basicWorld, 0);
            Assert.AreEqual(3f, basicSegment.Radius, 0.001f);
            Assert.AreEqual(4f, Vector3.Distance(basicSegment.A, basicSegment.B), 0.02f);
            Assert.AreEqual(2f, basicMatch.InkSpentStroke, 0.01f);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(basicHost);
            UnityEngine.Object.DestroyImmediate(basicCamHost);
        }

        GameObject host = CreateWorld(PlayAsset, out SimulationWorld world);
        InkMatchController match = host.AddComponent<InkMatchController>();
        InkInput input = host.AddComponent<InkInput>();
        GameObject camHost = CreateStrokeTestCamera(out Camera cam);
        try
        {
            WireStrokeInput(input, world, match, cam);

            // Switching is allowed before the match, in both directions.
            match.SetStrokePreset(InkMatchController.StrokePreset.Wide);
            Assert.AreEqual(InkMatchController.StrokePreset.Wide, match.Preset);
            Assert.AreEqual(4f, input.StrokeRadius, 0.001f);
            match.SetStrokePreset(InkMatchController.StrokePreset.Basic);
            Assert.AreEqual(InkMatchController.StrokePreset.Basic, match.Preset);
            Assert.AreEqual(3f, input.StrokeRadius, 0.001f);
            match.SetStrokePreset(InkMatchController.StrokePreset.Wide);
            Assert.AreEqual(4f, input.StrokeRadius, 0.001f);

            match.BeginMatch(true);
            GestureStroke(input, cam, Vector3.zero, new Vector3(4f, 0f, 0f), 0f);
            Assert.AreEqual(1, world.PendingStrokeCount);
            StrokeSegment wideSegment = PeekQueuedStroke(world, 0);
            Assert.AreEqual(4f, wideSegment.Radius, 0.001f);
            Assert.AreEqual(4f, Vector3.Distance(wideSegment.A, wideSegment.B), 0.02f);
            Assert.AreEqual(1.2f, match.InkSpentStroke, 0.01f);

            // Switching inside a started match is a no-op.
            match.SetStrokePreset(InkMatchController.StrokePreset.Basic);
            Assert.AreEqual(InkMatchController.StrokePreset.Wide, match.Preset);
            Assert.AreEqual(4f, input.StrokeRadius, 0.001f);

            // Play Again keeps the chosen preset.
            match.PlayAgain();
            Assert.AreEqual(InkMatchController.StrokePreset.Wide, match.Preset);
            GestureStroke(input, cam, new Vector3(10f, 0f, 0f), new Vector3(14f, 0f, 0f), 10f);
            Assert.AreEqual(1, world.PendingStrokeCount);
            Assert.AreEqual(4f, PeekQueuedStroke(world, 0).Radius, 0.001f);
            Assert.AreEqual(1.2f, match.InkSpentStroke, 0.01f);

            // Shortage in wide preset: only the affordable 2 m of a 4 m
            // segment are queued, for exactly the remaining ink.
            SetMatchInk(match, 0.6f);
            float spendBeforeShortage = match.InkSpentStroke;
            FeedStrokePoint(input, cam, StrokeGesturePhase.Began, new Vector3(20f, 0f, 0f), 20f);
            FeedStrokePoint(input, cam, StrokeGesturePhase.Moved, new Vector3(24f, 0f, 0f), 20.05f);
            Assert.AreEqual(2, world.PendingStrokeCount);
            StrokeSegment shortSegment = PeekQueuedStroke(world, 1);
            Assert.AreEqual(4f, shortSegment.Radius, 0.001f);
            Assert.AreEqual(2f, Vector3.Distance(shortSegment.A, shortSegment.B), 0.02f);
            Assert.AreEqual(spendBeforeShortage + 0.6f, match.InkSpentStroke, 0.01f);

            // The same finger stays aborted until release, even after ink
            // is available again: no further segment is accepted.
            SetMatchInk(match, 10f);
            FeedStrokePoint(input, cam, StrokeGesturePhase.Moved, new Vector3(28f, 0f, 0f), 20.1f);
            Assert.AreEqual(2, world.PendingStrokeCount);
            Assert.AreEqual(spendBeforeShortage + 0.6f, match.InkSpentStroke, 0.01f);
            FeedStrokePoint(input, cam, StrokeGesturePhase.Ended, new Vector3(28f, 0f, 0f), 20.15f);

            // A new gesture may draw again.
            GestureStroke(input, cam, new Vector3(30f, 0f, 0f), new Vector3(34f, 0f, 0f), 21f);
            Assert.AreEqual(3, world.PendingStrokeCount);
            Assert.AreEqual(4f, PeekQueuedStroke(world, 2).Radius, 0.001f);
            Assert.AreEqual(spendBeforeShortage + 0.6f + 1.2f, match.InkSpentStroke, 0.01f);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
            UnityEngine.Object.DestroyImmediate(camHost);
        }
    }

    private static GameObject CreateStrokeTestCamera(out Camera cam)
    {
        GameObject host = new GameObject("G3StrokeCamera");
        cam = host.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 10f;
        cam.nearClipPlane = 1f;
        cam.farClipPlane = 200f;
        cam.pixelRect = new Rect(0f, 0f, 1600f, 900f);
        cam.aspect = 1600f / 900f;
        cam.transform.position = new Vector3(2f, 50f, 0f);
        cam.transform.rotation = Quaternion.LookRotation(new Vector3(0f, -1f, 0f), new Vector3(0f, 0f, 1f));
        cam.ResetWorldToCameraMatrix();
        cam.ResetProjectionMatrix();
        return host;
    }

    private static void WireStrokeInput(InkInput input, SimulationWorld world, InkMatchController match, Camera cam)
    {
        SerializedObject so = new SerializedObject(input);
        so.FindProperty("world").objectReferenceValue = world;
        so.FindProperty("match").objectReferenceValue = match;
        so.FindProperty("rayCamera").objectReferenceValue = cam;
        so.ApplyModifiedPropertiesWithoutUndo();

        // Awake does not reliably run for components added in EditMode;
        // run it once if the recognizer has no subscribers yet.
        FieldInfo recognizerField = typeof(InkInput).GetField(
            "recognizer", BindingFlags.Instance | BindingFlags.NonPublic);
        object recognizer = recognizerField.GetValue(input);
        FieldInfo beganField = recognizer.GetType().GetField(
            "StrokeBegan", BindingFlags.Instance | BindingFlags.NonPublic);
        if (beganField.GetValue(recognizer) == null)
        {
            MethodInfo awake = typeof(InkInput).GetMethod(
                "Awake", BindingFlags.Instance | BindingFlags.NonPublic);
            awake.Invoke(input, null);
        }
    }

    private static void GestureStroke(InkInput input, Camera cam, Vector3 from, Vector3 to, float time)
    {
        FeedStrokePoint(input, cam, StrokeGesturePhase.Began, from, time);
        FeedStrokePoint(input, cam, StrokeGesturePhase.Moved, to, time + 0.05f);
        FeedStrokePoint(input, cam, StrokeGesturePhase.Ended, to, time + 0.1f);
    }

    private static void FeedStrokePoint(InkInput input, Camera cam, StrokeGesturePhase phase, Vector3 worldPoint, float time)
    {
        Vector3 screen3 = cam.WorldToScreenPoint(worldPoint);
        Vector2 screen = new Vector2(screen3.x, screen3.y);
        // Width 100 sets the recognizer threshold (3% of width) far below
        // the segment's pixel distance, so the first Moved raises one segment.
        MethodInfo feed = typeof(InkInput).GetMethod(
            "Feed", BindingFlags.Instance | BindingFlags.NonPublic);
        feed.Invoke(input, new object[] { 0, phase, screen, time, 100f });
    }

    private static StrokeSegment PeekQueuedStroke(SimulationWorld world, int index)
    {
        FieldInfo queueField = typeof(SimulationWorld).GetField(
            "strokeQueue", BindingFlags.Instance | BindingFlags.NonPublic);
        StrokeSegment[] queue = (StrokeSegment[])queueField.GetValue(world);
        Assert.Greater(queue.Length, index);
        return queue[index];
    }

    private static void SetMatchInk(InkMatchController match, float ink)
    {
        FieldInfo inkField = typeof(InkMatchController).GetField(
            "ink", BindingFlags.Instance | BindingFlags.NonPublic);
        inkField.SetValue(match, ink);
    }

    private static ZoneCommand Kill(Vector2 center, float radius, int slot, bool first, uint order)
    {
        return new ZoneCommand
        {
            Center = center,
            Radius = radius,
            TeamMask = 0b11,
            Action = (uint)ZoneAction.Kill,
            SlotId = (uint)slot,
            FirstStep = first ? 1u : 0u,
            Order = order,
        };
    }

    private static GameObject CreateWorld(string assetPath, out SimulationWorld world)
    {
        GameObject host = new GameObject("G3World");
        host.SetActive(false);
        world = host.AddComponent<SimulationWorld>();
        SerializedObject so = new SerializedObject(world);
        so.FindProperty("effect").objectReferenceValue = AssetDatabase.LoadAssetAtPath<EffectAsset>(assetPath);
        so.FindProperty("useRuntimeCopy").boolValue = true;
        AssignLibrary(so.FindProperty("passLibrary"));
        so.ApplyModifiedPropertiesWithoutUndo();
        host.SetActive(true);
        world.Rebuild();
        Assert.IsTrue(world.enabled, "world failed to build");
        return host;
    }

    private static void PauseMotion(SimulationWorld world)
    {
        SerializedObject so = new SerializedObject(world.Effect);
        so.FindProperty("simulationSpeed").floatValue = 0f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void AssignLibrary(SerializedProperty library)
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
            "Assets/Shaders/GPU/Passes/PoolZonePasses.compute",
        };
        library.arraySize = paths.Length;
        for (int i = 0; i < paths.Length; i++)
        {
            library.GetArrayElementAtIndex(i).objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<ComputeShader>(paths[i]);
        }
    }

    private static void Step(SimulationWorld world)
    {
        MethodInfo update = typeof(SimulationWorld).GetMethod(
            "Update", BindingFlags.Instance | BindingFlags.NonPublic);
        update.Invoke(world, null);
    }

    private static uint[] ReadTeams(SimulationWorld world)
    {
        Assert.IsTrue(world.TryGetParticleBuffer(BuiltinAttributes.TeamId, out GraphicsBuffer buffer));
        var data = new uint[buffer.count];
        buffer.GetData(data);
        return data;
    }

    private static Vector3[] ReadPositions(SimulationWorld world)
    {
        Assert.IsTrue(world.TryGetParticleBuffer(BuiltinAttributes.Position, out GraphicsBuffer buffer));
        var data = new Vector3[buffer.count];
        buffer.GetData(data);
        return data;
    }

    private static void Freeze(SimulationWorld world, int index, Vector3 position, uint team)
    {
        Assert.IsTrue(world.TryGetParticleBuffer(BuiltinAttributes.Position, out GraphicsBuffer pos));
        Assert.IsTrue(world.TryGetParticleBuffer(BuiltinAttributes.TeamId, out GraphicsBuffer teams));
        Assert.IsTrue(world.TryGetParticleBuffer(BuiltinAttributes.Velocity, out GraphicsBuffer vel));
        pos.SetData(new[] { position }, 0, index, 1);
        teams.SetData(new[] { team }, 0, index, 1);
        vel.SetData(new[] { Vector3.zero }, 0, index, 1);
    }

    private static ZoneCounter[] ReadCounters(SimulationWorld world)
    {
        ZoneCounter[] copy = null;
        world.RequestZoneCounters(result =>
        {
            Assert.IsTrue(result.Success);
            copy = result.Counters;
        });
        UnityEngine.Rendering.AsyncGPUReadback.WaitAllRequests();
        Assert.IsNotNull(copy);
        return copy;
    }

    private static int CountParticles(EffectAsset asset)
    {
        SwarmSource swarm = (SwarmSource)asset.ResolveSource();
        int n = 0;
        for (int i = 0; i < swarm.Spawns.Count; i++)
        {
            n += swarm.Spawns[i].Count;
        }

        return n;
    }

    private static bool IsEnabled(string scenePath)
    {
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        for (int i = 0; i < scenes.Length; i++)
        {
            if (scenes[i].path == scenePath)
            {
                return scenes[i].enabled;
            }
        }

        return false;
    }
}
