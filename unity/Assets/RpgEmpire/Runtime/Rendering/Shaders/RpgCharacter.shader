Shader "RpgEmpire/Character"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap("Atlas (frame dans les UV)", 2D) = "white" {}
        [MainColor] _BaseColor("Teinte", Color) = (1, 1, 1, 1)
        _Cutoff("Seuil de découpe", Range(0.001, 1)) = 0.5
        _Backlight("Lumière à travers la face arrière", Range(0, 1)) = 0.5
        _SunShadowOffset("Décalage d'ombre, soleil", Range(0, 0.2)) = 0.0208333
        _LampShadowOffset("Décalage d'ombre, lampes", Range(0, 0.2)) = 0.0416667
        _ShadowSoftness("Douceur du bord d'ombre (0 : net)", Range(0, 0.2)) = 0.03
        _SortBias("Départage à même ligne de pieds (DepthOrder)", Float) = 0

        [Header(Effets)]
        _HitFlash("Flash de coup (1 : couleur x3)", Range(0, 1)) = 0
        _SilhouetteColor("Silhouette derrière le décor (alpha 0 : désactivée)", Color) = (0.1, 0.15, 0.3, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest+10"
            "IgnoreProjector" = "True"
            "DisableBatching" = "True" // un lot fusionné perdrait l'origine de chaque objet
        }
        Cull Off

        HLSLINCLUDE
        #pragma target 3.5
        #include "RpgLighting.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        #define RPG_CHARACTER_LEVEL 2.0 // DepthOrder.CharacterLevel
        #define RPG_HIT_BRIGHTNESS 3.0

        TEXTURE2D(_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_TexelSize;
            half4 _BaseColor;
            half4 _SilhouetteColor;
            half _HitFlash;
            half _Cutoff;
            half _Backlight;
            float _SunShadowOffset;
            float _LampShadowOffset;
            float _ShadowSoftness;
            float _SortBias;
        CBUFFER_END

        struct RpgAttributes
        {
            float4 positionOS : POSITION;
            float3 uv : TEXCOORD0; // z : niveau de tri constant d'un calque de sol, 0 : trié depuis les pieds
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct RpgTexel
        {
            float2 uv : TEXCOORD2;
            nointerpolation half3 lampsAtFeet : TEXCOORD3;
        };

        // Même normale partout, rabat au sol compris : le maillage n'a pas à la fournir. Un calque de sol s'éclaire
        // comme le sol.
        float3 RpgGetNormal(RpgAttributes input)
        {
            return input.uv.z > 0.0 ? float3(0.0, 1.0, 0.0) : float3(0.0, 0.0, -1.0);
        }

        float3 RpgGetFeet()
        {
            float4x4 objectToWorld = GetObjectToWorldMatrix();
            return float3(objectToWorld._m03, objectToWorld._m13, objectToWorld._m23);
        }

        // L'origine de l'objet est aux pieds, au sol : le niveau vaut 2 + hauteur affichée au-dessus des pieds, et le
        // personnage le plus bas à l'écran passe devant, rabat compris. L'arrondi donne à tous les calques d'un
        // personnage exactement la même profondeur : c'est alors l'ordre des triangles qui les départage.
        // Un calque de sol garde un niveau constant : il reste sous tous les personnages, même placés derrière lui.
        float3 RpgGetDepthPosition(RpgAttributes input, float3 positionWS)
        {
            if (input.uv.z > 0.0)
            {
                return float3(positionWS.x, input.uv.z, positionWS.y + positionWS.z - input.uv.z);
            }

            float3 feet = RpgGetFeet();
            float3 fromFeet = positionWS - feet;
            float aboveFeet = round((fromFeet.y + fromFeet.z) * 1024.0) / 1024.0;
            float level = RPG_CHARACTER_LEVEL + _SortBias;
            return float3(positionWS.x, level + aboveFeet, feet.y + feet.z - level);
        }

        RpgTexel RpgGetTexel(RpgAttributes input)
        {
            RpgTexel texel;
            texel.uv = input.uv.xy;
            texel.lampsAtFeet = RpgLampsAtFeet(RpgGetFeet(), _LampShadowOffset);
            return texel;
        }

        half4 RpgSample(RpgTexel texel, float3 positionWS)
        {
            float2 position = clamp(floor(texel.uv * _BaseMap_TexelSize.zw), 0.0, _BaseMap_TexelSize.zw - 1.0);
            return LOAD_TEXTURE2D(_BaseMap, uint2(position)) * _BaseColor;
        }

        // Le facteur porte sur la couleur affichée, donc en sRGB.
        half3 RpgFinish(half3 color)
        {
            half3 flashed = half3(SRGBToLinear(saturate(LinearToSRGB(saturate(color)) * RPG_HIT_BRIGHTNESS)));
            return lerp(color, flashed, _HitFlash);
        }

        half RpgEmission(RpgTexel texel)
        {
            return half(0.0);
        }

        // Une lampe à la même profondeur que le personnage éclaire son quad par la tranche, donc presque pas.
        // Il reçoit au moins la lumière de lampe du sol à ses pieds.
        half3 RpgMinimumLamps(RpgTexel texel)
        {
            return texel.lampsAtFeet;
        }

        half RpgLampWrap(RpgTexel texel)
        {
            return half(0.0); // il a déjà la lumière du sol à ses pieds
        }

        void RpgClip(half alpha)
        {
            clip(alpha - _Cutoff);
        }

        half4 RpgToBlend(half4 color)
        {
            return half4(color.rgb, 1.0);
        }

        #include "RpgPasses.hlsl"
        ENDHLSL

        Pass
        {
            Name "Silhouette"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZTest Greater
            ZWrite Off
            // Seulement derrière du décor, jamais derrière un autre personnage, et une seule fois par pixel
            // quand les calques se superposent.
            Stencil { Ref 1 ReadMask 1 WriteMask 1 Comp Equal Pass Zero }

            HLSLPROGRAM
            #pragma vertex SilhouetteVertex
            #pragma fragment SilhouetteFragment
            #pragma multi_compile_instancing

            RpgVaryings SilhouetteVertex(RpgAttributes input)
            {
                RpgVaryings output = RpgVertex(input);
                if (_SilhouetteColor.a <= 0.0)
                {
                    output.positionCS = float4(2.0, 2.0, 2.0, 1.0); // hors champ : rien à dessiner
                }
                return output;
            }

            half4 SilhouetteFragment(RpgVaryings input) : SV_Target
            {
                RpgClippedSample(input);
                return _SilhouetteColor;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Stencil { WriteMask 1 Pass Zero }

            HLSLPROGRAM
            #pragma vertex RpgVertex
            #pragma fragment RpgForwardFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            // Lampes lues aussi par sommet, aux pieds.
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex RpgShadowVertex
            #pragma fragment RpgShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex RpgVertex
            #pragma fragment RpgDepthOnlyFragment
            #pragma multi_compile_instancing
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex RpgVertex
            #pragma fragment RpgDepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }

    FallBack Off
}
