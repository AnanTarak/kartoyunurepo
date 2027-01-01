// Smoke of the pub over the campaign map, as one sheet over the picture: thin in the middle of the picture, thicker towards
// its far end, with a halo around every candle. PubHaze does the same for the match table, but measures from the middle of
// that table, and this one is 190 long: here the middle travels with the camera. See CampaignLights.cs.
Shader "Mashed/MapHaze"
{
    Properties
    {
        _Smoke ("Smoke", Color) = (0.05, 0.045, 0.075, 1)
        _Density ("Density per unit", Range(0, 0.2)) = 0.05
        _From ("Clear up to this far from the middle of the picture", Float) = 14
        _Most ("Covers at most", Range(0, 1)) = 0.45
        _Halo ("Size of the halos", Range(0.1, 6)) = 0.7
        _Glow ("Strength of the halos", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+30" }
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
                float _Density, _From, _Most, _Halo, _Glow;
            CBUFFER_END
            #define MOST 8
            float4 _Flames[MOST], _FlameColors[MOST];
            float _FlameCount, _Middle; // Z of the ground in the middle of the picture.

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

                float away = max(0, length(float2(world.x * 0.7, world.z - _Middle)) - _From);
                float cover = (1 - exp(-away * _Density)) * _Most;

                float3 halo = 0;
                for (int i = 0; i < min((int)_FlameCount, MOST); i++)
                {
                    float3 to = _Flames[i].xyz - _WorldSpaceCameraPos;
                    float along = dot(to, way);
                    float aside = sqrt(max(dot(to, to) - along * along, 0) + _Halo * _Halo);
                    float seen = atan((distance - along) / aside) - atan(-min(along, 14) / aside);
                    halo += _FlameColors[i].rgb * (seen / (aside * aside)); // Falls off faster than smoke would: small and round.
                }
                halo *= _Glow;
                halo /= 1 + Max3(halo.r, halo.g, halo.b); // Never burns out.
                return half4(_Smoke.rgb * cover + halo, cover);
            }
            ENDHLSL
        }
    }
}
