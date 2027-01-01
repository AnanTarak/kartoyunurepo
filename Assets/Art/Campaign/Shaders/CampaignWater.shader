// The river on the campaign map: ValleyWater by candle light. That one is as bright as by day wherever no sun throws a
// shadow; here the lamp over the map takes the place of the sun, see MashedKeyLight.hlsl, and the candles add to it.
Shader "Mashed/CampaignWater"
{
    Properties
    {
        _DeepColor ("Deep", Color) = (0.24, 0.47, 0.53, 1)
        _ShallowColor ("Shallow", Color) = (0.45, 0.68, 0.66, 1)
        _GlintColor ("Glint", Color) = (1, 0.88, 0.62, 1)
        _FoamColor ("Foam", Color) = (0.95, 0.96, 0.9, 1)
        _FlowSpeed ("Flow speed", Range(0, 2)) = 0.28
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _DeepColor, _ShallowColor, _GlintColor, _FoamColor;
            float _FlowSpeed;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../Stylized/MashedKeyLight.hlsl"

            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float3 world : TEXCOORD0; float2 uv : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.position.xyz);
                o.position = TransformWorldToHClip(o.world);
                o.uv = v.uv;
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            /// What falls on the water. 1 is a white sun; without the lamp it is the sun of ValleyWater.
            half3 Light3(Varyings i)
            {
                if (!HasKeyLight()) return lerp(0.62, 1, GetMainLight(TransformWorldToShadowCoord(i.world)).shadowAttenuation);
                Light key = DarkKeyLight(i.world);
                half3 lamps = 0;
                #if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.world;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.position);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp = GetAdditionalLight(lightIndex, i.world, half4(1, 1, 1, 1));
                    if (IsKeyLight(lightIndex)) key = lamp;
                    else lamps += lamp.color * (lamp.distanceAttenuation * saturate(lamp.direction.y * 0.6 + 0.4));
                LIGHT_LOOP_END
                lamps /= 1 + Max3(lamps.r, lamps.g, lamps.b) * 0.7;
                #endif
                return lerp(_MashedKeyShade.rgb * 0.7, KeyColor(key), smoothstep(0.15, 0.85, key.shadowAttenuation)) + lamps;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float flow = _Time.y * _FlowSpeed;
                float2 p = float2(i.uv.x * 5, i.uv.y * 3 + flow);
                float ripple = Noise(p + Noise(p * 0.7 + 4) * 1.4) * 0.65 + Noise(float2(p.x * 2.3, p.y * 1.9 + flow * 0.6)) * 0.35;
                // The meadow hides everything outside of 0.17 .. 0.83.
                float bank = abs(i.uv.x - 0.5) * 3;
                half3 color = lerp(_DeepColor.rgb, _ShallowColor.rgb, smoothstep(0.42, 0.46, ripple) * 0.6 + smoothstep(0.55, 0.95, bank) * 0.4);
                color = lerp(color, _GlintColor.rgb, smoothstep(0.66, 0.69, ripple) * 0.75);
                color = lerp(color, _FoamColor.rgb, smoothstep(0.8, 0.84, bank + (ripple - 0.5) * 0.35) * 0.7);
                return half4(color * Light3(i), 1);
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
            float4 Vert(float4 position : POSITION) : SV_POSITION { return TransformObjectToHClip(position.xyz); }
            half4 Frag() : SV_Target { return half4(0, 1, 0, 0); }
            ENDHLSL
        }
    }
}
