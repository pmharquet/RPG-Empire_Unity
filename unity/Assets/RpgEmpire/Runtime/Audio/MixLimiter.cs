using UnityEngine;

namespace RpgEmpire.Runtime.Audio
{
    /// <summary>
    /// Empêche le mixage final de saturer. Posé par <see cref="AudioRoot"/> à côté de l'AudioListener : Unity y fait
    /// passer tout le son du jeu.
    /// </summary>
    [RequireComponent(typeof(AudioListener))]
    public sealed class MixLimiter : MonoBehaviour
    {
        private PeakLimiter? _limiter;

        private void Awake() => _limiter = new PeakLimiter(AudioSettings.outputSampleRate);

        // Appelé par le fil audio d'Unity.
        private void OnAudioFilterRead(float[] data, int channels) => _limiter?.Process(data, channels);
    }
}
