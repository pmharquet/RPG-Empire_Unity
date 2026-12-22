using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Player;

namespace RpgEmpire.Tests.EditMode.MonstersRuntime
{
    internal static class Maps
    {
        /// <summary>Carte en texte : « # » bloque la tuile, première ligne en haut.</summary>
        public static CollisionMap FromRows(params string[] rows)
        {
            var walls = new List<CollisionShape>();
            for (int y = 0; y < rows.Length; y++)
            {
                for (int x = 0; x < rows[0].Length; x++)
                {
                    if (rows[rows.Length - 1 - y][x] == '#')
                    {
                        walls.Add(new RectangleShape(TileRect.FromBounds(x, y, x + 1, y + 1)));
                    }
                }
            }

            return new CollisionMap(TileRect.FromBounds(0, 0, rows[0].Length, rows.Length), walls);
        }

        public static CollisionMap Open(int size) =>
            new CollisionMap(TileRect.FromBounds(0, 0, size, size), new CollisionShape[0]);
    }

    /// <summary>Hasard dicté : errance figée et butin choisi.</summary>
    internal sealed class FixedRandom : IRandom
    {
        public double Value { get; set; } = 0.99;

        public double NextDouble() => Value;

        public int Next(int minInclusive, int maxExclusive) => 0;
    }

    internal sealed class FakeTarget : IMonsterTarget
    {
        public static readonly TileVector Far = new TileVector(1000f, 1000f);

        public TileVector BoxCenter { get; set; } = Far;

        public TileVector BoxSize { get; set; } = new TileVector(0.625f, 0.4167f);

        public bool IsAlive { get; set; } = true;

        public List<int> Hits { get; } = new List<int>();

        public Action? OnHit { get; set; }

        public void TakeHit(int rawDamage, TileVector attackerCenter)
        {
            Hits.Add(rawDamage);
            OnHit?.Invoke();
        }
    }

    /// <summary>Simulation montée sur une petite carte, avec une caméra qui voit tout par défaut.</summary>
    internal sealed class Stage
    {
        public static readonly MonsterCatalog Catalog = LoadCatalog();

        public Stage(CollisionMap map, params MonsterSpawn[] spawns)
            : this(map, new FixedRandom(), spawns)
        {
        }

        public Stage(CollisionMap map, IRandom random, params MonsterSpawn[] spawns)
        {
            Map = map;
            Spawns = spawns;
            Simulation = new MonsterSimulation(
                Catalog, spawns, map, Target, (monster, damage) => monster.ApplyDamage(damage, Loot), random);
        }

        public CollisionMap Map { get; }

        public IReadOnlyList<MonsterSpawn> Spawns { get; }

        public FakeTarget Target { get; } = new FakeTarget();

        /// <summary>Butin de tous les morts.</summary>
        public List<LootDrop> Loot { get; } = new List<LootDrop>();

        public MonsterSimulation Simulation { get; }

        public TileVector Camera { get; set; } = new TileVector(10f, 10f);

        public TileVector CameraSize { get; set; } = new TileVector(60f, 60f);

        public MonsterActor this[int id] => Simulation.Actors[id];

        public static MonsterSpawn At(string typeId, float x, float y) =>
            new MonsterSpawn(typeId, new TileVector(x, y));

        public void Step() => Simulation.Step(Camera, CameraSize);

        public void Run(float seconds, Action? check = null)
        {
            int steps = (int)Math.Round(seconds / FixedStepClock.StepSeconds);
            for (int i = 0; i < steps; i++)
            {
                Step();
                check?.Invoke();
            }
        }

        public bool RunUntil(Func<bool> condition, float maxSeconds)
        {
            int steps = (int)Math.Round(maxSeconds / FixedStepClock.StepSeconds);
            for (int i = 0; i < steps && !condition(); i++)
            {
                Step();
            }

            return condition();
        }

        public bool IsInWall(MonsterActor actor)
        {
            TileVector size = actor.Definition.BoxSize;
            const float Slack = 2f * Footprint.Slack;
            return Map.IsBlocked(TileRect.FromCenter(
                actor.Position.X, actor.Position.Y, size.X - Slack, size.Y - Slack));
        }

        /// <summary>Vrai si le joueur et un monstre vivant se recouvrent de plus d'un quart de pixel.</summary>
        public bool TouchesPlayer()
        {
            const float Tolerance = 0.25f / 48f;
            foreach (MonsterActor actor in Simulation.Actors)
            {
                TileVector size = (actor.Definition.BoxSize + Target.BoxSize) * 0.5f;
                TileVector offset = actor.Position - Target.BoxCenter;
                if (actor.IsAlive
                    && MathF.Abs(offset.X) < size.X - Tolerance
                    && MathF.Abs(offset.Y) < size.Y - Tolerance)
                {
                    return true;
                }
            }

            return false;
        }

        private static MonsterCatalog LoadCatalog([CallerFilePath] string source = "")
        {
            string path = Path.Combine(Path.GetDirectoryName(source)!, "..", "..", "..", "Data", "monsters.json");
            return new MonsterCatalog(JsonConvert.DeserializeObject<MonsterCatalogData>(File.ReadAllText(path))!);
        }
    }
}
