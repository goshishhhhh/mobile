Shader "Mothlight/PixelMap"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _PixelCount ("Pixels Per Tile", Range(32, 256)) = 96
        _ColorSteps ("Color Steps", Range(4, 24)) = 12
        _Dither ("Dither", Range(0, 0.25)) = 0.06

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15

        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;
            float _PixelCount;
            float _ColorSteps;
            float _Dither;

            float Bayer4x4(float2 pos)
            {
                int2 p = int2(fmod(pos, 4.0));
                int idx = p.x + p.y * 4;
                if (idx == 0) return -0.5;
                if (idx == 1) return 0.0;
                if (idx == 2) return -0.375;
                if (idx == 3) return 0.125;
                if (idx == 4) return 0.25;
                if (idx == 5) return -0.25;
                if (idx == 6) return 0.375;
                if (idx == 7) return -0.125;
                if (idx == 8) return -0.3125;
                if (idx == 9) return 0.1875;
                if (idx == 10) return -0.4375;
                if (idx == 11) return 0.0625;
                if (idx == 12) return 0.4375;
                if (idx == 13) return -0.0625;
                if (idx == 14) return 0.3125;
                return -0.1875;
            }

            v2f vert(appdata_t v)
            {
                v2f OUT;
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float px = max(16.0, _PixelCount);
                float2 snappedUv = (floor(IN.texcoord * px) + 0.5) / px;
                half4 tex = tex2D(_MainTex, snappedUv) + _TextureSampleAdd;

                float dither = Bayer4x4(floor(IN.texcoord * px)) * _Dither;
                float steps = max(2.0, _ColorSteps);
                tex.rgb = saturate(floor((tex.rgb + dither) * steps + 0.5) / steps);

                half4 color = tex * IN.color;

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif

                return color;
            }
            ENDCG
        }
    }
}
