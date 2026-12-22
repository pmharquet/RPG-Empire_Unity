using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Tests.EditMode.World;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace RpgEmpire.Tests.EditMode.MonstersRuntime
{
    /// <summary>Les 143 monstres sur la vraie carte, assets/rpg-map.tmx.</summary>
    public sealed class RealMapMonsterTests
    {
        private static readonly TileVector ScreenSize = new TileVector(20f, 11.25f);

        [Test]
        public void EveryMonster_StandsOnFreeGround()
        {
            Stage stage = CreateStage();

            Assert.That(stage.Simulation.Actors.Count, Is.EqualTo(143));
            foreach (MonsterActor actor in stage.Simulation.Actors)
            {
                float moved = actor.SpawnPosition.DistanceTo(stage.Spawns[actor.Id].Position);
                Assert.That(moved, Is.LessThan(1f), $"{actor.Definition.Id} {actor.Id} est loin de son point");
            }

            MonsterCrowdTests.AssertOutsideWalls(stage);
        }

        [Test]
        public void EveryMonster_StaysOutOfWallsWhileThePlayerRunsAround()
        {
            Stage stage = CreateStage();
            stage.Camera = new TileVector(100f, 100f);
            stage.CameraSize = new TileVector(200f, 200f);
            foreach (MonsterActor prey in stage.Simulation.Actors.Where(actor => actor.Id % 12 == 0).ToArray())
            {
                // Le joueur tourne autour de monstres répartis sur toute la carte.
                for (int i = 0; i < 300; i++)
                {
                    float angle = i * 0.02f;
                    stage.Target.BoxCenter = prey.SpawnPosition
                        + (new TileVector(MathF.Cos(angle), MathF.Sin(angle)) * 3f);
                    stage.Step();
                }

                MonsterCrowdTests.AssertOutsideWalls(stage);
            }

            Assert.That(stage.Simulation.Actors.Sum(actor => actor.AttackCount), Is.GreaterThan(0));
        }

        // Cas relevé sur la vraie carte : poussé par ses voisins, l'ogre entrait dans l'obstacle rond d'un arrondi.
        [Test]
        public void PushedMonster_StaysOutOfWalls()
        {
            var stage = new Stage(
                TmxTestMap.Instance.Collisions,
                new SeededRandom(1),
                Stage.At("ogre", 15.3133545f, 173.924942f),
                Stage.At("goblin", 15.9344568f, 174.226151f),
                Stage.At("orc", 15.5129967f, 174.539841f))
            {
                Camera = new TileVector(15.3133497f, 173.924927f),
            };
            stage.Target.BoxCenter = new TileVector(102.606377f, 15.6361856f);

            stage.Run(0.5f, () => MonsterCrowdTests.AssertOutsideWalls(stage));
        }

        [Test]
        public void Frame_DoesNotAllocate()
        {
            Stage stage = CreateStage();
            stage.CameraSize = ScreenSize;
            MonsterActor goblin = stage.Simulation.Actors.First(actor => actor.Definition.Id == "goblin");
            stage.Camera = goblin.SpawnPosition;
            stage.Target.BoxCenter = goblin.SpawnPosition + new TileVector(2f, 0f);
            stage.Target.Hits.Capacity = 10000;
            stage.Run(5f);

            // Le compteur de .NET rend toujours 0 dans l'éditeur : celui d'Unity est le seul à compter.
            Assert.That(() => stage.Run(20f), Is.Not.AllocatingGCMemory());
        }

        private static Stage CreateStage()
        {
            TmxTestMap map = TmxTestMap.Instance;
            Dictionary<string, TileVector> offsets = ReadFeetOffsets();
            var spawns = new List<MonsterSpawn>();
            foreach (TmxObject mob in map.Mobs)
            {
                RpgEmpire.Domain.World.TilePoint point = map.Coordinates.FromTiled(mob.X, mob.Y);
                string typeId = Stage.Catalog.Get(mob.Name).Id;
                spawns.Add(new MonsterSpawn(typeId, new TileVector((float)point.X, (float)point.L) + offsets[typeId]));
            }

            return new Stage(map.Collisions, new SeededRandom(1), spawns.ToArray());
        }

        private static Dictionary<string, TileVector> ReadFeetOffsets()
        {
            string path = TmxTestMap.FindInRepository("unity/Assets/RpgEmpire/Data/animations.json");
            return JObject.Parse(File.ReadAllText(path))["characters"]!
                .Where(character => (string?)character["kind"] == "monster")
                .ToDictionary(character => (string)character["id"]!, character => ToVector(character["feetOffset"]!));
        }

        private static TileVector ToVector(JToken pair) => new TileVector((float)pair[0]!, (float)pair[1]!);
    }
}
