using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RpgEmpire.Domain.Shadows
{
    /// <summary>
    /// Réunit les plaques d'un bloc en un maillage par planche. Chaque tuile y garde sa place et ses coordonnées de
    /// texture : la découpe au pixel est celle de plaques séparées.
    /// </summary>
    public static class PlateMeshBuilder
    {
        /// <param name="plates">En général <see cref="ShadowBlock.Plates"/>, filtrées ou non.</param>
        /// <param name="patterns">
        /// Tuiles des motifs d'objets.json, par id, variantes comprises. Une tuile seule n'y figure pas.
        /// </param>
        /// <param name="isOnMap">
        /// Dit si la carte porte cette tuile à la colonne et à la ligne données, ligne 0 en bas. Un motif liste toutes
        /// ses variantes : seule celle qui est posée projette, et rien au-delà du bord de la carte. Une tuile seule
        /// vient de la carte elle-même : elle n'est pas vérifiée ici.
        /// </param>
        /// <exception cref="ArgumentException">Une plaque désigne un motif inconnu, ou absent de la carte.</exception>
        public static IReadOnlyList<PlateMesh> Build(
            IEnumerable<CutoutPlate> plates,
            IReadOnlyDictionary<string, PlateTile[]> patterns,
            Func<int, int, PlateTile, bool> isOnMap)
        {
            var parts = new SortedDictionary<string, Part>(StringComparer.Ordinal);
            foreach (CutoutPlate plate in plates)
            {
                // La plaque garde la ligne L = y + z de son dessin ; son retrait est bien plus petit qu'une case.
                int left = (int)MathF.Round(plate.X);
                int foot = (int)MathF.Round(plate.Bottom + plate.Z);
                bool hasVariants = patterns.ContainsKey(plate.ObjectId);
                bool isPlaced = false;
                foreach (PlateTile tile in TilesOf(plate, patterns))
                {
                    int line = foot + plate.Height - 1 - tile.Row;
                    if (hasVariants && !isOnMap(left + ColumnOf(plate, tile), line, tile))
                    {
                        continue;
                    }

                    isPlaced = true;
                    if (!parts.TryGetValue(tile.Tileset, out Part? part))
                    {
                        part = new Part();
                        parts.Add(tile.Tileset, part);
                    }

                    part.Add(plate, tile);
                }

                if (!isPlaced)
                {
                    throw new ArgumentException(
                        $"Plaque d'ombre : aucune tuile de {plate.ObjectId} sur la carte en ({left}, {foot}).",
                        nameof(plates));
                }
            }

            return parts
                .Select(entry => new PlateMesh(
                    entry.Key, new ShadowMesh(entry.Value.Vertices, entry.Value.Triangles), entry.Value.Texels))
                .ToArray();
        }

        private static int ColumnOf(CutoutPlate plate, PlateTile tile) =>
            plate.Mirrored ? plate.Width - 1 - tile.Column : tile.Column;

        private static PlateTile[] TilesOf(CutoutPlate plate, IReadOnlyDictionary<string, PlateTile[]> patterns)
        {
            if (patterns.TryGetValue(plate.ObjectId, out PlateTile[]? tiles))
            {
                return tiles;
            }

            // « planche:numéro » : tuile seule, comme le linge pendu.
            int colon = plate.ObjectId.LastIndexOf(':');
            if (colon > 0 && int.TryParse(
                plate.ObjectId.Substring(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int localId))
            {
                return new[] { new PlateTile(0, 0, plate.ObjectId.Substring(0, colon), localId) };
            }

            throw new ArgumentException($"Plaque d'ombre : motif {plate.ObjectId} inconnu.", nameof(patterns));
        }

        private sealed class Part
        {
            public List<ShadowVertex> Vertices { get; } = new List<ShadowVertex>();

            public List<int> Triangles { get; } = new List<int>();

            public List<PlateTexel> Texels { get; } = new List<PlateTexel>();

            public void Add(CutoutPlate plate, PlateTile tile)
            {
                float x = plate.X + ColumnOf(plate, tile);
                float y = plate.Bottom + plate.Height - 1 - tile.Row;
                int first = Vertices.Count;
                for (int corner = 0; corner < 4; corner++)
                {
                    int right = corner % 2;
                    int up = corner / 2;
                    Vertices.Add(new ShadowVertex(x + right, y + up, plate.Z));
                    Texels.Add(new PlateTexel(plate.Mirrored ? 1 - right : right, up, tile.LocalId));
                }

                Triangles.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
            }
        }
    }
}
