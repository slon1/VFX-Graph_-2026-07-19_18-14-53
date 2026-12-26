using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

[TestFixture]
public class InkTideG4Tests
{
    private const string G4Asset = "Assets/InkTide/Effects/InkTide_G4_Play.asset";
    private const string G3Asset = "Assets/InkTide/Effects/InkTide_G3_Play.asset";
    private const string G4Scene = "Assets/InkTide/Scenes/InkTide_G4_Play.unity";

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        if (AssetDatabase.LoadAssetAtPath<EffectAsset>(G4Asset) == null
            || AssetDatabase.LoadAssetAtPath<SceneAsset>(G4Scene) == null)
        {
            InkTideG4Tools.CreateG4Play();
        }
    }

    [Test]
    public void Panel_OnlyBlocksInputWhereItIsDrawn()
    {
        GameObject host = new GameObject("InkTide panel input test");
        try
        {
            InkTidePanel panel = host.AddComponent<InkTidePanel>();
            Vector2 button = new Vector2(16f, Screen.height - 16f);
            Vector2 arena = new Vector2(16f, Screen.height - 80f);

            Assert.IsTrue(panel.ContainsScreenPoint(arena));
            panel.enabled = false;
            Assert.IsFalse(panel.ContainsScreenPoint(arena));
            Assert.IsFalse(panel.ContainsScreenPoint(button));

            panel.enabled = true;
            SetField(panel, "collapsed", true);
            Assert.IsTrue(panel.ContainsScreenPoint(button));
            Assert.IsFalse(panel.ContainsScreenPoint(arena));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void Asset_G4EnablesSharedNeighborhoodAndTeamCurrent()
    {
        EffectAsset g4 = AssetDatabase.LoadAssetAtPath<EffectAsset>(G4Asset);
        EffectAsset g3 = AssetDatabase.LoadAssetAtPath<EffectAsset>(G3Asset);
        Assert.AreEqual(6f, g4.Teams[0].Cruise);
        Assert.AreEqual(8f, g4.Teams[1].Cruise);
        Assert.AreEqual(4f, g4.Teams[0].Turn);
        Assert.AreEqual(4f, g4.Teams[1].Turn);
        Assert.AreEqual(1f, g4.Teams[0].CurrentResponse);
        Assert.AreEqual(0.6f, g4.Teams[1].CurrentResponse, 1e-5f);
        Assert.AreEqual(2f, g4.Teams[0].SeparationWeight);
        Assert.AreEqual(2f, g4.Teams[1].SeparationWeight);
        Assert.AreEqual(1f, g4.Teams[0].InterGroupSeparationMultiplier);
        Assert.AreEqual(1f, g4.Teams[1].InterGroupSeparationMultiplier);
        Assert.IsTrue(FindForce(g4).SharedNeighborhood);
        Assert.IsTrue(FindCurrent(g4, 6f).UseTeamCurrent);
        Assert.IsFalse(FindCurrent(g4, 0f).UseTeamCurrent);
        Assert.IsFalse(FindForce(g3).SharedNeighborhood);
        Assert.IsFalse(FindCurrent(g3, 6f).UseTeamCurrent);
        Assert.AreEqual(0f, g3.Teams[0].CurrentResponse);
        Assert.IsTrue(IsEnabled(G4Scene));
    }

    [Test]
    public void TeamUpload_ZeroCurrentResponseStaysZero()
    {
        var profile = new TeamProfile { Cruise = 6f, Turn = 4f, CurrentResponse = 0f };
        var scratch = new TeamParams[TeamProfile.MaxTeams];
        using (var buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, TeamProfile.MaxTeams, TeamParams.Stride))
        {
            TeamParams.Upload(buffer, new[] { profile }, scratch);
            var data = new TeamParams[TeamProfile.MaxTeams];
            buffer.GetData(data);
            Assert.AreEqual(0f, data[0].Motion.z);
            Assert.AreEqual(6f, data[0].Motion.x);
        }
    }

    [Test]
    public void Spawn_MixedWaveSplitsFiftyFastPerDisk()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(out SimulationWorld world);
        try
        {
            PauseMotion(world);
            world.DispatchMarkDead(0, 1);
            PoolSpawnRequest wave = InkMatchController.MakeWave(true, 2);
            wave.MixTeams = 1;
            Assert.IsTrue(world.TryEnqueuePoolSpawn(wave));
            Step(world);
            CountDisks(world, out int regular0, out int fast0, out int regular1, out int fast1);
            Assert.AreEqual(200, regular0);
            Assert.AreEqual(50, fast0);
            Assert.AreEqual(200, regular1);
            Assert.AreEqual(50, fast1);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Spawn_MixedWaveTenthFastPerDisk()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(out SimulationWorld world);
        try
        {
            PauseMotion(world);
            world.DispatchMarkDead(0, 1);
            PoolSpawnRequest wave = InkMatchController.MakeWave(true, 2);
            wave.MixTeams = 1;
            wave.MixPeriod = InkMatchController.FastEveryTenth;
            Assert.IsTrue(world.TryEnqueuePoolSpawn(wave));
            Step(world);
            CountDisks(world, out int regular0, out int fast0, out int regular1, out int fast1);
            Assert.AreEqual(225, regular0);
            Assert.AreEqual(25, fast0);
            Assert.AreEqual(225, regular1);
            Assert.AreEqual(25, fast1);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Spawn_ShortPoolKeepsMixPeriodRule()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(out SimulationWorld world);
        try
        {
            PauseMotion(world);
            world.DispatchMarkDead(0, 1);
            PoolSpawnRequest wave = InkMatchController.MakeWave(false, 4);
            wave.Count = 24;
            wave.MixTeams = 1;
            wave.MixPeriod = InkMatchController.FastEveryTenth;
            Assert.IsTrue(world.TryEnqueuePoolSpawn(wave));
            Step(world);
            CountDisks(world, out int regular0, out int fast0, out int regular1, out int fast1);
            Assert.AreEqual(11, regular0);
            Assert.AreEqual(1, fast0);
            Assert.AreEqual(11, regular1);
            Assert.AreEqual(1, fast1);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Spawn_ShortPoolKeepsEveryFifth()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(out SimulationWorld world);
        try
        {
            PauseMotion(world);
            world.DispatchMarkDead(0, 1);
            PoolSpawnRequest wave = InkMatchController.MakeWave(false, 4);
            wave.Count = 12;
            wave.MixTeams = 1;
            Assert.IsTrue(world.TryEnqueuePoolSpawn(wave));
            Step(world);
            CountDisks(world, out int regular0, out int fast0, out int regular1, out int fast1);
            Assert.AreEqual(5, regular0);
            Assert.AreEqual(1, fast0);
            Assert.AreEqual(5, regular1);
            Assert.AreEqual(1, fast1);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Spawn_DefaultRequestStaysTeamZero()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(out SimulationWorld world);
        try
        {
            PauseMotion(world);
            world.DispatchMarkDead(0, 1);
            Assert.IsTrue(world.TryEnqueuePoolSpawn(InkMatchController.MakeWave(true, 1)));
            Step(world);
            uint[] teams = ReadTeams(world);
            int live = 0;
            for (int i = 0; i < teams.Length; i++)
            {
                if (teams[i] == 7u)
                {
                    continue;
                }

                live++;
                Assert.AreEqual(0u, teams[i]);
            }

            Assert.AreEqual(500, live);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Clock_FastChargeFiresAtFifteen()
    {
        var clock = new InkFireClock();
        clock.Start(InkFireClock.FastChargeSeconds);
        clock.Advance(0.14f, 1f);
        Assert.IsFalse(clock.Burning);
        clock.Advance(0.02f, 1.02f);
        Assert.IsTrue(clock.FirstBurnStep);
        Assert.AreEqual(InkFireClock.FastChargeSeconds, clock.Charge, 1e-5f);
    }

    [Test]
    public void Choice_PausesBeforeInputAndCanRepeatUpgrade()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(out SimulationWorld world);
        InkMatchController match = host.AddComponent<InkMatchController>();
        InkInput input = host.AddComponent<InkInput>();
        InkFireController fire = host.AddComponent<InkFireController>();
        SerializedObject matchSo = new SerializedObject(match);
        matchSo.FindProperty("g4Mode").boolValue = true;
        matchSo.FindProperty("world").objectReferenceValue = world;
        matchSo.FindProperty("input").objectReferenceValue = input;
        matchSo.FindProperty("fire").objectReferenceValue = fire;
        matchSo.ApplyModifiedPropertiesWithoutUndo();
        SerializedObject fireSo = new SerializedObject(fire);
        fireSo.FindProperty("world").objectReferenceValue = world;
        fireSo.FindProperty("match").objectReferenceValue = match;
        fireSo.ApplyModifiedPropertiesWithoutUndo();
        try
        {
            match.BeginMatch(true);
            Assert.AreEqual(InkMatchController.StrokePreset.Wide, match.Preset);
            SetField(match, "nextWave", 1);
            SetField(world, "simulationTime", 16f);
            Feed(input, StrokeGesturePhase.Began, new Vector2(100f, 100f));
            match.TickEarlyPause();
            Assert.AreEqual(InkMatchController.Phase.AwaitChoice, match.CurrentPhase);
            Assert.IsTrue(world.Paused);
            Assert.IsFalse(match.CombatEnabled);
            int queued = world.PendingStrokeCount;
            Feed(input, StrokeGesturePhase.Moved, new Vector2(400f, 100f));
            Assert.AreEqual(queued, world.PendingStrokeCount);
            float ink = match.Ink;
            match.HandleStrokeSegment(0, Vector3.zero, new Vector3(4f, 0f, 0f), 4f);
            Assert.AreEqual(ink, match.Ink, 0.001f);
            Assert.IsFalse(match.TryAcceptFire(out _));
            Assert.IsTrue(fire.TryPlace(Vector2.zero));
            InkFireClock clock = FirstFireClock(fire);
            clock.Advance(0.29f, 1f);
            Assert.IsFalse(clock.Burning);
            MethodInfo fireUpdate = typeof(InkFireController).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            fireUpdate.Invoke(fire, null);
            Assert.AreEqual(0.29f, clock.Age, 1e-4f);
            Assert.IsFalse(clock.Burning);
            clock.Advance(0.02f, 1.02f);
            Assert.IsTrue(clock.FirstBurnStep);

            var counters = new ZoneCounter[DeadSlot.MaxZones];
            match.ApplyCounterSnapshot(new ZoneReadbackResult
            {
                Success = true,
                Generation = world.WorldGeneration,
                Step = world.SimulationStep,
                Counters = counters,
            });
            Assert.AreEqual(InkMatchController.Phase.Choice, match.CurrentPhase);
            match.SelectUpgrade(InkMatchController.Upgrade.FastIgnite);
            Assert.AreEqual(InkMatchController.Phase.Match, match.CurrentPhase);
            Assert.IsFalse(world.Paused);
            match.TickEarlyPause();
            Assert.AreEqual(InkMatchController.Phase.Match, match.CurrentPhase);
            Assert.IsFalse(world.Paused);
            Assert.AreEqual(1f, world.CurrentUpgradeScale);
            Assert.AreEqual(InkFireClock.FastChargeSeconds, match.ActiveChargeSeconds, 1e-5f);

            SetField(match, "nextWave", 2);
            SetField(world, "simulationTime", 31f);
            match.TickEarlyPause();
            match.ApplyCounterSnapshot(new ZoneReadbackResult
            {
                Success = true,
                Generation = world.WorldGeneration,
                Step = world.SimulationStep,
                Counters = counters,
            });
            match.SelectUpgrade(InkMatchController.Upgrade.FastIgnite);
            Assert.AreEqual(InkMatchController.Upgrade.FastIgnite, match.CurrentUpgrade);

            match.PlayAgain();
            Assert.AreEqual(InkMatchController.Upgrade.None, match.CurrentUpgrade);
            Assert.AreEqual(1f, world.CurrentUpgradeScale);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Choice_ZeroHealthBeatsSelection()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(out SimulationWorld world);
        InkMatchController match = host.AddComponent<InkMatchController>();
        SerializedObject matchSo = new SerializedObject(match);
        matchSo.FindProperty("g4Mode").boolValue = true;
        matchSo.FindProperty("world").objectReferenceValue = world;
        matchSo.ApplyModifiedPropertiesWithoutUndo();
        try
        {
            match.BeginMatch(true);
            SetField(match, "nextWave", 1);
            SetField(world, "simulationTime", 16f);
            match.TickEarlyPause();
            var counters = new ZoneCounter[DeadSlot.MaxZones];
            counters[DeadSlot.BeaconSlot].Total = 100;
            match.ApplyCounterSnapshot(new ZoneReadbackResult
            {
                Success = true,
                Generation = world.WorldGeneration,
                Step = world.SimulationStep,
                Counters = counters,
            });
            Assert.AreEqual(InkMatchController.Phase.Result, match.CurrentPhase);
            Assert.AreEqual("Поражение", match.ResultText);
            match.SelectUpgrade(InkMatchController.Upgrade.StrongCurrent);
            Assert.AreEqual(InkMatchController.Upgrade.None, match.CurrentUpgrade);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    private static InkMatchController CreateGrowthMatch(GameObject host, SimulationWorld world, bool growth)
    {
        InkMatchController match = host.AddComponent<InkMatchController>();
        InkInput input = host.AddComponent<InkInput>();
        InkFireController fire = host.AddComponent<InkFireController>();
        SerializedObject matchSo = new SerializedObject(match);
        matchSo.FindProperty("g4Mode").boolValue = true;
        matchSo.FindProperty("world").objectReferenceValue = world;
        matchSo.FindProperty("input").objectReferenceValue = input;
        matchSo.FindProperty("fire").objectReferenceValue = fire;
        matchSo.ApplyModifiedPropertiesWithoutUndo();
        SerializedObject fireSo = new SerializedObject(fire);
        fireSo.FindProperty("world").objectReferenceValue = world;
        fireSo.FindProperty("match").objectReferenceValue = match;
        fireSo.ApplyModifiedPropertiesWithoutUndo();
        if (growth)
        {
            match.SetBeaconGrowthTrial(true);
        }

        return match;
    }

    private static void OpenChoicePause(InkMatchController match, SimulationWorld world, int nextWave, float simulationTime)
    {
        SetField(match, "nextWave", nextWave);
        SetField(world, "simulationTime", simulationTime);
        match.TickEarlyPause();
        Assert.AreEqual(InkMatchController.Phase.AwaitChoice, match.CurrentPhase);
        var counters = new ZoneCounter[DeadSlot.MaxZones];
        match.ApplyCounterSnapshot(new ZoneReadbackResult
        {
            Success = true,
            Generation = world.WorldGeneration,
            Step = world.SimulationStep,
            Counters = counters,
        });
        Assert.AreEqual(InkMatchController.Phase.Choice, match.CurrentPhase);
    }

    private static float BeaconZoneRadius(InkMatchController match)
    {
        MethodInfo zone = typeof(InkMatchController).GetMethod("BeaconZone", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(zone, "BeaconZone");
        object command = zone.Invoke(match, null);
        FieldInfo radius = command.GetType().GetField("Radius");
        Assert.IsNotNull(radius, "ZoneCommand.Radius");
        return (float)radius.GetValue(command);
    }

    [Test]
    public void Growth_Off_KeepsBaseRadiusOnBothChoices()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(out SimulationWorld world);
        InkMatchController match = CreateGrowthMatch(host, world, growth: false);
        try
        {
            match.BeginMatch(true);
            Assert.IsFalse(match.BeaconGrowthTrial);
            Assert.AreEqual(3f, match.ActiveBeaconRadius, 1e-5f);

            OpenChoicePause(match, world, 1, 16f);
            Assert.AreEqual(3f, match.PendingBeaconRadius, 1e-5f);
            match.SelectUpgrade(InkMatchController.Upgrade.FastIgnite);
            Assert.AreEqual(3f, match.ActiveBeaconRadius, 1e-5f);
            Assert.AreEqual(3f, BeaconZoneRadius(match), 1e-5f);

            OpenChoicePause(match, world, 2, 31f);
            Assert.AreEqual(3f, match.PendingBeaconRadius, 1e-5f);
            match.SelectUpgrade(InkMatchController.Upgrade.StrongCurrent);
            Assert.AreEqual(3f, match.ActiveBeaconRadius, 1e-5f);
            Assert.AreEqual(3f, BeaconZoneRadius(match), 1e-5f);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Growth_On_AppliesBeforeResumeAndResetsOnReplay()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(out SimulationWorld world);
        InkMatchController match = CreateGrowthMatch(host, world, growth: true);
        try
        {
            match.BeginMatch(true);
            Assert.IsTrue(match.BeaconGrowthTrial);
            Assert.AreEqual(3f, match.ActiveBeaconRadius, 1e-5f);

            OpenChoicePause(match, world, 1, 16f);
            Assert.AreEqual(3f, match.ActiveBeaconRadius, 1e-5f);
            Assert.AreEqual(4f, match.PendingBeaconRadius, 1e-5f);
            int stepAtChoice = world.SimulationStep;
            match.SelectUpgrade(InkMatchController.Upgrade.FastIgnite);
            Assert.AreEqual(InkMatchController.Phase.Match, match.CurrentPhase);
            Assert.IsFalse(world.Paused);
            Assert.AreEqual(stepAtChoice, world.SimulationStep, "SelectUpgrade itself must not step the world");
            Assert.AreEqual(4f, match.ActiveBeaconRadius, 1e-5f);
            Assert.AreEqual(4f, BeaconZoneRadius(match), 1e-5f);

            OpenChoicePause(match, world, 2, 31f);
            Assert.AreEqual(4f, match.ActiveBeaconRadius, 1e-5f);
            Assert.AreEqual(4.5f, match.PendingBeaconRadius, 1e-5f);
            match.SelectUpgrade(InkMatchController.Upgrade.StrongCurrent);
            Assert.AreEqual(4.5f, match.ActiveBeaconRadius, 1e-5f);
            Assert.AreEqual(4.5f, BeaconZoneRadius(match), 1e-5f);

            match.PlayAgain();
            Assert.IsTrue(match.BeaconGrowthTrial, "restart keeps the trial choice");
            Assert.AreEqual(3f, match.ActiveBeaconRadius, 1e-5f);
            Assert.AreEqual(3f, BeaconZoneRadius(match), 1e-5f);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Growth_On_ZeroHealthOnBoundaryDoesNotGrow()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(out SimulationWorld world);
        InkMatchController match = CreateGrowthMatch(host, world, growth: true);
        try
        {
            match.BeginMatch(true);
            SetField(match, "nextWave", 1);
            SetField(world, "simulationTime", 16f);
            match.TickEarlyPause();
            Assert.AreEqual(InkMatchController.Phase.AwaitChoice, match.CurrentPhase);

            var counters = new ZoneCounter[DeadSlot.MaxZones];
            counters[DeadSlot.BeaconSlot].Total = 100;
            match.ApplyCounterSnapshot(new ZoneReadbackResult
            {
                Success = true,
                Generation = world.WorldGeneration,
                Step = world.SimulationStep,
                Counters = counters,
            });
            Assert.AreEqual(InkMatchController.Phase.Result, match.CurrentPhase);
            Assert.AreEqual("Поражение", match.ResultText);
            Assert.AreEqual(3f, match.ActiveBeaconRadius, 1e-5f);

            match.SelectUpgrade(InkMatchController.Upgrade.StrongCurrent);
            Assert.AreEqual(3f, match.ActiveBeaconRadius, 1e-5f);
            Assert.AreEqual(3f, BeaconZoneRadius(match), 1e-5f);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Rebalance_TrialDefaultsAreTenTenQuarterAndGlobalsUnchanged()
    {
        GameObject host = new GameObject("G4 rebalance trial defaults");
        try
        {
            InkMatchController match = host.AddComponent<InkMatchController>();
            Assert.AreEqual(InkMatchController.TrialRepulsionStrength, match.FireRepulsionStrength, 1e-5f);
            Assert.AreEqual(InkMatchController.TrialRepulsionRadius, match.FireRepulsionRadius, 1e-5f);
            Assert.AreEqual(InkMatchController.TrialRepulsionEdge, match.FireRepulsionEdge, 1e-5f);
            Assert.AreEqual(10f, InkMatchController.TrialRepulsionStrength);
            Assert.AreEqual(10f, InkMatchController.TrialRepulsionRadius);
            Assert.AreEqual(0.25f, InkMatchController.TrialRepulsionEdge);
            Assert.AreEqual(0.6f, InkG4Launch.DefaultRepulsionStrength, 1e-5f);
            Assert.AreEqual(5.5f, InkFireController.RepulsionRadius, 1e-5f);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void Control_ConfigureSetsOrdinaryMatchRun()
    {
        GameObject host = new GameObject("G4 control configure test");
        try
        {
            InkMatchController match = host.AddComponent<InkMatchController>();
            match.ConfigureControl(InkMatchController.FastEveryTenth);
            Assert.IsTrue(match.ControlRun);
            Assert.IsFalse(match.ProbeRun);
            Assert.IsFalse(match.BonusEnabled);
            Assert.IsTrue(match.BeaconGrowthTrial);
            Assert.IsTrue(match.FireRepulsionTrial);
            Assert.IsTrue(match.FireRepulsionFieldEnabled);
            Assert.AreEqual(InkMatchController.FastEveryTenth, match.FastPeriod);
            Assert.AreEqual(InkFireClock.TrialChargeSeconds, match.ActiveChargeSeconds, 1e-5f);
            Assert.AreEqual(9.6f, InkG4ControlMatch.LoopFireAtSeconds);
            Assert.AreEqual(6.2f, InkG4ControlMatch.InterceptFireAtSeconds);
            Assert.AreEqual(5, InkG4ControlMatch.EndWave);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void Control_QueueRoundTripsFastEveryOnce()
    {
        InkG4Launch.QueueEditorControlLaunch(InkMatchController.FastEveryTenth);
        Assert.IsTrue(InkG4Launch.TryGetControlFastEvery(out int fastEvery));
        Assert.AreEqual(InkMatchController.FastEveryTenth, fastEvery);
        Assert.IsFalse(InkG4Launch.TryGetControlFastEvery(out _));
        Assert.Throws<System.ArgumentException>(() => InkG4Launch.QueueEditorControlLaunch(7));
    }

    [Test]
    public void Perf_RescaleSpawnsSumsExactlyToPool()
    {
        SwarmSource swarm = new SwarmSource();
        swarm.Spawns = new System.Collections.Generic.List<SwarmSource.Spawn>();
        for (int i = 0; i < 4; i++)
        {
            swarm.Spawns.Add(new SwarmSource.Spawn { Count = 2500 });
        }

        Assert.AreEqual(20000, InkG4PerfDriver.RescaleSpawns(swarm, 20000));
        int sum = 0;
        for (int i = 0; i < swarm.Spawns.Count; i++)
        {
            Assert.AreEqual(5000, swarm.Spawns[i].Count);
            sum += swarm.Spawns[i].Count;
        }

        Assert.AreEqual(20000, sum);

        Assert.AreEqual(10001, InkG4PerfDriver.RescaleSpawns(swarm, 10001));
        sum = 0;
        for (int i = 0; i < swarm.Spawns.Count; i++)
        {
            sum += swarm.Spawns[i].Count;
        }

        Assert.AreEqual(10001, sum);
    }

    [Test]
    public void Perf_MakePerfSpawnUsesTenthFastShare()
    {
        PoolSpawnRequest request = InkG4PerfDriver.MakePerfSpawn(1234, 7);
        Assert.AreEqual(1234, request.Count);
        Assert.AreEqual(1, request.MixTeams);
        Assert.AreEqual(InkMatchController.FastEveryTenth, request.MixPeriod);
        Assert.AreEqual(10, request.MixPeriod);
    }

    [Test]
    public void Rebalance_FastPeriodToggleOnlyAcceptsFifthOrTenth()
    {
        GameObject host = new GameObject("G4 fast period test");
        try
        {
            InkMatchController match = host.AddComponent<InkMatchController>();
            Assert.AreEqual(InkMatchController.FastEveryFifth, match.FastPeriod);
            match.SetFastPeriod(InkMatchController.FastEveryTenth);
            Assert.AreEqual(InkMatchController.FastEveryTenth, match.FastPeriod);
            match.SetFastPeriod(7);
            Assert.AreEqual(InkMatchController.FastEveryTenth, match.FastPeriod);
            match.SetFastPeriod(InkMatchController.FastEveryFifth);
            Assert.AreEqual(InkMatchController.FastEveryFifth, match.FastPeriod);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void Growth_OnWithRepulsionTrial_StillGrowsAndKeepsTrialCharge()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(out SimulationWorld world);
        InkMatchController match = CreateGrowthMatch(host, world, growth: true);
        try
        {
            match.SetFireRepulsionTrial(true);
            match.BeginMatch(true);
            Assert.IsTrue(match.BeaconGrowthTrial);
            Assert.IsTrue(match.FireRepulsionTrial);
            Assert.AreEqual(InkFireClock.TrialChargeSeconds, match.ActiveChargeSeconds, 1e-5f);

            OpenChoicePause(match, world, 1, 16f);
            Assert.AreEqual(4f, match.PendingBeaconRadius, 1e-5f);
            match.SelectUpgrade(InkMatchController.Upgrade.StrongCurrent);
            Assert.AreEqual(4f, match.ActiveBeaconRadius, 1e-5f);
            Assert.AreEqual(4f, BeaconZoneRadius(match), 1e-5f);

            OpenChoicePause(match, world, 2, 31f);
            Assert.AreEqual(4.5f, match.PendingBeaconRadius, 1e-5f);
            match.SelectUpgrade(InkMatchController.Upgrade.StrongCurrent);
            Assert.AreEqual(4.5f, match.ActiveBeaconRadius, 1e-5f);
            Assert.AreEqual(InkFireClock.TrialChargeSeconds, match.ActiveChargeSeconds, 1e-5f);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void ProbeRadius_ValidParsedAndInvalidRejected()
    {
        MethodInfo parse = typeof(InkG4Launch).GetMethod("TryParseProbeArgs", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Static);
        Assert.IsNotNull(parse, "TryParseProbeArgs");

        object[] good =
        {
            new[] { "-inkG4Probe", "-inkG4BeaconRadius", "4.5" }, false, null, false, 0, false, 0f, false,
        };
        Assert.IsTrue((bool)parse.Invoke(null, good));
        Assert.IsTrue((bool)good[7], "found");
        Assert.AreEqual(4.5f, (float)good[6], 1e-5f);

        object[] bad =
        {
            new[] { "-inkG4Probe", "-inkG4BeaconRadius", "5.5" }, false, null, false, 0, false, 0f, false,
        };
        LogAssert.Expect(LogType.Error, "INK_G4_PROBE invalid beaconRadius=5.5 allowed=3,4,4.5");
        Assert.IsFalse((bool)parse.Invoke(null, bad), "radius 5.5 must be rejected in this trial");

        object[] wrongCulture =
        {
            new[] { "-inkG4Probe", "-inkG4BeaconRadius", "4,5" }, false, null, false, 0, false, 0f, false,
        };
        LogAssert.Expect(LogType.Error, "INK_G4_PROBE invalid beaconRadius=4,5 allowed=3,4,4.5");
        Assert.IsFalse((bool)parse.Invoke(null, wrongCulture), "comma decimal must be rejected");

        LogAssert.Expect(LogType.Error, "INK_G4_PROBE invalid beaconRadius=5 allowed=3,4,4.5");
        Assert.Throws<System.ArgumentException>(
            () => InkG4Launch.QueueEditorProbeLaunch("-inkG4Probe", "-inkG4BeaconRadius", "5"));
    }

    [Test]
    public void Probe_FixedRadiusBecomesActive()
    {
        GameObject host = new GameObject("G4 probe radius");
        try
        {
            InkMatchController match = host.AddComponent<InkMatchController>();
            Assert.AreEqual(3f, match.ActiveBeaconRadius, 1e-5f);
            match.ConfigureProbe(true, true, 1, InkMatchController.Upgrade.None, 4.5f);
            Assert.IsTrue(match.ProbeRun);
            Assert.AreEqual(4.5f, match.ActiveBeaconRadius, 1e-5f);
            Assert.AreEqual(4.5f, match.PendingBeaconRadius, 1e-5f, "probe radius stays fixed");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void Choice_StaleSnapshotDoesNotOpenLaterPauseOrFinish()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(out SimulationWorld world);
        InkMatchController match = host.AddComponent<InkMatchController>();
        SerializedObject matchSo = new SerializedObject(match);
        matchSo.FindProperty("g4Mode").boolValue = true;
        matchSo.FindProperty("world").objectReferenceValue = world;
        matchSo.ApplyModifiedPropertiesWithoutUndo();
        try
        {
            match.BeginMatch(true);
            Step(world);
            SetField(match, "nextWave", 1);
            SetField(world, "simulationTime", 16f);
            match.TickEarlyPause();
            Assert.AreEqual(InkMatchController.Phase.AwaitChoice, match.CurrentPhase);
            int firstPause = match.FinalStep;
            Assert.AreEqual(world.SimulationStep, firstPause);

            var empty = new ZoneCounter[DeadSlot.MaxZones];
            match.ApplyCounterSnapshot(new ZoneReadbackResult
            {
                Success = true,
                Generation = world.WorldGeneration,
                Step = firstPause,
                Counters = empty,
            });
            Assert.AreEqual(InkMatchController.Phase.Choice, match.CurrentPhase);
            match.SelectUpgrade(InkMatchController.Upgrade.FastIgnite);
            Assert.AreEqual(InkMatchController.Phase.Match, match.CurrentPhase);

            Step(world);
            Step(world);
            SetField(match, "nextWave", 2);
            SetField(world, "simulationTime", 31f);
            match.TickEarlyPause();
            Assert.AreEqual(InkMatchController.Phase.AwaitChoice, match.CurrentPhase);
            int secondPause = match.FinalStep;
            Assert.Greater(secondPause, firstPause);

            match.ApplyCounterSnapshot(new ZoneReadbackResult
            {
                Success = true,
                Generation = world.WorldGeneration,
                Step = firstPause,
                Counters = empty,
            });
            Assert.AreEqual(InkMatchController.Phase.AwaitChoice, match.CurrentPhase);
            Assert.AreNotEqual(InkMatchController.Phase.Choice, match.CurrentPhase);

            var lethalPause = new ZoneCounter[DeadSlot.MaxZones];
            lethalPause[DeadSlot.BeaconSlot].Total = 100;
            match.ApplyCounterSnapshot(new ZoneReadbackResult
            {
                Success = false,
                Generation = world.WorldGeneration,
                Step = secondPause,
                Counters = lethalPause,
            });
            Assert.AreEqual(InkMatchController.Phase.AwaitChoice, match.CurrentPhase);
            Assert.AreEqual(100, match.Health);

            match.ApplyCounterSnapshot(new ZoneReadbackResult
            {
                Success = true,
                Generation = world.WorldGeneration,
                Step = secondPause,
                Counters = empty,
            });
            Assert.AreEqual(InkMatchController.Phase.Choice, match.CurrentPhase);
            match.SelectUpgrade(InkMatchController.Upgrade.StrongCurrent);

            Step(world);
            match.StopAndAwaitCounters();
            Assert.AreEqual(InkMatchController.Phase.AwaitResult, match.CurrentPhase);
            int finish = match.FinalStep;
            Assert.Greater(finish, secondPause);

            match.ApplyCounterSnapshot(new ZoneReadbackResult
            {
                Success = true,
                Generation = world.WorldGeneration,
                Step = secondPause,
                Counters = empty,
            });
            Assert.AreEqual(InkMatchController.Phase.AwaitResult, match.CurrentPhase);
            Assert.AreNotEqual("Победа", match.ResultText);

            var lethalFinish = new ZoneCounter[DeadSlot.MaxZones];
            lethalFinish[DeadSlot.BeaconSlot].Total = 100;
            match.ApplyCounterSnapshot(new ZoneReadbackResult
            {
                Success = true,
                Generation = world.WorldGeneration,
                Step = finish,
                Counters = lethalFinish,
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
    public void Fire_ReusedSlotKeepsBothIgnitionTotals()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(out SimulationWorld world);
        InkMatchController match = host.AddComponent<InkMatchController>();
        InkFireController fire = host.AddComponent<InkFireController>();
        SerializedObject matchSo = new SerializedObject(match);
        matchSo.FindProperty("g4Mode").boolValue = true;
        matchSo.FindProperty("world").objectReferenceValue = world;
        matchSo.FindProperty("fire").objectReferenceValue = fire;
        matchSo.ApplyModifiedPropertiesWithoutUndo();
        SerializedObject fireSo = new SerializedObject(fire);
        fireSo.FindProperty("world").objectReferenceValue = world;
        fireSo.FindProperty("match").objectReferenceValue = match;
        fireSo.ApplyModifiedPropertiesWithoutUndo();
        try
        {
            match.BeginMatch(true);
            Assert.IsTrue(world.TryEnqueuePoolSpawn(InkMatchController.MakeWave(true, 1)));
            Step(world);
            FreezeCluster(world, new Vector3(-20f, 0f, 0f));
            Assert.IsTrue(fire.TryPlace(new Vector2(-20f, 0f)));
            BurnAndSettle(world, match, fire);
            Assert.AreEqual(1, fire.IgnitionCount);
            Assert.IsTrue(fire.TrySumIgnitions(out uint flash1, out uint kills1));
            Assert.Greater(kills1, 0u);

            FreezeCluster(world, new Vector3(-20f, 0f, 0f));
            Assert.IsTrue(fire.TryPlace(new Vector2(-20f, 0f)));
            BurnAndSettle(world, match, fire);
            Assert.AreEqual(2, fire.IgnitionCount);
            Assert.IsTrue(fire.TrySumIgnitions(out uint flash2, out uint kills2));
            Assert.Greater(kills2, kills1);
            Assert.GreaterOrEqual(flash2, flash1);
            Assert.Less(fire.LastZoneTotal, kills2);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void Neighborhood_SharedFlagSeesOtherTeam()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        float shared = CrossTeamForce(true, 1u);
        float separate = CrossTeamForce(false, 1u);
        float sameOff = CrossTeamForce(false, 0u);
        float sameOn = CrossTeamForce(true, 0u);
        Assert.Greater(Mathf.Abs(shared - separate), 0.05f);
        Assert.AreEqual(sameOff, sameOn, 0.05f);
        Assert.Greater(sameOff, 0.05f);
    }

    [Test]
    public void Current_TeamScaleUpgradeAndUnsetZero()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        float regular = CurrentSpeed(1f, true, 1f);
        float fast = CurrentSpeed(0.6f, true, 1f);
        float upgraded = CurrentSpeed(1f, true, 1.25f);
        float unsetOn = CurrentSpeed(0f, true, 1f);
        float unsetOff = CurrentSpeed(0f, false, 1f);
        Assert.Greater(regular, 0.05f);
        Assert.AreEqual(regular * 0.6f, fast, regular * 0.08f);
        Assert.AreEqual(regular * 1.25f, upgraded, regular * 0.08f);
        Assert.AreEqual(unsetOff, unsetOn, Mathf.Max(0.02f, unsetOff * 0.05f));
        Assert.AreEqual(regular, unsetOn, regular * 0.08f);
    }

    [Test]
    public void Cooldown_G3UsesTimeAndG4UsesMatchClock()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject g3Host = CreateWorld(G3Asset, out SimulationWorld g3World);
        InkMatchController g3 = g3Host.AddComponent<InkMatchController>();
        GameObject g4Host = CreateWorld(G4Asset, out SimulationWorld g4World);
        InkMatchController g4 = g4Host.AddComponent<InkMatchController>();
        SerializedObject g4So = new SerializedObject(g4);
        g4So.FindProperty("g4Mode").boolValue = true;
        g4So.FindProperty("world").objectReferenceValue = g4World;
        g4So.ApplyModifiedPropertiesWithoutUndo();
        try
        {
            g3.BeginMatch(true);
            g3.NotifyFireAccepted();
            Assert.IsFalse(g3.TryAcceptFire(out string g3Reason));
            Assert.AreEqual("Огонь перезаряжается", g3Reason);
            float g3Until = (float)typeof(InkMatchController)
                .GetField("cooldownUntil", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(g3);
            Assert.AreEqual(Time.time + 0.75f, g3Until, 0.05f);

            g4.BeginMatch(true);
            Assert.AreEqual(InkMatchController.StrokePreset.Wide, g4.Preset);
            g4.SetStrokePreset(InkMatchController.StrokePreset.Basic);
            Assert.AreEqual(InkMatchController.StrokePreset.Wide, g4.Preset);
            g4.NotifyFireAccepted();
            float g4Until = (float)typeof(InkMatchController)
                .GetField("cooldownUntil", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(g4);
            Assert.AreEqual(0.75f, g4Until, 0.001f);
            Assert.AreEqual(0f, g4.MatchClock, 0.001f);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(g3Host);
            SimulationWorldTestCleanup.DestroyHost(g4Host);
        }
    }

    [Test]
    public void Spawn_ReusedSlotsKeepMixedCounts()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(out SimulationWorld world);
        try
        {
            PauseMotion(world);
            world.DispatchMarkDead(0, 1);
            PoolSpawnRequest wave = InkMatchController.MakeWave(true, 2);
            wave.MixTeams = 1;
            Assert.IsTrue(world.TryEnqueuePoolSpawn(wave));
            Step(world);
            world.DispatchMarkDead(0, 1);
            wave.Seed = 3;
            Assert.IsTrue(world.TryEnqueuePoolSpawn(wave));
            Step(world);
            CountDisks(world, out int regular0, out int fast0, out int regular1, out int fast1);
            Assert.AreEqual(200, regular0);
            Assert.AreEqual(50, fast0);
            Assert.AreEqual(200, regular1);
            Assert.AreEqual(50, fast1);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    [Test]
    public void ProbeLoop_MirroredRightMatchesLeftAndSpendsSameInk()
    {
        const float tolerance = 1e-3f;
        var center = new Vector2(2f, -3f);
        const float radius = 5f;
        int segments = InkG4Probe.LoopSegments;
        float chord = 2f * radius * Mathf.Sin(Mathf.PI / segments);

        // Pure geometry: same point order, X mirrored about the centre, Z kept,
        // every segment is one chord and the loop closes back onto its start.
        Vector3 prevLeft = InkG4Probe.LoopPoint(0, true, center, radius);
        Vector3 prevRight = InkG4Probe.LoopPoint(0, false, center, radius);
        Assert.AreEqual(2f * center.x - prevLeft.x, prevRight.x, tolerance, "segment 0 mirror x");
        Assert.AreEqual(prevLeft.z, prevRight.z, tolerance, "segment 0 mirror z");
        float totalLeft = 0f;
        float totalRight = 0f;
        for (int segment = 1; segment <= segments; segment++)
        {
            Vector3 leftPoint = InkG4Probe.LoopPoint(segment, true, center, radius);
            Vector3 rightPoint = InkG4Probe.LoopPoint(segment, false, center, radius);
            Assert.AreEqual(2f * center.x - leftPoint.x, rightPoint.x, tolerance, $"segment {segment} mirror x");
            Assert.AreEqual(leftPoint.z, rightPoint.z, tolerance, $"segment {segment} mirror z");
            Assert.AreEqual(0f, leftPoint.y, tolerance);
            Assert.AreEqual(0f, rightPoint.y, tolerance);
            float leftLength = Vector3.Distance(prevLeft, leftPoint);
            float rightLength = Vector3.Distance(prevRight, rightPoint);
            Assert.AreEqual(chord, leftLength, tolerance, $"segment {segment} left chord");
            Assert.AreEqual(chord, rightLength, tolerance, $"segment {segment} right chord");
            totalLeft += leftLength;
            totalRight += rightLength;
            prevLeft = leftPoint;
            prevRight = rightPoint;
        }

        Assert.AreEqual(0f, Vector3.Distance(InkG4Probe.LoopPoint(0, true, center, radius), prevLeft), tolerance, "left loop closes");
        Assert.AreEqual(0f, Vector3.Distance(InkG4Probe.LoopPoint(0, false, center, radius), prevRight), tolerance, "right loop closes");
        Assert.AreEqual(segments * chord, totalLeft, tolerance, "left total length");
        Assert.AreEqual(segments * chord, totalRight, tolerance, "right total length");

        // Actual probe path on both sides: Arm -> DrawLoopProgress -> match spend.
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(out SimulationWorld world);
        InkMatchController match = host.AddComponent<InkMatchController>();
        InkInput input = host.AddComponent<InkInput>();
        InkFireController fire = host.AddComponent<InkFireController>();
        InkG4Probe probe = host.AddComponent<InkG4Probe>();
        SerializedObject matchSo = new SerializedObject(match);
        matchSo.FindProperty("g4Mode").boolValue = true;
        matchSo.FindProperty("world").objectReferenceValue = world;
        matchSo.FindProperty("input").objectReferenceValue = input;
        matchSo.FindProperty("fire").objectReferenceValue = fire;
        matchSo.ApplyModifiedPropertiesWithoutUndo();
        SerializedObject probeSo = new SerializedObject(probe);
        probeSo.FindProperty("world").objectReferenceValue = world;
        probeSo.FindProperty("match").objectReferenceValue = match;
        probeSo.FindProperty("fire").objectReferenceValue = fire;
        probeSo.FindProperty("input").objectReferenceValue = input;
        probeSo.ApplyModifiedPropertiesWithoutUndo();
        try
        {
            MethodInfo draw = typeof(InkG4Probe).GetMethod("DrawLoopProgress", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(draw, "DrawLoopProgress");
            FieldInfo loopStartField = typeof(InkG4Probe).GetField("loopStart", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo loopSecondsField = typeof(InkG4Probe).GetField("loopSeconds", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(loopStartField, "loopStart");
            Assert.IsNotNull(loopSecondsField, "loopSeconds");
            float finish = (float)loopStartField.GetValue(probe) + (float)loopSecondsField.GetValue(probe);
            float expectedSpend = segments * chord * InkMatchController.WideStrokeCostPerMeter;

            float[] spends = new float[2];
            bool[] sides = { true, false };
            for (int side = 0; side < sides.Length; side++)
            {
                match.BeginMatch(true);
                probe.Configure(false, sides[side], 1, true, InkMatchController.Upgrade.None);
                SetField(probe, "loopCenter", center);
                probe.Arm();
                draw.Invoke(probe, new object[] { finish });
                spends[side] = match.InkSpentStroke;
                Assert.AreEqual(
                    expectedSpend,
                    spends[side],
                    tolerance,
                    sides[side] ? "left loop spend" : "right loop spend");
                Step(world);
            }

            Assert.AreEqual(spends[0], spends[1], tolerance, "left and right loop spend");
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    private static float CrossTeamForce(bool shared, uint otherTeam)
    {
        GameObject host = CreateWorld(out SimulationWorld world);
        try
        {
            IsolateForce(world.Effect, shared);
            world.Rebuild();
            PauseMotion(world);
            world.DispatchMarkDead(0, 1);
            Freeze(world, 0, new Vector3(0f, 0f, 0f), 0u);
            Freeze(world, 1, new Vector3(1.2f, 0f, 0f), otherTeam);
            SetSimulationSpeed(world, 1f);
            Step(world);
            Vector3[] velocity = ReadVelocity(world);
            return velocity[0].magnitude;
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    private static float CurrentSpeed(float response, bool useTeam, float upgrade)
    {
        GameObject host = CreateWorld(out SimulationWorld world);
        try
        {
            IsolateCurrent(world.Effect, response, useTeam);
            world.Rebuild();
            world.CurrentUpgradeScale = upgrade;
            PauseMotion(world);
            world.DispatchMarkDead(0, 1);
            Freeze(world, 0, Vector3.zero, 0u);
            Assert.IsTrue(world.EnqueueStroke(new StrokeSegment
            {
                A = new Vector3(-6f, 0f, 0f),
                B = new Vector3(6f, 0f, 0f),
                Radius = 4f,
                Weight = 1f,
            }));
            SetSimulationSpeed(world, 1f);
            for (int i = 0; i < 4; i++)
            {
                Step(world);
            }

            Freeze(world, 0, Vector3.zero, 0u);
            Step(world);
            return ReadVelocity(world)[0].magnitude;
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
    }

    private static void IsolateForce(EffectAsset asset, bool shared)
    {
        for (int i = 0; i < asset.Passes.Count; i++)
        {
            SimPass pass = asset.Passes[i];
            if (pass is FieldNeighborForcePass force)
            {
                force.SharedNeighborhood = shared;
                force.Enabled = true;
            }
            else if (pass is FieldDensityPressurePass
                || pass is SampleVelocityFieldPass
                || pass is SwarmPointForcePass
                || pass is TeamHeadingSteerPass)
            {
                pass.Enabled = false;
            }
        }
    }

    private static void IsolateCurrent(EffectAsset asset, float response, bool useTeam)
    {
        asset.Teams[0].CurrentResponse = response;
        for (int i = 0; i < asset.Passes.Count; i++)
        {
            SimPass pass = asset.Passes[i];
            if (pass is SampleVelocityFieldPass sample && sample.VelocityFieldName == "current" && sample.Strength > 0f)
            {
                sample.UseTeamCurrent = useTeam;
                sample.Enabled = true;
            }
            else if (pass is FieldNeighborForcePass
                || pass is FieldDensityPressurePass
                || pass is SwarmPointForcePass
                || pass is TeamHeadingSteerPass)
            {
                pass.Enabled = false;
            }
        }
    }

    private static InkFireClock FirstFireClock(InkFireController fire)
    {
        FieldInfo slotsField = typeof(InkFireController).GetField("slots", BindingFlags.Instance | BindingFlags.NonPublic);
        System.Array slots = (System.Array)slotsField.GetValue(fire);
        object slot = slots.GetValue(0);
        FieldInfo clockField = slot.GetType().GetField("Clock");
        return (InkFireClock)clockField.GetValue(slot);
    }

    private static FieldNeighborForcePass FindForce(EffectAsset asset)
    {
        for (int i = 0; i < asset.Passes.Count; i++)
        {
            if (asset.Passes[i] is FieldNeighborForcePass force)
            {
                return force;
            }
        }

        Assert.Fail("missing force");
        return null;
    }

    private static SampleVelocityFieldPass FindCurrent(EffectAsset asset, float strength)
    {
        for (int i = 0; i < asset.Passes.Count; i++)
        {
            if (asset.Passes[i] is SampleVelocityFieldPass sample
                && sample.VelocityFieldName == "current"
                && Mathf.Abs(sample.Strength - strength) < 1e-4f)
            {
                return sample;
            }
        }

        Assert.Fail("missing current " + strength);
        return null;
    }

    private static void CountDisks(SimulationWorld world, out int regular0, out int fast0, out int regular1, out int fast1)
    {
        regular0 = fast0 = regular1 = fast1 = 0;
        uint[] teams = ReadTeams(world);
        Vector3[] positions = ReadPositions(world);
        for (int i = 0; i < teams.Length; i++)
        {
            if (teams[i] == 7u)
            {
                continue;
            }

            bool upper = positions[i].z >= 0f;
            if (teams[i] == 1u)
            {
                if (upper)
                {
                    fast1++;
                }
                else
                {
                    fast0++;
                }
            }
            else
            {
                if (upper)
                {
                    regular1++;
                }
                else
                {
                    regular0++;
                }
            }
        }
    }

    private static GameObject CreateWorld(out SimulationWorld world)
    {
        return CreateWorld(G4Asset, out world);
    }

    private static GameObject CreateWorld(string assetPath, out SimulationWorld world)
    {
        GameObject host = new GameObject("G4World");
        host.SetActive(false);
        world = host.AddComponent<SimulationWorld>();
        SerializedObject so = new SerializedObject(world);
        so.FindProperty("effect").objectReferenceValue = AssetDatabase.LoadAssetAtPath<EffectAsset>(assetPath);
        so.FindProperty("useRuntimeCopy").boolValue = true;
        SerializedProperty library = so.FindProperty("passLibrary");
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
            library.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<ComputeShader>(paths[i]);
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        host.SetActive(true);
        world.Rebuild();
        Assert.IsTrue(world.enabled, "world failed to build");
        return host;
    }

    private static void PauseMotion(SimulationWorld world)
    {
        SetSimulationSpeed(world, 0f);
    }

    private static void SetSimulationSpeed(SimulationWorld world, float speed)
    {
        SerializedObject so = new SerializedObject(world.Effect);
        so.FindProperty("simulationSpeed").floatValue = speed;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void FreezeCluster(SimulationWorld world, Vector3 center)
    {
        Assert.IsTrue(world.TryGetParticleBuffer(BuiltinAttributes.TeamId, out GraphicsBuffer teams));
        uint[] ids = ReadTeams(world);
        int placed = 0;
        for (int i = 0; i < ids.Length && placed < 40; i++)
        {
            if (ids[i] == DeadSlot.TeamId)
            {
                continue;
            }

            Freeze(world, i, center + new Vector3((placed % 5) * 0.2f, 0f, (placed / 5) * 0.2f), ids[i]);
            placed++;
        }

        Assert.Greater(placed, 0);
    }

    private static void BurnAndSettle(SimulationWorld world, InkMatchController match, InkFireController fire)
    {
        MethodInfo fireUpdate = typeof(InkFireController).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
        MethodInfo submit = typeof(InkMatchController).GetMethod("SubmitMatchZones", BindingFlags.Instance | BindingFlags.NonPublic);
        for (int i = 0; i < 240; i++)
        {
            AdvanceFireClocks(fire, 0.05f);
            fireUpdate.Invoke(fire, null);
            submit.Invoke(match, null);
            Step(world);
            UnityEngine.Rendering.AsyncGPUReadback.WaitAllRequests();
            if (fire.CountersSettled && fire.TrySumIgnitions(out _, out uint kills) && kills > 0)
            {
                return;
            }
        }

        Assert.Fail("fire counters did not settle");
    }

    private static void AdvanceFireClocks(InkFireController fire, float dt)
    {
        FieldInfo slotsField = typeof(InkFireController).GetField("slots", BindingFlags.Instance | BindingFlags.NonPublic);
        System.Array slots = (System.Array)slotsField.GetValue(fire);
        for (int i = 0; i < slots.Length; i++)
        {
            object slot = slots.GetValue(i);
            if (slot == null)
            {
                continue;
            }

            FieldInfo active = slot.GetType().GetField("Active");
            if (active == null || !(bool)active.GetValue(slot))
            {
                continue;
            }

            FieldInfo clockField = slot.GetType().GetField("Clock");
            InkFireClock clock = (InkFireClock)clockField.GetValue(slot);
            clock.Advance(dt, Time.unscaledTime + i * 0.001f);
        }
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

    private static Vector3[] ReadVelocity(SimulationWorld world)
    {
        Assert.IsTrue(world.TryGetParticleBuffer(BuiltinAttributes.Velocity, out GraphicsBuffer buffer));
        var data = new Vector3[buffer.count];
        buffer.GetData(data);
        return data;
    }

    private static void Step(SimulationWorld world)
    {
        MethodInfo update = typeof(SimulationWorld).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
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

    private static void SetField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, name);
        field.SetValue(target, value);
    }

    private static void Feed(InkInput input, StrokeGesturePhase phase, Vector2 screen)
    {
        MethodInfo feed = typeof(InkInput).GetMethod("Feed", BindingFlags.Instance | BindingFlags.NonPublic);
        feed.Invoke(input, new object[] { 0, phase, screen, 1f, 100f });
    }

    [Test]
    public void Repulsion_TrialChargeHalfSecond_FieldOnAndOff_AndGrowthSuppressed()
    {
        GameObject host = new GameObject("G4 repulsion trial charge");
        try
        {
            InkMatchController match = host.AddComponent<InkMatchController>();
            Assert.AreEqual(InkFireClock.ChargeSeconds, match.ActiveChargeSeconds, 1e-5f);

            match.ConfigureProbe(true, true, 1, InkMatchController.Upgrade.None, 3f, true, false, 0.45f);
            Assert.IsTrue(match.FireRepulsionTrial);
            Assert.IsFalse(match.FireRepulsionFieldEnabled, "field-off control keeps trial charge below");
            Assert.AreEqual(InkFireClock.TrialChargeSeconds, match.ActiveChargeSeconds, 1e-5f);

            match.ConfigureProbe(true, true, 1, InkMatchController.Upgrade.None, 3f, true, true, 0.45f);
            Assert.IsTrue(match.FireRepulsionFieldEnabled);
            Assert.AreEqual(0.45f, match.FireRepulsionStrength, 1e-5f);
            Assert.AreEqual(InkFireClock.TrialChargeSeconds, match.ActiveChargeSeconds, 1e-5f);

            match.SetBeaconGrowthTrial(true);
            SetField(match, "pendingChoiceWave", 2);
            Assert.AreEqual(3f, match.PendingBeaconRadius, 1e-5f, "probe windows keep the fixed radius; manual combined growth is covered by Growth_OnWithRepulsionTrial");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void Repulsion_ProbeArgs_FullParsedAndInvalidRejected()
    {
        MethodInfo parse = typeof(InkG4Launch).GetMethod("TryParseProbeArgsFull", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Static);
        Assert.IsNotNull(parse, "TryParseProbeArgsFull");

        object[] good =
        {
            new[]
            {
                "-inkG4Probe", "-inkG4BeaconRadius", "3", "-inkG4Repulsion", "0",
                "-inkG4RepulsionStrength", "0.45", "-inkG4Stroke", "0", "-inkG4Capture01", "0.9",
                "-inkG4FireAt", "4.5", "-inkG4FireX", "-30", "-inkG4FireZ", "6.5",
                "-inkG4Tactic", "intercept", "-inkG4Side", "L", "-inkG4Seed", "2",
            },
            false, null, false, 0, false, 0f, false, false, 0f, true, 0f, -1f, float.NaN, float.NaN, false,
        };
        Assert.IsTrue((bool)parse.Invoke(null, good));
        Assert.IsTrue((bool)good[15], "found");
        Assert.IsTrue((bool)good[7], "repulsionTrial");
        Assert.IsFalse((bool)good[8], "repulsionField stays off for control");
        Assert.AreEqual(0.45f, (float)good[9], 1e-5f);
        Assert.IsFalse((bool)good[10], "stroke off");
        Assert.AreEqual(0.9f, (float)good[11], 1e-5f);
        Assert.AreEqual(4.5f, (float)good[12], 1e-5f);
        Assert.AreEqual(-30f, (float)good[13], 1e-5f);
        Assert.AreEqual(6.5f, (float)good[14], 1e-5f);
        Assert.IsFalse((bool)good[5], "intercept tactic");

        object[] badStrength =
        {
            new[] { "-inkG4Probe", "-inkG4Repulsion", "1", "-inkG4RepulsionStrength", "0,45" },
            false, null, false, 0, false, 0f, false, false, 0f, true, 0f, -1f, float.NaN, float.NaN, false,
        };
        LogAssert.Expect(LogType.Error, "INK_G4_PROBE invalid repulsionStrength=0,45 allowed=0..10");
        Assert.IsFalse((bool)parse.Invoke(null, badStrength), "comma decimal strength must be rejected");

        object[] badRepulsion =
        {
            new[] { "-inkG4Probe", "-inkG4Repulsion", "2" },
            false, null, false, 0, false, 0f, false, false, 0f, true, 0f, -1f, float.NaN, float.NaN, false,
        };
        LogAssert.Expect(LogType.Error, "INK_G4_PROBE invalid repulsion=2 allowed=0,1");
        Assert.IsFalse((bool)parse.Invoke(null, badRepulsion), "repulsion flag 2 must be rejected");

        LogAssert.Expect(LogType.Error, "INK_G4_PROBE invalid repulsionStrength=-1 allowed=0..10");
        Assert.Throws<System.ArgumentException>(
            () => InkG4Launch.QueueEditorProbeLaunch("-inkG4Probe", "-inkG4RepulsionStrength", "-1"));
    }

    [Test]
    public void Repulsion_CohortClassify_ZonesDeadAndBoundaries()
    {
        Vector3[] positions =
        {
            new Vector3(4.9f, 0f, 0f),
            new Vector3(5f, 0f, 0f),
            new Vector3(0f, 0f, 5.4f),
            new Vector3(5.5f, 0f, 0f),
            new Vector3(1f, 0f, 0f),
            new Vector3(10f, 0f, 0f),
        };
        uint[] teams = { 0u, 1u, 0u, 0u, DeadSlot.TeamId, 1u };
        Vector2 center = Vector2.zero;

        var inside = InkG4Probe.CollectAliveIndices(positions, teams, center, 0f, 5f);
        var band = InkG4Probe.CollectAliveIndices(positions, teams, center, 5f, 5.5f);
        CollectionAssert.AreEqual(new[] { 0 }, inside);
        CollectionAssert.AreEqual(new[] { 1, 2 }, band);

        InkG4Probe.ClassifyCohort(
            positions, teams, center, 5f, 5.5f, new List<int> { 0, 1, 2, 3, 4 },
            out int inInner, out int inBand, out int inOuter, out int dead);
        Assert.AreEqual(1, inInner);
        Assert.AreEqual(2, inBand);
        Assert.AreEqual(1, inOuter);
        Assert.AreEqual(1, dead);

        InkG4Probe.ClassifyCohort(
            positions, teams, center, 5f, 5.5f, null,
            out int emptyInner, out int emptyBand, out int emptyOuter, out int emptyDead);
        Assert.AreEqual(0, emptyInner + emptyBand + emptyOuter + emptyDead);
    }

    [Test]
    public void Repulsion_StartsAtFlashFadesDuringBurnAndPreservesBeaconTuning()
    {
        Assume.That(SystemInfo.supportsComputeShaders);
        GameObject host = CreateWorld(out SimulationWorld world);
        InkMatchController match = host.AddComponent<InkMatchController>();
        InkFireController fire = host.AddComponent<InkFireController>();
        InkTidePanel panel = host.AddComponent<InkTidePanel>();
        SerializedObject matchSo = new SerializedObject(match);
        matchSo.FindProperty("g4Mode").boolValue = true;
        matchSo.FindProperty("world").objectReferenceValue = world;
        matchSo.FindProperty("fire").objectReferenceValue = fire;
        matchSo.ApplyModifiedPropertiesWithoutUndo();
        SerializedObject fireSo = new SerializedObject(fire);
        fireSo.FindProperty("world").objectReferenceValue = world;
        fireSo.FindProperty("match").objectReferenceValue = match;
        fireSo.ApplyModifiedPropertiesWithoutUndo();
        SerializedObject panelSo = new SerializedObject(panel);
        panelSo.FindProperty("world").objectReferenceValue = world;
        panelSo.FindProperty("fire").objectReferenceValue = fire;
        panelSo.ApplyModifiedPropertiesWithoutUndo();
        try
        {
            match.ConfigureProbe(true, true, 1, InkMatchController.Upgrade.None, 3f, true, true, 0.45f);
            match.BeginMatch(true);
            Assert.AreEqual(1, world.Effect.SwarmPoints.Count, "runtime copy starts from beacon point only");

            Assert.IsTrue(fire.TryPlace(new Vector2(-20f, 0f)));
            Assert.AreEqual(InkFireClock.TrialChargeSeconds, FirstFireClock(fire).Charge, 1e-5f);

            MethodInfo fireUpdate = typeof(InkFireController).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int i = 0; i < 4; i++)
            {
                AdvanceFireClocks(fire, 0.05f);
                fireUpdate.Invoke(fire, null);
            }

            Assert.IsFalse(FirstFireClock(fire).Burning);
            Assert.AreEqual(1, world.Effect.SwarmPoints.Count, "no repulsion during charge");
            for (int i = 0; i < 60 && !FirstFireClock(fire).Burning; i++)
            {
                AdvanceFireClocks(fire, 0.05f);
                fireUpdate.Invoke(fire, null);
            }

            Assert.IsTrue(FirstFireClock(fire).Burning);
            Assert.AreEqual(2, world.Effect.SwarmPoints.Count, "repulsion starts on the first burn step");
            SwarmPoint temporary = world.Effect.SwarmPoints[1];
            Assert.AreEqual(-20f, temporary.PositionXZ.x, 1e-5f);
            Assert.AreEqual(0f, temporary.PositionXZ.y, 1e-5f);
            Assert.AreEqual(-0.45f, temporary.Weight, 1e-5f);
            Assert.AreEqual(InkFireController.RepulsionRadius, temporary.Radius, 1e-5f);
            Assert.AreEqual(InkFireController.RepulsionEdge, temporary.Edge, 1e-5f);
            Assert.AreEqual(1, fire.TemporarySwarmPointStartIndex);

            SetField(panel, "attraction", 1.7f);
            MethodInfo applySliders = typeof(InkTidePanel).GetMethod("ApplySliders", BindingFlags.Instance | BindingFlags.NonPublic);
            applySliders.Invoke(panel, null);
            Assert.AreEqual(1.7f, world.Effect.SwarmPoints[0].Weight, 1e-5f, "panel still edits beacon point");
            Assert.AreEqual(-0.45f, temporary.Weight, 1e-5f, "panel must not rewrite temporary repulsion point");

            AdvanceFireClocks(fire, 0.5f);
            fireUpdate.Invoke(fire, null);
            float expectedFade = 1f - (FirstFireClock(fire).Age - FirstFireClock(fire).Charge) / InkFireClock.BurnSeconds;
            Assert.AreEqual(-0.45f * expectedFade, temporary.Weight, 1e-5f, "repulsion fades while burning");

            AdvanceFireClocks(fire, InkFireClock.BurnSeconds);
            fireUpdate.Invoke(fire, null);
            Assert.IsTrue(FirstFireClock(fire).Finished);
            Assert.AreEqual(1, world.Effect.SwarmPoints.Count, "temporary point removed at burn end");
            Assert.AreEqual(1.7f, world.Effect.SwarmPoints[0].Weight, 1e-5f, "beacon tuning survives burn end");
            Assert.AreEqual(int.MaxValue, fire.TemporarySwarmPointStartIndex);

            fire.NotifyRestart();
            Assert.AreEqual(1, world.Effect.SwarmPoints.Count);
        }
        finally
        {
            SimulationWorldTestCleanup.DestroyHost(host);
        }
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
