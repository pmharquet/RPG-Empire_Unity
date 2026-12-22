using System;
using UnityEngine;

namespace RpgEmpire.Runtime.Audio
{
    /// <summary>
    /// Tous les clips cités par Data/audio.json, à référencer une fois dans la composition.
    /// Un nouveau son se range dans Content/Audio/Clips et s'ajoute à Content/Audio/AudioClips.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "RPG Empire/Catalogue de sons", fileName = "AudioClips")]
    public sealed class AudioClipCatalog : ScriptableObject
    {
        [SerializeField] private AudioClip[] _clips = Array.Empty<AudioClip>();

        /// <param name="name">Nom du fichier, sans extension.</param>
        /// <returns>Null si le clip n'est pas référencé.</returns>
        public AudioClip? Find(string name)
        {
            foreach (AudioClip clip in _clips)
            {
                // Une référence perdue reste dans la liste, à null.
                if (clip != null && clip.name == name)
                {
                    return clip;
                }
            }

            return null;
        }
    }
}
