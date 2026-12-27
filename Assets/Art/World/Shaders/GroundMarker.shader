// Ring on the ground under a slot. Solid, or cut into dashes that turn.
Shader "PatatesJoe/GroundMarker"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.85, 0.2, 1)
        _Fill ("Fill opacity", Range(0, 1)) = 0.25
        _Thickness ("Ring thickness", Range(0.01, 0.3)) = 0.09
        _Dashes ("Dashes, 0 = solid", Float) = 0
        _Spin ("Turns per second", Float) = 0.1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-30" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Fill, _Thickness, _Dashes, _Spin;
            CBUFFER_END
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float4 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position.xyz);
                o.uv = uv * 2 - 1;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float r = length(i.uv), soft = max(fwidth(r), 1e-4);
                float ring = smoothstep(1 - _Thickness - soft, 1 - _Thickness, r - 0.02);
                if (_Dashes > 0)
                {
                    float turn = frac((atan2(i.uv.y, i.uv.x) / 6.28318 + _Time.y * _Spin) * _Dashes);
                    ring *= smoothstep(0.0, 0.04, turn) * smoothstep(0.66, 0.62, turn);
                }
                float inside = smoothstep(1, 1 - soft, r + 0.02);
                float alpha = max(ring, _Fill * smoothstep(0.2, 1, r)) * inside;
                return half4(_Color.rgb, _Color.a * alpha);
            }
            ENDHLSL
        }
    }
}
