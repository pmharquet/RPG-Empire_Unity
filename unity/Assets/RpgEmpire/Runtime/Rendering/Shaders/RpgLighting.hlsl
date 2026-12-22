#ifndef RPG_LIGHTING_INCLUDED
#define RPG_LIGHTING_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Brouillard par hauteur, global (Shader.SetGlobal*). Non renseigné, il vaut zéro : désactivé.
half4 _RpgFogColor;
float4 _RpgFogParams; // x : hauteur du haut du brouillard, y : densité par unité, z : opacité plancher, w : 1 = actif

float _RpgNightFactor; // global, 0 le jour, 1 la nuit (SunController)

// Lampes, la nuit seulement : des feux restent allumés le jour, et l'image de jour ne doit rien à ces réglages.
#define RPG_LAMP_ABOVE 0.6   // part reçue par un objet dressé d'une lampe placée au-dessus de lui
#define RPG_LAMP_BEHIND 0.4  // et d'une lampe placée derrière lui
#define RPG_LAMP_REACH 0.9   // distance, vers cette lampe, où rien ne lui fait d'ombre : sa plaque d'ombre y est
#define RPG_LAMP_LIMIT 0.83  // lumière maximale des lampes : le reste, jusqu'à 1, est au ciel nocturne

// Avance de profondeur (DepthOrder.cs) : seule la profondeur est celle de depthPositionWS, le même point de
// l'image à un autre niveau. La place à l'image, la lumière et les ombres gardent la position réelle.
float4 RpgProject(float3 positionWS, float3 depthPositionWS)
{
    float4 positionCS = TransformWorldToHClip(positionWS);
    float4 advanced = TransformWorldToHClip(depthPositionWS);
    positionCS.z = advanced.z / advanced.w * positionCS.w;
    return positionCS;
}

struct RpgSurface
{
    float3 positionWS;
    float3 normalWS;
    float2 screenUV;
    half3 albedo;           // prémultipliée par coverage
    half coverage;
    half emission;          // 0 : éclairé par la scène, 1 : couleur de la texture dans le noir
    half backlight;         // part de lumière qui traverse le quad quand la source est derrière
    float sunShadowOffset;  // décalages du point récepteur vers la source, en unités
    float lampShadowOffset;
    float shadowSoftness;   // largeur du bord d'ombre, en unités
    half3 minimumLamps;     // lumière de lampe reçue au moins, quelle que soit l'orientation du quad
    float feetSpread;       // 0, ou pas entre les lectures d'ombre faites aux pieds d'un personnage
    half lampWrap;          // 0, ou part de l'adoucissement des lampes placées derrière ou au-dessus du quad
};

half RpgFogAmount(float3 positionWS)
{
    float opacity = 1.0 - exp(-_RpgFogParams.y * (_RpgFogParams.x - positionWS.y));
    return _RpgFogParams.w > 0.5 ? half(saturate(max(_RpgFogParams.z, opacity))) : half(0.0);
}

// Couleur prémultipliée : le fond vu à travers porte déjà son propre brouillard.
half3 RpgApplyFog(half3 color, half coverage, float3 positionWS)
{
    return lerp(color, _RpgFogColor.rgb * coverage, RpgFogAmount(positionWS));
}

// Normale du côté vu. Fondé sur la caméra et non sur le sens des triangles : un miroir ne change rien.
float3 RpgFacingNormal(float3 normalWS)
{
    float3 normal = normalize(normalWS);
    return dot(normal, GetViewForwardDir()) > 0.0 ? -normal : normal;
}

half RpgDiffuse(float normalDotLight, half backlight)
{
    return half(saturate(max(normalDotLight, -normalDotLight * backlight)));
}

// Point où lire l'ombre : décalé hors du quad, du côté de la source, contre l'auto-ombrage.
float3 RpgShadowPosition(RpgSurface surface, float normalDotLight, float offset)
{
    return surface.positionWS + surface.normalWS * (normalDotLight < 0.0 ? -offset : offset);
}

// Écart de lecture (-1, 0 ou 1 sur chaque axe) dans le plan du quad. Rester dans ce plan rend le bord doux sans
// demander plus de biais, et sa largeur ne dépend pas de la résolution de la carte d'ombre.
float3 RpgShadowTap(RpgSurface surface, int index)
{
    float3 reference = abs(surface.normalWS.x) > 0.9 ? float3(0, 1, 0) : float3(1, 0, 0);
    float3 tangent = normalize(cross(surface.normalWS, reference));
    float3 bitangent = cross(surface.normalWS, tangent);
    float2 tap = float2(index % 3, index / 3) - 1.0;
    return (tangent * tap.x + bitangent * tap.y) * (surface.shadowSoftness * 0.5);
}

// Aux pieds, neuf lectures au sol valent pour tout le personnage : étalées, il ne clignote pas au bord d'une ombre ;
// prises du côté de la lampe, elles ne tombent pas dans sa propre ombre.
float3 RpgLampShadowTap(RpgSurface surface, float3 lampDirection, int index)
{
    if (surface.feetSpread <= 0.0)
    {
        return RpgShadowTap(surface, index);
    }

    float2 tap = float2(index % 3 - 1, index / 3) * surface.feetSpread;
    return float3(tap.x, 0.0, (tap.y + 0.05) * (lampDirection.z < 0.0 ? -1.0 : 1.0));
}

half3 RpgSunLight(RpgSurface surface)
{
    Light sun = GetMainLight();
    float normalDotLight = dot(surface.normalWS, sun.direction);
    float3 shadowPosition = RpgShadowPosition(surface, normalDotLight, surface.sunShadowOffset);
    half shadow = 0;
    [unroll] for (int tap = 0; tap < 9; tap++)
    {
        shadow += MainLightShadow(TransformWorldToShadowCoord(shadowPosition + RpgShadowTap(surface, tap)),
            surface.positionWS, half4(1, 1, 1, 1), half4(0, 0, 0, 0));
    }
    shadow /= half(9.0);
    return sun.color * (sun.distanceAttenuation * RpgDiffuse(normalDotLight, surface.backlight) * shadow);
}

#if defined(_ADDITIONAL_LIGHTS)
// Un objet dressé est un plan : une lampe placée derrière lui le laisserait noir au milieu d'un sol éclairé.
half RpgLampDiffuse(RpgSurface surface, float3 lampDirection, float normalDotLight)
{
    half diffuse = RpgDiffuse(normalDotLight, surface.backlight);
    half wrapped = half(max(RPG_LAMP_ABOVE * lampDirection.y, RPG_LAMP_BEHIND * lampDirection.z));
    return lerp(diffuse, max(diffuse, wrapped), surface.lampWrap);
}

float RpgLampDistance(float3 positionWS, int lightIndex)
{
#if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
    float4 lamp = _AdditionalLightsBuffer[lightIndex].position;
#else
    float4 lamp = _AdditionalLightsPosition[lightIndex];
#endif
    return length(lamp.xyz - positionWS * lamp.w);
}

half3 RpgLampLight(RpgSurface surface, int lightIndex)
{
    Light lamp = GetAdditionalPerObjectLight(lightIndex, surface.positionWS);
    float normalDotLight = dot(surface.normalWS, lamp.direction);
    half amount = lamp.distanceAttenuation * RpgLampDiffuse(surface, lamp.direction, normalDotLight);

    // Forward+ parcourt aussi des lampes hors de portée ou sans ombre : elles se passent des neuf lectures.
    [branch] if (amount > 0.0 && GetAdditionalLightShadowParams(lightIndex).w >= 0.0)
    {
        float3 shadowPosition = RpgShadowPosition(surface, normalDotLight, surface.lampShadowOffset);
        if (surface.lampWrap > 0.0 && normalDotLight < 0.0)
        {
            // Plus près de la lampe, sur le même rayon : hors de l'ombre de l'objet lui-même.
            float reach = min(RPG_LAMP_REACH, 0.9 * RpgLampDistance(surface.positionWS, lightIndex));
            shadowPosition = surface.positionWS + lamp.direction * reach;
        }

        half shadow = 0;
        [unroll] for (int tap = 0; tap < 9; tap++)
        {
            shadow += AdditionalLightShadow(lightIndex, shadowPosition + RpgLampShadowTap(surface, lamp.direction, tap),
                lamp.direction, half4(1, 1, 1, 1), half4(0, 0, 0, 0));
        }
        amount *= shadow / half(9.0);
    }

    return lamp.color * amount;
}

half3 RpgLamps(RpgSurface surface)
{
    half3 light = half3(0, 0, 0);
    #if USE_CLUSTER_LIGHT_LOOP
    // Noms attendus par LIGHT_LOOP_BEGIN.
    InputData inputData = (InputData)0;
    inputData.positionWS = surface.positionWS;
    inputData.normalizedScreenSpaceUV = surface.screenUV;

    uint directionalCount = min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS);
    [loop] for (uint directional = 0; directional < directionalCount; directional++)
    {
        light += RpgLampLight(surface, int(directional));
    }
    #endif

    uint lampCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lampCount)
    #if USE_CLUSTER_LIGHT_LOOP
        light += RpgLampLight(surface, int(lightIndex));
    #else
        light += RpgLampLight(surface, GetPerObjectLightIndex(lightIndex));
    #endif
    LIGHT_LOOP_END
    return light;
}

// Près de la source, les lampes dépassent 1 : borner chaque canal à part ferait virer la teinte.
half3 RpgLimitLamps(half3 light)
{
    half strongest = max(light.r, max(light.g, light.b));
    return light * lerp(half(1.0), half(RPG_LAMP_LIMIT) / max(half(RPG_LAMP_LIMIT), strongest), half(_RpgNightFactor));
}
#endif

// Lumière de lampe du sol aux pieds d'un personnage. À calculer par sommet : elle vaut pour tout l'objet.
half3 RpgLampsAtFeet(float3 feet, float lampShadowOffset)
{
#if defined(_ADDITIONAL_LIGHTS)
    float4 positionCS = TransformWorldToHClip(feet);
    float2 ndc = float2(positionCS.x, positionCS.y * _ProjectionParams.x) / positionCS.w;
    RpgSurface ground = (RpgSurface)0;
    ground.positionWS = feet;
    ground.normalWS = float3(0.0, 1.0, 0.0);
    // Forward+ range les lampes par zone de l'image : des pieds hors champ lisent la zone du bord.
    ground.screenUV = clamp(ndc * 0.5 + 0.5, 0.0, 1.0 - 0.5 / GetScaledScreenParams().xy);
    ground.lampShadowOffset = lampShadowOffset;
    ground.feetSpread = 0.2;
    return RpgLamps(ground);
#else
    return half3(0, 0, 0);
#endif
}

// Diffus pur. La somme ciel + lampes est bornée à 1 : une surface n'est jamais plus claire que sa texture, même sous
// un feu en plein jour. Les texels émissifs comblent ce qui manque jusqu'à 1. Le gain qui compense N·L = 2/3 est
// porté par l'intensité du soleil (docs/rendu.md).
half3 RpgShade(RpgSurface surface)
{
    half3 light = unity_AmbientSky.rgb + RpgSunLight(surface);

#if defined(_ADDITIONAL_LIGHTS)
    light += RpgLimitLamps(max(RpgLamps(surface), surface.minimumLamps));
#endif

    light = lerp(saturate(light), half(1.0), surface.emission);
    return RpgApplyFog(surface.albedo * light, surface.coverage, surface.positionWS);
}

#endif
