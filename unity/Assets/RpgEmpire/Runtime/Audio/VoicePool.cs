using System;

namespace RpgEmpire.Runtime.Audio
{
    /// <summary>
    /// Attribue un nombre fixe de voix. À la limite d'un événement, sa voix la plus ancienne est reprise ;
    /// si toute la réserve est occupée, la plus ancienne de toutes.
    /// </summary>
    public sealed class VoicePool
    {
        private const int Free = -1;

        private readonly int[] _event;
        private readonly double[] _start;
        private readonly double[] _end;
        private readonly double[] _lastTrigger;
        private double _now;

        public VoicePool(int voiceCount, int eventCount)
        {
            if (voiceCount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(voiceCount));
            }

            _event = new int[voiceCount];
            _start = new double[voiceCount];
            _end = new double[voiceCount];
            _lastTrigger = new double[eventCount];
            Array.Fill(_event, Free);
            Array.Fill(_lastTrigger, double.NegativeInfinity);
        }

        public void Tick(float deltaSeconds)
        {
            _now += deltaSeconds;
            for (int i = 0; i < _event.Length; i++)
            {
                if (_event[i] != Free && _now >= _end[i])
                {
                    _event[i] = Free;
                }
            }
        }

        /// <summary>Vrai si l'événement respecte son délai minimal.</summary>
        public bool CanTrigger(int eventIndex, float minInterval) =>
            minInterval <= 0f || _now - _lastTrigger[eventIndex] >= minInterval;

        /// <summary>Réserve une voix pour la durée donnée et renvoie son indice.</summary>
        public int Acquire(int eventIndex, int maxVoices, float duration)
        {
            int free = -1;
            int oldest = 0;
            int oldestSame = -1;
            int same = 0;

            for (int i = 0; i < _event.Length; i++)
            {
                if (_event[i] == Free)
                {
                    if (free < 0)
                    {
                        free = i;
                    }

                    continue;
                }

                if (_event[oldest] == Free || _start[i] < _start[oldest])
                {
                    oldest = i;
                }

                if (_event[i] == eventIndex)
                {
                    same++;
                    if (oldestSame < 0 || _start[i] < _start[oldestSame])
                    {
                        oldestSame = i;
                    }
                }
            }

            int voice = same >= maxVoices ? oldestSame : free >= 0 ? free : oldest;
            _event[voice] = eventIndex;
            _start[voice] = _now;
            _end[voice] = _now + duration;
            _lastTrigger[eventIndex] = _now;
            return voice;
        }

        public void Clear() => Array.Fill(_event, Free);

        public bool IsActive(int voice) => _event[voice] != Free;

        public bool IsPlaying(int voice, int eventIndex) => _event[voice] == eventIndex;

        /// <summary>Temps restant avant la fin de la voix, en secondes ; 0 si elle est libre.</summary>
        public float Remaining(int voice) =>
            _event[voice] == Free ? 0f : (float)Math.Max(0.0, _end[voice] - _now);

        /// <summary>Avance la fin d'une voix occupée, sans jamais la retarder.</summary>
        public void EndWithin(int voice, float seconds) => _end[voice] = Math.Min(_end[voice], _now + seconds);
    }
}
