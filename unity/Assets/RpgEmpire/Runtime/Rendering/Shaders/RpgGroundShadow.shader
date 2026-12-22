Shader "RpgEmpire/GroundShadow"
{
    Properties
    {
        [MainColor] _BaseColor("Couleur et opacité", Color) = (0, 0, 0, 0.45)
        _PixelSize("Taille du quad (px)", Vector) = (30, 16, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-100"
            "IgnoreProjector" = "True"
            "DisableBatching" = "True" // un lot fusionné perdrait l'origine de chaque objet
        }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include "RpgLighting.hlsl"

            // Entre les calques du bas (0) et les personnages (2) de DepthOrder.
            #define RPG_SHADOW_LEVEL 1.0

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float4 _PixelSize;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            Varyings Vertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float depthOffset = RPG_SHADOW_LEVEL - GetObjectToWorldMatrix()._m13;
                output.positionCS = RpgProject(
                    output.positionWS, output.positionWS + float3(0.0, depthOffset, -depthOffset));
                output.uv = input.uv;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                // Ellipse calée sur la grille de pixels, son contour d'un pixel à demi-opacité.
                float2 size = max(_PixelSize.xy, 3.0);
                float2 fromCenter = floor(input.uv * size) + 0.5 - size * 0.5;
                float2 outer = fromCenter / (size * 0.5);
                float2 inner = fromCenter / (size * 0.5 - 1.0);
                clip(1.0 - dot(outer, outer));
                half edge = dot(inner, inner) > 1.0 ? half(0.5) : half(1.0);
                half fog = RpgFogAmount(input.positionWS);
                return half4(_BaseColor.rgb, _BaseColor.a * edge * (half(1.0) - fog));
            }
            ENDHLSL
        }
    }

    FallBack Off
}
