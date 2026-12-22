using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Tests.EditMode.MonstersRuntime;
using RpgEmpire.Tests.EditMode.World;

namespace RpgEmpire.Tests.EditMode.Reference
{
    /// <summary>Joue un essai avec notre monstre, sur la vraie carte, face au joueur enregistré.</summary>
    internal sealed class MonsterReplay
    {
        private const float PixelsPerTile = 48f;

        /// <summary>Du centre du sprite du joueur au centre de sa boîte, puis à ses pieds, en pixels.</summary>
        private const float PlayerBoxOffset = 14f;
        private const float PlayerFeetOffset = 24f;

        private static readonly TileVector CameraSize = new TileVector(20f, 11.25f);

        private readonly MonsterCatalog _catalog;

        /// <param name="speedFactor">1,02 rend les monstres 2 % trop rapides.</param>
        public MonsterReplay(float speedFactor = 1f)
        {
            string path = TmxTestMap.FindInRepository("unity/Assets/RpgEmpire/Data/monsters.json");
            MonsterCatalogData data = JsonConvert.DeserializeObject<MonsterCatalogData>(File.ReadAllText(path))!;
            foreach (MonsterData monster in data.Monsters)
            {
                monster.Speed *= speedFactor;
            }

            _catalog = new MonsterCatalog(data);
        }

        public MonsterMeasures Play(MonsterTrial trial)
        {
            TileVector toBoxCenter = BoxCenterOf(trial.Species);
            TileVector start = trial.Start + toBoxCenter;
            var target = new FakeTarget();
            var simulation = new MonsterSimulation(
                _catalog,
                new[] { new MonsterSpawn(trial.Species, start * (1f / PixelsPerTile)) },
                TmxTestMap.Instance.Collisions,
                target,
                (monster, damage) => false,
                new SeededRandom());

            int image = 0;
            var strikes = new List<(int Image, int Damage)>();
            target.OnHit = () => strikes.Add((image, target.Hits[target.Hits.Count - 1]));
            var path = new List<TileVector>(trial.Images);
            for (; image < trial.Images; image++)
            {
                ActorSample player = trial.Player.Samples[image];
                target.BoxCenter = new TileVector(player.X, player.Y - PlayerBoxOffset) * (1f / PixelsPerTile);
                var camera = new TileVector(player.X, player.Y - PlayerFeetOffset) * (1f / PixelsPerTile);
                simulation.Step(camera, CameraSize);
                path.Add((simulation.Actors[0].Position * PixelsPerTile) - toBoxCenter);
            }

            return new MonsterMeasures(trial.Start, path, strikes);
        }

        /// <summary>Du coin de la case Java au centre de la boîte de collision.</summary>
        private static TileVector BoxCenterOf(string species) =>
            new TileVector(32f, species.StartsWith("rabbit", StringComparison.Ordinal) ? 32f : 48f);

        /// <summary>Même tirage à chaque passage.</summary>
        private sealed class SeededRandom : IRandom
        {
            private readonly Random _random = new Random(1);

            public double NextDouble() => _random.NextDouble();

            public int Next(int minInclusive, int maxExclusive) => _random.Next(minInclusive, maxExclusive);
        }
    }
}
