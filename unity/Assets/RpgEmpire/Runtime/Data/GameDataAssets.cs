using System;
using UnityEngine;

namespace RpgEmpire.Runtime.Data
{
    /// <summary>Fichiers de Data/ référencés par la scène, un par source de <see cref="GameDataSources"/>.</summary>
    [Serializable]
    public sealed class GameDataAssets
    {
        [SerializeField] private TextAsset _items = null!;
        [SerializeField] private TextAsset _shop = null!;
        [SerializeField] private TextAsset _quests = null!;
        [SerializeField] private TextAsset _newGame = null!;
        [SerializeField] private TextAsset _npcs = null!;
        [SerializeField] private TextAsset _monsters = null!;
        [SerializeField] private TextAsset _herbs = null!;
        [SerializeField] private TextAsset _dialogues = null!;
        [SerializeField] private TextAsset _weapons = null!;

        /// <summary>Textes pour <see cref="GameDatabase.Load"/>, qui nomme en une fois tous les fichiers absents.</summary>
        public GameDataSources Read() => new GameDataSources
        {
            Items = TextOf(_items),
            Shop = TextOf(_shop),
            Quests = TextOf(_quests),
            NewGame = TextOf(_newGame),
            Npcs = TextOf(_npcs),
            Monsters = TextOf(_monsters),
            Herbs = TextOf(_herbs),
            Dialogues = TextOf(_dialogues),
            Weapons = TextOf(_weapons)
        };

        private static string? TextOf(TextAsset file) => file != null ? file.text : null;
    }
}
