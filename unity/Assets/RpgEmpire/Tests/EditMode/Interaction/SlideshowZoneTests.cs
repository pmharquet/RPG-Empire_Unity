#nullable enable

using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Runtime.Interaction;

namespace RpgEmpire.Tests.EditMode.Interaction
{
    /// <summary>
    /// Zone du diaporama (PPT-01) : aux pieds du joueur, le carré x 172,917 à 173,917 et L 52,208 à 53,208, bords
    /// compris comme Rectangle.contains de LibGDX.
    /// </summary>
    public sealed class SlideshowZoneTests
    {
        private const float Left = 8300f;
        private const float Right = 8348f;
        private const float Bottom = 2530f - 24f;
        private const float Top = 2578f - 24f;
        private const float CenterX = (Left + Right) / 2f;
        private const float CenterY = (Bottom + Top) / 2f;

        /// <summary>Un dixième de pixel.</summary>
        private const float Step = 0.1f;

        private static InteractionSelector NewSelector() => new InteractionSelector(
            InteractionPlaces.CreateTargets(new NpcDefinition[0], new HerbPatches(new HerbSpot[0])));

        [TestCase(Left, Bottom)]
        [TestCase(Right, Bottom)]
        [TestCase(Left, Top)]
        [TestCase(Right, Top)]
        [TestCase(Left, CenterY)]
        [TestCase(Right, CenterY)]
        [TestCase(CenterX, Bottom)]
        [TestCase(CenterX, Top)]
        [TestCase(CenterX, CenterY)]
        public void Dedans_BordsCompris(float x, float y)
        {
            Assert.That(NewSelector().Select(MapPosition.FromPixels(x, y))?.Kind, Is.EqualTo(InteractionKind.Slideshow));
        }

        [TestCase(Left - Step, CenterY)]
        [TestCase(Right + Step, CenterY)]
        [TestCase(CenterX, Bottom - Step)]
        [TestCase(CenterX, Top + Step)]
        [TestCase(Left - Step, Bottom)]
        [TestCase(Left, Bottom - Step)]
        [TestCase(Right + Step, Bottom)]
        [TestCase(Right, Bottom - Step)]
        [TestCase(Left - Step, Top)]
        [TestCase(Left, Top + Step)]
        [TestCase(Right + Step, Top)]
        [TestCase(Right, Top + Step)]
        public void JusteDehors_EnEntrantCommeEnSortant(float x, float y)
        {
            MapPosition outside = MapPosition.FromPixels(x, y);
            Assert.That(NewSelector().Select(outside), Is.Null, "en entrant");

            InteractionSelector selector = NewSelector();
            Assert.That(selector.Select(MapPosition.FromPixels(CenterX, CenterY)), Is.Not.Null);
            Assert.That(selector.Select(outside), Is.Null, "en sortant");
        }
    }
}
