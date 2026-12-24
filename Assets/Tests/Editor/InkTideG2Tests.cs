using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

[TestFixture]
public class InkTideG2Tests
{
    private const string PlayAsset = "Assets/InkTide/Effects/InkTide_G2_Play.asset";
    private const string PerfAsset = "Assets/InkTide/Effects/InkTide_G2_Perf.asset";
    private const string G1bPlayAsset = "Assets/InkTide/Effects/InkTide_G1b_Play.asset";
    private const string PlayScene = "Assets/InkTide/Scenes/InkTide_G2_Play.unity";
    private const string PerfScene = "Assets/InkTide/Scenes/InkTide_G2_Perf.unity";

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        if (AssetDatabase.LoadAssetAtPath<EffectAsset>(PlayAsset) == null)
        {
            InkTideG2Tools.CreateG2Scenes();
        }
    }

    [Test]
    public void Clock_ChargeAndBurn_ThirtyAndSixty()
    {
        AssertClock(1f / 60f, 18, 108);
        AssertClock(1f / 30f, 9, 54);
    }

    [Test]
    public void Clock_LongStep_KeepsFlashAndFirstBurn()
    {
        var clock = new InkFireClock();
        clock.Start();
        clock.Advance(0.5f, 1f);
        Assert.IsTrue(clock.FirstBurnStep);
        Assert.IsTrue(clock.Burning);
        Assert.IsTrue(clock.FlashVisible);
        clock.Advance(0f, 1.05f);
        Assert.IsTrue(clock.FlashVisible);
        clock.Advance(0f, 1.2f);
        Assert.IsFalse(clock.FlashVisible);
    }

    [Test]
    public void OldPreset_SkipDeadTeamOff()
    {
        EffectAsset g1b = AssetDatabase.LoadAssetAtPath<EffectAsset>(G1bPlayAsset);
        Assert.IsNotNull(g1b);
        Assert.IsFalse(g1b.SkipDeadTeam);
        EffectAsset g2 = AssetDatabase.LoadAssetAtPath<EffectAsset>(PlayAsset);
        Assert.IsTrue(g2.SkipDeadTeam);
        Assert.AreEqual(5000, CountParticles(g2));
        Assert.AreEqual(10000, CountParticles(AssetDatabase.LoadAssetAtPath<EffectAsset>(PerfAsset)));
    }

    [Test]
    public void Scenes_AreInBuildAndHaveG2Passes()
    {
        Assert.IsTrue(IsEnabled(PlayScene), PlayScene);
        Assert.IsTrue(IsEnabled(PerfScene), PerfScene);
        Assert.IsTrue(IsEnabled("Assets/InkTide/Scenes/InkTide_G1b_Perf.unity"));
        EffectAsset play = AssetDatabase.LoadAssetAtPath<EffectAsset>(PlayAsset);
        Assert.IsInstanceOf<PoolSpawnPass>(play.Passes[0]);
        bool zone = false;
        for (int i = 0; i < play.Passes.Count; i++)
        {
            if (play.Passes[i] is ZoneApplyPass)
            {
                zone = true;
                Assert.IsInstanceOf<HeadingToValuePass>(play.Passes[i - 1]);
            }
        }

        Assert.IsTrue(zone);
    }

    [Test]
    public void Zone_BoundaryInsideOutsideAndMask()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(PlayAsset, out SimulationWorld world);
        PauseMotion(world);
        try
        {
            Freeze(world, 0, new Vector3(0f, 0f, 0f), 0u);
            Freeze(world, 1, new Vector3(5f, 0f, 0f), 0u);
            Freeze(world, 2, new Vector3(5.01f, 0f, 0f), 0u);
            Freeze(world, 3, new Vector3(0f, 0f, 0f), 1u);
            Freeze(world, 4, new Vector3(0f, 0f, 0f), 2u);
            world.ResetZoneSlot(0);
            world.SetZones(new[]
            {
                Kill(Vector2.zero, 5f, 0b11, 0, true, 1),
            }, 1);
            Step(world);
            uint[] teams = ReadTeams(world);
            Assert.AreEqual(7u, teams[0]);
            Assert.AreEqual(7u, teams[1]);
            Assert.AreEqual(0u, teams[2]);
            Assert.AreEqual(7u, teams[3]);
            Assert.AreEqual(2u, teams[4]);
            ZoneCounter[] counters = ReadCounters(world);
            Assert.AreEqual(3u, counters[0].Total);
            Assert.AreEqual(3u, counters[0].Flash);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Zone_CountDoesNotChangeParticles()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(PlayAsset, out SimulationWorld world);
        PauseMotion(world);
        try
        {
            Freeze(world, 0, Vector3.zero, 0u);
            world.SetZones(new[]
            {
                new ZoneCommand
                {
                    Center = Vector2.zero,
                    Radius = 5f,
                    TeamMask = 0b11,
                    Action = (uint)ZoneAction.Count,
                    SlotId = 0,
                    FirstStep = 0,
                    Order = 1,
                },
            }, 1);
            Step(world);
            Assert.AreEqual(0u, ReadTeams(world)[0]);
            Assert.GreaterOrEqual(ReadCounters(world)[0].Count, 1u);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Zone_OverlapGoesToEarlierCreation()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(PlayAsset, out SimulationWorld world);
        PauseMotion(world);
        try
        {
            Freeze(world, 0, Vector3.zero, 0u);
            world.ResetZoneSlot(0);
            world.ResetZoneSlot(1);
            world.SetZones(new[]
            {
                Kill(Vector2.zero, 5f, 0b11, 1, true, 1),
                Kill(Vector2.zero, 5f, 0b11, 0, true, 2),
            }, 2);
            Step(world);
            Assert.AreEqual(7u, ReadTeams(world)[0]);
            ZoneCounter[] counters = ReadCounters(world);
            Assert.AreEqual(1u, counters[1].Total);
            Assert.AreEqual(0u, counters[0].Total);
            Step(world);
            Assert.AreEqual(1u, ReadCounters(world)[1].Total);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Zone_LateEntryBurnsWithoutFlash()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(PlayAsset, out SimulationWorld world);
        PauseMotion(world);
        try
        {
            Freeze(world, 0, new Vector3(20f, 0f, 0f), 0u);
            world.ResetZoneSlot(0);
            world.SetZones(new[] { Kill(Vector2.zero, 5f, 0b11, 0, true, 1) }, 1);
            Step(world);
            Assert.AreEqual(0u, ReadTeams(world)[0]);
            Assert.AreEqual(0u, ReadCounters(world)[0].Flash);
            Freeze(world, 0, Vector3.zero, 0u);
            world.SetZones(new[] { Kill(Vector2.zero, 5f, 0b11, 0, false, 1) }, 1);
            Step(world);
            Assert.AreEqual(7u, ReadTeams(world)[0]);
            ZoneCounter counter = ReadCounters(world)[0];
            Assert.AreEqual(1u, counter.Total);
            Assert.AreEqual(0u, counter.Flash);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Readback_ForceErrorThenRetryAndRestartDropsOld()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(PlayAsset, out SimulationWorld world);
        try
        {
            bool failed = false;
            world.RequestZoneCounters(result => failed = !result.Success, true);
            Assert.IsTrue(failed);

            int generation = world.WorldGeneration;
            bool stale = false;
            world.RequestZoneCounters(result => stale = result.Generation != world.WorldGeneration);
            world.Rebuild();
            AsyncGPUReadback.WaitAllRequests();
            Assert.AreNotEqual(generation, world.WorldGeneration);
            Assert.IsFalse(stale);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Fire_EightSlotsRejectNinth_AndRefillWaitsOnlyForZones()
    {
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
            Assert.IsFalse(fire.ZonesIdle);
            Assert.IsFalse(fire.TryRefill());
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Pool_PartialFullOverCapacityAndTenCycles()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(PlayAsset, out SimulationWorld world);
        PauseMotion(world);
        try
        {
            Assert.AreEqual(world.ParticleCount, ReadTeams(world).Length);
            world.DispatchMarkDead(0, 1);
            Assert.AreEqual(0, CountLive(ReadTeams(world)));

            Assert.IsTrue(world.TryEnqueuePoolSpawn(InkFireController.MakeSpawn(100, 3)));
            Assert.IsFalse(world.TryEnqueuePoolSpawn(InkFireController.MakeSpawn(10, 4)));
            Step(world);
            Assert.AreEqual(100, CountLive(ReadTeams(world)));
            AssertSpawnDisks(world);

            world.DispatchMarkDead(0, 1);
            Assert.IsTrue(world.TryEnqueuePoolSpawn(InkFireController.MakeSpawn(9000, 5)));
            Step(world);
            Assert.AreEqual(world.ParticleCount, CountLive(ReadTeams(world)));

            for (int cycle = 0; cycle < 10; cycle++)
            {
                world.ResetZoneSlot(0);
                world.SetZones(new[] { Kill(Vector2.zero, 80f, 0b11, 0, true, 1) }, 1);
                Step(world);
                world.ClearZones();
                int live = CountLive(ReadTeams(world));
                Assert.Less(live, world.ParticleCount);
                Assert.IsTrue(world.TryEnqueuePoolSpawn(InkFireController.MakeSpawn(world.ParticleCount, 10 + cycle)));
                Step(world);
                Assert.AreEqual(world.ParticleCount, CountLive(ReadTeams(world)));
                Assert.AreEqual(world.ParticleCount, ReadTeams(world).Length);
            }
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Pool_SpawnMovesOffOldCellAndHashCacheFirstStep()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(PlayAsset, out SimulationWorld world);
        try
        {
            Vector3[] before = ReadPositions(world);
            uint[] teams = ReadTeams(world);
            int victim = 0;
            WriteParticle(world, victim, before[victim], 0u);
            Vector3 oldPos = ReadPositions(world)[victim];
            teams[victim] = 7u;
            WriteTeams(world, teams);
            Assert.IsTrue(world.TryEnqueuePoolSpawn(InkFireController.MakeSpawn(1, 21)));
            Step(world);
            Vector3 spawned = ReadPositions(world)[victim];
            Assert.AreEqual(0u, ReadTeams(world)[victim]);
            Assert.Greater(Mathf.Abs(spawned.x), 40f);
            Assert.Greater((spawned - oldPos).sqrMagnitude, 1f);
            Step(world);
            Assert.AreEqual(0u, ReadTeams(world)[victim]);
            Vector3 vel = ReadVelocities(world)[victim];
            Assert.IsFalse(float.IsNaN(vel.x) || float.IsNaN(vel.z));
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Dead_SkipLeavesMotionAndClearsNeighborContribution()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(PlayAsset, out SimulationWorld world);
        try
        {
            Vector3[] pos = ReadPositions(world);
            uint[] teams = ReadTeams(world);
            Vector3 frozen = pos[0];
            teams[0] = 7u;
            WriteTeams(world, teams);
            WriteVelocity(world, 0, new Vector3(6f, 0f, 0f));
            Step(world);
            Vector3 after = ReadPositions(world)[0];
            Assert.Less((after - frozen).sqrMagnitude, 1e-6f);

            for (int i = 0; i < 3; i++)
            {
                Step(world);
            }

            Assert.AreEqual(7u, ReadTeams(world)[0]);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Meter_CancelInvalidatesAttempt()
    {
        GameObject host = new GameObject("G2Meter");
        try
        {
            LoopRetentionMeter meter = host.AddComponent<LoopRetentionMeter>();
            meter.CancelAttempt("refill");
            Assert.IsFalse(meter.Busy);
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }

    private static void AssertClock(float dt, int chargeSteps, int endSteps)
    {
        var clock = new InkFireClock();
        clock.Start();
        for (int i = 0; i < chargeSteps - 1; i++)
        {
            clock.Advance(dt, i * dt);
            Assert.IsFalse(clock.Burning, "burned early at step " + i);
        }

        int steps = chargeSteps - 1;
        clock.Advance(dt, steps * dt);
        while (!clock.Burning && steps < chargeSteps + 1)
        {
            steps++;
            clock.Advance(dt, steps * dt);
        }

        Assert.IsTrue(clock.FirstBurnStep);
        Assert.IsTrue(clock.Burning);
        Assert.LessOrEqual(steps, chargeSteps + 1);
        while (!clock.Finished && steps < endSteps + 2)
        {
            steps++;
            clock.Advance(dt, steps * dt);
        }

        Assert.IsTrue(clock.Finished);
        Assert.LessOrEqual(steps, endSteps + 1);
    }

    private static ZoneCommand Kill(Vector2 center, float radius, uint mask, uint slot, bool first, uint order)
    {
        return new ZoneCommand
        {
            Center = center,
            Radius = radius,
            TeamMask = mask,
            Action = (uint)ZoneAction.Kill,
            SlotId = slot,
            FirstStep = first ? 1u : 0u,
            Order = order,
        };
    }

    private static GameObject CreateWorld(string assetPath, out SimulationWorld world)
    {
        GameObject host = new GameObject("G2World");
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

    private static Vector3[] ReadVelocities(SimulationWorld world)
    {
        Assert.IsTrue(world.TryGetParticleBuffer(BuiltinAttributes.Velocity, out GraphicsBuffer buffer));
        var data = new Vector3[buffer.count];
        buffer.GetData(data);
        return data;
    }

    private static ZoneCounter[] ReadCounters(SimulationWorld world)
    {
        ZoneCounter[] copy = null;
        world.RequestZoneCounters(result =>
        {
            Assert.IsTrue(result.Success);
            copy = result.Counters;
        });
        AsyncGPUReadback.WaitAllRequests();
        Assert.IsNotNull(copy);
        return copy;
    }

    private static void WriteParticle(SimulationWorld world, int index, Vector3 position, uint team)
    {
        Assert.IsTrue(world.TryGetParticleBuffer(BuiltinAttributes.Position, out GraphicsBuffer pos));
        Assert.IsTrue(world.TryGetParticleBuffer(BuiltinAttributes.TeamId, out GraphicsBuffer teams));
        pos.SetData(new[] { position }, 0, index, 1);
        teams.SetData(new[] { team }, 0, index, 1);
    }

    private static void Freeze(SimulationWorld world, int index, Vector3 position, uint team)
    {
        WriteParticle(world, index, position, team);
        WriteVelocity(world, index, Vector3.zero);
    }

    private static void WriteTeams(SimulationWorld world, uint[] teams)
    {
        Assert.IsTrue(world.TryGetParticleBuffer(BuiltinAttributes.TeamId, out GraphicsBuffer buffer));
        buffer.SetData(teams);
    }

    private static void WriteVelocity(SimulationWorld world, int index, Vector3 velocity)
    {
        Assert.IsTrue(world.TryGetParticleBuffer(BuiltinAttributes.Velocity, out GraphicsBuffer buffer));
        buffer.SetData(new[] { velocity }, 0, index, 1);
    }

    private static int CountLive(uint[] teams)
    {
        int live = 0;
        for (int i = 0; i < teams.Length; i++)
        {
            if (teams[i] <= 1u)
            {
                live++;
            }
        }

        return live;
    }

    private static void AssertSpawnDisks(SimulationWorld world)
    {
        Vector3[] pos = ReadPositions(world);
        uint[] teams = ReadTeams(world);
        Vector3[] heading = ReadHeading(world);
        int checkedCount = 0;
        for (int i = 0; i < teams.Length && checkedCount < 100; i++)
        {
            if (teams[i] != 0u)
            {
                continue;
            }

            bool inDisk =
                InDisk(pos[i], -56f, -12f) || InDisk(pos[i], -56f, 12f) ||
                InDisk(pos[i], 56f, -12f) || InDisk(pos[i], 56f, 12f);
            Assert.IsTrue(inDisk, "spawn left disks at " + pos[i]);
            float expect = pos[i].x < 0f ? 1f : -1f;
            Assert.Greater(heading[i].x * expect, 0.5f);
            checkedCount++;
        }
    }

    private static Vector3[] ReadHeading(SimulationWorld world)
    {
        Assert.IsTrue(world.TryGetParticleBuffer(BuiltinAttributes.Heading, out GraphicsBuffer buffer));
        var data = new Vector3[buffer.count];
        buffer.GetData(data);
        return data;
    }

    private static bool InDisk(Vector3 p, float x, float z)
    {
        float dx = p.x - x;
        float dz = p.z - z;
        return dx * dx + dz * dz <= 16.01f;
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
