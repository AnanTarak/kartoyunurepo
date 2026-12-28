// Inside of the dome that closes around the arena while the camera is in it. Its edges, seen from outside, dissolve into the pub.
Shader "PatatesJoe/Battle/NightDome"
{
    Properties
    {
        _MainTex ("Painting", 2D) = "black" {}
        _Cover ("Cover", Range(0, 1)) = 1
        _Light ("Moonlight", Range(0, 1)) = 1
        _Edge ("Soft edge", Range(0.01, 1)) = 0.4
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Front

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
                half _Cover, _Light, _Edge;
            CBUFFER_END

            struct Attributes { float4 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 normal : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.position.xyz);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(i.uv.x, clamp(i.uv.y, 0.002, 0.998)));
                float3 view = normalize(i.world - _WorldSpaceCameraPos);
                half facing = smoothstep(0, _Edge, dot(view, normalize(i.normal)));   // 0 where the wall is seen edge-on.
                half alpha = c.a * facing * _Cover;
                return half4(c.rgb * _Light * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
