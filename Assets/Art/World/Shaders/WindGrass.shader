// Grass blades that bend in the wind. Vertex colour R = height along the blade, G = phase, B = brightness.
Shader "PatatesJoe/WindGrass"
{
    Properties
    {
        _RootColor ("Root", Color) = (0.2, 0.36, 0.11, 1)
        _TipColor ("Tip", Color) = (0.62, 0.8, 0.3, 1)
        _ShadeColor ("Shade", Color) = (0.62, 0.68, 0.6, 1)
        _WindDirection ("Wind direction (XZ)", Vector) = (1, 0, 0.35, 0)
        _WindStrength ("Wind strength", Range(0, 0.4)) = 0.1
        _WindSpeed ("Wind speed", Range(0, 6)) = 1.7
        _GustScale ("Gust size", Range(0.05, 2)) = 0.45
        _Sheen ("Light on the tips in a gust", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _RootColor, _TipColor, _ShadeColor;
            float4 _WindDirection;
            float _WindStrength, _WindSpeed, _GustScale, _Sheen;
        CBUFFER_END

        /// A slow gust that rolls over the field, 0..1.
        float Gust(float3 world)
        {
            return sin(dot(world.xz, normalize(_WindDirection.xz + 1e-4)) * _GustScale * 3 - _Time.y * _WindSpeed) * 0.5 + 0.5;
        }

        float3 Sway(float3 world, float height, float phase)
        {
            float2 wind = normalize(_WindDirection.xz + 1e-4);
            float t = _Time.y * _WindSpeed;
            float gust = Gust(world);
            // Every tuft adds its own quick flutter.
            float flutter = sin(t * 2.7 + phase * 6.283 + world.x * 1.7) * 0.35;
            float bend = (gust * 1.3 + flutter) * _WindStrength * height * height;
            world.xz += wind * bend;
            world.y -= bend * bend * 0.9;
            return world;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../Stylized/MashedNight.hlsl"

            struct Attributes { float4 position : POSITION; half4 color : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float3 world : TEXCOORD0; half4 color : TEXCOORD1; half gust : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.position.xyz);
                o.gust = Gust(world);
                o.world = Sway(world, v.color.r, v.color.g);
                o.position = TransformWorldToHClip(o.world);
                o.color = v.color;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 color = lerp(_RootColor.rgb, _TipColor.rgb, i.color.r) * (0.82 + 0.3 * i.color.b);
                Light light = GetMainLight(TransformWorldToShadowCoord(i.world));
                half lit = smoothstep(0.25, 0.75, light.shadowAttenuation);
                color *= lerp(_ShadeColor.rgb, 1, lit);
                color += color * half3(1, 0.95, 0.6) * (_Sheen * smoothstep(0.55, 1, i.gust) * i.color.r * i.color.r * lit);
                return half4(ApplyArenaNight(color, half3(0, 1, 0)), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float4 position : POSITION, half4 color : COLOR) : SV_POSITION
            {
                return TransformWorldToHClip(Sway(TransformObjectToWorld(position.xyz), color.r, color.g));
            }
            half Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float4 position : POSITION, half4 color : COLOR) : SV_POSITION
            {
                return TransformWorldToHClip(Sway(TransformObjectToWorld(position.xyz), color.r, color.g));
            }
            half4 Frag() : SV_Target { return half4(0, 1, 0, 0); } // As if it were flat ground: no dark speckles from SSAO.
            ENDHLSL
        }
    }
}
