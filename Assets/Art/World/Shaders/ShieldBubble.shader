// See-through bubble: bright rim, thin drawn outline, two painted highlights and a faint sheen that drifts around.
Shader "PatatesJoe/ShieldBubble"
{
    Properties
    {
        _Color ("Rim", Color) = (0.25, 0.62, 0.98, 1)
        _Light ("Highlights", Color) = (0.93, 0.98, 1, 1)
        _Line ("Outline", Color) = (0.05, 0.2, 0.45, 1)
        _Fill ("Opacity of the middle", Range(0, 0.5)) = 0.05
        _Drift ("Sheen speed", Range(0, 2)) = 0.35
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+30" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _Light, _Line;
                half _Fill, _Drift;
            CBUFFER_END

            struct Attributes { float4 position : POSITION; float3 normal : NORMAL; };
            struct Varyings { float4 position : SV_POSITION; float3 normal : TEXCOORD0; float3 view : TEXCOORD1; float3 local : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.position.xyz);
                o.position = TransformWorldToHClip(world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.view = GetWorldSpaceViewDir(world);
                o.local = normalize(v.position.xyz);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 normal = normalize(i.normal), view = normalize(i.view);
                // The bubble as a disc facing the camera: 0 in the middle, 1 at the edge.
                float3 right = normalize(cross(view, float3(0, 1, 0))), up = cross(right, view);
                float2 disc = float2(dot(normal, right), dot(normal, up));
                float r = length(disc), angle = atan2(disc.y, disc.x);

                half rim = pow(saturate(r), 7);
                half edge = smoothstep(0.95, 0.985, r);
                // Painted highlights: long one upper left, short one lower right.
                half band = smoothstep(0.7, 0.75, r) * smoothstep(0.86, 0.81, r);
                half shine = band * (smoothstep(0.55, 0.4, abs(angle - 2.3)) + 0.7 * smoothstep(0.32, 0.2, abs(angle + 0.75)));
                half sheen = 0.5 + 0.5 * sin(atan2(i.local.z, i.local.x) * 3 + i.local.y * 4 + _Time.y * _Drift * 6);

                half alpha = saturate(_Fill * (0.6 + 0.8 * sheen) + rim * (0.55 + 0.2 * sheen));
                half3 color = lerp(_Color.rgb, _Light.rgb, saturate(1 - r) * 0.5);
                color = lerp(color, _Line.rgb, edge * 0.8);
                alpha = max(alpha, edge * 0.8);
                color = lerp(color, _Light.rgb, shine);
                alpha = max(alpha, shine * 0.85);
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
