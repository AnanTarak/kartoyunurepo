#ifndef MASHED_KEY_LIGHT_INCLUDED
#define MASHED_KEY_LIGHT_INCLUDED
// A room without a sun: the lamp over the match table takes its place in the shaders that paint with one main light.
// ArenaKeyLight (C#) sets these globals while the match scene is open. Everywhere else w is 0 and nothing changes.
// Include after Lighting.hlsl.
float4 _MashedKeyPosition; // xyz of the lamp, w 1 = it stands in for the sun
float4 _MashedKeyShade;    // rgb multiplies whatever its light does not reach

bool HasKeyLight() { return _MashedKeyPosition.w > 0.5; }

/// Whether this light of the additional ones is the lamp. index as in GetAdditionalLight.
bool IsKeyLight(uint index)
{
    #if !USE_CLUSTER_LIGHT_LOOP
    index = GetPerObjectLightIndex(index);
    #endif
    float3 away = _AdditionalLightsPosition[index].xyz - _MashedKeyPosition.xyz;
    return dot(away, away) < 0.0025 && HasKeyLight();
}

/// The lamp before its light is found: right direction, no light.
Light DarkKeyLight(float3 world)
{
    Light key = (Light)0;
    key.direction = normalize(_MashedKeyPosition.xyz - world);
    key.shadowAttenuation = 1;
    key.layerMask = 0xFFFFFFFF;
    return key;
}

/// Its strength at this place as a colour: 1 is a white sun. Bright spots level off instead of burning out.
half3 KeyColor(Light key)
{
    half3 color = key.color * key.distanceAttenuation;
    return color / max(1, Max3(color.r, color.g, color.b) * 0.8);
}
#endif
