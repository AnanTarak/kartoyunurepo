// Dark painted clouds. The mesh holds one quad per cloud: its middle in TEXCOORD1, its size and seed in the colour. The
// picture holds the slope of the cloud in red and green, its depth in blue and its shape in alpha, so lightning can light it
// from inside. ArenaStorm.cs sets cover, gap and flash.
Shader "PatatesJoe/Atmosphere/StormCloud"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Four clouds: slope, depth, shape", 2D) = "gray" {}
        _Dark ("Underside", Color) = (0.085, 0.07, 0.08, 1)
        _Mid ("Body", Color) = (0.2, 0.175, 0.195, 1)
        _Edge ("Upper edge", Color) = (0.4, 0.35, 0.39, 1)
        [HDR] _Flash ("Lightning", Color) = (1.5, 1.25, 2.1, 1)
        _Moonlight ("Edge by moonlight", Color) = (0.5, 0.66, 1, 1)
        _Reach ("Reach of the lightning", Range(0.5, 12)) = 4
        _Drift ("Drift", Range(0, 2)) = 0.55
        _Opacity ("Opacity", Range(0, 1)) = 0.94
        _Cover ("Closed", Range(0, 1)) = 1
        _Part ("Open in the middle", Range(0, 1)) = 0
        _Moonlit ("Moonlit", Range(0, 1)) = 0
        _FlashAt ("Lightning: place, strength", Vector) = (0, 8, 4, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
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
                float4 _Dark, _Mid, _Edge, _Flash, _Moonlight, _FlashAt;
                float _Reach, _Drift, _Opacity, _Cover, _Part, _Moonlit;
            CBUFFER_END

            struct Attributes { float2 corner : TEXCOORD0; float3 middle : TEXCOORD1; half4 color : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 look : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float seed = v.color.b, t = _Time.y * _Drift;
                float3 middle = TransformObjectToWorld(v.middle);
                middle += float3(sin(t * 0.7 + seed * 40) * 0.6, sin(t + seed * 70) * 0.13, 0);
                middle.x += (middle.x < 0 ? -1 : 1) * _Part * 3.1 * saturate(1 - abs(middle.x) / 9);
                // Each comes in its own time, from further outside.
                float here = smoothstep(0, 1, saturate(_Cover * 1.7 - seed * 0.7));
                middle.x *= lerp(1.5, 1, here);
                float2 size = v.color.rg * 10 * lerp(0.5, 1, here);
                size.x *= (frac(seed * 13) < 0.5 ? -1 : 1);
                float2 corner = (v.corner - 0.5) * size;
                o.world = middle + UNITY_MATRIX_I_V._m00_m10_m20 * corner.x + UNITY_MATRIX_I_V._m01_m11_m21 * corner.y;
                o.position = TransformWorldToHClip(o.world);
                float cell = floor(frac(seed * 7.7) * 4);
                o.uv = (v.corner * 0.98 + 0.01 + float2(fmod(cell, 2), floor(cell / 2))) * 0.5;
                o.look = float3(here, sign(size.x), seed);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 cloud = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float2 slope = (cloud.rg * 2 - 1) * float2(i.look.y, 1);
                float up = slope.y + slope.x * 0.25;
                float3 color = lerp(_Dark.rgb, _Mid.rgb, smoothstep(-0.45, 0.25, up));
                color = lerp(color, lerp(_Edge.rgb, _Moonlight.rgb, _Moonlit), smoothstep(0.45, 0.85, up) * (0.55 + 0.45 * _Moonlit));

                float3 to = _FlashAt.xyz - i.world;
                float near = exp(-dot(to, to) / (_Reach * _Reach)) * _FlashAt.w;
                float lit = 0.35 + 0.65 * smoothstep(-0.2, 0.5, dot(slope, normalize(to.xy + 1e-3)));
                color += _Flash.rgb * (near * lit * (0.45 + 0.55 * cloud.b));

                float alpha = cloud.a * i.look.x * _Opacity;
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
