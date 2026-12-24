Shader "M3D/TrailStroke"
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
        BlendOp Max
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

            StructuredBuffer<float3> _Positions;
            StructuredBuffer<float> _Values;
            StructuredBuffer<float3> _Velocities;
            StructuredBuffer<uint> _TeamIds;
            Texture2D<float4> _LutTex;
            SamplerState sampler_LutTex;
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
            float _TrailStride;
            float _TrailDtSum;
            float _StrokeWidth;
            float _StrokeEdge;
            float _StrokeMaxLength;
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
                float2 worldXZ : TEXCOORD1;
                nointerpolation float2 head : TEXCOORD2;
                nointerpolation float2 tail : TEXCOORD3;
            };

            Varyings Vert(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
            {
                Varyings output;
                uint stride = (uint)max(_TrailStride, 1.0);
                if ((instanceID % stride) != 0)
                {
                    output.positionCS = float4(2.0, 2.0, 0.0, 1.0);
                    output.color = 0.0;
                    output.worldXZ = 0.0;
                    output.head = 0.0;
                    output.tail = 0.0;
                    return output;
                }

                float3 centerWS = _Positions[instanceID];
                float3 velocity = _Velocities[instanceID];
                float2 planar = float2(velocity.x, velocity.z);
                float speed = length(planar);
                float2 direction = speed > 1e-5 ? planar / speed : float2(0.0, 0.0);
                float lengthWS = min(speed * max(_TrailDtSum, 0.0), max(_StrokeMaxLength, 0.0));
                float2 head = centerWS.xz;
                float2 tail = head - direction * lengthWS;
                float halfWidth = max(_StrokeWidth, 0.0) * 0.5;
                float edge = max(_StrokeEdge, 0.0) * max(_TrailTexelSize, 0.0);
                float margin = halfWidth + edge;
                float2 minCorner = min(head, tail) - margin;
                float2 maxCorner = max(head, tail) + margin;
                float2 quad = QuadOffsets[vertexID % 6];
                float2 worldXZ = lerp(minCorner, maxCorner, quad + 0.5);
                float worldSize = max(_TrailWorldSize, 1e-4);
                float2 worldUv = (worldXZ - _TrailOrigin) / worldSize;
                float2 clip = worldUv * 2.0 - 1.0;
                #if UNITY_UV_STARTS_AT_TOP
                clip.y = -clip.y;
                #endif

                float value = 0.0;
                uint team = 0;
                if (_UseDirection > 0.5)
                    value = DirectionToValue(velocity, _DirAxis);
                else if (_UseLut > 0.5)
                    value = _Values[instanceID];
                if (_UseTeams > 0.5 || _SkipDeadTeam > 0.5)
                    team = _TeamIds[instanceID];
                if (_SkipDeadTeam > 0.5 && team == 7u)
                {
                    output.positionCS = float4(2.0, 2.0, 0.0, 1.0);
                    output.color = 0.0;
                    output.worldXZ = 0.0;
                    output.head = 0.0;
                    output.tail = 0.0;
                    return output;
                }

                output.positionCS = float4(clip, 0.0, 1.0);
                output.color = ParticlePaletteColor(
                    value, team, _UseLut, _UseTeams, _TeamCount, _Scale, _Color, _LutTex, sampler_LutTex);
                output.worldXZ = worldXZ;
                output.head = head;
                output.tail = tail;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 segment = input.head - input.tail;
                float lengthSq = dot(segment, segment);
                float along = lengthSq > 1e-12
                    ? saturate(dot(input.worldXZ - input.tail, segment) / lengthSq)
                    : 0.0;
                float2 closest = input.tail + segment * along;
                float distanceWS = length(input.worldXZ - closest);
                float halfWidth = max(_StrokeWidth, 0.0) * 0.5;
                float edge = max(_StrokeEdge, 0.0) * max(_TrailTexelSize, 0.0);
                float cover;
                if (edge <= 1e-6)
                    cover = distanceWS <= halfWidth ? 1.0 : 0.0;
                else
                    cover = 1.0 - smoothstep(halfWidth - edge * 0.5, halfWidth + edge * 0.5, distanceWS);

                float weight = cover * input.color.a;
                return float4(input.color.rgb * weight, weight);
            }
            ENDHLSL
        }
    }
}
