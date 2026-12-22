#ifndef RPG_TILE_INCLUDED
#define RPG_TILE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "RpgLighting.hlsl"

TEXTURE2D(_BaseMap);
TEXTURE2D(_EmissionMap); // même disposition que _BaseMap ; r : toujours allumé, g : allumé la nuit

// Identique dans toutes les passes : condition du SRP Batcher.
CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_TexelSize;
    half4 _BaseColor;
    float _TileSize;
    half _Cutoff;
    half _Blended;
    half _Backlight;
    float _SunShadowOffset;
    float _LampShadowOffset;
    float _ShadowSoftness;
CBUFFER_END

// Format décrit dans docs/rendu.md.
struct RpgAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tile : TEXCOORD0;    // xy : position dans la tuile, z : nombre de frames, w : durée d'une frame (s)
    float4 framesA : TEXCOORD1; // frames 0 à 7, deux par composante : a + 4096 * b
    float3 framesB : TEXCOORD2; // xy : frames 8 à 11, z : avance de profondeur
};

struct RpgTexel
{
    float2 uv : TEXCOORD2;
    nointerpolation float2 origin : TEXCOORD3; // texel bas gauche de la tuile dans l'atlas
    nointerpolation half prop : TEXCOORD4;     // 1 : objet dressé, 0 : sol, mur ou toit
};

#define RPG_MAX_FRAMES 12u
#define RPG_FIRST_PROP_LAYER 6u // deco-1 ; avant, les calques sol et mur

uint RpgCurrentTile(RpgAttributes input)
{
    uint count = clamp(uint(input.tile.z + 0.5), 1u, RPG_MAX_FRAMES);
    uint frame = count > 1u ? uint(_Time.y / max(input.tile.w, 0.001)) % count : 0u;
    float pairs[6] =
    {
        input.framesA.x, input.framesA.y, input.framesA.z, input.framesA.w, input.framesB.x, input.framesB.y
    };
    // Entier exact, à ne pas arrondir : au-delà de 2^23, ajouter 0,5 passe au numéro suivant.
    uint pair = uint(pairs[frame >> 1]);
    return (frame & 1u) != 0u ? pair >> 12 : pair & 4095u;
}

float3 RpgGetNormal(RpgAttributes input)
{
    return input.normalOS;
}

float3 RpgGetDepthPosition(RpgAttributes input, float3 positionWS)
{
    return positionWS + float3(0.0, input.framesB.z, -input.framesB.z);
}

// Le niveau de tri (hauteur + avance) porte le calque : DepthOrder.TileLevel, en 256es.
half RpgIsProp(RpgAttributes input)
{
    float level = TransformObjectToWorld(input.positionOS.xyz).y + input.framesB.z;
    uint layer = uint(int(round(level * 256.0)) & 255);
    bool upright = abs(TransformObjectToWorldNormal(input.normalOS).y) < 0.5;
    return upright && layer >= RPG_FIRST_PROP_LAYER ? half(1.0) : half(0.0);
}

RpgTexel RpgGetTexel(RpgAttributes input)
{
    uint tile = RpgCurrentTile(input);
    uint columns = max(uint(_BaseMap_TexelSize.z / _TileSize + 0.001), 1u);
    RpgTexel texel;
    texel.uv = input.tile.xy;
    texel.origin = float2(tile % columns * _TileSize, _BaseMap_TexelSize.w - (tile / columns + 1u) * _TileSize);
    texel.prop = RpgIsProp(input);
    return texel;
}

// Texel borné à sa tuile : ni filtrage, ni débordement sur la tuile voisine de l'atlas.
uint2 RpgTexelPosition(RpgTexel texel)
{
    float2 inTile = clamp(floor(texel.uv * _TileSize), 0.0, _TileSize - 1.0);
    return uint2(texel.origin + inTile + 0.5);
}

half4 RpgLoadTile(RpgTexel texel)
{
    return LOAD_TEXTURE2D(_BaseMap, RpgTexelPosition(texel)) * _BaseColor;
}

half RpgEmission(RpgTexel texel)
{
    half2 mask = LOAD_TEXTURE2D(_EmissionMap, RpgTexelPosition(texel)).rg;
    return saturate(mask.r + mask.g * half(_RpgNightFactor));
}

half3 RpgMinimumLamps(RpgTexel texel)
{
    return half3(0, 0, 0);
}

// Objets dressés seulement : une lampe sans ombre éclairerait une façade à travers sa maison.
half RpgLampWrap(RpgTexel texel)
{
    return texel.prop * half(_RpgNightFactor);
}

half3 RpgFinish(half3 color)
{
    return color;
}

// Deux matériaux au même _Cutoff se partagent les texels d'une tuile, sans doublon ni trou : la découpe garde ceux
// qui l'atteignent, _Blended les autres.
void RpgClip(half alpha)
{
    if (_Blended > 0.5)
    {
        clip(alpha < _Cutoff ? alpha - half(0.002) : half(-1.0));
    }
    else
    {
        clip(alpha - _Cutoff);
    }
}

// Couleur prémultipliée. Le jeu d'origine mélange en sRGB, le GPU en linéaire : l'import a déjà ajusté couleur et alpha
// aux fonds réels de la carte.
half4 RpgToBlend(half4 color)
{
    return _Blended < 0.5 ? half4(color.rgb, 1.0) : color;
}
#endif
