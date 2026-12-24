using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Semi-implicit Euler: position += velocity * dt. Put after all force passes.</summary>
[Serializable]
public sealed class IntegratePass : ParticleKernelPass
{
    public override string DisplayName => "Integrate";
    public override PassCategory Category => PassCategory.Dynamics;
    protected override string KernelName => "Integrate";
    public override IReadOnlyList<AttributeId> Reads => AttrSets.Velocity;
    public override IReadOnlyList<AttributeId> Writes => AttrSets.Position;

    protected override void SetParams(SimContext context, float deltaTime)
    {
        SetFloat(context, SimShaderIds.DeltaTime, deltaTime);
        DeadSlotSkip.Push(context, Kernel.Shader, Kernel.Index);
    }
}

/// <summary>GPU zero of particle velocity — force accumulator reset before kinematic heading (ADR-012).</summary>
[Serializable]
public sealed class ClearVelocityPass : ParticleKernelPass
{
    public override string DisplayName => "Clear Velocity";
    public override PassCategory Category => PassCategory.Dynamics;
    protected override string KernelName => "ClearVelocity";
    public override IReadOnlyList<AttributeId> Reads => AttrSets.None;
    public override IReadOnlyList<AttributeId> Writes => AttrSets.Velocity;

    protected override void SetParams(SimContext context, float deltaTime)
    {
        DeadSlotSkip.Push(context, Kernel.Shader, Kernel.Index);
    }
}

/// <summary>
/// Kinematic heading steer (Rivalry modern): nlerp heading toward normalized force sum,
/// flatten Y, snap velocity to heading * CruiseSpeed. ADR-012.
/// </summary>
[Serializable]
public sealed class HeadingSteerPass : ParticleKernelPass
{
    private static readonly int TurnSpeedId = Shader.PropertyToID("TurnSpeed");
    private static readonly int CruiseSpeedId = Shader.PropertyToID("CruiseSpeed");

    [SerializeField, Min(0f)] private float turnSpeed = 0.15f;
    [SerializeField, Min(0f)] private float cruiseSpeed = 4f;

    public float TurnSpeed
    {
        get => turnSpeed;
        set => turnSpeed = value;
    }

    public float CruiseSpeed
    {
        get => cruiseSpeed;
        set => cruiseSpeed = value;
    }

    public override string DisplayName => "Heading Steer";
    public override PassCategory Category => PassCategory.Dynamics;
    protected override string KernelName => "HeadingSteer";
    public override IReadOnlyList<AttributeId> Reads => AttrSets.HeadingVelocity;
    public override IReadOnlyList<AttributeId> Writes => AttrSets.HeadingVelocity;

    protected override void SetParams(SimContext context, float deltaTime)
    {
        SetFloat(context, TurnSpeedId, turnSpeed);
        SetFloat(context, CruiseSpeedId, cruiseSpeed);
        SetFloat(context, SimShaderIds.DeltaTime, deltaTime);
    }
}

[Serializable]
public sealed class SpeedLimitPass : ParticleKernelPass
{
    private static readonly int MaxSpeedId = Shader.PropertyToID("MaxSpeed");

    [SerializeField, Min(0f)] private float maxSpeed = 10f;

    public float MaxSpeed
    {
        get => maxSpeed;
        set => maxSpeed = value;
    }

    public override string DisplayName => "Speed Limit";
    public override PassCategory Category => PassCategory.Dynamics;
    protected override string KernelName => "SpeedLimit";
    public override IReadOnlyList<AttributeId> Reads => AttrSets.None;
    public override IReadOnlyList<AttributeId> Writes => AttrSets.Velocity;

    protected override void SetParams(SimContext context, float deltaTime)
    {
        SetFloat(context, MaxSpeedId, maxSpeed);
    }
}

[Serializable]
public sealed class PlaneColliderPass : ParticleKernelPass
{
    private static readonly int PlanePointId = Shader.PropertyToID("PlanePoint");
    private static readonly int PlaneNormalId = Shader.PropertyToID("PlaneNormal");
    private static readonly int PlaneBounceId = Shader.PropertyToID("PlaneBounce");
    private static readonly int PlaneFrictionId = Shader.PropertyToID("PlaneFriction");

    [SerializeField] private Vector3 point = new Vector3(0f, -1f, 0f);
    [SerializeField] private Vector3 normal = Vector3.up;
    [SerializeField, Range(0f, 1f)] private float bounce = 0.4f;
    [SerializeField, Range(0f, 1f)] private float friction = 0.2f;

    public Vector3 Point
    {
        get => point;
        set => point = value;
    }

    public Vector3 Normal
    {
        get => normal;
        set => normal = value;
    }

    public float Bounce
    {
        get => bounce;
        set => bounce = value;
    }

    public float Friction
    {
        get => friction;
        set => friction = value;
    }

    public override string DisplayName => "Plane Collider";
    public override PassCategory Category => PassCategory.Dynamics;
    protected override string KernelName => "PlaneCollider";
    public override IReadOnlyList<AttributeId> Reads => AttrSets.PositionVelocity;
    public override IReadOnlyList<AttributeId> Writes => AttrSets.PositionVelocity;

    protected override void SetParams(SimContext context, float deltaTime)
    {
        SetVector(context, PlanePointId, point);
        SetVector(context, PlaneNormalId, normal);
        SetFloat(context, PlaneBounceId, bounce);
        SetFloat(context, PlaneFrictionId, friction);
    }
}

[Serializable]
public sealed class SphereColliderPass : ParticleKernelPass
{
    private static readonly int SphereCenterId = Shader.PropertyToID("SphereCenter");
    private static readonly int SphereRadiusId = Shader.PropertyToID("SphereRadius");
    private static readonly int SphereBounceId = Shader.PropertyToID("SphereBounce");
    private static readonly int SphereFrictionId = Shader.PropertyToID("SphereFriction");

    [SerializeField] private Vector3 center = Vector3.zero;
    [SerializeField, Min(0f)] private float radius = 1f;
    [SerializeField, Range(0f, 1f)] private float bounce = 0.5f;
    [SerializeField, Range(0f, 1f)] private float friction = 0.1f;

    public Vector3 Center
    {
        get => center;
        set => center = value;
    }

    public float Radius
    {
        get => radius;
        set => radius = value;
    }

    public float Bounce
    {
        get => bounce;
        set => bounce = value;
    }

    public float Friction
    {
        get => friction;
        set => friction = value;
    }

    public override string DisplayName => "Sphere Collider";
    public override PassCategory Category => PassCategory.Dynamics;
    protected override string KernelName => "SphereCollider";
    public override IReadOnlyList<AttributeId> Reads => AttrSets.PositionVelocity;
    public override IReadOnlyList<AttributeId> Writes => AttrSets.PositionVelocity;

    protected override void SetParams(SimContext context, float deltaTime)
    {
        SetVector(context, SphereCenterId, center);
        SetFloat(context, SphereRadiusId, radius);
        SetFloat(context, SphereBounceId, bounce);
        SetFloat(context, SphereFrictionId, friction);
    }
}

public enum BoundsBehaviour
{
    Bounce = 0,
    Wrap = 1,
}

[Serializable]
public sealed class BoxBoundsPass : ParticleKernelPass
{
    private static readonly int BoundsCenterId = Shader.PropertyToID("BoundsCenter");
    private static readonly int BoundsExtentsId = Shader.PropertyToID("BoundsExtents");
    private static readonly int BoundsBounceId = Shader.PropertyToID("BoundsBounce");
    private static readonly int BoundsModeId = Shader.PropertyToID("BoundsMode");

    [SerializeField] private Vector3 center = Vector3.zero;
    [SerializeField] private Vector3 extents = new Vector3(2f, 2f, 2f);
    [SerializeField] private BoundsBehaviour behaviour = BoundsBehaviour.Bounce;
    [SerializeField, Range(0f, 1f)] private float bounce = 0.6f;

    public Vector3 Center
    {
        get => center;
        set => center = value;
    }

    public Vector3 Extents
    {
        get => extents;
        set => extents = value;
    }

    public BoundsBehaviour Behaviour
    {
        get => behaviour;
        set => behaviour = value;
    }

    public float Bounce
    {
        get => bounce;
        set => bounce = value;
    }

    public override string DisplayName => "Box Bounds";
    public override PassCategory Category => PassCategory.Dynamics;
    protected override string KernelName => "BoxBounds";
    public override IReadOnlyList<AttributeId> Reads => AttrSets.PositionVelocity;
    public override IReadOnlyList<AttributeId> Writes => AttrSets.PositionVelocity;

    protected override void SetParams(SimContext context, float deltaTime)
    {
        SetVector(context, BoundsCenterId, center);
        SetVector(context, BoundsExtentsId, extents);
        SetFloat(context, BoundsBounceId, bounce);
        SetInt(context, BoundsModeId, (int)behaviour);
        DeadSlotSkip.Push(context, Kernel.Shader, Kernel.Index);
    }
}

/// <summary>Present writer: value = saturate(|velocity| / SpeedRef). No dt. Not on Boids_mk1.</summary>
[Serializable]
public sealed class SpeedToValuePass : ParticleKernelPass
{
    private static readonly int SpeedRefId = Shader.PropertyToID("SpeedRef");

    [SerializeField, Min(1e-4f)] private float speedRef = 1f;

    public float SpeedRef
    {
        get => speedRef;
        set => speedRef = value;
    }

    public override string DisplayName => "Speed To Value";
    public override PassCategory Category => PassCategory.Dynamics;
    protected override string KernelName => "SpeedToValue";
    public override IReadOnlyList<AttributeId> Reads => AttrSets.Velocity;
    public override IReadOnlyList<AttributeId> Writes => AttrSets.Value;

    protected override void SetParams(SimContext context, float deltaTime)
    {
        SetFloat(context, SpeedRefId, speedRef);
    }
}

/// <summary>Present writer: value = heading angle in XZ, mapped to [0,1]. No dt.</summary>
[Serializable]
public sealed class HeadingToValuePass : ParticleKernelPass
{
    public override string DisplayName => "Heading To Value";
    public override PassCategory Category => PassCategory.Dynamics;
    protected override string KernelName => "HeadingToValue";
    public override IReadOnlyList<AttributeId> Reads => AttrSets.Heading;
    public override IReadOnlyList<AttributeId> Writes => AttrSets.Value;

    protected override void SetParams(SimContext context, float deltaTime)
    {
        DeadSlotSkip.Push(context, Kernel.Shader, Kernel.Index);
    }
}

/// <summary>
/// Reserved for a future teamId ticket. No compute kernel. Initialize throws
/// because FindKernel("TeamToValue") fails. Do not attach to an asset.
/// </summary>
[Serializable]
public sealed class TeamToValuePass : ParticleKernelPass
{
    public override string DisplayName => "Team To Value";
    public override PassCategory Category => PassCategory.Dynamics;
    protected override string KernelName => "TeamToValue";
    public override IReadOnlyList<AttributeId> Reads => AttrSets.None;
    public override IReadOnlyList<AttributeId> Writes => AttrSets.Value;
}

/// <summary>
/// Jones physarum motor: three trail sensors, one fixed turn per step, snap velocity.
/// Angle is degrees per Execute, not scaled by dt. Deposit/decay stay on other passes (ADR-032).
/// </summary>
[Serializable]
public sealed class PhysarumSteerPass : ParticleKernelPass
{
    private static readonly int SensorAngleId = Shader.PropertyToID("SensorAngle");
    private static readonly int SensorDistanceId = Shader.PropertyToID("SensorDistance");
    private static readonly int TurnAngleId = Shader.PropertyToID("TurnAngle");
    private static readonly int MoveSpeedId = Shader.PropertyToID("MoveSpeed");
    private static readonly int RandomWiggleId = Shader.PropertyToID("RandomWiggle");
    private static readonly int StepSaltId = Shader.PropertyToID("StepSalt");

    [SerializeField] private string trailFieldName = "trail";
    [SerializeField] private float sensorAngle = 22.5f;
    [SerializeField, Min(0f)] private float sensorDistance = 1f;
    [SerializeField] private float turnAngle = 45f;
    [SerializeField, Min(0f)] private float moveSpeed = 15f;
    [SerializeField, Min(0f)] private float randomWiggle = 10f;

    [NonSerialized] private int stepSalt;
    [NonSerialized] private FieldRequest[] fieldReadsCache;

    private FieldDescriptor fieldDescriptor;
    private int fieldReadId;

    public float SensorAngle
    {
        get => sensorAngle;
        set => sensorAngle = value;
    }

    public float SensorDistance
    {
        get => sensorDistance;
        set => sensorDistance = value;
    }

    public float TurnAngle
    {
        get => turnAngle;
        set => turnAngle = value;
    }

    public float MoveSpeed
    {
        get => moveSpeed;
        set => moveSpeed = value;
    }

    public float RandomWiggle
    {
        get => randomWiggle;
        set => randomWiggle = value;
    }

    public override string DisplayName => "Physarum Steer";
    public override PassCategory Category => PassCategory.Dynamics;
    protected override string KernelName => "PhysarumSteer";
    public override IReadOnlyList<AttributeId> Reads => AttrSets.PositionHeading;
    public override IReadOnlyList<AttributeId> Writes => AttrSets.HeadingVelocity;

    public override IReadOnlyList<FieldRequest> FieldReads =>
        FieldRequestSets.Single(
            ref fieldReadsCache, trailFieldName,
            FieldAccess.Read, FieldSemantic.Scalar, 1);

    public override void Initialize(SimContext context)
    {
        base.Initialize(context);
        fieldDescriptor = context.Fields.Get(trailFieldName).Descriptor;
        fieldReadId = SimShaderIds.FieldRead;
    }

    protected override void SetParams(SimContext context, float deltaTime)
    {
        stepSalt++;
        SimField field = context.Fields.Get(trailFieldName);
        context.Cmd.SetComputeTextureParam(Kernel.Shader, Kernel.Index, fieldReadId, field.Current);
        FieldShaderParams.Push(context.Cmd, Kernel.Shader, fieldDescriptor);
        SetFloat(context, SensorAngleId, sensorAngle * Mathf.Deg2Rad);
        SetFloat(context, SensorDistanceId, sensorDistance);
        SetFloat(context, TurnAngleId, turnAngle * Mathf.Deg2Rad);
        SetFloat(context, MoveSpeedId, moveSpeed);
        SetFloat(context, RandomWiggleId, randomWiggle * Mathf.Deg2Rad);
        SetInt(context, StepSaltId, stepSalt);
    }
}
