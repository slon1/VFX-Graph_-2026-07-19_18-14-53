#ifndef M3D_PARTICLE_MIX_KERNEL_INCLUDED
#define M3D_PARTICLE_MIX_KERNEL_INCLUDED

// uv is -0.5..0.5. Weight is 1 at the center and 0 at the circle edge (r = 1).
float MixKernel(float2 uv)
{
    float r2 = 4.0 * dot(uv, uv);
    float edge = 1.0 - saturate(r2);
    return edge * edge;
}

void MixResolve(float4 acc, float gain, out float3 rgb, out float alpha)
{
    rgb = acc.rgb / max(acc.a, 1e-4);
    alpha = 1.0 - exp(-gain * acc.a);
}

#endif
