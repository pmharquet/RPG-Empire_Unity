namespace RpgEmpire.Domain.Lighting
{
    /// <summary>Éclairage global à un instant du cycle.</summary>
    public readonly struct SkyLighting
    {
        public SkyLighting(LightColor sunColor, float sunIntensity, LightColor ambient, float nightFactor)
        {
            SunColor = sunColor;
            SunIntensity = sunIntensity;
            Ambient = ambient;
            NightFactor = nightFactor;
        }

        public LightColor SunColor { get; }
        public float SunIntensity { get; }
        public LightColor Ambient { get; }

        /// <summary>0 en plein jour, 1 la nuit : poids des lumières nocturnes.</summary>
        public float NightFactor { get; }

        /// <summary>Lumière reçue par un sol ou un mur de face, tous deux à 1/1,5 du soleil.</summary>
        public LightColor SurfaceLight
        {
            get
            {
                var sun = SunIntensity * DayNightCurve.SurfaceIncidence;
                return new LightColor(
                    SunColor.R * sun + Ambient.R,
                    SunColor.G * sun + Ambient.G,
                    SunColor.B * sun + Ambient.B);
            }
        }
    }

    /// <summary>
    /// Courbe jour/nuit. La direction du soleil est fixe : sols (0,1,0) et murs (0,0,-1) reçoivent
    /// ainsi la même lumière à toute heure. La nuit, la même source tient lieu de lune.
    /// En plein jour, une surface éclairée reçoit exactement 1 et garde la couleur de l'art.
    /// </summary>
    public sealed class DayNightCurve
    {
        public const float SunDirectionX = 0.5f;
        public const float SunDirectionY = -1f;
        public const float SunDirectionZ = 1f;

        /// <summary>N·L commun aux sols et aux murs de face.</summary>
        public const float SurfaceIncidence = 1f / 1.5f;

        private readonly Key[] _keys;

        /// <param name="shadowRatio">
        /// Part de lumière gardée à l'ombre en plein jour, en linéaire : <c>WorldLighting.Ambient</c>.
        /// </param>
        public DayNightCurve(float shadowRatio)
        {
            if (!(shadowRatio >= 0f && shadowRatio <= 1f))
            {
                throw new System.ArgumentOutOfRangeException(nameof(shadowRatio));
            }

            // La clé de minuit est relue par unity/tools/lights/simulate_night.py.
            _keys = new[]
            {
                new Key(0f, new LightColor(0.66f, 0.80f, 1.00f), 0.15f, new LightColor(0.06f, 0.07f, 0.10f), 1f),
                new Key(4.5f, new LightColor(0.66f, 0.80f, 1.00f), 0.15f, new LightColor(0.06f, 0.07f, 0.10f), 1f),
                new Key(6f, new LightColor(1.00f, 0.66f, 0.46f), 0.50f, new LightColor(0.25f, 0.24f, 0.31f), 0.5f),
                new Key(8f, new LightColor(1.00f, 0.96f, 0.90f), 0.76f, new LightColor(0.46f, 0.46f, 0.48f), 0f),
                FullDay(10f, shadowRatio),
                FullDay(17f, shadowRatio),
                new Key(19f, new LightColor(1.00f, 0.72f, 0.45f), 0.70f, new LightColor(0.33f, 0.28f, 0.31f), 0.35f),
                new Key(20.5f, new LightColor(0.86f, 0.62f, 0.62f), 0.32f, new LightColor(0.14f, 0.125f, 0.165f), 0.9f),
                new Key(21.5f, new LightColor(0.66f, 0.80f, 1.00f), 0.15f, new LightColor(0.06f, 0.07f, 0.10f), 1f),
            };
        }

        /// <summary>Éclairage à l'heure de l'horloge, jour permanent compris ; celui de midi sans horloge.</summary>
        public SkyLighting Evaluate(GameClock clock) => Evaluate(clock?.LightingTime ?? GameClock.Noon);

        /// <param name="timeOfDay">Moment du cycle, 0 = minuit ; toute valeur finie est ramenée dans [0 ; 1[.</param>
        public SkyLighting Evaluate(float timeOfDay)
        {
            var hour = (timeOfDay - (float)System.Math.Floor(timeOfDay)) * 24f;
            var index = _keys.Length - 1;
            while (index > 0 && _keys[index].Hour > hour)
            {
                index--;
            }

            var from = _keys[index];
            var isLast = index == _keys.Length - 1;
            var to = _keys[isLast ? 0 : index + 1];
            var end = isLast ? 24f : to.Hour;
            var t = (hour - from.Hour) / (end - from.Hour);
            t = t * t * (3f - 2f * t);

            return new SkyLighting(
                LightColor.Lerp(from.SunColor, to.SunColor, t),
                from.SunIntensity + (to.SunIntensity - from.SunIntensity) * t,
                LightColor.Lerp(from.Ambient, to.Ambient, t),
                from.NightFactor + (to.NightFactor - from.NightFactor) * t);
        }

        private static Key FullDay(float hour, float shadowRatio) => new Key(
            hour,
            new LightColor(1f, 1f, 1f),
            (1f - shadowRatio) / SurfaceIncidence,
            new LightColor(shadowRatio, shadowRatio, shadowRatio),
            0f);

        private readonly struct Key
        {
            public Key(float hour, LightColor sunColor, float sunIntensity, LightColor ambient, float nightFactor)
            {
                Hour = hour;
                SunColor = sunColor;
                SunIntensity = sunIntensity;
                Ambient = ambient;
                NightFactor = nightFactor;
            }

            public float Hour { get; }
            public LightColor SunColor { get; }
            public float SunIntensity { get; }
            public LightColor Ambient { get; }
            public float NightFactor { get; }
        }
    }
}
