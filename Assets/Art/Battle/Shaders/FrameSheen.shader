// A card frame on a canvas with a band of light that wanders over its metal now and then, and small glints that follow it.
Shader "PatatesJoe/UI/FrameSheen"
{
    Properties
    {
        [PerRendererData] _MainTex ("Frame", 2D) = "white" {}
        _SheenColor ("Light", Color) = (1, 0.96, 0.78, 1)
        _Strength ("Strength", Range(0, 2)) = 0.85
        _Width ("Width of the band", Range(0.02, 0.5)) = 0.11
        _Period ("Seconds between two bands", Range(1, 20)) = 5.5
        _Travel ("Seconds one band takes", Range(0.3, 10)) = 1.7
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            sampler2D _MainTex;
            float4 _ClipRect, _SheenColor;
            float _Strength, _Width, _Period, _Travel;

            struct Attributes { float4 position : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float2 canvas : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.position);
                o.canvas = v.position.xy;
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 Frag(Varyings i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                float along = i.uv.x * 0.62 + i.uv.y;                     // From the lower left to the upper right.
                float place = fmod(_Time.y, _Period) / _Travel * 2.1 - 0.25;
                float off = abs(along - place) / _Width;
                float band = saturate(1 - off) * 0.7 + saturate(1 - off * 3.4) * 0.5;
                float light = dot(c.rgb, float3(0.3, 0.59, 0.11));
                c.rgb += _SheenColor.rgb * band * _Strength * smoothstep(0.1, 0.65, light) * i.color.rgb; // The ink lines stay dark.
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.canvas, _ClipRect);
                #endif
                return fixed4(c.rgb * c.a, c.a);
            }
            ENDCG
        }
    }
}
