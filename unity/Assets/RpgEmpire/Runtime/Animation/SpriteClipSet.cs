using System;
using System.Collections.Generic;

namespace RpgEmpire.Runtime.Animation
{
    /// <summary>Clips d'un personnage, partagés entre ses instances.</summary>
    public sealed class SpriteClipSet
    {
        private readonly SpriteClip[] _clips;
        private readonly Dictionary<string, int> _indices;

        /// <param name="restartOnTurn">
        /// Vrai si l'animation repart à zéro quand le personnage se tourne (joueur). Les monstres
        /// gardent leur phase.
        /// </param>
        public SpriteClipSet(IReadOnlyList<SpriteClip> clips, bool restartOnTurn)
        {
            if (clips == null || clips.Count == 0)
            {
                throw new ArgumentException("Aucun clip.", nameof(clips));
            }

            RestartOnTurn = restartOnTurn;
            _clips = new SpriteClip[clips.Count];
            _indices = new Dictionary<string, int>(clips.Count, StringComparer.Ordinal);
            for (int i = 0; i < clips.Count; i++)
            {
                _clips[i] = clips[i];
                _indices.Add(clips[i].Id, i);
            }
        }

        public bool RestartOnTurn { get; }

        public int Count => _clips.Length;

        public SpriteClip this[int index] => _clips[index];

        public bool Contains(string? clipId) => clipId != null && _indices.ContainsKey(clipId);

        public int IndexOf(string clipId)
        {
            if (_indices.TryGetValue(clipId, out int index))
            {
                return index;
            }

            throw new ArgumentException($"Clip inconnu : {clipId}", nameof(clipId));
        }
    }
}
