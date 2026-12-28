#ifndef MASHED_NIGHT_INCLUDED
#define MASHED_NIGHT_INCLUDED
// The arena's own night. ArenaNight (C#) sets these globals; only shaders of things that stand in the arena call ApplyArenaNight.
// Never call it from a material of the pub: that is what keeps the pub's light as it is. At 0 it returns the colour unchanged.
float _MashedNight;          // 0 day, 1 full moon
float4 _MashedNightTint;     // multiplies everything at night, e.g. (0.30, 0.38, 0.72)
float4 _MashedMoonDirection; // xyz, towards the moon, normalised
float4 _MashedMoonColor;     // added on surfaces that face the moon

float3 ApplyArenaNight(float3 color, float3 normalWS)
{
    float facing = saturate(dot(normalWS, _MashedMoonDirection.xyz));
    float grey = dot(color, float3(0.3, 0.59, 0.11));
    float3 night = lerp(color, grey.xxx, 0.35) * _MashedNightTint.rgb + grey * smoothstep(0.35, 0.75, facing) * _MashedMoonColor.rgb;
    return lerp(color, night, saturate(_MashedNight));
}
#endif
