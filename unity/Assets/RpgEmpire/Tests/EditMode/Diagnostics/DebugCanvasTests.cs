using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.Diagnostics;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Diagnostics
{
    public sealed class DebugCanvasTests
    {
        private DebugCanvas _canvas = null!;

        [SetUp]
        public void SetUp()
        {
            _canvas = new DebugCanvas();
            _canvas.Begin(new MapArea(10f, 20f, 20f, 10f));
        }

        [Test]
        public void Shapes_OutsideTheView_AreIgnored()
        {
            _canvas.Rectangle(new MapArea(0f, 0f, 5f, 5f), DebugPalette.Collision);
            _canvas.Ellipse(new MapArea(50f, 20f, 5f, 5f), DebugPalette.Collision);
            _canvas.Line(new MapPosition(0f, 0f), new MapPosition(5f, 40f), DebugPalette.Path);
            _canvas.Label("loin", new MapPosition(31f, 25f), DebugPalette.Text);
            _canvas.Chunk("loin", new Bounds(new Vector3(100f, 0f, 25f), Vector3.one));

            Assert.That(_canvas.Lines.Count, Is.Zero);
            Assert.That(_canvas.Labels, Is.Empty);
        }

        [Test]
        public void Label_IsPlacedInImagePixels_FromTheTopLeft()
        {
            _canvas.Label("texte", new MapPosition(11f, 29f), DebugPalette.Text);

            Vector2 pixel = _canvas.Labels.Single().Pixel;
            Assert.That(pixel.x, Is.EqualTo(48f));
            Assert.That(pixel.y, Is.EqualTo(48f - 12f));
        }

        [Test]
        public void Actor_ShowsBodyDirectionAndTexts()
        {
            _canvas.Actor(new DebugActor(
                "m7", "Gobelin", new MapPosition(15f, 25f), new MapArea(14.5f, 25f, 1f, 1f), 1f, 0f, 40, 50));

            Assert.That(_canvas.Lines.Count, Is.EqualTo(10));
            Assert.That(_canvas.Lines.Vertices[8].Color, Is.EqualTo(DebugPalette.Direction));
            Assert.That(_canvas.Lines.Vertices[9].Position.x, Is.EqualTo(15f + (50f / 48f)).Within(1e-4f));
            Assert.That(
                _canvas.Labels.Select(label => label.Text),
                Is.EqualTo(new[] { "X: 15.00 Y: 25.00", "Health: 40/50", "Name: Gobelin [m7]" }));
        }

        /// <summary>DBG-01 : RED, YELLOW, ORANGE et WHITE de libGDX, dans l'ordre de DebugRenderer.</summary>
        [Test]
        public void Colors_AreThoseOfTheJavaGame()
        {
            var red = new Color32(255, 0, 0, 255);
            var yellow = new Color32(255, 255, 0, 255);
            var orange = new Color32(255, 165, 0, 255);
            var white = new Color32(255, 255, 255, 255);

            _canvas.Actor(new DebugActor(
                "m7", "Gobelin", new MapPosition(15f, 25f), new MapArea(14.5f, 25f, 1f, 1f), 1f, 0f, 40, 50));
            Assert.That(LineColors().Take(8), Is.All.EqualTo(red), "collision");
            Assert.That(LineColors().Skip(8), Is.EqualTo(new[] { yellow, yellow }), "direction");
            Assert.That(_canvas.Labels.Select(label => label.Color), Is.EqualTo(new[] { white, white, white }));

            _canvas.Begin(_canvas.View);
            _canvas.Attack("ONE_SLASH1", 10, new MapArea(14f, 24f, 2f, 1f));
            Assert.That(LineColors().Length, Is.EqualTo(8));
            Assert.That(LineColors(), Is.All.EqualTo(orange), "attaque");
            Assert.That(_canvas.Labels.Single().Color, Is.EqualTo(white));

            Color32[] LineColors() =>
                _canvas.Lines.Vertices.Take(_canvas.Lines.Count).Select(vertex => vertex.Color).ToArray();
        }

        [Test]
        public void Path_And_ClosedPolygon_HaveOneSegmentPerSide()
        {
            var points = new[] { new MapPosition(12f, 22f), new MapPosition(14f, 22f), new MapPosition(14f, 24f) };
            _canvas.Path(points);
            Assert.That(_canvas.Lines.Count, Is.EqualTo(4));

            _canvas.Polyline(points, DebugPalette.Collision, closed: true);
            Assert.That(_canvas.Lines.Count, Is.EqualTo(10));
        }

        [Test]
        public void Chunk_DrawsTheTwelveEdgesOfItsBox()
        {
            _canvas.Chunk("bloc", new Bounds(new Vector3(20f, 1f, 24f), new Vector3(4f, 2f, 4f)));

            var edges = Enumerable.Range(0, _canvas.Lines.Count / 2)
                .Select(i => (From: _canvas.Lines.Vertices[2 * i].Position, To: _canvas.Lines.Vertices[(2 * i) + 1].Position))
                .ToArray();
            Assert.That(edges.Distinct().Count(), Is.EqualTo(12));
            Assert.That(edges.Select(edge => (edge.To - edge.From).magnitude).OrderBy(length => length),
                Is.EqualTo(new[] { 2f, 2f, 2f, 2f, 4f, 4f, 4f, 4f, 4f, 4f, 4f, 4f }));
        }

        [Test]
        public void Lamp_ShowsItsHaloAsSeenByTheCamera()
        {
            // À 2 tuiles au-dessus de la ligne 23, elle s'affiche sur la ligne 25.
            _canvas.Lamp("lampe-1", new Vector3(20f, 2f, 23f), 2f, 12.34f, 0.5f);

            DebugVertex[] halo = _canvas.Lines.Vertices.Take(_canvas.Lines.Count).ToArray();
            Assert.That(halo.Max(vertex => vertex.Position.x), Is.EqualTo(22f).Within(1e-4f));
            Assert.That(halo.Max(vertex => vertex.Position.z), Is.EqualTo(25f + (2f * Mathf.Sqrt(2f))).Within(1e-4f));
            Assert.That(_canvas.Labels.Single().Text, Is.EqualTo("lampe-1 : 12.3, ombre 50 %"));
        }

        [Test]
        public void GroundHeights_LabelOnlyWhereTheHeightChanges()
        {
            _canvas.GroundHeights(new Plateau());

            // Plateau de 3×2 tuiles : 6 cases, plus les 2 à sa droite et les 3 au-dessus, où le sol redescend.
            Assert.That(_canvas.Lines.Count, Is.EqualTo(11 * 8));
            Assert.That(_canvas.Labels.Count(label => label.Text == "2.5"), Is.EqualTo(4));
            Assert.That(_canvas.Labels.Count(label => label.Text == "0"), Is.EqualTo(5));
        }

        [Test]
        public void Begin_ClearsThePreviousImage_AndKeepsTheBuffer()
        {
            for (int i = 0; i < 3000; i++)
            {
                _canvas.Line(new MapPosition(12f, 22f), new MapPosition(13f, 22f), DebugPalette.Path);
            }

            DebugVertex[] buffer = _canvas.Lines.Vertices;
            _canvas.Begin(_canvas.View);

            Assert.That(buffer.Length, Is.EqualTo(8192));
            Assert.That(_canvas.Lines.Count, Is.Zero);
            Assert.That(_canvas.Lines.Vertices, Is.SameAs(buffer));
        }

        private sealed class Plateau : IDebugGround
        {
            public float HeightAt(MapPosition position) =>
                position.X > 15f && position.X < 18f && position.Row > 22f && position.Row < 24f ? 2.5f : 0f;
        }
    }
}
