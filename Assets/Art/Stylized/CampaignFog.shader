// The bank of fog at the end of the campaign map: layered sheets whose clouds drift slowly against each other.
// Vertex colour: R how solid the sheet is, G how light, B a number of its own per sheet.
Shader "Mashed/CampaignFog"
{
    Properties
    {
        [NoScaleOffset] _CloudMap ("Clouds, tiling", 2D) = "grey" {}
        _DarkColor ("Folds", Color) = (0.34, 0.33, 0.45, 1)
        _LightColor ("Crests", Color) = (0.72, 0.72, 0.82, 1)
        _Scale ("Clouds per unit", Range(0.005, 0.3)) = 0.05
        _Speed ("Drift", Range(0, 1)) = 0.16
        _Softness ("Softness of the edge", Range(0.05, 1)) = 0.45
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_CloudMap); SAMPLER(sampler_CloudMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _DarkColor, _LightColor;
                float _Scale, _Speed, _Softness;
            CBUFFER_END

            struct Varyings { float4 position : SV_POSITION; float3 world : TEXCOORD0; half4 color : TEXCOORD1; };

            Varyings Vert(float4 position : POSITION, half4 color : COLOR)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position.xyz);
                o.position = TransformWorldToHClip(o.world);
                o.color = color;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = (i.world.xz + float2(0, i.world.y * 0.6)) * _Scale + i.color.b * 7.3, drift = float2(_Time.y * _Speed * 0.05, 0);
                half wide = SAMPLE_TEXTURE2D(_CloudMap, sampler_CloudMap, p + drift * (0.6 + i.color.b)).r;
                half fine = SAMPLE_TEXTURE2D(_CloudMap, sampler_CloudMap, p * 2.7 - drift * 1.7 + 0.4).r;
                half cloud = wide * 0.68 + fine * 0.32;
                half alpha = smoothstep(0, _Softness, i.color.r * (1 + _Softness) - (1 - i.color.r) * cloud * 1.3 - 0.02);
                half3 color = lerp(_DarkColor.rgb, _LightColor.rgb, saturate(i.color.g * 0.75 + (cloud - 0.5) * 1.1 + 0.1));
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
