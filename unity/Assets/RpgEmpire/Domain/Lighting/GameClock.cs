using System;

namespace RpgEmpire.Domain.Lighting
{
    /// <summary>Horloge du cycle jour/nuit. Son seul état à sauvegarder est <see cref="TimeOfDay"/>.</summary>
    public sealed class GameClock
    {
        public const float DefaultCycleSeconds = 24f * 60f;
        public const float DefaultStartHour = 9f;

        /// <summary>Midi, en part de cycle.</summary>
        public const float Noon = 0.5f;

        private readonly double _cycleSeconds;
        private double _timeOfDay;

        public GameClock(float cycleSeconds = DefaultCycleSeconds, float startHour = DefaultStartHour)
        {
            if (!(cycleSeconds > 0f) || float.IsInfinity(cycleSeconds))
            {
                throw new ArgumentOutOfRangeException(nameof(cycleSeconds));
            }

            _cycleSeconds = cycleSeconds;
            Restore(startHour / 24f);
        }

        /// <summary>Jour permanent : l'heure se fige et l'éclairage reste celui de midi.</summary>
        public bool PermanentDay { get; set; }

        /// <summary>Moment du cycle dans [0 ; 1[, 0 = minuit. C'est la valeur à sauvegarder.</summary>
        public float TimeOfDay
        {
            get
            {
                var value = (float)_timeOfDay;
                return value < 1f ? value : 0f;
            }
        }

        /// <summary>Moment à utiliser pour l'éclairage, midi en jour permanent.</summary>
        public float LightingTime => PermanentDay ? Noon : TimeOfDay;

        public float Hour => TimeOfDay * 24f;

        public void Tick(float deltaSeconds)
        {
            if (PermanentDay || !(deltaSeconds > 0f) || float.IsInfinity(deltaSeconds))
            {
                return;
            }

            _timeOfDay = Wrap(_timeOfDay + deltaSeconds / _cycleSeconds);
        }

        /// <summary>Restaure une valeur sauvegardée ; une valeur illisible ramène à l'heure de départ par défaut.</summary>
        public void Restore(float timeOfDay)
        {
            var valid = !float.IsNaN(timeOfDay) && !float.IsInfinity(timeOfDay);
            _timeOfDay = Wrap(valid ? timeOfDay : DefaultStartHour / 24d);
        }

        private static double Wrap(double value) => value - Math.Floor(value);
    }
}
