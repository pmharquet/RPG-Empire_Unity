using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using RpgEmpire.Domain.World;
using UnityEngine;

namespace RpgEmpire.Tests.PlayMode.World.Collisions
{
    /// <summary>Lit le calque « collision » de la carte du jeu Java, sans dépendre de l'import Tiled.</summary>
    internal static class TmxCollisions
    {
        public static CollisionMap Load()
        {
            string path = Path.Combine(Application.dataPath, "..", "..", "assets", "rpg-map.tmx");
            XElement root = XDocument.Load(path).Root!;
            var builder = new CollisionMapBuilder(
                new MapCoordinates((int)root.Attribute("width"), (int)root.Attribute("height")));

            IEnumerable<XElement> objects = root.Elements("objectgroup")
                .Single(layer => (string)layer.Attribute("name") == "collision")
                .Elements("object");
            foreach (XElement item in objects)
            {
                var id = (int)item.Attribute("id");
                var x = (double)item.Attribute("x");
                var y = (double)item.Attribute("y");
                double width = (double?)item.Attribute("width") ?? 0;
                double height = (double?)item.Attribute("height") ?? 0;
                if (item.Element("polygon") is XElement polygon)
                {
                    builder.AddPolygon(id, x, y, ParsePoints((string)polygon.Attribute("points")));
                }
                else if (item.Element("ellipse") != null)
                {
                    builder.AddEllipse(id, x, y, width, height);
                }
                else
                {
                    builder.AddRectangle(id, x, y, width, height);
                }
            }

            return builder.Build();
        }

        private static IEnumerable<(double X, double Y)> ParsePoints(string points) => points
            .Split(' ')
            .Select(pair => pair.Split(','))
            .Select(pair => (Parse(pair[0]), Parse(pair[1])));

        private static double Parse(string value) => double.Parse(value, CultureInfo.InvariantCulture);
    }
}
