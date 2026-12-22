using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Data;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Player;

namespace RpgEmpire.Tests.EditMode.FrameRate
{
    /// <summary>
    /// Une partie sans scène, avec les vraies données : <see cref="WorldSimulation"/> l'avance image par image, comme
    /// dans <c>GameWorld.Tick</c>.
    /// </summary>
    internal sealed class WorldReplay : IPlayerCommands
    {
        /// <summary>
        /// Temps déjà entamé quand le scénario commence. Sans lui, un appui tombe pile sur la limite d'un pas, et
        /// l'arrondi de 1/144 s le sert un pas plus tôt.
        /// </summary>
        public const float Phase = 0.001f;

        private static readonly GameDatabase Database = LoadDatabase();
        private static readonly TileVector ViewSize = new TileVector(20f, 11.25f);

        private readonly WorldSimulation _simulation;
        private PlayerInput _input;

        public WorldReplay(CollisionMap map, TileVector start, IRandom random, params MonsterSpawn[] spawns)
        {
            Session = GameSession.StartNew(
                Database.CreateDefinitions(new ZoneMap(new Zone[0])), "Test", Guid.Empty);
            Session.MoveTo(start);

            var target = new PlayerMonsterTarget(Session.Health, Session.DamagePlayer);
            Monsters = new MonsterSimulation(Database.Monsters, spawns, map, target, Session.DamageMonster, random);
            var obstacles = new MapObstacles(map);
            Player = SessionPlayer.Create(Session, obstacles, obstacles, new MonsterTargets(Monsters));
            target.Player = Player;
            _simulation = new WorldSimulation(Session, Player, Monsters, this, ViewSize);

            Session.PlayerDied += _ => Monsters.ResetAll();
            Session.PlayerDied += _ => Deaths++;
            Session.Health.Damaged += lost => HitsTaken.Add(lost);
            Monsters.Damaged += (_, lost) => HitsDealt.Add(lost);
            Player.AttackStarted += _ => AttacksStarted++;
            Tick(Phase, default);
        }

        public GameSession Session { get; }

        public PlayerSimulation Player { get; }

        public MonsterSimulation Monsters { get; }

        /// <summary>PV perdus par le joueur, coup par coup.</summary>
        public List<int> HitsTaken { get; } = new List<int>();

        /// <summary>PV perdus par les monstres, coup par coup.</summary>
        public List<int> HitsDealt { get; } = new List<int>();

        public int AttacksStarted { get; private set; }

        public int Deaths { get; private set; }

        /// <summary>Position lissée, avant le calage sur les pixels.</summary>
        public TileVector Smooth => Player.PositionAt(_simulation.Alpha);

        /// <summary>Rejoue un scénario, image par image.</summary>
        /// <param name="check">Appelé après chaque image, avec sa fin.</param>
        public WorldReplay Play(InputScript script, IEnumerable<Frame> frames, Action<double>? check = null)
        {
            foreach (Frame frame in frames)
            {
                Tick(frame.Delta, script.Read(frame));
                check?.Invoke(frame.End);
            }

            return this;
        }

        public void Tick(float deltaSeconds, PlayerInput input)
        {
            _input = input;
            _simulation.Tick(deltaSeconds);
        }

        /// <summary>Le monde s'arrête : pause ou écran ouvert.</summary>
        public void Stop() => _simulation.DropInput();

        PlayerInput IPlayerCommands.Read() => _input;

        private static GameDatabase LoadDatabase([CallerFilePath] string source = "")
        {
            string folder = Path.Combine(Path.GetDirectoryName(source)!, "..", "..", "..", "Data");
            string Read(string name) => File.ReadAllText(Path.Combine(folder, name + ".json"));
            return GameDatabase.Load(new GameDataSources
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
        }
    }
}
