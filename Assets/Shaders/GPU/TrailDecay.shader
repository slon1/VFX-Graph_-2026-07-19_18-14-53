Shader "M3D/TrailDecay"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Blend Zero SrcColor
        ZTest Always
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _TrailDecay;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings Vert(uint vertexID : SV_VertexID)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(vertexID);
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                return _TrailDecay.xxxx;
            }
            ENDHLSL
        }
    }
}
