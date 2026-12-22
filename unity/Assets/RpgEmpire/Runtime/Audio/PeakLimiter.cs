using System;

namespace RpgEmpire.Runtime.Audio
{
    /// <summary>
    /// Limiteur de crête : retarde le son de 2 ms pour baisser le gain avant une crête, puis le remonte en douceur.
    /// Sous <see cref="Ceiling"/>, le son ressort intact. Aucune allocation après la construction.
    /// </summary>
    public sealed class PeakLimiter
    {
        /// <summary>Crête maximale en sortie : -0,3 dBFS.</summary>
        public const float Ceiling = 0.966f;

        private const int MaxChannels = 8;
        private const float LookaheadSeconds = 0.002f;
        private const float ReleaseSeconds = 0.08f;

        private readonly int _length;
        private readonly double _release;
        private readonly float[] _delayed;
        private readonly double[] _needed;
        private readonly double[] _held;
        private double _heldSum;
        private double _lastHeld = 1.0;
        private int _cursor;
        private int _framesToWatch;

        public PeakLimiter(int sampleRate)
        {
            if (sampleRate <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(sampleRate));
            }

            _length = Math.Max(1, (int)(sampleRate * LookaheadSeconds));
            _release = 1.0 - Math.Exp(-1.0 / (sampleRate * ReleaseSeconds));
            _delayed = new float[_length * MaxChannels];
            _needed = new double[_length];
            _held = new double[_length];
            Array.Fill(_needed, 1.0);
            Array.Fill(_held, 1.0);
            _heldSum = _length;
        }

        /// <summary>Retard ajouté, en images audio.</summary>
        public int Latency => _length - 1;

        /// <summary>Traite sur place un bloc entrelacé, de taille quelconque.</summary>
        public void Process(float[] data, int channels)
        {
            if (channels < 1 || channels > MaxChannels)
            {
                return;
            }

            for (int start = 0; start + channels <= data.Length; start += channels)
            {
                double gain = NextGain(PeakOf(data, start, channels));

                // L'image la plus ancienne suit celle qui vient d'être écrite.
                int oldest = (_cursor + 1) % _length;
                for (int c = 0; c < channels; c++)
                {
                    float input = data[start + c];
                    _delayed[(_cursor * MaxChannels) + c] = input;
                    double output = _delayed[(oldest * MaxChannels) + c] * gain;
                    data[start + c] = (float)Math.Max(-Ceiling, Math.Min(Ceiling, output));
                }

                _cursor = oldest;
            }
        }

        private static float PeakOf(float[] data, int start, int channels)
        {
            float peak = 0f;
            for (int c = 0; c < channels; c++)
            {
                peak = Math.Max(peak, Math.Abs(data[start + c]));
            }

            return peak;
        }

        /// <summary>
        /// Gain de l'image qui sort. C'est la moyenne des gains tenus pendant le retard, et chacun d'eux couvre déjà
        /// cette image : la moyenne descend en pente douce et ne dépasse jamais le gain qu'il lui faut.
        /// </summary>
        private double NextGain(float peak)
        {
            double needed = peak > Ceiling ? Ceiling / peak : 1.0;
            _needed[_cursor] = needed;
            if (needed < 1.0)
            {
                _framesToWatch = _length;
            }

            double lowest = 1.0;
            if (_framesToWatch > 0)
            {
                _framesToWatch--;
                foreach (double value in _needed)
                {
                    lowest = Math.Min(lowest, value);
                }
            }

            _lastHeld = Math.Min(lowest, _lastHeld + ((1.0 - _lastHeld) * _release));
            _heldSum += _lastHeld - _held[_cursor];
            _held[_cursor] = _lastHeld;
            return Math.Min(1.0, _heldSum / _length);
        }
    }
}
