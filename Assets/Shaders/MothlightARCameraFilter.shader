Shader "Mothlight/ARCameraFilter"
{
    Properties
    {
        _TargetWidth ("Target Pixel Width", Range(120, 480)) = 240.0
        _ColorSteps ("Color Steps", Range(6, 32)) = 12.0
        _PosterizeAmount ("Posterize Amount", Range(0, 1)) = 0.85
        _DitherStrength ("Dither Strength", Range(0, 0.15)) = 0.085
        _DayTwilight ("Day Twilight", Range(0, 1)) = 0.42
        _NightTwilight ("Night Twilight", Range(0, 1)) = 0.62
        _NightFactor ("Night Factor", Range(0, 1)) = 0.5
        _ShadowTint ("Shadow Tint", Color) = (0.48, 0.54, 0.94, 1)
        _ShadowLift ("Shadow Lift", Color) = (0.03, 0.035, 0.09, 1)
        _HighlightTint ("Highlight Tint", Color) = (1.0, 0.82, 0.46, 1)
        _HighlightWarmth ("Highlight Warmth", Range(0, 0.5)) = 0.16
        _Saturation ("Saturation", Range(0.5, 1.3)) = 0.90
        _ScanlineStrength ("Scanline Strength", Range(0, 0.25)) = 0.05
        _LanternGlow ("Lantern Glow", Range(0, 1)) = 0.0
        _VignetteColor ("Vignette Color", Color) = (0.045, 0.04, 0.12, 1)
        _VignetteStrength ("Vignette Strength", Range(0, 1)) = 0.46
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZTest Always
        ZWrite Off
        Cull Off

        Pass
        {
            Name "MothlightARCameraFilter"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _TargetWidth;
                half _ColorSteps;
                half _PosterizeAmount;
                half _DitherStrength;
                half _DayTwilight;
                half _NightTwilight;
                half _NightFactor;
                half4 _ShadowTint;
                half4 _ShadowLift;
                half4 _HighlightTint;
                half _HighlightWarmth;
                half _Saturation;
                half _ScanlineStrength;
                half _LanternGlow;
                half4 _VignetteColor;
                half _VignetteStrength;
            CBUFFER_END

            half Bayer4x4(int2 p)
            {
                static const half kBayer[16] =
                {
                     0.0h / 16.0h,  8.0h / 16.0h,  2.0h / 16.0h, 10.0h / 16.0h,
                    12.0h / 16.0h,  4.0h / 16.0h, 14.0h / 16.0h,  6.0h / 16.0h,
                     3.0h / 16.0h, 11.0h / 16.0h,  1.0h / 16.0h,  9.0h / 16.0h,
                    15.0h / 16.0h,  7.0h / 16.0h, 13.0h / 16.0h,  5.0h / 16.0h
                };
                int idx = (p.y & 3) * 4 + (p.x & 3);
                return kBayer[idx];
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                half3 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;

                int2 px = int2(input.positionCS.xy);
                half bayer = Bayer4x4(px);
                half3 dithered = saturate(col + (bayer - 0.5h) * _DitherStrength);
                half3 quantized = floor(dithered * _ColorSteps + 0.5h) / _ColorSteps;
                col = lerp(col, quantized, _PosterizeAmount);

                half luma = dot(col, half3(0.2126h, 0.7152h, 0.0722h));
                col = lerp((half3)luma, col, _Saturation);

                half twilight = lerp(_DayTwilight, _NightTwilight, saturate(_NightFactor));
                half3 shadowGraded = col * lerp(half3(1.0h, 1.0h, 1.0h), _ShadowTint.rgb, twilight) + _ShadowLift.rgb * twilight;
                half shadowMask = 1.0h - smoothstep(0.18h, 0.75h, luma);
                col = lerp(col, shadowGraded, shadowMask * twilight + 0.25h * twilight);

                half hiMask = smoothstep(0.55h, 0.95h, luma);
                col = lerp(col, col * _HighlightTint.rgb, hiMask * _HighlightWarmth);

                half scanline = 1.0h - ((half)(px.y & 1) * _ScanlineStrength);
                col *= scanline;

                half2 centered = (half2)(uv - 0.5) * half2(1.0h, 1.15h);
                half falloff = 1.0h - smoothstep(0.0h, 0.92h, length(centered));
                half lanternBeam = falloff * falloff * _LanternGlow;
                col = col * (1.0h + half3(0.16h, 0.12h, 0.05h) * lanternBeam) + half3(0.04h, 0.028h, 0.014h) * lanternBeam;

                half vig = smoothstep(0.45h, 1.18h, length(centered)) * _VignetteStrength;
                col = lerp(col, _VignetteColor.rgb, saturate(vig));

                return half4(saturate(col), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "MothlightARCameraFilterUpscale"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragCopy

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 FragCopy(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, input.texcoord);
            }
            ENDHLSL
        }
    }
}
