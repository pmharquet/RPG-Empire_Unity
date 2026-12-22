using System;
using System.IO;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Domain.Save;
using RpgEmpire.Domain.World;
using RpgEmpire.Editor.Sprites;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Data;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Npc;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RpgEmpire.Editor.Capture
{
    /// <summary>
    /// Monstres, PNJ et joueur tels que GameWorld les pose au début d'une partie, immobiles sur leur première image.
    /// </summary>
    internal static class CaptureCharacters
    {
        private const string Materials = "Assets/RpgEmpire/Content/World/";

        /// <summary>Plus grand que la carte : tous les monstres sont affichés, quelle que soit la vue.</summary>
        private const float Everywhere = 1000f;

        public static GameObject Create(IWorldMap map)
        {
            var root = new GameObject("Capture Characters");
            try
            {
                Fill(root, map);
                return root;
            }
            catch
            {
                // Des personnages à moitié créés resteraient sur les vues du décor seul.
                Object.DestroyImmediate(root);
                throw;
            }
        }

        private static void Fill(GameObject root, IWorldMap map)
        {
            CharacterSpriteLibrary sprites = CharacterSpriteImporter.LoadLibrary();
            Material shadow = LoadMaterial("ground-shadow.mat");
            GameDatabase database = GameDatabase.Load(ReadData());

            // Sans joueur à viser et sans temps qui passe, les monstres restent où ils apparaissent. Rien n'est libéré :
            // Destroy est réservé au mode Play, et l'éditeur se ferme après les captures.
            var health = new MonsterMaterials(
                shadow, LoadMaterial("monster-health-frame.mat"), LoadMaterial("monster-health-gauge.mat"));
            var monsters = new MonsterSystem(
                database.Monsters,
                map.Monsters,
                map.Collisions,
                new PlayerMonsterTarget(new Health(1), (_, _) => 0),
                (_, _) => false,
                new SeededRandom(0),
                new CharacterMonsterSprites(sprites, health, map.Ground, root.transform),
                new TileVector(Everywhere, Everywhere));
            monsters.Render(0f, 0f, new MapPosition(0f, 0f));

            foreach (NpcDefinition npc in database.CopyNpcs())
            {
                Add<NpcView>(root, npc.Id).Initialize(
                    npc, sprites.Get(npc.Id), shadow, map.Ground.HeightAt(new MapPosition(npc.X, npc.Y)));
            }

            SavePosition start = NewGame.SpawnPosition;
            MapPosition feet = new MapPosition(start.X, start.Line).SnappedToPixel();
            CharacterSpriteRenderer player = Add<CharacterSpriteRenderer>(root, "Player");
            player.Initialize(sprites.Get("player"));
            player.transform.position = WorldProjection.ToWorld(feet, map.Ground.HeightAt(feet));
            _ = new CharacterVisual(player, shadow);
        }

        private static T Add<T>(GameObject root, string name)
            where T : Component
        {
            var child = new GameObject(name);
            child.transform.SetParent(root.transform, false);
            return child.AddComponent<T>();
        }

        private static Material LoadMaterial(string file)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(Materials + file);
            return material != null
                ? material
                : throw new InvalidOperationException($"Matériau introuvable : {Materials}{file}.");
        }

        private static GameDataSources ReadData() => new GameDataSources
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
        };

        private static string Read(string name) =>
            File.ReadAllText(Path.Combine(Application.dataPath, $"RpgEmpire/Data/{name}.json"));
    }
}
