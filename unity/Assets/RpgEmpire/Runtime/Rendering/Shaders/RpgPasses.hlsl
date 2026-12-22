#ifndef RPG_PASSES_INCLUDED
#define RPG_PASSES_INCLUDED

// Passes communes au décor et aux personnages : la même découpe partout, donc des ombres et une
// profondeur toujours d'accord avec la couleur. Le shader fournit avant l'inclusion :
//   RpgAttributes, RpgTexel (interpolants du texel), RpgGetNormal, RpgGetDepthPosition, RpgGetTexel,
//   half4 RpgSample(RpgTexel texel, float3 positionWS), RpgClip, RpgToBlend, RpgEmission,
//   RpgMinimumLamps, RpgLampWrap et RpgFinish.

#include "RpgLighting.hlsl"

struct RpgVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    RpgTexel texel; // TEXCOORD2 et suivants
};

RpgVaryings RpgVertex(RpgAttributes input)
{
    UNITY_SETUP_INSTANCE_ID(input);
    RpgVaryings output;
    output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
    output.positionCS = RpgProject(output.positionWS, RpgGetDepthPosition(input, output.positionWS));
    output.normalWS = TransformObjectToWorldNormal(RpgGetNormal(input));
    output.texel = RpgGetTexel(input);
    return output;
}

half4 RpgClippedSample(RpgVaryings input)
{
    half4 color = RpgSample(input.texel, input.positionWS);
    RpgClip(color.a);
    return color;
}

half4 RpgForwardFragment(RpgVaryings input) : SV_Target
{
    half4 color = RpgToBlend(RpgClippedSample(input));

    RpgSurface surface;
    surface.positionWS = input.positionWS;
    surface.normalWS = RpgFacingNormal(input.normalWS);
    surface.screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
    surface.albedo = color.rgb;
    surface.coverage = color.a;
    surface.emission = RpgEmission(input.texel);
    surface.backlight = _Backlight;
    surface.sunShadowOffset = _SunShadowOffset;
    surface.lampShadowOffset = _LampShadowOffset;
    surface.shadowSoftness = _ShadowSoftness;
    surface.minimumLamps = RpgMinimumLamps(input.texel);
    surface.feetSpread = 0.0;
    surface.lampWrap = RpgLampWrap(input.texel);

    return half4(RpgFinish(RpgShade(surface)), color.a);
}

half RpgDepthOnlyFragment(RpgVaryings input) : SV_Target
{
    RpgClippedSample(input);
    return input.positionCS.z;
}

half4 RpgDepthNormalsFragment(RpgVaryings input) : SV_Target
{
    RpgClippedSample(input);
    float3 normalWS = RpgFacingNormal(input.normalWS);
#if defined(_GBUFFER_NORMALS_OCT)
    float2 octahedral = saturate(PackNormalOctQuadEncode(normalWS) * 0.5 + 0.5);
    return half4(PackFloat2To888(octahedral), 0.0);
#else
    return half4(normalWS, 0.0);
#endif
}

// Renseignés par URP (ShadowUtils.SetupShadowCasterConstantBuffer).
float3 _LightDirection;
float3 _LightPosition;

RpgVaryings RpgShadowVertex(RpgAttributes input)
{
    RpgVaryings output = RpgVertex(input);
#if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
    float3 lightDirection = normalize(_LightPosition - output.positionWS);
#else
    float3 lightDirection = _LightDirection;
#endif
    // Un quad n'a pas d'épaisseur : le biais de normale suit la face éclairée, quel que soit son sens.
    float3 litNormal = dot(output.normalWS, lightDirection) < 0.0 ? -output.normalWS : output.normalWS;
    float3 biased = ApplyShadowBias(output.positionWS, litNormal, lightDirection);
    output.positionCS = ApplyShadowClamping(TransformWorldToHClip(biased));
    return output;
}

half4 RpgShadowFragment(RpgVaryings input) : SV_Target
{
    RpgClippedSample(input);
    return 0;
}

#endif
