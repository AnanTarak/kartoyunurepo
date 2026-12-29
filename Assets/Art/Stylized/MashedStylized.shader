// Painterly light for potatoes, the arena and the campaign map: three soft bands with a brushed edge, warm light and cool
// shadows, a warm glow where light turns into shadow, a rim of light, worn edges and dark crevices.
// Colours carry the names of Unity Toon Shader (Toon/Toon), so a material keeps its look when it changes sides and back.
// Everything it draws follows the arena's night (MashedNight.hlsl): never put it on a material of the pub.
Shader "Mashed/Stylized"
{
    Properties
    {
        [Header(Colours shared with Unity Toon Shader)]
        [MainTexture] _MainTex ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Lit", Color) = (1, 1, 1, 1)
        _1st_ShadeColor ("Shade", Color) = (0.74, 0.64, 0.62, 1)
        _2nd_ShadeColor ("Deep shade", Color) = (0.52, 0.42, 0.44, 1)
        _BaseColor_Step ("Where shade begins", Range(0, 1)) = 0.68
        _ShadeColor_Step ("Where deep shade begins", Range(0, 1)) = 0.3
        [Toggle(_)] _Is_LightColor_Base ("Takes light (off = flat ink)", Float) = 1
        [Toggle(_NORMALMAP)] _Is_NormalMapToBase ("Use normal map", Float) = 0
        _NormalMap ("Normal map", 2D) = "bump" {}
        _BumpScale ("Normal map strength", Range(0, 1)) = 1
        _Emissive_Tex ("Glow texture", 2D) = "white" {}
        [HDR] _Emissive_Color ("Glow", Color) = (0, 0, 0, 1)

        [Header(Light)]
        _BandSoftness ("Softness of the bands", Range(0.005, 0.4)) = 0.09
        _LightTint ("Light", Color) = (1.0, 0.985, 0.95, 1)
        _ShadowTint ("Shadow", Color) = (0.86, 0.93, 1.0, 1)
        _Turning ("Warm edge of the light", Range(0, 1)) = 0.35
        _Bounce ("Light from below", Range(0, 1)) = 0.2
        _RimColor ("Rim", Color) = (1, 0.94, 0.8, 1)
        _Rim ("Rim strength", Range(0, 1)) = 0.4
        _Gloss ("Highlight strength", Range(0, 1)) = 0.12
        _GlossSize ("Highlight size", Range(0, 1)) = 0.45

        [Header(Surface)]
        [NoScaleOffset] _BrushMap ("Brush strokes (RG slope, B height)", 2D) = "grey" {}
        _BrushScale ("Strokes per unit", Range(0.05, 4)) = 1
        _BrushNormal ("Strokes in the light", Range(0, 1)) = 0.3
        _BrushTone ("Strokes in the colour", Range(0, 1)) = 0.2
        _Edge ("Light on edges", Range(0, 1)) = 0.35
        _Crevice ("Dark in crevices", Range(0, 1)) = 0.5
        [Toggle(_)] _VertexPaint ("Vertex colours are paint, not edges", Float) = 0

        [Header(Ink line)]
        _Outline_Width ("Width, thousandths of a unit", Float) = 0
        _Outline_Color ("Colour", Color) = (0.09, 0.07, 0.06, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _BaseColor, _1st_ShadeColor, _2nd_ShadeColor, _Emissive_Color, _LightTint, _ShadowTint, _RimColor, _Outline_Color;
            half _BaseColor_Step, _ShadeColor_Step, _Is_LightColor_Base, _Is_NormalMapToBase, _BumpScale;
            half _BandSoftness, _Turning, _Bounce, _Rim, _Gloss, _GlossSize;
            half _BrushNormal, _BrushTone, _Edge, _Crevice, _VertexPaint;
            float _BrushScale, _Outline_Width;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _NORMALMAP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_LAYERS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "MashedNight.hlsl"
            #include "MashedKeyLight.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_Emissive_Tex);
            TEXTURE2D(_NormalMap);
            TEXTURE2D(_BrushMap); SAMPLER(sampler_BrushMap);

            struct Attributes { float4 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float3 local : TEXCOORD3;
                half3 localNormal : TEXCOORD4;
                half4 color : TEXCOORD5;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.position.xyz);
                o.position = TransformWorldToHClip(o.world);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.normal = TransformObjectToWorldNormal(v.normal);
                // Strokes stick to the figure when it jumps. Static batches are in world units already.
                o.local = v.position.xyz;
                o.localNormal = v.normal;
                o.color = v.color;
                return o;
            }

            /// Strokes from three sides. xyz: slope in object space, w: height -1..1.
            half4 Brush(float3 p, half3 normal)
            {
                half3 weight = pow(abs(normal), 4);
                weight /= weight.x + weight.y + weight.z;
                p *= _BrushScale;
                half3 x = SAMPLE_TEXTURE2D(_BrushMap, sampler_BrushMap, p.zy).rgb * 2 - 1;
                half3 y = SAMPLE_TEXTURE2D(_BrushMap, sampler_BrushMap, p.xz + 0.37).rgb * 2 - 1;
                half3 z = SAMPLE_TEXTURE2D(_BrushMap, sampler_BrushMap, p.xy + 0.71).rgb * 2 - 1;
                return half4(half3(0, x.y, x.x) * weight.x + half3(y.x, 0, y.y) * weight.y + half3(z.x, z.y, 0) * weight.z,
                    x.z * weight.x + y.z * weight.y + z.z * weight.z);
            }

            #if defined(_NORMALMAP)
            /// Tangents from the picture itself: the imported models have none.
            float3 Bumped(float3 normal, float3 world, float2 uv)
            {
                half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_MainTex, uv), _BumpScale);
                float3 dx = ddx(world), dy = ddy(world);
                float2 ux = ddx(uv), uy = ddy(uv);
                float3 a = cross(dy, normal), b = cross(normal, dx);
                float3 tangent = a * ux.x + b * uy.x, bitangent = a * ux.y + b * uy.y;
                float size = rsqrt(max(max(dot(tangent, tangent), dot(bitangent, bitangent)), 1e-12)) * (dot(dx, a) < 0 ? -1 : 1);
                return normalize(tangent * size * bump.x + bitangent * size * bump.y + normal * bump.z);
            }
            #endif

            half Band(half edge, half soft, half x) { return smoothstep(edge - soft, edge + soft, x); }

            bool Lights(Light light)
            {
                #if defined(_LIGHT_LAYERS)
                return IsMatchingLightLayer(light.layerMask, GetMeshRenderingLayer());
                #else
                return true;
                #endif
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 texel = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb;
                float3 smoothNormal = normalize(i.normal);
                half3 glow = SAMPLE_TEXTURE2D(_Emissive_Tex, sampler_MainTex, i.uv).rgb * _Emissive_Color.rgb;
                if (_Is_LightColor_Base < 0.5) return half4(ApplyArenaNight(texel * _BaseColor.rgb, smoothNormal) + glow, 1);

                half4 brush = Brush(i.local, i.localNormal);
                texel *= lerp(1, i.color.rgb * i.color.rgb, _VertexPaint); // Stored as square roots: finer steps in the dark.
                half crevice = lerp(1 - i.color.r, 1 - i.color.a, _VertexPaint);
                half edge = (1 - i.color.g) * (1 - _VertexPaint);

                float3 normal = smoothNormal;
                #if defined(_NORMALMAP)
                normal = Bumped(normal, i.world, i.uv);
                #endif
                normal = normalize(normal + TransformObjectToWorldDir(brush.xyz, false) * _BrushNormal);
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                float2 screen = GetNormalizedScreenSpaceUV(i.position);

                half occlusion = 1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                occlusion = GetScreenSpaceAmbientOcclusion(screen, false).indirectAmbientOcclusion;
                #endif

                // Lamps and flashes. They stay bright at night, and many of them together do not burn out.
                // One of them may stand in for the sun.
                bool room = HasKeyLight();
                Light key = DarkKeyLight(i.world);
                half3 lamps = 0;
                #if defined(_ADDITIONAL_LIGHTS) || defined(_CLUSTER_LIGHT_LOOP)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.world;
                inputData.normalizedScreenSpaceUV = screen;
                uint count = GetAdditionalLightsCount();
                #if defined(_CLUSTER_LIGHT_LOOP)
                for (uint far = 0; far < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); far++)
                {
                    Light lamp = GetAdditionalLight(far, i.world, half4(1, 1, 1, 1));
                    if (Lights(lamp)) lamps += lamp.color * lamp.shadowAttenuation * smoothstep(0.45, 0.75, dot(normal, lamp.direction) * 0.5 + 0.5);
                }
                #endif
                LIGHT_LOOP_BEGIN(count)
                    Light lamp = GetAdditionalLight(lightIndex, i.world, half4(1, 1, 1, 1));
                    if (IsKeyLight(lightIndex)) key = lamp;
                    else if (Lights(lamp))
                        lamps += lamp.color * (lamp.distanceAttenuation * lamp.shadowAttenuation) * smoothstep(0.45, 0.75, dot(normal, lamp.direction) * 0.5 + 0.5);
                LIGHT_LOOP_END
                lamps /= 1 + Max3(lamps.r, lamps.g, lamps.b) * 0.7;
                #endif

                // Sun: lit, shade, deep shade.
                Light sun = key;
                if (!room) sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half reach = Lights(sun) ? 1 : 0;
                // Half of its colour is enough: grey steel shall not turn yellow.
                half3 sunColor = lerp(1, sun.color / max(1, Max3(sun.color.r, sun.color.g, sun.color.b)), 0.55) * _LightTint.rgb * 1.05;
                // By moonlight the arena is lit as if there were a sun: its night is painted over that.
                half3 shade = 1;
                if (room)
                {
                    sunColor = lerp(KeyColor(sun), sunColor, saturate(_MashedNight)) * _LightTint.rgb;
                    shade = lerp(_MashedKeyShade.rgb, 1, saturate(_MashedNight));
                }
                half facing = dot(normal, sun.direction) * 0.5 + 0.5 + brush.w * _BrushTone * 0.12;
                half shadow = smoothstep(0.15, 0.85, sun.shadowAttenuation + brush.w * 0.1);
                half light = Band(_BaseColor_Step, _BandSoftness, facing) * reach;
                half deep = 1 - Band(_ShadeColor_Step, _BandSoftness * 1.3, facing);

                half3 lit = texel * _BaseColor.rgb * sunColor * lerp(0.94, 1.08, smoothstep(_BaseColor_Step, 1, facing));
                half3 dark = texel * lerp(_1st_ShadeColor.rgb, _2nd_ShadeColor.rgb, deep) * _ShadowTint.rgb;
                // Sky from above, warm light thrown back by the ground.
                dark *= lerp(half3(1.12, 0.98, 0.84), half3(0.98, 1.02, 1.08), smoothNormal.y * 0.5 + 0.5);
                dark += texel * _BaseColor.rgb * half3(0.42, 0.33, 0.22) * _Bounce * saturate(-smoothNormal.y * 0.7 + 0.25);
                dark *= shade;
                half3 color = lerp(dark, lit, light * shadow);
                // Where the light turns, it glows through the skin.
                half turning = light * (1 - light) * 4 * shadow + shadow * (1 - shadow) * 1.6 * light;
                color += texel * texel * _BaseColor.rgb * half3(0.62, 0.24, 0.08) * (_Turning * turning) * shade;

                // Worn edges and crevices.
                color *= lerp(1, half3(0.5, 0.42, 0.46), saturate(crevice * _Crevice));
                color *= lerp(half3(0.52, 0.46, 0.52), 1, occlusion);
                color += (color * 0.9 + 0.05) * edge * _Edge * (0.55 + 0.45 * light * shadow) * (0.8 + 0.5 * brush.w);
                color *= 1 + brush.w * _BrushTone * half3(0.5, 0.42, 0.3);

                // Rim, mostly where the sun is, and a broad painted highlight.
                half fresnel = 1 - saturate(dot(smoothNormal, view));
                half rim = smoothstep(0.5, 0.78, fresnel + brush.w * 0.05) * _Rim;
                half sunny = smoothstep(-0.25, 0.45, dot(smoothNormal, sun.direction)) * lerp(0.35, 1, shadow) * reach;
                color += (color * 0.9 + 0.08) * rim * lerp(_ShadowTint.rgb * shade * 0.35, _RimColor.rgb * sunColor, sunny);
                half shine = dot(normal, normalize(sun.direction + view));
                half size = lerp(0.995, 0.8, _GlossSize);
                shine = smoothstep(size - 0.02 - _GlossSize * 0.04, size + 0.02 + _GlossSize * 0.04, shine + brush.w * 0.015);
                color += (lit * 0.6 + 0.4 * sunColor) * shine * _Gloss * light * shadow;

                return half4(ApplyArenaNight(color, smoothNormal) + texel * _BaseColor.rgb * lamps + glow, 1);
            }
            ENDHLSL
        }

        // Ink line for models that do not have one in their mesh. Off unless the material switches the pass on.
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "MashedNight.hlsl"
            struct Varyings { float4 position : SV_POSITION; float3 normal : TEXCOORD0; };

            Varyings Vert(float4 position : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                float away = distance(TransformObjectToWorld(position.xyz), _WorldSpaceCameraPos);
                o.position = TransformObjectToHClip(position.xyz + normal * _Outline_Width * 0.001 * smoothstep(100, 0.5, away));
                o.normal = TransformObjectToWorldNormal(normal);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(ApplyArenaNight(_Outline_Color.rgb, normalize(i.normal)), 1); }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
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
            Name "DepthOnly"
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
            Name "DepthNormals"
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
