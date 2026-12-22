using System;
using RpgEmpire.Domain.Lighting;
using RpgEmpire.Runtime.World;
using UnityEngine;

namespace RpgEmpire.Runtime.Lighting
{
    /// <summary>
    /// Applique au soleil et à l'ambiante l'heure d'une horloge qu'il ne fait jamais avancer : elle appartient à la
    /// session, qui la sauvegarde et l'arrête en pause. Sans horloge, l'éclairage reste celui du plein jour.
    /// </summary>
    [RequireComponent(typeof(Light))]
    [DefaultExecutionOrder(-50)]
    public sealed class SunController : MonoBehaviour
    {
        private static readonly DayNightCurve Curve = new DayNightCurve(WorldLighting.Ambient);

        private static readonly int NightFactorId = Shader.PropertyToID("_RpgNightFactor");

        private GameClock _clock;
        private Light _sun;

        /// <summary>0 en plein jour, 1 la nuit.</summary>
        public float NightFactor => Curve.Evaluate(_clock).NightFactor;

        /// <summary>Suit cette horloge, dès maintenant.</summary>
        public void Bind(GameClock clock)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            Apply();
        }

        /// <summary>Applique l'heure courante. Appelé à chaque frame, utile seulement pour devancer la prochaine.</summary>
        public void Apply()
        {
            if (_sun == null)
            {
                _sun = GetComponent<Light>();
                WorldLighting.Apply(_sun);
            }

            var sky = Curve.Evaluate(_clock);
            _sun.color = ToUnity(sky.SunColor);
            _sun.intensity = sky.SunIntensity;
            RenderSettings.ambientLight = ToUnity(sky.Ambient);
            Shader.SetGlobalFloat(NightFactorId, sky.NightFactor); // texels émissifs allumés la nuit seulement
        }

        private void Awake() => Apply();

        // Après la session, qui avance l'horloge dans Update, et avant PointLightPool.
        private void LateUpdate() => Apply();

        // Unity attend des couleurs sRGB et les convertit lui-même en rendu linéaire.
        private static Color ToUnity(LightColor color)
        {
            var linear = new Color(color.R, color.G, color.B);
            return QualitySettings.activeColorSpace == ColorSpace.Linear ? linear.gamma : linear;
        }
    }
}
