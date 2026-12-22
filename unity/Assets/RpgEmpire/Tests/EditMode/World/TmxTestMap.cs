using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.World
{
    /// <summary>Mini-lecteur des calques d'objets de rpg-map.tmx, propre à ces tests.</summary>
    internal sealed class TmxTestMap
    {
        private static readonly Lazy<TmxTestMap> Shared = new Lazy<TmxTestMap>(Load);

        private TmxTestMap(XElement root)
        {
            Coordinates = new MapCoordinates((int)root.Attribute("width")!, (int)root.Attribute("height")!);
            CollisionObjects = ReadLayer(root, "collision");
            Mobs = ReadLayer(root, "mob");

            Builder = new CollisionMapBuilder(Coordinates);
            foreach (TmxObject item in CollisionObjects)
            {
                switch (item.Kind)
                {
                    case "ellipse":
                        Builder.AddEllipse(item.Id, item.X, item.Y, item.Width, item.Height);
                        break;
                    case "polygon":
                        Builder.AddPolygon(item.Id, item.X, item.Y, item.Points);
                        break;
                    default:
                        Builder.AddRectangle(item.Id, item.X, item.Y, item.Width, item.Height);
                        break;
                }
            }

            Collisions = Builder.Build();
            Zones = new ZoneMap(ReadLayer(root, "zone").Select(zone => new Zone(zone.Name, Outline(zone))));
        }

        public static TmxTestMap Instance => Shared.Value;

        public MapCoordinates Coordinates { get; }

        public IReadOnlyList<TmxObject> CollisionObjects { get; }

        public IReadOnlyList<TmxObject> Mobs { get; }

        public CollisionMapBuilder Builder { get; }

        public CollisionMap Collisions { get; }

        public ZoneMap Zones { get; }

        public TilePoint[] Outline(TmxObject item) =>
            item.Points.Select(p => Coordinates.FromTiled(item.X + p.X, item.Y + p.Y)).ToArray();

        /// <summary>Cherche un fichier du dépôt en remontant depuis ce source, puis depuis le dossier courant.</summary>
        public static string FindInRepository(string relativePath, [CallerFilePath] string source = "")
        {
            foreach (string? start in new[] { Path.GetDirectoryName(source), Directory.GetCurrentDirectory() })
            {
                if (string.IsNullOrEmpty(start))
                {
                    continue;
                }

                for (DirectoryInfo? folder = new DirectoryInfo(start); folder != null; folder = folder.Parent)
                {
                    string candidate = Path.Combine(folder.FullName, relativePath);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }

            throw new FileNotFoundException("Fichier du dépôt introuvable.", relativePath);
        }

        private static TmxTestMap Load() =>
            new TmxTestMap(XDocument.Load(FindInRepository("assets/rpg-map.tmx")).Root!);

        private static List<TmxObject> ReadLayer(XElement root, string name) => root
            .Elements("objectgroup")
            .Single(layer => (string?)layer.Attribute("name") == name)
            .Elements("object")
            .Select(element => new TmxObject(element))
            .ToList();
    }

    internal sealed class TmxObject
    {
        public TmxObject(XElement element)
        {
            Id = (int)element.Attribute("id")!;
            Name = (string?)element.Attribute("name") ?? string.Empty;
            X = (double)element.Attribute("x")!;
            Y = (double)element.Attribute("y")!;
            Width = (double?)element.Attribute("width") ?? 0;
            Height = (double?)element.Attribute("height") ?? 0;
            Kind = element.Elements().Select(child => child.Name.LocalName).FirstOrDefault() ?? "rectangle";
            Points = ((string?)element.Element("polygon")?.Attribute("points") ?? string.Empty)
                .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(pair => pair.Split(','))
                .Select(pair => (Parse(pair[0]), Parse(pair[1])))
                .ToArray();
        }

        public int Id { get; }

        public string Name { get; }

        public string Kind { get; }

        public double X { get; }

        public double Y { get; }

        public double Width { get; }

        public double Height { get; }

        public (double X, double Y)[] Points { get; }

        private static double Parse(string value) => double.Parse(value, CultureInfo.InvariantCulture);
    }
}
