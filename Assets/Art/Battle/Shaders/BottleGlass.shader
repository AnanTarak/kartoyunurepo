// Drawn bottle glass: a dark rim, one hard highlight, one soft one, and the empty inside brighter where light comes through.
Shader "PatatesJoe/Battle/BottleGlass"
{
    Properties
    {
        _Color ("Glass", Color) = (0.25, 0.48, 0.23, 1)
        _Deep ("Where it is thick", Color) = (0.05, 0.16, 0.09, 1)
        _Through ("Light through it", Color) = (0.62, 0.84, 0.36, 1)
        _Shine ("Highlight", Color) = (1, 1, 0.94, 1)
        _Alpha ("Cover", Range(0, 1)) = 0.86
        _LightFrom ("Light comes from", Vector) = (-0.45, 0.8, -0.4, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-10" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _Deep, _Through, _Shine;
                float4 _LightFrom;
                half _Alpha;
            CBUFFER_END

            struct Attributes { float4 position : POSITION; float3 normal : NORMAL; };
            struct Varyings { float4 position : SV_POSITION; float3 normal : TEXCOORD0; float3 world : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.position.xyz);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normal), view = normalize(_WorldSpaceCameraPos - i.world), light = normalize(_LightFrom.xyz);
                half facing = saturate(dot(n, view));
                half3 color = lerp(_Deep.rgb, _Color.rgb, smoothstep(0.12, 0.62, facing));
                // Light that entered on the bright side collects on the other one.
                half through = smoothstep(0.15, 0.85, saturate(dot(n, -light) * 0.7 + 0.45)) * smoothstep(0.1, 0.45, facing);
                color = lerp(color, _Through.rgb, through * 0.55);
                half shine = dot(n, normalize(light + view));
                color = lerp(color, _Shine.rgb, smoothstep(0.982, 0.99, shine) * 0.55 + smoothstep(0.88, 0.95, shine) * 0.12);
                half rim = smoothstep(0.42, 0.3, facing) * smoothstep(0.16, 0.24, facing);
                color += _Through.rgb * rim * 0.22 * saturate(n.y + 0.4);
                color = min(color, 0.85); // Below what blooms: the body stays green under any lamp.
                half alpha = lerp(1, _Alpha, smoothstep(0.2, 0.7, facing));
                return half4(color * alpha, alpha);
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 Vert(float4 position : POSITION, float3 normal : NORMAL) : SV_POSITION
            {
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(position.xyz), TransformObjectToWorldNormal(normal), _LightDirection)));
            }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
