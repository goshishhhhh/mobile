Shader "Mothlight/ARPlaneGrid"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.28, 0.88, 1.0, 0.60)
        _GridScale ("Grid Cells Per Meter", Float) = 4.0
        _LineWidth ("Line Width", Range(0.01, 0.20)) = 0.032
        _FillAlpha ("Fill Alpha", Range(0, 0.5)) = 0.015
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

        Stencil
        {
            Ref 1
            Comp NotEqual
            Pass Replace
        }

        Pass
        {
            Name "MothlightARPlaneGrid"

            HLSLPROGRAM
            #pragma target 3.0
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

            float4 _MothlightGridFocus;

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
                float3 n = normalize(input.normalWS);
                float2 coord;
                if (abs(n.y) >= 0.5)
                {
                    coord = input.positionWS.xz;
                }
                else
                {
                    float3 horiz = cross(float3(0.0, 1.0, 0.0), n);
                    float3 tangentH = horiz / max(length(horiz), 0.0001);
                    coord = float2(dot(input.positionWS, tangentH), input.positionWS.y);
                }

                float2 scaled = coord * _GridScale;
                float2 fw = max(fwidth(scaled), float2(0.0005, 0.0005));
                float2 cellDist = abs(frac(scaled - 0.5) - 0.5);

                float halfLine = (float)_LineWidth * 0.5;
                float2 lineAA = 1.0 - smoothstep(halfLine - fw, halfLine + fw, cellDist);
                half lineMask = (half)max(lineAA.x, lineAA.y);

                float maxFw = max(fw.x, fw.y);
                half moireFade = (half)(1.0 - smoothstep(0.22, 0.60, maxFw));

                float cornerDist = length(cellDist);
                float dotRadius = (float)_LineWidth * 0.95;
                half dotMask = (half)(1.0 - smoothstep(dotRadius - maxFw, dotRadius + maxFw, cornerDist));

                float camDist = length(_WorldSpaceCameraPos - input.positionWS);
                half distFade = (half)saturate(1.0 - smoothstep(2.4, 5.8, camDist));

                half pulse = 0.90h + 0.10h * sin((half)_Time.y * 1.8h + (half)(coord.x + coord.y) * 1.2h);
                half focusBoost = 0.65h;
                if (_MothlightGridFocus.w > 0.5)
                {
                    float focusDist = length(input.positionWS - _MothlightGridFocus.xyz);
                    half radial = (half)saturate(1.0 - smoothstep(0.45, 1.25, focusDist));
                    focusBoost = lerp(0.12h, 1.0h, radial);
                }

                half gridAlpha = max(lineMask * 0.78h, dotMask * 0.92h) * moireFade * pulse;
                half alpha = saturate((_FillAlpha + gridAlpha) * _BaseColor.a) * distFade * focusBoost;
                half3 rgb = lerp(_BaseColor.rgb, half3(1.0h, 1.0h, 1.0h), dotMask * 0.25h * moireFade);

                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
