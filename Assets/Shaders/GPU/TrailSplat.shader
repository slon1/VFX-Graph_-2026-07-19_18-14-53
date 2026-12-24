Shader "M3D/TrailSplat"
{
    Properties
    {
        _Size ("Size", Float) = 0.05
        _Color ("Color", Color) = (1,1,1,1)
        _Scale ("Value Scale", Float) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend One One
        ZTest Always
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Shaders/GPU/Includes/ParticlePalette.hlsl"
            #include "Assets/Shaders/GPU/Includes/ParticleDirection.hlsl"
            #include "Assets/Shaders/GPU/Includes/ParticleMixKernel.hlsl"

            StructuredBuffer<float3> _Positions;
            StructuredBuffer<float> _Values;
            StructuredBuffer<float3> _Velocities;
            StructuredBuffer<uint> _TeamIds;
            Texture2D<float4> _LutTex;
            SamplerState sampler_LutTex;
            float _Size;
            float4 _Color;
            float _Scale;
            float _UseLut;
            float _UseTeams;
            float _TeamCount;
            float _UseDirection;
            float3 _DirAxis;
            float2 _TrailOrigin;
            float _TrailWorldSize;
            float _TrailTexelSize;
            float _TrailSizeScale;
            float _TrailSplatWeight;
            float _TrailStride;
            float _SkipDeadTeam;

            static const float2 QuadOffsets[6] =
            {
                float2(-0.5, -0.5), float2(0.5, -0.5), float2(-0.5, 0.5),
                float2(-0.5, 0.5), float2(0.5, -0.5), float2(0.5, 0.5),
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                nointerpolation float4 color : TEXCOORD0;
                float2 uv : TEXCOORD1;
                nointerpolation float energy : TEXCOORD2;
            };

            Varyings Vert(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
            {
                Varyings output;
                uint stride = (uint)max(_TrailStride, 1.0);
                if ((instanceID % stride) != 0)
                {
                    output.positionCS = float4(2.0, 2.0, 0.0, 1.0);
                    output.color = 0.0;
                    output.uv = 0.0;
                    output.energy = 0.0;
                    return output;
                }

                float3 centerWS = _Positions[instanceID];
                float worldSize = max(_TrailWorldSize, 1e-4);
                float2 worldUv = (centerWS.xz - _TrailOrigin) / worldSize;
                float sizeEff = max(_Size * max(_TrailSizeScale, 0.0), 1.5 * _TrailTexelSize);
                float energy = (_Size / max(sizeEff, 1e-6));
                energy *= energy;
                float2 quad = QuadOffsets[vertexID % 6];
                float2 clip = worldUv * 2.0 - 1.0;
                float2 offset = quad * (sizeEff / worldSize) * 2.0;
                #if UNITY_UV_STARTS_AT_TOP
                clip.y = -clip.y;
                offset.y = -offset.y;
                #endif

                float value = 0.0;
                uint team = 0;
                if (_UseDirection > 0.5)
                    value = DirectionToValue(_Velocities[instanceID], _DirAxis);
                else if (_UseLut > 0.5)
                    value = _Values[instanceID];
                if (_UseTeams > 0.5 || _SkipDeadTeam > 0.5)
                    team = _TeamIds[instanceID];
                if (_SkipDeadTeam > 0.5 && team == 7u)
                {
                    output.positionCS = float4(2.0, 2.0, 0.0, 1.0);
                    output.color = 0.0;
                    output.uv = 0.0;
                    output.energy = 0.0;
                    return output;
                }

                output.positionCS = float4(clip + offset, 0.0, 1.0);
                output.color = ParticlePaletteColor(
                    value, team, _UseLut, _UseTeams, _TeamCount, _Scale, _Color, _LutTex, sampler_LutTex);
                output.uv = quad;
                output.energy = energy;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float w = input.color.a * MixKernel(input.uv) * input.energy * _TrailSplatWeight;
                return float4(input.color.rgb * w, w);
            }
            ENDHLSL
        }
    }
}
