using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Runtime.Audio;
using UnityEngine;
using UnityEngine.Video;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Lit les sources de la scène. Elles sont cherchées à chaque image : un son ajouté hors du service audio doit
    /// s'entendre aussi.
    /// </summary>
    internal sealed class SceneSounds : ISoundView
    {
        public float Now => Time.unscaledTime;

        public bool HasListener
        {
            get
            {
                AudioListener[] listeners = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
                return listeners.Length == 1 && listeners[0].isActiveAndEnabled;
            }
        }

        public bool IsFullVolume
        {
            get
            {
                AudioService service = Object.FindAnyObjectByType<AudioService>();
                return service.MasterVolume >= 1f && service.EffectsVolume >= 1f && service.AmbienceVolume >= 1f;
            }
        }

        public float VideoSeconds
        {
            get
            {
                VideoPlayer video = Object.FindAnyObjectByType<VideoPlayer>();
                return video != null ? (float)video.time : -1f;
            }
        }

        public IReadOnlyList<SoundSource> Sources =>
            Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Select(Read).ToArray();

        private static SoundSource Read(AudioSource source)
        {
            AudioClip clip = source.clip;
            if (clip == null)
            {
                return new SoundSource(source.GetInstanceID(), string.Empty, source.isPlaying, false, 0f, 1f, 0f, 0f);
            }

            return new SoundSource(
                source.GetInstanceID(), clip.name, source.isPlaying && !source.mute, source.loop, source.volume,
                source.pitch, source.timeSamples / (float)clip.frequency, clip.length);
        }
    }
}
