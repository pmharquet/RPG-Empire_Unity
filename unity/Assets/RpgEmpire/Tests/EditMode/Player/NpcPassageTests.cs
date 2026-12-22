#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Tests.EditMode.World;

namespace RpgEmpire.Tests.EditMode.Player
{
    /// <summary>JOU-07: the player code ignores the NPCs, but the map puts an obstacle under each of them.</summary>
    public sealed class NpcPassageTests
    {
        // Running, 5 px per step.
        private static readonly TileVector StepUp = new TileVector(0f, 5f / 48f);
        private const int StepsToTheNpc = 10;

        private static readonly MapObstacles Walls = new MapObstacles(TmxTestMap.Instance.Collisions);

        private static IEnumerable<TestCaseData> Npcs() =>
            JObject.Parse(File.ReadAllText(Path.Combine(SourceFolder(), "../../../Data/npcs.json")))["npcs"]!
                .Select(npc => new TestCaseData(new TileVector((float)npc["x"]!, (float)npc["y"]!)).SetName("Player_IsStoppedBy_" + npc["id"]));

        /// <summary>From below, the side that is free for all twelve NPCs.</summary>
        [TestCaseSource(nameof(Npcs))]
        public void Player_IsStoppedByTheNpc(TileVector npc)
        {
            TileVector start = npc - (StepUp * StepsToTheNpc);
            TileVector position = start;
            Assert.That(Walls.IsBlocked(PlayerBody.At(start)), Is.False, "départ libre");

            for (int i = 0; i < 2 * StepsToTheNpc; i++)
            {
                position = PlayerMotion.Move(position, StepUp, Walls, Array.Empty<ArrowTarget>());
            }

            Assert.That(position.Y, Is.GreaterThan(start.Y).And.LessThan(npc.Y));
        }

        private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
    }
}
