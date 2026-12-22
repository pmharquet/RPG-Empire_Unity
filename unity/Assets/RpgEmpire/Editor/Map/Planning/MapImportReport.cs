using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Tiled;

namespace RpgEmpire.Editor.Map.Planning
{
    /// <summary>Bilan d'import, sans date ni durée pour rester identique d'une exécution à l'autre.</summary>
    public sealed class MapImportReport
    {
        private static readonly string[] KnownObjectLayers = { "collision", "mob", "zone" };

        private readonly List<string> _content = new List<string>();
        private readonly List<string> _ignored = new List<string>();
        private readonly List<string> _assumed = new List<string>();

        public string ToMarkdown()
        {
            var text = new StringBuilder("# Rapport d'import de la carte\n\nFichier généré, ne pas modifier.\n");
            Append("Contenu", _content);
            Append("Ignoré", _ignored);
            Append("Supposé", _assumed);
            return text.ToString();

            void Append(string title, List<string> lines)
            {
                text.Append("\n## ").Append(title).Append("\n\n");
                foreach (string line in lines)
                {
                    text.Append("- ").Append(line).Append('\n');
                }
            }
        }

        internal static MapImportReport Create(
            TiledMap map, TileAtlas atlas, FittedAtlas fitted, ReliefPlan relief, IReadOnlyList<BlockGeometry> blocks)
        {
            var report = new MapImportReport();
            report.DescribeTiles(map, atlas);
            report.DescribeBlending(map, fitted);
            report.DescribeMeshes(blocks);
            report.DescribeRelief(relief);
            report.DescribeObjects(map);
            return report;
        }

        private void DescribeTiles(TiledMap map, TileAtlas atlas)
        {
            int placedCount = 0;
            int invisibleCount = 0;
            var partialAlpha = new SortedDictionary<string, int>(System.StringComparer.Ordinal);
            foreach ((TileLayer layer, PlacedTile placed) in map.TileLayers
                .SelectMany(layer => layer.EnumerateTiles().Select(placed => (layer, placed))))
            {
                placedCount++;
                if (!atlas.TryGetTile(layer, placed, out AtlasTile? tile))
                {
                    invisibleCount++;
                }
                else if (tile.HasPartialAlpha)
                {
                    string name = map.Tilesets[placed.Tile.TilesetIndex].Tileset.Name;
                    partialAlpha.TryGetValue(name, out int count);
                    partialAlpha[name] = count + 1;
                }
            }

            _content.Add($"{placedCount} tuiles posées sur {map.TileLayers.Count} calques, "
                + $"{atlas.DistinctTileCount} tuiles distinctes.");
            _content.Add($"Atlas de {atlas.Width}x{atlas.Height} px : {atlas.Count} images sans doublon, "
                + $"frames d'animation comprises, dont {atlas.EmissiveCount} lumineuses.");

            _ignored.Add("Pinceaux de terrain (wangsets) des tilesets, propres à l'éditeur Tiled.");
            _ignored.Add("Tuiles jamais posées et absentes des animations posées.");
            if (invisibleCount > 0)
            {
                _ignored.Add($"{invisibleCount} tuiles posées entièrement transparentes, ombres effacées comprises.");
            }

            _ignored.Add("Couleur des pixels entièrement transparents, mise à zéro.");
            _ignored.Add("Ombres dessinées dans les tuiles d'arbres et de corde à linge, recalculées par le soleil.");
            if (partialAlpha.Count > 0)
            {
                _assumed.Add("Tuiles posées à alpha partiel, ajustées à leurs fonds : "
                    + string.Join(", ", partialAlpha.Select(pair => $"{pair.Key} {pair.Value}")) + ".");
            }
        }

        private void DescribeBlending(TiledMap map, FittedAtlas fitted)
        {
            double share = 100 * fitted.WrongPixelCount
                / ((double)map.Width * map.Height * map.TileWidth * map.TileHeight);
            _content.Add($"Mélanges : {fitted.Count} images ajustées, {fitted.CopyCount} poses avec les leurs. "
                + $"Pixels à plus de {FittedAtlas.Tolerance} niveaux du jeu d'origine : "
                + share.ToString("0.000", CultureInfo.InvariantCulture) + " %.");
        }

        private void DescribeMeshes(IReadOnlyList<BlockGeometry> blocks)
        {
            const int size = ReliefMeshBuilder.BlockSize;
            _content.Add($"{blocks.Count} maillages, par bloc de {size}x{size} tuiles et par matériau :");
            foreach (IGrouping<DecorSurface, BlockGeometry> surface in blocks.GroupBy(block => block.Surface)
                .OrderBy(group => group.Key))
            {
                _content.Add($"{surface.Key} : {surface.Count()} maillages, "
                    + $"{surface.Sum(block => block.Vertices.Count)} sommets, "
                    + $"{surface.Sum(block => block.Triangles.Count) / 3} triangles.");
            }
        }

        private void DescribeRelief(ReliefPlan relief)
        {
            _content.Add($"{relief.Objects.Count} objets peints relevés.");
            _content.Add($"{relief.KeptShadowCount} tuiles d'ombre peinte gardées : voile de forêt, halo, exceptions.");
            _ignored.Add($"{relief.RemovedShadowCount} tuiles d'ombre peinte, remplacées par les ombres du soleil.");
            _ignored.Add("Tuiles cachées par une tuile opaque d'un calque supérieur.");
            if (relief.Unclassified.Count > 0)
            {
                _assumed.Add($"Tuiles sans nature connue, posées à plat ({relief.Unclassified.Count}) : "
                    + string.Join(", ", relief.Unclassified) + ".");
            }

            foreach (IGrouping<ConflictKind, ReliefConflict> conflicts in relief.Ground.Conflicts
                .GroupBy(conflict => conflict.Kind).OrderBy(group => group.Key))
            {
                _assumed.Add($"Relief, écarts {conflicts.Key} entre l'image et les hauteurs : {conflicts.Count()}.");
            }
        }

        private void DescribeObjects(TiledMap map)
        {
            foreach (ObjectLayer layer in map.ObjectLayers)
            {
                if (KnownObjectLayers.Contains(layer.Name))
                {
                    _content.Add($"Calque {layer.Name} : {layer.Objects.Count} objets.");
                    if (!layer.Visible)
                    {
                        _assumed.Add($"Calque {layer.Name} masqué dans Tiled, importé quand même.");
                    }
                }
                else
                {
                    _ignored.Add($"Calque d'objets {layer.Name}, inconnu : {layer.Objects.Count} objets.");
                }
            }

            foreach (TileLayer layer in map.TileLayers.Where(layer => !layer.Visible))
            {
                _assumed.Add($"Calque de tuiles {layer.Name} masqué dans Tiled, importé quand même.");
            }

            IReadOnlyList<TiledObject> collisions = map.GetObjectLayer("collision").Objects;
            AssumeObjects(
                "Collisions d'aire nulle, conservées",
                collisions.Where(item => item.Bounds.Width == 0 || item.Bounds.Height == 0));
            AssumeObjects(
                "Ellipses non rondes, conservées telles quelles",
                collisions.Where(item => item.Shape == TiledShape.Ellipse && item.Bounds.Width != item.Bounds.Height));
            AssumeObjects(
                "Polygones répétant leur premier sommet à la fin, conservés tels quels",
                collisions.Concat(map.GetObjectLayer("zone").Objects).Where(item =>
                    item.Vertices.Count > 0 && item.Vertices[0].Equals(item.Vertices[item.Vertices.Count - 1])));
        }

        private void AssumeObjects(string what, IEnumerable<TiledObject> items)
        {
            int[] ids = items.Select(item => item.Id).ToArray();
            if (ids.Length > 0)
            {
                _assumed.Add($"{what} ({ids.Length}) : objets {string.Join(", ", ids)}.");
            }
        }
    }
}
