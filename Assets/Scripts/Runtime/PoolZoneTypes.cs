using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>Dead pool slot marker (ADR-072). Live teams stay 0 and 1.</summary>
public static class DeadSlot
{
    public const uint TeamId = 7u;
    public const int MaxZones = 9;
    public const int MaxFireSlots = 8;
    public const int BeaconSlot = 8;
}

public enum ZoneAction : uint
{
    Count = 0,
    Kill = 1,
}

/// <summary>One circle submitted by the game layer. Layout matches PoolZonePasses.compute.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct ZoneCommand
{
    public Vector2 Center;
    public float Radius;
    public uint TeamMask;
    public uint Action;
    public uint SlotId;
    public uint FirstStep;
    public uint Order;

    public const int Stride = 8 * sizeof(float);
}

/// <summary>Per-slot accumulators. Kill totals persist; Count is a snapshot of the current step.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct ZoneCounter
{
    public uint Total;
    public uint Flash;
    public uint Count;
    public uint SlotId;

    public const int Stride = 4 * sizeof(uint);
}

/// <summary>One GPU spawn request. Disks are XZ centers with radius in Z.</summary>
public struct PoolSpawnRequest
{
    public int Count;
    public int Seed;
    public Vector4 Disk0;
    public Vector4 Disk1;
    public Vector4 Disk2;
    public Vector4 Disk3;
    /// <summary>Disks used by spawn. 0 keeps the G2 four-disk layout.</summary>
    public int DiskCount;
    /// <summary>0 keeps every spawned particle on team 0. 1 assigns team 1 on mixed two-disk ranks.</summary>
    public int MixTeams;
    /// <summary>Team-1 period over the local rank within a disk when MixTeams is on. 0 keeps the legacy every-5 rule; 5 gives 20%, 10 gives 10%.</summary>
    public int MixPeriod;
}

public struct ZoneReadbackResult
{
    public bool Success;
    public int Generation;
    public int Step;
    public ZoneCounter[] Counters;
}

public struct SpawnReadbackResult
{
    public bool Success;
    public int Generation;
    public int RequestId;
    public int Step;
    public int Claimed;
}
