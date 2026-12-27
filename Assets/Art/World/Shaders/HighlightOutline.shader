// Second half of the figure outline: the figure pushed outwards by a fixed number of pixels, drawn only where
// HighlightMask left no mark, and clearing the marks for the next figure.
Shader "PatatesJoe/HighlightOutline"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.85, 0.2, 1)
        _Width ("Width, thousandths of the screen height", Range(0, 20)) = 5
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-19" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off
            Stencil { Ref 64 ReadMask 64 Comp NotEqual }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
            CBUFFER_END
            float4 Vert(float4 position : POSITION, float3 normal : NORMAL) : SV_POSITION
            {
                float4 clip = TransformObjectToHClip(position.xyz);
                float2 direction = mul((float3x3)UNITY_MATRIX_VP, TransformObjectToWorldNormal(normal)).xy;
                direction.x *= _ScreenParams.x / _ScreenParams.y;
                direction /= max(length(direction), 1e-4);
                direction.x *= _ScreenParams.y / _ScreenParams.x;
                clip.xy += direction * _Width * 0.002 * clip.w;
                return clip;
            }
            half4 Frag() : SV_Target { return _Color; }
            ENDHLSL
        }
    }
}
