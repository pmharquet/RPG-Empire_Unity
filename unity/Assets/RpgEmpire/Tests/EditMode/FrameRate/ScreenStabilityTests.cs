using System;
using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.World;
using RpgEmpire.Tests.EditMode.MonstersRuntime;
using Vector2 = UnityEngine.Vector2;

namespace RpgEmpire.Tests.EditMode.FrameRate
{
    /// <summary>
    /// Position à l'écran, en pixels de l'image du monde, du joueur et d'un point fixe du décor, image par image. La
    /// caméra vise le centre du sprite, calé sur la même grille : voir <c>WorldCamera.Follow</c>.
    /// </summary>
    public sealed class ScreenStabilityTests
    {
        private static readonly MapPosition Tree = new MapPosition(61f, 59f);

        [Test]
        public void MovingPlayer_DoesNotShake(
            [Values(60, 144, 240)] int fps,
            [Range(0, 7)] int direction,
            [Values(false, true)] bool run)
        {
            (int x, int row) = Frames.Direction(direction);

            // Départ hors de la grille de pixels, comme en jeu.
            var world = new WorldReplay(Maps.Open(120), new TileVector(60.0137f, 60.0071f), new FixedRandom());
            var shown = new List<Vector2>();
            var smooth = new List<Vector2>();
            InputScript script = new InputScript().Hold(0d, 4d, x, row, run);
            world.Play(script, Frames.Cut(fps, 3d), _ =>
            {
                MapPosition feet = PlayerPlacement.OnPixelGrid(world.Smooth);
                MapPosition camera = PlayerPlacement.CameraFocus(feet).SnappedToPixel();

                // Le joueur reste au milieu de l'image, au pixel près.
                Vector2 player = OnScreen(feet, camera);
                Assert.That(player.x, Is.EqualTo(0f).Within(0.01f));
                Assert.That(player.y, Is.EqualTo(-24f).Within(0.01f));

                shown.Add(OnScreen(Tree, camera));
                smooth.Add(new Vector2(world.Smooth.X, world.Smooth.Y) * MapPosition.PixelsPerTile);
            });

            float worst = 0f;
            for (int i = 1; i < shown.Count; i++)
            {
                // Le décor défile à l'inverse du joueur, avec au plus un pixel d'écart : l'arrondi.
                Vector2 scroll = shown[i] - shown[i - 1];
                Vector2 expected = smooth[i - 1] - smooth[i];
                worst = Math.Max(worst, Math.Max(Math.Abs(scroll.x - expected.x), Math.Abs(scroll.y - expected.y)));

                // Jamais en arrière : ce serait un tremblement.
                Assert.That(scroll.x * x, Is.LessThan(0.01f), $"recul horizontal à l'image {i}");
                Assert.That(scroll.y * row, Is.LessThan(0.01f), $"recul vertical à l'image {i}");
            }

            TestContext.WriteLine($"écart maximal du défilement : {worst:0.000} px");
            Assert.That(worst, Is.LessThanOrEqualTo(1.01f));
        }

        private static Vector2 OnScreen(MapPosition point, MapPosition camera) => new Vector2(
            (point.X - camera.X) * MapPosition.PixelsPerTile, (point.Row - camera.Row) * MapPosition.PixelsPerTile);
    }
}
