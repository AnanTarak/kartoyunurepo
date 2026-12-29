// Smoke in the pub, over the whole picture: reads the depth and covers what is far behind the table. Around the flames it
// glows. The table itself stays clear. See PubHaze.cs.
Shader "PatatesJoe/Atmosphere/PubHaze"
{
    Properties
    {
        _Smoke ("Smoke", Color) = (0.085, 0.1, 0.17, 1)
        _Density ("Density per unit", Range(0, 0.1)) = 0.018
        _From ("Clear up to this far from the middle of the table", Float) = 17
        _Most ("Covers at most", Range(0, 1)) = 0.6
        _Low ("Thicker near the floor", Range(0, 2)) = 0.6
        _Floor ("Height of the floor", Float) = -10
        _Halo ("Size of the halos", Range(0.1, 6)) = 1.6
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-20" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Smoke;
                float _Density, _From, _Most, _Low, _Floor, _Halo;
            CBUFFER_END
            #define MOST 8
            float4 _Flames[MOST], _FlameColors[MOST];
            float _FlameCount;

            float4 Vert(float4 position : POSITION) : SV_POSITION
            {
                return float4(position.xy * 2, UNITY_NEAR_CLIP_VALUE, 1); // A quad of size 1 becomes the picture.
            }

            half4 Frag(float4 position : SV_POSITION) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(position);
                float3 world = ComputeWorldSpacePosition(uv, SampleSceneDepth(uv), UNITY_MATRIX_I_VP);
                float3 way = world - _WorldSpaceCameraPos;
                float distance = min(length(way), 120);
                way = normalize(way);

                float away = max(0, length(world.xz) - _From);
                float low = 1 + _Low * saturate(1 - (world.y - _Floor) / 12);
                float cover = (1 - exp(-away * _Density * low)) * _Most;

                // Light thrown back by the smoke between eye and wall: the closed form for a point light without shadow.
                float3 halo = 0;
                for (int i = 0; i < min((int)_FlameCount, MOST); i++)
                {
                    float3 to = _Flames[i].xyz - _WorldSpaceCameraPos;
                    float along = dot(to, way);
                    float aside = sqrt(max(dot(to, to) - along * along, 0) + _Halo * _Halo);
                    float near = max(along - 14, 0); // Not over the table in front of it.
                    float seen = distance > near ? atan((distance - along) / aside) - atan((near - along) / aside) : 0;
                    halo += _FlameColors[i].rgb * (seen / aside);
                }
                halo *= 0.16;
                // Soft steps, as if brushed on.
                float strength = Max3(halo.r, halo.g, halo.b);
                halo *= lerp(1, (floor(strength * 9) + smoothstep(0.2, 0.8, frac(strength * 9))) / max(strength * 9, 1e-3), 0.45);
                return half4(_Smoke.rgb * cover + halo, cover);
            }
            ENDHLSL
        }
    }
}
