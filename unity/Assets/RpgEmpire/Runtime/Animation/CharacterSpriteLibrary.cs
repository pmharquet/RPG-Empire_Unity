using System;
using System.Collections.Generic;
using UnityEngine;

namespace RpgEmpire.Runtime.Animation
{
    /// <summary>
    /// Tous les personnages et petits objets du monde, à référencer une fois dans la composition. Généré par
    /// CharacterSpriteImporter.
    /// </summary>
    public sealed class CharacterSpriteLibrary : ScriptableObject
    {
        [SerializeField] private CharacterSpriteAsset[] _characters = null!;

        public IReadOnlyList<CharacterSpriteAsset> Characters => _characters;

        /// <param name="id">Identifiant de monstre ou de PNJ, « player », ou <see cref="WorldSpriteIds"/>.</param>
        public CharacterSpriteAsset Get(string id)
        {
            foreach (CharacterSpriteAsset character in _characters)
            {
                if (character.CharacterId == id)
                {
                    return character;
                }
            }

            throw new ArgumentException($"Sprite inconnu : {id}", nameof(id));
        }

        /// <summary>Remplit l'asset ; réservé à l'import.</summary>
        public void SetData(CharacterSpriteAsset[] characters) => _characters = characters;
    }
}
