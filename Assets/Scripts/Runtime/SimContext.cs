using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// One active touch/pointer converted to world space. Layout must match Touch.hlsl.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct TouchForce
{
    public Vector3 Position;
    public Vector3 Delta;
    public float Radius;
    public float Strength;

    public const int Stride = 8 * sizeof(float);
}

/// <summary>
/// One stroke segment in world space. Layout must match StrokeSegment in StrokeFieldPasses.compute.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct StrokeSegment
{
    public Vector3 A;
    public float Radius;
    public Vector3 B;
    public float Weight;

    public const int Stride = 8 * sizeof(float);
}

public readonly struct KernelHandle
{
    public readonly ComputeShader Shader;
    public readonly int Index;

    public KernelHandle(ComputeShader shader, int index)
    {
        Shader = shader;
        Index = index;
    }

    public bool IsValid => Shader != null;
}

/// <summary>
/// Everything a SimPass needs at runtime: simulation resources (Particles, Fields)
/// plus infrastructure services (TouchBuffer, Cmd, Time, kernel lookup).
/// </summary>
public sealed class SimContext
{
    private readonly ComputeShader[] shaders;

    public ParticleSet Particles { get; }
    public FieldSet Fields { get; }
    public GraphicsBuffer TouchBuffer { get; internal set; }
    public int TouchCount { get; internal set; }
    public GraphicsBuffer StrokeBuffer { get; internal set; }
    public int StrokeCount { get; internal set; }
    public CommandBuffer Cmd { get; internal set; }

    /// <summary>Accumulated simulation time (scaled by EffectAsset.SimulationSpeed).</summary>
    public float Time { get; internal set; }

    /// <summary>Set by BuildSpatialHashPass.Initialize (ADR-034). Null when the effect has no builder.</summary>
    public SpatialHashSet SpatialHash { get; internal set; }

    /// <summary>Set by FieldNeighborCollectPass.Initialize (ADR-061). Null when the effect has no field.</summary>
    public FieldNeighborSet FieldNeighbor { get; internal set; }

    /// <summary>Eight team slots (ADR-037). Null when the effect has no teams. Not disposed here.</summary>
    public GraphicsBuffer Teams { get; internal set; }

    /// <summary>
    /// 32 float4 slots, two per point (ADR-049). Null when the effect has no swarm points. Not disposed here.
    /// </summary>
    public GraphicsBuffer SwarmPoints { get; internal set; }

    /// <summary>Live swarm points, at most <see cref="SwarmPoint.MaxPoints"/>.</summary>
    public int SwarmPointCount { get; internal set; }

    /// <summary>When true, teamId 7 is a dead pool slot (ADR-072). Off by default.</summary>
    public bool SkipDeadTeam { get; internal set; }

    /// <summary>Increments on Rebuild so late GPU callbacks can be dropped.</summary>
    public int WorldGeneration { get; internal set; }

    public GraphicsBuffer ZoneBuffer { get; internal set; }
    public int ZoneCount { get; internal set; }
    public GraphicsBuffer ZoneCounterBuffer { get; internal set; }

    public GraphicsBuffer SpawnClaimed { get; internal set; }
    public int SpawnCount { get; internal set; }
    public int SpawnSeed { get; internal set; }
    public Vector4 SpawnDisk0 { get; internal set; }
    public Vector4 SpawnDisk1 { get; internal set; }
    public Vector4 SpawnDisk2 { get; internal set; }
    public Vector4 SpawnDisk3 { get; internal set; }
    public int SpawnDiskCount { get; internal set; }
    public int SpawnMixTeams { get; internal set; }
    public int SpawnMixPeriod { get; internal set; }

    /// <summary>Upgrade scale for SampleVelocityField team current. Default 1.</summary>
    public float CurrentUpgradeScale { get; internal set; } = 1f;

    /// <summary>Completed simulation steps since Build. Zero while paused.</summary>
    public int SimulationStep { get; internal set; }

    /// <summary>
    /// Largest separation, alignment or cohesion radius across teams.
    /// Zero means the sorted-walk guard does not check (ADR-047 §2.5).
    /// </summary>
    public float TeamMaxRadius { get; internal set; }

    public SimContext(
        ParticleSet particles,
        FieldSet fields,
        ComputeShader[] shaders,
        GraphicsBuffer touchBuffer)
    {
        Particles = particles;
        Fields = fields ?? throw new ArgumentNullException(nameof(fields));
        this.shaders = shaders;
        TouchBuffer = touchBuffer;
    }

    /// <summary>Finds a kernel by name across the whole pass library.</summary>
    public KernelHandle FindKernel(string kernelName)
    {
        for (int i = 0; i < shaders.Length; i++)
        {
            ComputeShader shader = shaders[i];
            if (shader != null && shader.HasKernel(kernelName))
            {
                return new KernelHandle(shader, shader.FindKernel(kernelName));
            }
        }

        throw new InvalidOperationException(
            $"Kernel '{kernelName}' not found in any compute shader of the pass library.");
    }
}
