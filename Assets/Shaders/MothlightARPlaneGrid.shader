Shader "Mothlight/ARPlaneGrid"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.28, 0.88, 1.0, 0.82)
        _GridScale ("Grid Cells Per Meter", Float) = 5.0
        _LineWidth ("Line Width", Range(0.02, 0.25)) = 0.065
        _FillAlpha ("Fill Alpha", Range(0, 0.5)) = 0.24
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "MothlightARPlaneGrid"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _GridScale;
                half _LineWidth;
                half _FillAlpha;
            CBUFFER_END

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionHCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 absN = abs(input.normalWS);
                float2 coord;
                if (absN.y >= 0.5)
                {
                    coord = input.positionWS.xz;
                }
                else if (absN.x >= absN.z)
                {
                    coord = input.positionWS.zy;
                }
                else
                {
                    coord = input.positionWS.xy;
                }

                float2 scaled = coord * _GridScale;
                float2 cell = frac(scaled);
                float2 distEdge = min(cell, 1.0 - cell);
                half lineMask = step(min(distEdge.x, distEdge.y), (float)_LineWidth);

                float cornerDist = length(distEdge);
                half dotMask = step(cornerDist, (float)_LineWidth * 1.45);

                half pulse = 0.85h + 0.15h * sin((half)_Time.y * 2.4h + (half)(coord.x + coord.y) * 1.5h);
                half gridAlpha = max(lineMask * 0.85h, dotMask * 1.0h) * pulse;
                half alpha = saturate((_FillAlpha + gridAlpha) * _BaseColor.a);
                half3 rgb = lerp(_BaseColor.rgb, half3(1.0h, 1.0h, 1.0h), dotMask * 0.35h);

                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
