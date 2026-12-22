using UnityEngine;
using UnityEngine.Rendering;

namespace RpgEmpire.Runtime.World
{
    /// <summary>
    /// Éclairage de référence : une surface éclairée, sol ou mur, garde exactement la couleur de l'art, une surface
    /// à l'ombre en garde la part ambiante. Toute variation d'ambiance (nuit, zone) part de ces valeurs.
    /// </summary>
    public static class WorldLighting
    {
        /// <summary>Rapport ombre / lumière, en linéaire.</summary>
        public const float Ambient = 0.48f;

        /// <summary>Sens de propagation. Autant vers le bas que vers le fond : sols et murs ont le même N·L.</summary>
        public static readonly Vector3 SunDirection = new Vector3(0.5f, -1f, 1f).normalized;

        /// <summary>Intensité telle que ambiant + soleil = 1 sur un sol comme sur un mur.</summary>
        public static float SunIntensity => (1f - Ambient) / -SunDirection.y;

        public static void Apply(Light sun)
        {
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.LookRotation(SunDirection);
            sun.color = Color.white;
            sun.intensity = SunIntensity;
            
            // Bord adouci d'environ un pixel et demi, réglé par la qualité « Low » de l'asset URP.
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 1f;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(Ambient, Ambient, Ambient).gamma;
            RenderSettings.reflectionIntensity = 0f;
        }
    }
}
