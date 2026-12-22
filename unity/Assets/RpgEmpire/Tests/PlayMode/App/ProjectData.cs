using System;
using System.IO;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Data;
using RpgEmpire.Runtime.World;
using UnityEngine;

namespace RpgEmpire.Tests.PlayMode.App
{
    /// <summary>Vraies données du jeu, lues dans le dossier Data du projet.</summary>
    internal static class ProjectData
    {
        public static GameDatabase LoadDatabase() => GameDatabase.Load(new GameDataSources
        {
            Items = Read("items"),
            Shop = Read("shop"),
            Quests = Read("quests"),
            NewGame = Read("new-game"),
            Npcs = Read("npcs"),
            Monsters = Read("monsters"),
            Herbs = Read("herbs"),
            Dialogues = Read("dialogues"),
            Weapons = Read("weapons"),
        });

        public static GameSession StartGame(GameDatabase database, ZoneMap zones) =>
            GameSession.StartNew(database.CreateDefinitions(zones), "Test", Guid.Empty);

        /// <summary>La carte importée, celle du jeu.</summary>
        public static ImportedWorldMap LoadMap()
        {
            WorldMapAsset asset = LoadContent<WorldMapAsset>("Map/World.worldmap");
            return new ImportedWorldMap(asset.Objects.text, asset.Ground.bytes, asset.Meshes);
        }

        /// <summary>Ressource importée, chemin relatif à Content.</summary>
        public static T LoadContent<T>(string path)
            where T : UnityEngine.Object
        {
#if UNITY_EDITOR
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<T>($"Assets/RpgEmpire/Content/{path}");
            return asset != null ? asset : throw new FileNotFoundException($"Ressource absente ou mal importée : {path}");
#else
            throw new NotSupportedException("Ces tests se lancent dans l'éditeur.");
#endif
        }

        /// <summary>Texte d'un fichier de données, nom sans extension.</summary>
        public static string Read(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, $"RpgEmpire/Data/{file}.json"));
    }
}
