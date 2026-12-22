using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.Monsters
{
    /// <summary>Carte en texte : « # » bloque, première ligne en haut. Tout l'extérieur est bloqué.</summary>
    internal sealed class TextGrid : IWalkabilityGrid
    {
        private readonly string[] _rows;

        public TextGrid(params string[] rows)
        {
            _rows = rows;
        }

        public static TextGrid Open(int width, int height)
        {
            var rows = new string[height];
            Array.Fill(rows, new string('.', width));
            return new TextGrid(rows);
        }

        public bool IsWalkable(int x, int y) =>
            y >= 0 && y < _rows.Length && x >= 0 && x < _rows[0].Length && _rows[_rows.Length - 1 - y][x] != '#';
    }

    /// <summary>Hasard dicté pour les probabilités, pseudo-aléatoire à graine fixe sinon.</summary>
    internal sealed class ScriptedRandom : IRandom
    {
        private readonly Random _random = new Random(1234);

        public double? Fixed { get; set; }

        public double NextDouble() => Fixed ?? _random.NextDouble();

        public int Next(int minInclusive, int maxExclusive) => _random.Next(minInclusive, maxExclusive);
    }

    internal static class MonsterTestKit
    {
        public const float Step = 1f / 60f;

        public static MonsterCatalogData LoadData([CallerFilePath] string thisFile = "")
        {
            string path = Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "..", "Data", "monsters.json");
            return JsonConvert.DeserializeObject<MonsterCatalogData>(File.ReadAllText(path))!;
        }

        public static MonsterCatalog LoadCatalog() => new MonsterCatalog(LoadData());
    }

    /// <summary>Un monstre, un joueur et une carte ; applique les intentions comme le fera le moteur.</summary>
    internal sealed class Arena
    {
        private static readonly MonsterCatalog Catalog = MonsterTestKit.LoadCatalog();

        public Arena(string monsterId, IWalkabilityGrid grid, TileVector spawn)
        {
            Grid = grid;
            Monster = new Monster(Catalog.Get(monsterId), Catalog.Ai, spawn, new PathFinder(grid), Random);
            Position = Monster.SpawnPosition;
            Camera = spawn;
        }

        public IWalkabilityGrid Grid { get; }

        public ScriptedRandom Random { get; } = new ScriptedRandom();

        public Monster Monster { get; }

        public TileVector Position { get; set; }

        public TileVector Player { get; set; } = new TileVector(1000f, 1000f);

        public TileVector PlayerVelocity { get; set; }

        public bool PlayerAlive { get; set; } = true;

        public TileVector Camera { get; set; }

        public TileVector CameraSize { get; set; } = new TileVector(60f, 60f);

        /// <summary>Le monstre est retenu par un obstacle que la grille ignore.</summary>
        public bool IsHeld { get; set; }

        public float Time { get; private set; }

        public int TotalDamage { get; private set; }

        public List<float> AttackTimes { get; } = new List<float>();

        public List<MonsterState> States { get; } = new List<MonsterState>();

        public float Gap => Frame.GapTo(Position, Monster.Definition.BoxSize);

        private MonsterFrame Frame => new MonsterFrame(
            Player, new TileVector(0.625f, 0.4167f), PlayerAlive, Camera, CameraSize, Catalog.Ai.ActiveMargin);

        public MonsterIntent Tick(float delta = MonsterTestKit.Step)
        {
            MonsterIntent intent = Monster.Tick(delta, Position, Frame);
            Time += delta;
            TotalDamage += intent.Damage;
            if (intent.AttackStarted)
            {
                AttackTimes.Add(Time);
            }

            if (States.Count == 0 || States[States.Count - 1] != Monster.State)
            {
                States.Add(Monster.State);
            }

            if (intent.Respawned)
            {
                Position = Monster.Position;
            }
            else if (!IsHeld)
            {
                Position += intent.Velocity * delta;
            }

            Player += PlayerVelocity * delta;
            return intent;
        }

        public void Run(float seconds, Action<MonsterIntent>? check = null)
        {
            int steps = (int)Math.Round(seconds / MonsterTestKit.Step);
            for (int i = 0; i < steps; i++)
            {
                MonsterIntent intent = Tick();
                check?.Invoke(intent);
            }
        }

        public bool RunUntil(Func<bool> condition, float maxSeconds)
        {
            for (float elapsed = 0f; elapsed < maxSeconds; elapsed += MonsterTestKit.Step)
            {
                if (condition())
                {
                    return true;
                }

                Tick();
            }

            return condition();
        }

        /// <summary>Vrai si la boîte réelle du monstre mord d'au moins deux pixels sur une tuile bloquée.</summary>
        public bool IsInsideWall()
        {
            const float Margin = 2f / 48f;
            TileVector half = Monster.Definition.BoxSize * 0.5f;
            for (int y = Footprint.TileOf(Position.Y - half.Y + Margin); y <= Footprint.TileOf(Position.Y + half.Y - Margin); y++)
            {
                for (int x = Footprint.TileOf(Position.X - half.X + Margin); x <= Footprint.TileOf(Position.X + half.X - Margin); x++)
                {
                    if (!Grid.IsWalkable(x, y))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
