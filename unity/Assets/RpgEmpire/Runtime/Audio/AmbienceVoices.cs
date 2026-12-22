using System;

namespace RpgEmpire.Runtime.Audio
{
    /// <summary>
    /// Répartit les voix d'une ambiance entre ses émetteurs. Un émetteur garde sa voix tant qu'il est audible :
    /// comme le gain part de 0 en entrant à portée, rien ne claque ni ne redémarre en marchant.
    /// </summary>
    public sealed class AmbienceVoices
    {
        public const int None = -1;

        private readonly float[] _x;
        private readonly float[] _l;
        private readonly float _near;
        private readonly float _far;
        private readonly int[] _emitterOf;
        private readonly float[] _gain;
        private readonly float[] _pan;

        public AmbienceVoices(float[] x, float[] l, float near, float far, int voiceCount)
        {
            if (x.Length != l.Length)
            {
                throw new ArgumentException("Autant d'abscisses que d'ordonnées attendues.", nameof(l));
            }

            _x = x;
            _l = l;
            _near = near;
            _far = far;
            _emitterOf = new int[voiceCount];
            _gain = new float[voiceCount];
            _pan = new float[voiceCount];
            Array.Fill(_emitterOf, None);
        }

        public int VoiceCount => _emitterOf.Length;

        /// <summary>Émetteur joué par la voix, ou <see cref="None"/>.</summary>
        public int EmitterOf(int voice) => _emitterOf[voice];

        public float Gain(int voice) => _gain[voice];

        public float Pan(int voice) => _pan[voice];

        public void Update(float listenerX, float listenerL)
        {
            for (int v = 0; v < _emitterOf.Length; v++)
            {
                int e = _emitterOf[v];
                if (e != None && !Apply(v, e, listenerX, listenerL))
                {
                    _emitterOf[v] = None;
                }
            }

            for (int v = 0; v < _emitterOf.Length; v++)
            {
                if (_emitterOf[v] == None)
                {
                    int e = LoudestUnassigned(listenerX, listenerL);
                    if (e == None)
                    {
                        return;
                    }

                    _emitterOf[v] = e;
                    Apply(v, e, listenerX, listenerL);
                }
            }
        }

        private bool Apply(int voice, int emitter, float listenerX, float listenerL)
        {
            _gain[voice] = GainOf(emitter, listenerX, listenerL);
            _pan[voice] = AudioRules.Pan(_x[emitter] - listenerX);
            return _gain[voice] > 0f;
        }

        private int LoudestUnassigned(float listenerX, float listenerL)
        {
            int best = None;
            float bestGain = 0f;
            for (int e = 0; e < _x.Length; e++)
            {
                float gain = GainOf(e, listenerX, listenerL);
                if (gain > bestGain && Array.IndexOf(_emitterOf, e) < 0)
                {
                    best = e;
                    bestGain = gain;
                }
            }

            return best;
        }

        private float GainOf(int emitter, float listenerX, float listenerL) =>
            AudioRules.Attenuation(_x[emitter] - listenerX, _l[emitter] - listenerL, _near, _far);
    }
}
