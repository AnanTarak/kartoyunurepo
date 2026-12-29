// Hot frying oil that runs over one side of the arena: a thick wavy front from left to right, froth and bubbles, painted bands of
// amber and gold. The mesh lies on the ground; the oil gives it its height. With _Level it breaks up into puddles that
// shrink. OilFlood.cs moves it.
Shader "PatatesJoe/Atmosphere/HotOil"
{
    Properties
    {
        _Deep ("Deep", Color) = (0.42, 0.17, 0.02, 1)
        _Body ("Oil", Color) = (0.86, 0.47, 0.06, 1)
        _Gold ("Lit", Color) = (1, 0.74, 0.2, 1)
        _Froth ("Froth", Color) = (1, 0.92, 0.66, 1)
        _Thick ("Thickness", Range(0, 1.5)) = 0.42
        _Wave ("Height of the waves", Range(0, 0.6)) = 0.16
        _Speed ("Flow", Range(0, 6)) = 2.2
        _Bubbles ("Bubbles per unit", Range(0.3, 6)) = 1.9
        _Front ("Front, X", Float) = 20
        _Level ("How much is left", Range(0, 1)) = 1
        _Seed ("Shape", Float) = 0
        _Area ("Side: X from, X to, Z from, Z to", Vector) = (-8, 8, 2, 12)
    }
    SubShader
    {
        // After everything solid, before the haze, glows and the print of the cards: those it covers fail the depth test.
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-60" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite On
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
                float4 _Deep, _Body, _Gold, _Froth, _Area;
                float _Thick, _Wave, _Speed, _Bubbles, _Front, _Level, _Seed;
            CBUFFER_END

            struct Varyings { float4 position : SV_POSITION; float3 world : TEXCOORD0; float3 ground : TEXCOORD1; float3 normal : TEXCOORD2; };

            float2 Random2(float2 p)
            {
                p = frac(p * float2(0.1031, 0.1030) + _Seed * 0.013);
                p += dot(p, p.yx + 33.33);
                return frac((p.xx + p.yx) * p.xy * 7.13);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Random2(i).x, Random2(i + float2(1, 0)).x, f.x), lerp(Random2(i + float2(0, 1)).x, Random2(i + float2(1, 1)).x, f.x), f.y);
            }

            /// How far behind the front this place lies. Tongues run ahead of it.
            float Behind(float2 p)
            {
                float t = _Time.y;
                float tongue = 0.55 * sin(p.y * 0.95 + _Seed + t * 2.1) + 0.3 * sin(p.y * 2.3 - t * 3.7) + 0.7 * (Noise(float2(p.y * 0.9, t * 0.9 + _Seed)) - 0.5);
                return _Front + tongue - p.x;
            }

            /// How far inside the side it lies: the rim is ragged. What is left of it with _Level.
            float Inside(float2 p)
            {
                float rim = min(min(p.x - _Area.x, _Area.y - p.x), min(p.y - _Area.z, _Area.w - p.y));
                rim += (Noise(p * 0.8 + _Seed) - 0.5) * 1.5;
                float puddle = Noise(p * 0.42 + _Seed * 3) * 0.75 + Noise(p * 1.3 + _Seed) * 0.25 + saturate(rim * 0.16) * 0.35;
                return min(rim, (puddle - lerp(1.15, -0.2, _Level)) * 3.2);
            }

            float Swell(float2 p)
            {
                float t = _Time.y * _Speed;
                float2 q = p * float2(0.55, 0.8);
                float n = Noise(q - float2(t * 0.55, sin(t * 0.3) * 0.3)) + 0.5 * Noise(q * 2.3 - float2(t * 0.9, 4.1)) + 0.28 * Noise(p * 3.1 - float2(t * 1.3, 0));
                return n - 0.85;
            }

            /// Height of the oil over the ground: a round lip at the front, thinner where it ends.
            float Height(float2 p)
            {
                float lip = saturate(Behind(p) / 1.1), side = saturate(Inside(p) / 0.9);
                float round = sqrt(lip * (2 - lip)) * sqrt(side * (2 - side));
                float crest = exp(-pow(max(Behind(p), 0) - 0.9, 2) * 0.9) * 0.85; // The wave piles up behind the front.
                return round * (_Thick * (0.45 + 0.55 * _Level) * (1 + crest) + Swell(p) * _Wave * (0.4 + crest + 0.6 * _Level));
            }

            Varyings Vert(float4 position : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                o.ground = TransformObjectToWorld(position.xyz);
                const float e = 0.15;
                float height = Height(o.ground.xz);
                float2 slope = float2(Height(o.ground.xz + float2(e, 0)), Height(o.ground.xz + float2(0, e))) - height;
                float3 ground = TransformObjectToWorldNormal(normal);
                o.normal = float3(ground.x / ground.y - slope.x / e, 1, ground.z / ground.y - slope.y / e);
                o.world = o.ground + float3(0, height - 0.06, 0);
                o.position = TransformWorldToHClip(o.world);
                return o;
            }

            /// Bubbles that swell and pop. x: rim, y: shine, z: how much of the bubble covers.
            float3 Froth(float2 p, float scale, float share)
            {
                p *= scale;
                float2 cell = floor(p);
                float3 seen = 0;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 id = cell + float2(x, y), r = Random2(id + 17.1);
                        float age = frac(_Time.y * lerp(0.5, 1.3, r.y) + r.x * 7);
                        float2 dice = Random2(id + floor(_Time.y * lerp(0.5, 1.3, r.y) + r.x * 7) * 3.7);
                        if (dice.y > share) continue;
                        float2 away = p - id - 0.25 - 0.5 * dice;
                        float radius = 0.38 * lerp(0.35, 1, dice.x) * sqrt(age);
                        float d = length(away) / radius;
                        float open = smoothstep(1, 0.9, age);
                        float ring = smoothstep(0.62, 0.86, d) * smoothstep(1.06, 0.94, d) * open;
                        float shine = smoothstep(0.34, 0.2, length(away / radius - float2(-0.35, 0.4))) * open;
                        seen = max(seen, float3(ring, shine, smoothstep(1.02, 0.95, d) * open));
                    }
                return seen;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.ground.xz;
                float behind = Behind(p), inside = Inside(p);
                float edge = min(behind, inside);
                clip(edge);

                // Slope of the surface, with the ground below it, and finer waves on top.
                float3 n = normalize(i.normal);
                const float e = 0.12;
                float2 slope = float2(Swell(p + float2(e, 0)) - Swell(p - float2(e, 0)), Swell(p + float2(0, e)) - Swell(p - float2(0, e))) / (2 * e);
                n = normalize(n + float3(-slope.x, 0, -slope.y) * 0.34);

                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                float3 light = normalize(float3(0.45, 1, -0.55));
                float facing = dot(n, light);
                float3 color = lerp(_Deep.rgb, _Body.rgb, smoothstep(0.42, 0.7, facing));
                color = lerp(color, _Gold.rgb, smoothstep(0.84, 0.93, facing) * 0.75);
                color = lerp(color, _Deep.rgb, 0.35 * smoothstep(0.55, 0.3, Noise(p * 0.7 - _Time.y * 0.35)));
                float shine = dot(n, normalize(light + view));
                color += half3(1, 0.88, 0.6) * (smoothstep(0.975, 0.99, shine) * 0.75);
                color += _Gold.rgb * (pow(1 - saturate(dot(n, view)), 3) * 0.35);

                // Froth at the front, along the rim, and where something stands in it.
                float scene = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.position)), _ZBufferParams);
                float stands = 1 - saturate((scene - i.position.w) / 0.55);
                float froth = max(smoothstep(1.5, 0.1, behind), max(smoothstep(0.55, 0.05, inside) * 0.8, stands * 0.55));
                float3 large = Froth(p, _Bubbles, 0.42 + 0.4 * froth), small = Froth(p + 3.7, _Bubbles * 2.3, 0.35 + 0.65 * froth);
                float speck = Noise(p * 7 - float2(_Time.y * 2, 0)) * 0.5 + Noise(p * 15) * 0.5;
                color = lerp(color, _Froth.rgb * (0.86 + 0.14 * speck), smoothstep(0.62, 0.82, froth * 0.85 + speck * 0.35));
                color = lerp(color, _Gold.rgb, large.z * 0.3);
                color = lerp(color, _Froth.rgb, saturate(large.x * 0.85 + large.y + small.x * (0.35 + 0.4 * froth) + small.y * 0.6));

                // A dark line around it, as everything in this game has one.
                color = lerp(_Deep.rgb * 0.55, color, smoothstep(0.02, 0.1, edge));
                return half4(color, smoothstep(0, 0.05, edge) * lerp(0.9, 1, _Level));
            }
            ENDHLSL
        }
    }
}
