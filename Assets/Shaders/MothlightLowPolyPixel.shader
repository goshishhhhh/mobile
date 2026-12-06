Shader "Mothlight/LowPolyPixel"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _ShadeSteps ("Shade Steps", Range(2, 6)) = 3
        _DitherStrength ("Dither Strength", Range(0, 0.5)) = 0.16
        _AmbientStrength ("Ambient Strength", Range(0.1, 0.8)) = 0.36
        _RimPower ("Rim Power", Range(1, 6)) = 2.4
        _RimStrength ("Rim Strength", Range(0, 2)) = 0.6
        _PixelSnap ("Vertex Pixel Snap (0=off)", Range(0, 320)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EmissionColor;
                float _ShadeSteps;
                float _DitherStrength;
                float _AmbientStrength;
                float _RimPower;
                float _RimStrength;
                float _PixelSnap;
            CBUFFER_END

            float Bayer4x4(float2 pos)
            {
                int2 p = int2(fmod(pos, 4.0));
                int index = p.x + p.y * 4;
                static const float bayer[16] =
                {
                     0.0 / 16.0,  8.0 / 16.0,  2.0 / 16.0, 10.0 / 16.0,
                    12.0 / 16.0,  4.0 / 16.0, 14.0 / 16.0,  6.0 / 16.0,
                     3.0 / 16.0, 11.0 / 16.0,  1.0 / 16.0,  9.0 / 16.0,
                    15.0 / 16.0,  7.0 / 16.0, 13.0 / 16.0,  5.0 / 16.0
                };
                return bayer[index] - 0.5;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionWS = posInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);

                float4 cs = posInputs.positionCS;
                if (_PixelSnap > 1.0)
                {
                    float4 snapped = cs;
                    snapped.xyz = cs.xyz / cs.w;
                    float2 grid = float2(_PixelSnap, _PixelSnap);
                    snapped.xy = floor(grid * snapped.xy) / grid;
                    snapped.xyz *= cs.w;
                    cs = snapped;
                }
                output.positionCS = cs;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 flatNormal = normalize(cross(ddy(input.positionWS), ddx(input.positionWS)));
                if (dot(flatNormal, input.normalWS) < 0.0)
                {
                    flatNormal = -flatNormal;
                }

                float3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                Light mainLight = GetMainLight();
                half lightPower = max(mainLight.color.r, max(mainLight.color.g, mainLight.color.b));
                float3 lightDir = lightPower > 0.05h
                    ? normalize(mainLight.direction)
                    : normalize(viewDir + float3(0.28, 0.72, 0.18));
                half3 lightCol = lightPower > 0.05h
                    ? max(mainLight.color, half3(0.85h, 0.85h, 0.85h))
                    : half3(1.08h, 1.05h, 1.02h);

                float ndl = saturate(dot(flatNormal, lightDir) * 0.5 + 0.5);

                float dither = Bayer4x4(floor(input.positionCS.xy / 3.0)) * (_DitherStrength * 0.45);
                float steps = max(2.0, floor(_ShadeSteps + 0.5));
                float quantized = saturate(floor((ndl + dither) * steps + 0.25) / (steps - 1.0));

                half ambient = max((half)_AmbientStrength, 0.48h);
                half3 lit = _BaseColor.rgb * (lerp(ambient, 1.15h, quantized) * lightCol);

                float fresnel = pow(1.0 - saturate(dot(flatNormal, viewDir)), _RimPower);
                float rimStep = step(0.42, fresnel + dither * 0.55);
                half3 rimTint = max(_EmissionColor.rgb, _BaseColor.rgb * 0.7h);
                half3 rim = rimTint * (rimStep * _RimStrength * 0.70h + fresnel * _RimStrength * 0.30h);

                half3 color = lit + _EmissionColor.rgb * 0.45h + rim;
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            float3 _LightDirection;

            Varyings vertShadow(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                return output;
            }

            half4 fragShadow(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
