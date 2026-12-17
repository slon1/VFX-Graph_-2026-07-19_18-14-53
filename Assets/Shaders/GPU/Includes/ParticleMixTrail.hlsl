#ifndef M3D_PARTICLE_MIX_TRAIL_INCLUDED
#define M3D_PARTICLE_MIX_TRAIL_INCLUDED

Texture2D _TrailTex;
SamplerState sampler_TrailTex;
float4 _TrailParams;
float4 _TrailParams2;

float4 ApplyTrail(float4 acc, float2 screenUV)
{
    if (_TrailParams2.y < 0.5)
    {
        return acc;
    }

    float3 nearWS = ComputeWorldSpacePosition(screenUV, UNITY_NEAR_CLIP_VALUE, unity_MatrixInvVP);
    float3 farWS = ComputeWorldSpacePosition(screenUV, UNITY_RAW_FAR_CLIP_VALUE, unity_MatrixInvVP);
    float3 ray = farWS - nearWS;
    if (abs(ray.y) < 1e-5 || abs(ray.y) > 1e8 || abs(nearWS.y) > 1e8)
    {
        return acc;
    }

    float t = (_TrailParams2.x - nearWS.y) / ray.y;
    if (t < 0.0 || t > 1.0 || abs(t) > 1e8)
    {
        return acc;
    }

    float3 world = nearWS + ray * t;
    float2 uv = (world.xz - _TrailParams.xy) * _TrailParams.z;
    if (any(uv < 0.0) || any(uv > 1.0) || any(abs(uv) > 1e8))
    {
        return acc;
    }

    float4 trail = _TrailTex.SampleLevel(sampler_TrailTex, uv, 0);
    if (trail.a < 1e-3 || abs(trail.a) > 1e8)
    {
        return acc;
    }

    acc.rgb += _TrailParams.w * trail.rgb;
    acc.a += _TrailParams.w * trail.a;
    return acc;
}

#endif
