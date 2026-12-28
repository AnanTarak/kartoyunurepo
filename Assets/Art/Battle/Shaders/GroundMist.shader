// A flat sheet of mist over the arena: two layers of clouds that drift past each other. It creeps in from the edges, clings
// to whatever stands in it and, with a wall, closes the ground around the grass.
Shader "PatatesJoe/Battle/GroundMist"
{
    Properties
    {
        _MainTex ("Clouds (R coarse, G fine)", 2D) = "gray" {}
        _Tint ("Mist", Color) = (0.55, 0.68, 0.95, 1)
        _Density ("Density", Range(0, 1)) = 0.6
        _Tiling ("Clouds per unit", Range(0.01, 0.5)) = 0.07
        _Drift ("Drift (XZ, ZW of the second layer)", Vector) = (0.012, 0.006, -0.017, 0.009)
        _Half ("Half size of the arena (XZ)", Vector) = (7.2, 8.25, 0, 0)
        _Soft ("Fade where something stands in it", Range(0.02, 2)) = 0.7
        _Wall ("Closes the ground beyond the arena", Range(0, 1)) = 0
        _WallColor ("Colour there", Color) = (0.08, 0.13, 0.28, 1)
        _Closed ("How far the wall stands", Range(0, 1)) = 1
        _Cover ("Cover", Range(0, 1)) = 1
        _Light ("Moonlight", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+30" }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST, _Tint, _Drift, _Half, _WallColor;
                float _Density, _Tiling, _Soft, _Wall, _Closed, _Cover, _Light;
            CBUFFER_END

            struct Varyings { float4 position : SV_POSITION; float3 world : TEXCOORD0; float2 local : TEXCOORD1; };

            Varyings Vert(float4 position : POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position.xyz);
                o.local = o.world.xz - TransformObjectToWorld(float3(0, 0, 0)).xz;
                o.position = TransformWorldToHClip(o.world);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 place = i.world.xz * _Tiling;
                float coarse = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, place + _Drift.xy * _Time.y).r;
                float fine = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, place * 1.9 + _Drift.zw * _Time.y).g;
                float cloud = smoothstep(0.32, 0.72, coarse * 0.62 + fine * 0.38);

                float2 p = abs(i.local) / _Half.xy;
                float r = pow(pow(p.x, 5) + pow(p.y, 5), 0.2);              // 1 on the edge of the arena, a rounded rectangle.
                float front = lerp(1.25, -0.5, saturate(_Cover * 1.25));     // Creeps in from there.
                float come = smoothstep(front, front + 0.45, r + (cloud - 0.5) * 0.3) * saturate(_Cover * 4);
                float mist = cloud * _Density * come * saturate(_Cover * 1.6) * smoothstep(1.18, 0.92, r * (1 - _Wall * _Closed));

                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.position)), _ZBufferParams);
                mist *= saturate((scene - i.position.w) / _Soft);
                mist *= smoothstep(0.02, 0.2, abs(normalize(i.world - _WorldSpaceCameraPos).y));   // No hard line where the sheet is seen edge-on.

                float wall = _Wall * _Closed * smoothstep(1.0, 1.12, r + (cloud - 0.5) * 0.1);
                float3 color = lerp(_Tint.rgb * lerp(0.75, 1.1, fine), _WallColor.rgb + _Tint.rgb * cloud * 0.18, wall) * _Light;
                float alpha = max(mist, wall);
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
