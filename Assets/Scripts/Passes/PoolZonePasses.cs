using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Binds the dead-slot skip flag used by G2 motion kernels.</summary>
internal static class DeadSlotSkip
{
    public static readonly int SkipDeadTeamId = Shader.PropertyToID("SkipDeadTeam");
    public static readonly int TeamIdId = Shader.PropertyToID("teamId");
    private static GraphicsBuffer dummyTeamIds;

    public static void Push(SimContext context, ComputeShader shader, int kernel)
    {
        int skip = context != null && context.SkipDeadTeam ? 1 : 0;
        context.Cmd.SetComputeIntParam(shader, SkipDeadTeamId, skip);

        GraphicsBuffer teams = null;
        if (context.Particles != null)
        {
            context.Particles.TryGet(BuiltinAttributes.TeamId, out teams);
        }

        if (skip != 0 && teams == null)
        {
            throw new InvalidOperationException("Dead-slot skip requires a teamId buffer.");
        }

        context.Cmd.SetComputeBufferParam(shader, kernel, TeamIdId, teams != null ? teams : Dummy());
    }

    private static GraphicsBuffer Dummy()
    {
        if (dummyTeamIds == null)
        {
            dummyTeamIds = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, sizeof(uint));
            dummyTeamIds.SetData(new uint[] { 0u });
        }

        return dummyTeamIds;
    }
}

/// <summary>
/// Claims dead slots on the GPU and writes a fresh life (ADR-072).
/// Runs before the swarm step. Empty requests skip dispatch.
/// </summary>
[Serializable]
public sealed class PoolSpawnPass : ParticleKernelPass
{
    private static readonly int SpawnClaimedId = Shader.PropertyToID("SpawnClaimed");
    private static readonly int SpawnCountId = Shader.PropertyToID("SpawnCount");
    private static readonly int SpawnSeedId = Shader.PropertyToID("SpawnSeed");
    private static readonly int Disk0Id = Shader.PropertyToID("SpawnDisk0");
    private static readonly int Disk1Id = Shader.PropertyToID("SpawnDisk1");
    private static readonly int Disk2Id = Shader.PropertyToID("SpawnDisk2");
    private static readonly int Disk3Id = Shader.PropertyToID("SpawnDisk3");
    private static readonly int DiskCountId = Shader.PropertyToID("SpawnDiskCount");
    private static readonly int MixTeamsId = Shader.PropertyToID("SpawnMixTeams");
    private static readonly int MixPeriodId = Shader.PropertyToID("SpawnMixPeriod");

    private static readonly AttributeId[] SpawnReads =
    {
        BuiltinAttributes.TeamId,
    };

    private static readonly AttributeId[] SpawnWrites =
    {
        BuiltinAttributes.Position,
        BuiltinAttributes.RestPosition,
        BuiltinAttributes.Heading,
        BuiltinAttributes.Velocity,
        BuiltinAttributes.TeamId,
    };

    public override string DisplayName => "Pool Spawn";
    public override PassCategory Category => PassCategory.Emit;
    protected override string KernelName => "PoolSpawn";
    public override IReadOnlyList<AttributeId> Reads => SpawnReads;
    public override IReadOnlyList<AttributeId> Writes => SpawnWrites;

    protected override KernelHandle SelectKernel(SimContext context)
    {
        if (context == null || context.SpawnCount <= 0 || context.SpawnClaimed == null)
        {
            return default;
        }

        return base.SelectKernel(context);
    }

    protected override void SetParams(SimContext context, float deltaTime)
    {
        context.SpawnClaimed.SetData(new uint[] { 0u });
        BindBuffer(context, SpawnClaimedId, context.SpawnClaimed);
        SetInt(context, SpawnCountId, context.SpawnCount);
        SetInt(context, SpawnSeedId, context.SpawnSeed);
        context.Cmd.SetComputeVectorParam(Kernel.Shader, Disk0Id, context.SpawnDisk0);
        context.Cmd.SetComputeVectorParam(Kernel.Shader, Disk1Id, context.SpawnDisk1);
        context.Cmd.SetComputeVectorParam(Kernel.Shader, Disk2Id, context.SpawnDisk2);
        context.Cmd.SetComputeVectorParam(Kernel.Shader, Disk3Id, context.SpawnDisk3);
        SetInt(context, DiskCountId, context.SpawnDiskCount);
        SetInt(context, MixTeamsId, context.SpawnMixTeams);
        SetInt(context, MixPeriodId, context.SpawnMixPeriod);
    }
}

/// <summary>
/// Applies Count and Kill circles after the swarm step (ADR-072).
/// Empty zone lists skip dispatch.
/// </summary>
[Serializable]
public sealed class ZoneApplyPass : SimPass
{
    private static readonly int ZonesId = Shader.PropertyToID("Zones");
    private static readonly int ZoneCountersId = Shader.PropertyToID("ZoneCounters");
    private static readonly int ZoneCountId = Shader.PropertyToID("ZoneCount");
    private static readonly int ParticleCountId = Shader.PropertyToID("ParticleCount");

    private static readonly AttributeId[] ZoneReads =
    {
        BuiltinAttributes.Position,
        BuiltinAttributes.TeamId,
    };

    private static readonly AttributeId[] ZoneWrites =
    {
        BuiltinAttributes.TeamId,
        BuiltinAttributes.Velocity,
    };

    [NonSerialized] private KernelHandle clearKernel;
    [NonSerialized] private KernelHandle applyKernel;

    public override string DisplayName => "Zone Apply";
    public override PassCategory Category => PassCategory.Dynamics;
    public override IReadOnlyList<AttributeId> Reads => ZoneReads;
    public override IReadOnlyList<AttributeId> Writes => ZoneWrites;

    public override void Initialize(SimContext context)
    {
        clearKernel = context.FindKernel("ZoneClearCounts");
        applyKernel = context.FindKernel("ZoneApply");
    }

    public override void Execute(SimContext context, float deltaTime)
    {
        LastExecuteDispatched = false;
        if (context == null
            || context.ZoneCount <= 0
            || context.ZoneBuffer == null
            || context.ZoneCounterBuffer == null
            || context.Particles == null
            || context.Particles.Count <= 0)
        {
            return;
        }

        CommandBuffer cmd = context.Cmd;
        cmd.SetComputeBufferParam(clearKernel.Shader, clearKernel.Index, ZoneCountersId, context.ZoneCounterBuffer);
        cmd.DispatchCompute(clearKernel.Shader, clearKernel.Index, 1, 1, 1);

        cmd.SetComputeBufferParam(applyKernel.Shader, applyKernel.Index, ZonesId, context.ZoneBuffer);
        cmd.SetComputeBufferParam(applyKernel.Shader, applyKernel.Index, ZoneCountersId, context.ZoneCounterBuffer);
        cmd.SetComputeIntParam(applyKernel.Shader, ZoneCountId, context.ZoneCount);
        cmd.SetComputeIntParam(applyKernel.Shader, ParticleCountId, context.Particles.Count);
        cmd.SetComputeBufferParam(
            applyKernel.Shader, applyKernel.Index, "position", context.Particles.Get(BuiltinAttributes.Position));
        cmd.SetComputeBufferParam(
            applyKernel.Shader, applyKernel.Index, "teamId", context.Particles.Get(BuiltinAttributes.TeamId));
        cmd.SetComputeBufferParam(
            applyKernel.Shader, applyKernel.Index, "velocity", context.Particles.Get(BuiltinAttributes.Velocity));

        int groups = (context.Particles.Count + 63) / 64;
        cmd.DispatchCompute(applyKernel.Shader, applyKernel.Index, groups, 1, 1);
        LastExecuteDispatched = true;
    }
}

/// <summary>Diagnostic mark of dead slots. Same death write as Kill.</summary>
public static class PoolMarkDead
{
    public static void Dispatch(
        SimContext context,
        int keepPerGroup,
        int groupSize)
    {
        KernelHandle kernel = context.FindKernel("PoolMarkDead");
        CommandBuffer cmd = context.Cmd;
        cmd.SetComputeBufferParam(kernel.Shader, kernel.Index, "teamId", context.Particles.Get(BuiltinAttributes.TeamId));
        cmd.SetComputeBufferParam(kernel.Shader, kernel.Index, "velocity", context.Particles.Get(BuiltinAttributes.Velocity));
        cmd.SetComputeIntParam(kernel.Shader, "ParticleCount", context.Particles.Count);
        cmd.SetComputeIntParam(kernel.Shader, "MarkKeepPerGroup", keepPerGroup);
        cmd.SetComputeIntParam(kernel.Shader, "MarkGroupSize", groupSize);
        int groups = (context.Particles.Count + 63) / 64;
        cmd.DispatchCompute(kernel.Shader, kernel.Index, groups, 1, 1);
    }
}
