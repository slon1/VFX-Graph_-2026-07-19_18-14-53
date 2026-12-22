using System.Collections.Generic;

/// <summary>Resolved trail values. Copied by value, no heap traffic.</summary>
public readonly struct TrailParams
{
    public readonly bool Enabled;
    public readonly TrailMode Mode;
    public readonly float Lifetime;
    public readonly float Intensity;
    public readonly float SizeScale;
    public readonly float TexelSize;
    public readonly int SampleStride;
    public readonly float PlaneY;
    public readonly float StrokeWidth;
    public readonly float StrokeEdge;
    public readonly float StrokeMaxLength;

    public TrailParams(
        bool enabled,
        TrailMode mode,
        float lifetime,
        float intensity,
        float sizeScale,
        float texelSize,
        int sampleStride,
        float planeY,
        float strokeWidth,
        float strokeEdge,
        float strokeMaxLength)
    {
        Enabled = enabled;
        Mode = mode;
        Lifetime = lifetime;
        Intensity = intensity;
        SizeScale = sizeScale;
        TexelSize = texelSize;
        SampleStride = sampleStride;
        PlaneY = planeY;
        StrokeWidth = strokeWidth;
        StrokeEdge = strokeEdge;
        StrokeMaxLength = strokeMaxLength;
    }

    public static TrailParams FromSettings(ParticleTrailSettings settings)
    {
        return new TrailParams(
            settings.TrailEnabled,
            settings.TrailMode,
            settings.TrailLifetime,
            settings.TrailIntensity,
            settings.TrailSizeScale,
            settings.TrailTexelSize,
            settings.TrailSampleStride,
            settings.TrailPlaneY,
            settings.StrokeWidth,
            settings.StrokeEdge,
            settings.StrokeMaxLength);
    }

    public static TrailParams FromEffect(EffectAsset effect)
    {
        return new TrailParams(
            effect.TrailEnabled,
            effect.TrailMode,
            effect.TrailLifetime,
            effect.TrailIntensity,
            effect.TrailSizeScale,
            effect.TrailTexelSize,
            effect.TrailSampleStride,
            effect.TrailPlaneY,
            effect.StrokeWidth,
            effect.StrokeEdge,
            effect.StrokeMaxLength);
    }

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (Lifetime <= 0f)
        {
            errors.Add("trailLifetime must be greater than 0.");
        }

        if (Intensity < 0f)
        {
            errors.Add("trailIntensity must be greater than or equal to 0.");
        }

        if (SizeScale <= 0f)
        {
            errors.Add("trailSizeScale must be greater than 0.");
        }

        if (TexelSize < 0.05f || TexelSize > 2f)
        {
            errors.Add("trailTexelSize must be between 0.05 and 2.");
        }

        if (SampleStride < 1)
        {
            errors.Add("trailSampleStride must be greater than or equal to 1.");
        }

        if (StrokeWidth <= 0f)
        {
            errors.Add("strokeWidth must be greater than 0.");
        }

        if (StrokeEdge < 0f)
        {
            errors.Add("strokeEdge must be greater than or equal to 0.");
        }

        if (StrokeMaxLength <= 0f)
        {
            errors.Add("strokeMaxLength must be greater than 0.");
        }

        return errors;
    }
}
