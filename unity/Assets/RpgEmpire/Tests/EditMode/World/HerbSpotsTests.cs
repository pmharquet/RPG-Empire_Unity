using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Xml;
using System.Xml.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.World
{
    /// <summary>Emplacements proposés dans Data/herbs.json.</summary>
    public class HerbSpotsTests
    {
        private static readonly List<XElement> Herbs = Load();

        private static IEnumerable<TilePoint> Points => Herbs.Select(PointOf);

        [Test]
        public void DouzeHerbes_SixParZone_IdentifiantsUniques()
        {
            Assert.That(Herbs.Count, Is.EqualTo(12));
            Assert.That(Herbs.Select(herb => (string?)herb.Element("id")), Is.Unique);
            Assert.That(Herbs.Select(herb => (string?)herb.Element("itemId")), Is.All.EqualTo("herbe-soin"));
            Assert.That(Herbs.Count(herb => (string?)herb.Element("zone") == "Forêt"), Is.EqualTo(6));
            Assert.That(Herbs.Count(herb => (string?)herb.Element("zone") == "Plaine"), Is.EqualTo(6));
        }

        [Test]
        public void ChaqueHerbe_DansSaZone_HorsDesMurs_EtAtteignable()
        {
            foreach (XElement herb in Herbs)
            {
                string? id = (string?)herb.Element("id");
                TilePoint point = PointOf(herb);

                Assert.That(TmxTestMap.Instance.Zones.FindAt(point)?.Name, Is.EqualTo((string?)herb.Element("zone")), id);
                Assert.That(TmxTestMap.Instance.Collisions.IsBlocked(TileRect.FromCenter(point.X, point.L, 1, 1)), Is.False, id);
                Assert.That(
                    AccessibilityTests.FromSpawn.Any(position => Footprint.Player.At(position).Contains(point)), Is.True, id + " : le joueur doit pouvoir marcher dessus");
            }
        }

        [Test]
        public void Herbes_EspaceesDAuMoinsCinqTuiles()
        {
            TilePoint[] points = Points.ToArray();
            for (int i = 0; i < points.Length; i++)
            {
                for (int j = i + 1; j < points.Length; j++)
                {
                    Assert.That(points[i].DistanceTo(points[j]), Is.GreaterThanOrEqualTo(5), $"{points[i]} et {points[j]}");
                }
            }
        }

        private static TilePoint PointOf(XElement herb) =>
            new TilePoint((double)herb.Element("x")!, (double)herb.Element("l")!);

        // Lecteur JSON du framework : ces tests ne dépendent d'aucun paquet.
        private static List<XElement> Load()
        {
            byte[] json = File.ReadAllBytes(TmxTestMap.FindInRepository("unity/Assets/RpgEmpire/Data/herbs.json"));
            using (XmlDictionaryReader reader = JsonReaderWriterFactory.CreateJsonReader(json, XmlDictionaryReaderQuotas.Max))
            {
                return XElement.Load(reader).Element("herbs")!.Elements().ToList();
            }
        }
    }
}
