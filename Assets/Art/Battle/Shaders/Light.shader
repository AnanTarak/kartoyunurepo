// Moon, beams, glints and ground rings: a drawing times a colour. The solid core of the drawing covers what is behind it,
// everything softer only adds light.
Shader "PatatesJoe/Battle/Light"
{
    Properties
    {
        _MainTex ("Drawing", 2D) = "white" {}
        _Color ("Colour, set by code", Color) = (1, 1, 1, 1)
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Boost ("Brightness", Range(0, 4)) = 1
        _Glow ("Soft parts add light", Range(0, 1)) = 1
        _Core ("Alpha from which it is solid", Range(0, 1.01)) = 1.01
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth test", Float) = 4
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        ZTest [_ZTest]
        Cull Off

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color, _Tint;
                half _Boost, _Glow, _Core;
            CBUFFER_END

            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.position = TransformObjectToHClip(v.position.xyz);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half solid = lerp(c.a, smoothstep(_Core - 0.06, _Core, c.a), _Glow) * i.color.a * _Tint.a;
                half alpha = c.a * i.color.a * _Tint.a;
                return half4(c.rgb * i.color.rgb * _Tint.rgb * _Boost * alpha, solid);
            }
            ENDHLSL
        }
    }
}
