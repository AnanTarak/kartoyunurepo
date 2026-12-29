// Crystals of the storm: flat painted facets from violet at the root to pink at the tip, a bright edge and a slow glow from
// inside. Vertex colour: R height along the crystal, G tone of the facet. They keep their own light at night, like glass.
Shader "PatatesJoe/Atmosphere/StormCrystal"
{
    Properties
    {
        _Root ("Root", Color) = (0.2, 0.06, 0.42, 1)
        _Tip ("Tip", Color) = (0.98, 0.36, 0.8, 1)
        _Shine ("Lit facets", Color) = (1, 0.86, 1, 1)
        _Rim ("Edge", Color) = (0.85, 0.6, 1, 1)
        _Glow ("Glow from inside", Range(0, 2)) = 0.45
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Root, _Tip, _Shine, _Rim;
            float _Glow;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            struct Attributes { float4 position : POSITION; float3 normal : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; half2 paint : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.position.xyz);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.paint = v.color.rg;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normal), view = GetWorldSpaceNormalizeViewDir(i.world);
                float facing = dot(n, normalize(float3(0.5, 0.75, -0.6))) * 0.5 + 0.5 + (i.paint.y - 0.5) * 0.3;
                float3 color = lerp(_Root.rgb, _Tip.rgb, smoothstep(0.05, 0.95, i.paint.x));
                color *= lerp(0.5, 1, smoothstep(0.42, 0.48, facing));
                color = lerp(color, _Shine.rgb, smoothstep(0.8, 0.85, facing) * 0.55);
                // Bands that slide through it as if one saw the back facets.
                float inner = sin(dot(reflect(-view, n), float3(5, 9, 7)) + i.paint.y * 9);
                color += _Tip.rgb * smoothstep(0.55, 0.75, inner) * 0.16;
                float pulse = 0.75 + 0.25 * sin(_Time.y * 2.1 + i.world.x * 1.3);
                color += lerp(_Root.rgb, _Tip.rgb, 0.6) * (_Glow * pulse * i.paint.x);
                color += _Rim.rgb * smoothstep(0.62, 0.85, 1 - saturate(dot(n, view))) * 0.5;
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            float4 Vert(float4 position : POSITION, float3 normal : NORMAL) : SV_POSITION
            {
                float3 world = TransformObjectToWorld(position.xyz);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 direction = normalize(_LightPosition - world);
                #else
                float3 direction = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world, TransformObjectToWorldNormal(normal), direction)));
            }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float4 position : POSITION) : SV_POSITION { return TransformObjectToHClip(position.xyz); }
            half Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Varyings { float4 position : SV_POSITION; float3 normal : TEXCOORD0; };
            Varyings Vert(float4 position : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position.xyz);
                o.normal = TransformObjectToWorldNormal(normal);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normal), 0); }
            ENDHLSL
        }
    }
}
