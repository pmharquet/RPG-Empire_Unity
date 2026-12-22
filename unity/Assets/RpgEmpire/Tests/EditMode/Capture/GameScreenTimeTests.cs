using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using RpgEmpire.Editor.Capture;
using RpgEmpire.Tiled;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Capture
{
    /// <summary>L'instant où <see cref="GameScreenArranger"/> fige le jeu.</summary>
    public sealed class GameScreenTimeTests
    {
        [TestCase(0.0)]
        [TestCase(0.05)]
        [TestCase(0.0563)]
        [TestCase(4.79)]
        [TestCase(123.4567)]
        public void NextStep_ReachesTheFrozenInstant_WithinOneCycle(double start)
        {
            double time = start;
            int frames = 0;
            for (float step; (step = GameScreenArranger.NextStep(time)) > 0f; frames++)
            {
                Assert.That(step, Is.LessThanOrEqualTo(GameScreenArranger.StepSeconds));
                Assert.That(frames, Is.LessThan(100));
                time += step;
            }

            Assert.That(
                time % GameScreenArranger.TileCycleSeconds,
                Is.EqualTo(GameScreenArranger.FrozenAtSeconds).Within(0.005));
        }

        [Test]
        public void FrozenInstant_ShowsTheFirstFrameOfEveryAnimatedTile()
        {
            TileAnimation[] animations = new TiledReader().ReadMap(MapPath())
                .Tilesets.SelectMany(tileset => tileset.Tileset.Animations.Values).ToArray();

            Assert.That(animations, Is.Not.Empty);
            foreach (TileAnimation animation in animations)
            {
                Assert.That((int)(GameScreenArranger.TileCycleSeconds * 1000) % animation.TotalDurationMs, Is.Zero);
                Assert.That(
                    GameScreenArranger.FrozenAtSeconds * 1000,
                    Is.InRange(10, animation.Frames[0].DurationMs - 10));
            }
        }

        // Compilé par Unity, le chemin source est relatif.
        private static string MapPath([CallerFilePath] string source = "")
        {
            string assets = Path.IsPathRooted(source)
                ? Path.Combine(Path.GetDirectoryName(source)!, "../../../..")
                : Application.dataPath;
            return Path.GetFullPath(Path.Combine(assets, "../../assets/rpg-map.tmx"));
        }
    }
}
