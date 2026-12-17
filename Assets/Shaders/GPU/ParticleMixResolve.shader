Shader "M3D/ParticleMixResolve"
{
    Properties
    {
        _MixGain ("Mix Gain", Float) = 2
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZTest Always
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Shaders/GPU/Includes/ParticleMixKernel.hlsl"
            #include "Assets/Shaders/GPU/Includes/ParticleMixTrail.hlsl"

            Texture2D _AccumTex;
            SamplerState sampler_AccumTex;
            float _MixGain;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(uint vertexID : SV_VertexID)
            {
                float2 uv = float2((vertexID << 1) & 2, vertexID & 2);
                Varyings output;
                output.positionCS = float4(uv * 2.0 - 1.0, 0.0, 1.0);
                output.uv = uv;
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float4 acc = _AccumTex.SampleLevel(sampler_AccumTex, input.uv, 0);
                acc = ApplyTrail(acc, input.uv);
                float3 rgb;
                float alpha;
                MixResolve(acc, _MixGain, rgb, alpha);
                return float4(rgb, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Unblended"
            Blend One Zero
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Shaders/GPU/Includes/ParticleMixKernel.hlsl"
            #include "Assets/Shaders/GPU/Includes/ParticleMixTrail.hlsl"

            Texture2D _AccumTex;
            SamplerState sampler_AccumTex;
            float _MixGain;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(uint vertexID : SV_VertexID)
            {
                float2 uv = float2((vertexID << 1) & 2, vertexID & 2);
                Varyings output;
                output.positionCS = float4(uv * 2.0 - 1.0, 0.0, 1.0);
                output.uv = uv;
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float4 acc = _AccumTex.SampleLevel(sampler_AccumTex, input.uv, 0);
                acc = ApplyTrail(acc, input.uv);
                float3 rgb;
                float alpha;
                MixResolve(acc, _MixGain, rgb, alpha);
                return float4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
