using System.Collections.Generic;
using UnityEngine;

/// <summary>Shared trail settings. EffectAsset may point at one of these.</summary>
[CreateAssetMenu(fileName = "ParticleTrailSettings", menuName = "M3D/Particle Trail Settings")]
public sealed class ParticleTrailSettings : ScriptableObject
{
    [SerializeField] private bool trailEnabled;
    [SerializeField] private TrailMode trailMode;
    [SerializeField] private float trailLifetime = 1.5f;
    [SerializeField] private float trailIntensity = 0.6f;
    [SerializeField] private float trailSizeScale = 1f;
    [SerializeField] private float trailTexelSize = 0.25f;
    [SerializeField] private int trailSampleStride = 1;
    [SerializeField] private float trailPlaneY;
    [SerializeField] private float strokeWidth = 0.25f;
    [SerializeField] private float strokeEdge = 1f;
    [SerializeField] private float strokeMaxLength = 4f;

    public bool TrailEnabled => trailEnabled;
    public TrailMode TrailMode => trailMode;
    public float TrailLifetime => trailLifetime;
    public float TrailIntensity => trailIntensity;
    public float TrailSizeScale => trailSizeScale;
    public float TrailTexelSize => trailTexelSize;
    public int TrailSampleStride => trailSampleStride;
    public float TrailPlaneY => trailPlaneY;
    public float StrokeWidth => strokeWidth;
    public float StrokeEdge => strokeEdge;
    public float StrokeMaxLength => strokeMaxLength;

    public void SetTrail(
        bool enabled,
        TrailMode mode,
        float lifetime,
        float intensity,
        float sizeScale,
        float texelSize,
        int sampleStride,
        float planeY,
        float strokeWidth = 0.25f,
        float strokeEdge = 1f,
        float strokeMaxLength = 4f)
    {
        trailEnabled = enabled;
        trailMode = mode;
        trailLifetime = lifetime;
        trailIntensity = intensity;
        trailSizeScale = sizeScale;
        trailTexelSize = texelSize;
        trailSampleStride = sampleStride;
        trailPlaneY = planeY;
        this.strokeWidth = strokeWidth;
        this.strokeEdge = strokeEdge;
        this.strokeMaxLength = strokeMaxLength;
    }

    public IReadOnlyList<string> Validate()
    {
        return TrailParams.FromSettings(this).Validate();
    }
}
