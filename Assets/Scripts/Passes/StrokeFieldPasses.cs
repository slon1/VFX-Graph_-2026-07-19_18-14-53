using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Injects stroke segments into a 2-channel current field (ADR-070 §3.2).
/// WritePingPong. Zero segments skip dispatch and leave ping-pong unswapped.
/// </summary>
[Serializable]
public sealed class StrokeInjectFieldPass : FieldKernelPass
{
    private static readonly int StrokesId = Shader.PropertyToID("Strokes");
    private static readonly int StrokeCountId = Shader.PropertyToID("StrokeCount");
    private static readonly int GainId = Shader.PropertyToID("Gain");
    private static readonly int PullId = Shader.PropertyToID("Pull");

    [SerializeField] private string fieldName = "current";
    [SerializeField, Min(0f)] private float gain = 3f;
    [SerializeField] private float pull = 0.8f;

    [NonSerialized] private FieldRequest[] fieldWritesCache;
    [NonSerialized] private SimContext boundContext;

    public string FieldName
    {
        get => fieldName;
        set => fieldName = value;
    }

    public float Gain
    {
        get => gain;
        set => gain = value;
    }

    public float Pull
    {
        get => pull;
        set => pull = value;
    }

    public override string DisplayName => "Stroke Inject Field";
    public override PassCategory Category => PassCategory.Emit;
    protected override string KernelName => "StrokeInjectField";

    protected override bool ShouldDispatch =>
        boundContext != null && boundContext.StrokeCount > 0 && boundContext.StrokeBuffer != null;

    public override IReadOnlyList<FieldRequest> FieldWrites =>
        FieldRequestSets.Single(
            ref fieldWritesCache, fieldName,
            FieldAccess.WritePingPong, FieldSemantic.Velocity, 2);

    public override void Initialize(SimContext context)
    {
        base.Initialize(context);
        boundContext = context;
    }

    protected override void SetParams(SimContext context, float deltaTime)
    {
        BindBuffer(context, StrokesId, context.StrokeBuffer);
        SetInt(context, StrokeCountId, context.StrokeCount);
        SetFloat(context, GainId, gain);
        SetFloat(context, PullId, pull);
    }
}

/// <summary>
/// Stamps scalar dye from the same stroke queue as <see cref="StrokeInjectFieldPass"/> (ADR-071).
/// WritePingPong. Zero segments skip dispatch and leave ping-pong unswapped.
/// </summary>
[Serializable]
public sealed class StrokeInjectDyePass : FieldKernelPass
{
    private static readonly int StrokesId = Shader.PropertyToID("Strokes");
    private static readonly int StrokeCountId = Shader.PropertyToID("StrokeCount");

    [SerializeField] private string fieldName = "dye";

    [NonSerialized] private FieldRequest[] fieldWritesCache;
    [NonSerialized] private SimContext boundContext;

    public string FieldName
    {
        get => fieldName;
        set => fieldName = value;
    }

    public override string DisplayName => "Stroke Inject Dye";
    public override PassCategory Category => PassCategory.Emit;
    protected override string KernelName => "StrokeInjectDye";

    protected override bool ShouldDispatch =>
        boundContext != null && boundContext.StrokeCount > 0 && boundContext.StrokeBuffer != null;

    public override IReadOnlyList<FieldRequest> FieldWrites =>
        FieldRequestSets.Single(
            ref fieldWritesCache, fieldName,
            FieldAccess.WritePingPong, FieldSemantic.Scalar, 1);

    public override void Initialize(SimContext context)
    {
        base.Initialize(context);
        boundContext = context;
    }

    protected override void SetParams(SimContext context, float deltaTime)
    {
        BindBuffer(context, StrokesId, context.StrokeBuffer);
        SetInt(context, StrokeCountId, context.StrokeCount);
    }
}
