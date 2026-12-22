Shader "RpgEmpire/Decor"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap("Atlas de tuiles", 2D) = "white" {}
        [NoScaleOffset] _EmissionMap("Émission (r : toujours, g : la nuit)", 2D) = "black" {}
        [MainColor] _BaseColor("Teinte", Color) = (1, 1, 1, 1)
        _TileSize("Taille d'une tuile (px)", Float) = 48
        _Cutoff("Seuil de découpe", Range(0.001, 1)) = 0.5
        _Backlight("Lumière à travers la face arrière", Range(0, 1)) = 0
        _SunShadowOffset("Décalage d'ombre, soleil", Range(0, 0.2)) = 0.0208333
        _LampShadowOffset("Décalage d'ombre, lampes", Range(0, 0.2)) = 0.0416667
        _ShadowSoftness("Douceur du bord d'ombre (0 : net)", Range(0, 0.2)) = 0.03
        [ToggleUI] _Blended("Semi-transparent", Float) = 0
        [ToggleUI] _ZWrite("Écrit la profondeur", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
            "IgnoreProjector" = "True"
        }
        Cull Off

        HLSLINCLUDE
        #pragma target 3.5
        #include "RpgTile.hlsl"

        half4 RpgSample(RpgTexel texel, float3 positionWS)
        {
            return RpgLoadTile(texel);
        }

        #include "RpgPasses.hlsl"
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            // Sans _Blended l'alpha sorti vaut 1 : le mélange redonne la source telle quelle.
            Blend One OneMinusSrcAlpha
            ZWrite [_ZWrite]
            // Bit lu par la silhouette des personnages.
            Stencil { Ref 1 WriteMask 1 Pass Replace }

            HLSLPROGRAM
            #pragma vertex RpgVertex
            #pragma fragment RpgForwardFragment
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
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
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex RpgVertex
            #pragma fragment RpgDepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
    }

    FallBack Off
}
