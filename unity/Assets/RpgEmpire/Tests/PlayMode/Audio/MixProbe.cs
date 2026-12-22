using System;
using UnityEngine;

namespace RpgEmpire.Tests.PlayMode.Audio
{
    /// <summary>
    /// Crête du son qui lui arrive sur l'objet de l'AudioListener. Elle le rend muet ensuite : rien ne sort des
    /// haut-parleurs.
    /// </summary>
    internal sealed class MixProbe : MonoBehaviour
    {
        // Le fil audio écrit, le test lit et remet à zéro.
        private readonly object _gate = new object();
        private float _peak;

        /// <summary>Plus forte valeur absolue depuis <see cref="Restart"/>.</summary>
        public float Peak
        {
            get
            {
                lock (_gate)
                {
                    return _peak;
                }
            }
        }

        public void Restart()
        {
            lock (_gate)
            {
                _peak = 0f;
            }
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            float peak = 0f;
            foreach (float sample in data)
            {
                peak = Math.Max(peak, Math.Abs(sample));
            }

            lock (_gate)
            {
                _peak = Math.Max(_peak, peak);
            }

            Array.Clear(data, 0, data.Length);
        }
    }
}
