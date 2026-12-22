using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.Data;
using RpgEmpire.Runtime.Input;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.World;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RpgEmpire.Runtime.App
{
    /// <summary>
    /// Monde d'une partie : crée et relie décor, joueur, PNJ, monstres, caméra et soleil. Une partie chargée ou
    /// recommencée en crée un autre.
    /// </summary>
    public sealed class GameWorld : IDisposable
    {
        private static readonly TileVector ImageSize = new TileVector(
            WorldCamera.ImageWidth / (float)MapPosition.PixelsPerTile,
            WorldCamera.ImageHeight / (float)MapPosition.PixelsPerTile);

        private readonly GameObject _root;
        private readonly GameSession _session;
        private readonly IWorldMap _map;
        private readonly WorldScene _scene;
        private readonly CharacterMonsterSprites _monsterSprites;
        private readonly WorldSimulation _simulation;

        /// <param name="area">Partie de la carte à créer, dont le joueur ne peut sortir ; null pour toute la carte.</param>
        public GameWorld(
            GameDatabase database,
            GameSession session,
            IWorldMap map,
            TileArea? area,
            WorldScene scene,
            WorldServices services)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _map = map;
            _scene = scene;
            _root = new GameObject("World");

            Decor = CreateGroup("Decor");
            map.CreateDecor(Decor, area);

            // Joueur et monstres se visent l'un l'autre : la cible est créée vide, puis reçoit le joueur.
            var target = new PlayerMonsterTarget(session.Health, services.DamagePlayer);
            _monsterSprites = new CharacterMonsterSprites(
                scene.Sprites,
                new MonsterMaterials(scene.Shadow, scene.HealthFrame, scene.HealthGauge),
                map.Ground,
                CreateGroup("Monsters"));
            Monsters = new MonsterSystem(
                database.Monsters,
                map.Monsters.Where(spawn => IsShown(FeetOf(spawn, database.Monsters), area)).ToArray(),
                map.Collisions,
                target,
                session.DamageMonster,
                services.Random,
                _monsterSprites,
                ImageSize);
            Player = CreatePlayer(area);
            target.Player = Player.Simulation;
            _simulation = new WorldSimulation(
                session,
                Player.Simulation,
                Monsters.Simulation,
                new InputCommands(services.Input, Player.Simulation, database.Combat.Sets.Count),
                ImageSize);
            session.PlayerDied += OnPlayerDied;

            Interactions = InteractionsRoot.Create(
                _root.transform,
                database.CopyNpcs().Where(npc => IsShown(new MapPosition(npc.X, npc.Y), area)).ToArray(),
                database.Dialogues,
                services.Herbs,
                session.Inventory,
                scene.Sprites,
                scene.Shadow,
                scene.PromptFont,
                map.Ground,
                services.Input,
                () => new MapPosition(Player.Simulation.Position.X, Player.Simulation.Position.Y),
                services.Conversations,
                services.Outcomes);

            // Première image juste avant même le premier Tick.
            Monsters.Render(0f, 0f, Player.CameraFocus);
            scene.Sun.Bind(session.Clock);
            scene.Camera.Follow(Player.CameraFocus);
        }

        /// <summary>Parent des blocs de la carte, volumes d'ombre compris.</summary>
        public Transform Decor { get; }

        /// <summary>Avancée de l'affichage entre les deux derniers pas, de 0 à 1.</summary>
        public float Alpha => _simulation.Alpha;

        public PlayerActor Player { get; }

        public MonsterSystem Monsters { get; }

        public InteractionsRoot Interactions { get; }

        /// <summary>
        /// Une image, après la lecture des entrées et avant l'interface. L'ordre compte : l'affichage suit la
        /// simulation, et la caméra suit le joueur dans la même image.
        /// </summary>
        /// <param name="advances">
        /// Faux en pause ou sous un écran : rien ne bouge, mais l'invite F et les effets des coups s'effacent.
        /// </param>
        public void Tick(float deltaSeconds, bool advances)
        {
            if (advances)
            {
                _simulation.Tick(deltaSeconds);
                Player.Render(deltaSeconds, _simulation.Alpha);
                Monsters.Render(deltaSeconds, _simulation.Alpha, Player.CameraFocus);
            }
            else
            {
                _simulation.DropInput();
                Player.StopEffects();
                Monsters.StopEffects();
            }

            Interactions.Tick(deltaSeconds);
            _scene.Camera.Follow(Player.CameraFocus);
        }

        public void Dispose()
        {
            _session.PlayerDied -= OnPlayerDied;

            // Quand la scène se ferme, Unity a pu détruire le monde, donc ses monstres, avant cet appel.
            if (_root != null)
            {
                Monsters.Dispose();
            }

            _monsterSprites.Dispose();
            Object.Destroy(_root);
        }

        private static bool IsShown(MapPosition position, TileArea? area) => area?.Contains(position) ?? true;

        /// <summary>La carte donne le coin de l'image d'un monstre, pas ses pieds.</summary>
        private MapPosition FeetOf(MonsterSpawn spawn, MonsterCatalog catalog)
        {
            TileVector feet = spawn.Position + _monsterSprites.FeetOffsetOf(catalog.Get(spawn.TypeId).Id);
            return new MapPosition(feet.X, feet.Y);
        }

        private void OnPlayerDied(PlayerDied death) => Monsters.Simulation.ResetAll();

        private Transform CreateGroup(string name)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(_root.transform, false);
            return group;
        }

        private PlayerActor CreatePlayer(TileArea? area)
        {
            var obstacles = new MapObstacles(_map.Collisions);
            IPlayerObstacles walls = area is TileArea shown ? new AreaObstacles(obstacles, shown) : obstacles;
            PlayerSimulation simulation = SessionPlayer.Create(_session, walls, obstacles, Monsters.Targets);

            CharacterSpriteRenderer sprite = new GameObject("Player").AddComponent<CharacterSpriteRenderer>();
            sprite.transform.SetParent(_root.transform, false);
            sprite.Initialize(_scene.Sprites.Get("player"));
            PlayerActor player = sprite.gameObject.AddComponent<PlayerActor>();
            player.Initialize(
                simulation,
                _map.Ground,
                new CharacterVisual(sprite, _scene.Shadow),
                new ArrowPool(_scene.Sprites.Get(WorldSpriteIds.Arrow), _root.transform));
            return player;
        }
    }
}
