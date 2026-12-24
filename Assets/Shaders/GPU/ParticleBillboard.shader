Shader "M3D/ParticleBillboard"
{
    Properties
    {
        _Size ("Size", Float) = 0.05
        _Color ("Color", Color) = (1,1,1,1)
        _Scale ("Value Scale", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
        _Softness ("Softness", Range(0, 1)) = 0
        _MinPixelSize ("Min Pixel Size", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend [_SrcBlend] [_DstBlend]
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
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
            float _Softness;
            float _MinPixelSize;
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

            Varyings vert(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
            {
                float3 centerWS = _Positions[instanceID];
                float4 centerCS = TransformWorldToHClip(centerWS);
                float pxWS = centerCS.w * 2.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                float minWorld = _MinPixelSize * pxWS;
                float sizeEff = max(_Size, minWorld);
                float energy = minWorld > _Size ? (_Size / sizeEff) * (_Size / sizeEff) : 1.0;
                float2 quad = QuadOffsets[vertexID % 6];
                float2 offset = quad * sizeEff;
                float3 right = UNITY_MATRIX_I_V._m00_m10_m20;
                float3 up = UNITY_MATRIX_I_V._m01_m11_m21;
                float3 posWS = centerWS + right * offset.x + up * offset.y;

                // Dummy _Values and _TeamIds are length 1. Read only the buffer the flag turns on.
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
                    Varyings hidden;
                    hidden.positionCS = float4(2.0, 2.0, 2.0, 1.0);
                    hidden.color = 0;
                    hidden.uv = 0;
                    hidden.energy = 0;
                    return hidden;
                }

                Varyings output;
                output.positionCS = TransformWorldToHClip(posWS);
                output.color = ParticlePaletteColor(
                    value, team, _UseLut, _UseTeams, _TeamCount, _Scale, _Color, _LutTex, sampler_LutTex);
                output.uv = quad;
                output.energy = energy;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float coverage = lerp(1.0, MixKernel(input.uv), _Softness) * input.energy;
                half4 color = (half4)input.color;
                color.a *= (half)coverage;
                return color;
            }
            ENDHLSL
        }
    }
}
