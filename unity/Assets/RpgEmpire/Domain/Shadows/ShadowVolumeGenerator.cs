using System;
using System.Collections.Generic;

namespace RpgEmpire.Domain.Shadows
{
    /// <summary>
    /// Volumes invisibles qui projettent les ombres, à rendre en « Shadows Only » : le décor visible, fait de
    /// plaques, ne doit rien projeter. Chaque volume épouse la surface visible puis recule le long du rayon
    /// (<see cref="SunGeometry.DefaultSetback"/>) : son ombre sur le reste du monde ne change pas, mais il ne peut
    /// plus ombrer la surface qu'il double.
    /// </summary>
    public static class ShadowVolumeGenerator
    {
        public const int DefaultBlockSize = 20;

        /// <summary>Bas commun des volumes, sous le niveau le plus bas (−1).</summary>
        public const float Bottom = -2f;

        /// <summary>Épaisseur d'un tablier de pont ; dessous, rien : le passage reste ouvert.</summary>
        public const float DeckThickness = 0.2f;

        /// <summary>Marge sous la ligne de pente : les marches passent alternativement dessus et dessous.</summary>
        private const double SlopeMargin = 0.25;

        /// <summary>
        /// Débord du toit de part et d'autre d'un pignon. Le dessin va de 10 à 26 pixels : le plus petit, moins le
        /// pixel du retrait, pour ne jamais dépasser du toit visible.
        /// </summary>
        private const double GableOverhang = 9d / 48;

        /// <summary>
        /// Débord d'un cône autour de son fût. Ceux des portes sont dessinés à 0,31 : plus large, il dépasserait.
        /// </summary>
        private const double ConeOverhang = 0.29;

        /// <summary>Débord du cône de la tour ouest du château, dessiné à 0,44.</summary>
        private const double WideConeOverhang = 0.33;

        /// <summary>Entre une halle et son mur du fond : ses petits faîtes en laissent voir 0 à 0,19 ligne.</summary>
        private const double FlatAwningGap = 0.2;

        private const int DefaultFacadeHeight = 4;

        /// <summary>Un cône est dessiné sur 4 à 4,5 lignes : à 45°, deux tuiles de haut en couvrent 4.</summary>
        private const int ConeHeight = 2;

        /// <summary>Une tour est ronde et large de 2 ; son dessus est dessiné un peu moins profond.</summary>
        private const double ShaftDepth = 1.7;

        /// <summary>Profondeur de la base d'un cône.</summary>
        private const double ConeBaseDepth = 1.5;

        private const int CrownHeight = 1;

        /// <summary>Le dessus d'une couronne est dessiné sur 0,7 à 1 ligne, bien moins que la largeur du fût.</summary>
        private const double CrownDepth = 0.7;

        /// <summary>Portée, en cases, sur laquelle un sol de niveau 0 peut ombrer un voisin plus bas.</summary>
        private const int ShallowReach = 2;

        public static IReadOnlyList<ShadowBlock> Generate(
            ShadowSources sources, int blockSize = DefaultBlockSize, float setback = SunGeometry.DefaultSetback)
        {
            if (blockSize <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(blockSize));
            }

            if (!(setback >= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(setback));
            }

            var ground = new GroundHeightField(sources);
            var blocks = new BlockSet(blockSize, setback, ground.Width, ground.Rows);
            AddGround(ground, blocks, blockSize);
            foreach (SlopeSurvey slope in sources.Slopes)
            {
                AddSlope(slope, blocks);
            }

            foreach (BridgeSurvey bridge in sources.Bridges)
            {
                double deck = bridge.DeckLevel;
                AddSlab(
                    blocks.At(bridge.X0, bridge.Row0), (bridge.Row0 - deck, deck), (bridge.Row1 + 1 - deck, deck),
                    bridge.X0, bridge.X1 + 1);
            }

            foreach (BuildingSurvey building in sources.Buildings)
            {
                AddBuilding(building, sources.Buildings, blocks.At(building.X0, building.FootRow));
            }

            foreach (TowerSurvey tower in sources.Towers)
            {
                AddTower(tower, blocks.At(tower.X0, tower.FootRow));
            }

            foreach (WallSurvey wall in sources.Walls)
            {
                AddWall(wall, blocks);
            }

            foreach (AwningSurvey awning in sources.Awnings)
            {
                AddAwning(awning, blocks.At(awning.X0, awning.FootRow));
            }

            foreach (ObjectPlacement placement in sources.Objects)
            {
                AddObject(placement, ground, blocks, setback);
            }

            return blocks.Build();
        }

        /// <summary>
        /// Colonnes de sol réunies en boîtes : même niveau, même bloc. Deux boîtes voisines partagent exactement leur
        /// frontière, et le retrait les déplace ensemble : aucune fente ne s'ouvre entre colonnes.
        /// </summary>
        private static void AddGround(GroundHeightField ground, BlockSet blocks, int blockSize)
        {
            var done = new HashSet<(int X, int Z)>();
            for (int z = ground.MinZ; z <= ground.MaxZ; z++)
            {
                for (int x = 0; x < ground.Width; x++)
                {
                    if (done.Contains((x, z)) || !Casts(ground, x, z, out int level, out float top))
                    {
                        continue;
                    }

                    if (ground.IsObliqueCorner(x, z, out bool openOnEast))
                    {
                        done.Add((x, z));
                        blocks.At(x, z + level).AddUpright(
                            new[] { ((double)x, z + 1d), (x + 1d, z + 1d), (openOnEast ? x : x + 1d, (double)z) },
                            Bottom,
                            top);
                        continue;
                    }

                    int column = x / blockSize;
                    int blockRow = (z + level) / blockSize;
                    bool Joins(int otherX, int otherZ) =>
                        otherX / blockSize == column && (otherZ + level) / blockSize == blockRow
                        && !done.Contains((otherX, otherZ))
                        && Casts(ground, otherX, otherZ, out int otherLevel, out float otherTop)
                        && otherLevel == level && otherTop == top
                        && !ground.IsObliqueCorner(otherX, otherZ, out _);

                    float offset = ground.FrontOffset(x, z);
                    int x1 = x + 1;
                    while (Joins(x1, z) && ground.FrontOffset(x1, z) == offset)
                    {
                        x1++;
                    }

                    int z1 = z + 1;
                    while (AllJoin(x, x1, z1, Joins))
                    {
                        z1++;
                    }

                    for (int usedZ = z; usedZ < z1; usedZ++)
                    {
                        for (int usedX = x; usedX < x1; usedX++)
                        {
                            done.Add((usedX, usedZ));
                        }
                    }

                    blocks.At(x, z + level).AddBox(x, x1, Bottom, top, z + offset, z1);
                }
            }
        }

        private static bool AllJoin(int x0, int x1, int z, Func<int, int, bool> joins)
        {
            for (int x = x0; x < x1; x++)
            {
                if (!joins(x, z))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>La plaine n'ombre que ses bords de canal : ailleurs, son volume serait inutile.</summary>
        private static bool Casts(GroundHeightField ground, int x, int z, out int level, out float top)
        {
            if (!ground.TryGet(x, z, out level, out top) || z + level < 0 || z + level >= ground.Rows)
            {
                return false;
            }

            if (level > 0)
            {
                return true;
            }

            for (int dz = -ShallowReach; dz <= ShallowReach; dz++)
            {
                for (int dx = -ShallowReach; dx <= ShallowReach; dx++)
                {
                    if (ground.TryGet(x + dx, z + dz, out int other, out _) && other < level)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static void AddSlope(SlopeSurvey slope, BlockSet blocks)
        {
            double z0 = slope.Row0 - slope.SouthLevel;
            double z1 = slope.Row1 + 1 - slope.NorthLevel;
            if (z1 <= z0)
            {
                // Escalier dessiné vertical : la paroi derrière lui projette déjà son ombre.
                return;
            }

            blocks.At(slope.X0, slope.Row0).AddAlongX(
                new[]
                {
                    (z0, (double)Bottom), (z0, slope.SouthLevel - SlopeMargin), (z1, slope.NorthLevel - SlopeMargin),
                    (z1, (double)Bottom),
                },
                slope.X0,
                slope.X1 + 1);
        }

        /// <summary>
        /// Rien sous le pied : au bord d'une rivière, l'eau enfoncée se dessine jusque sous la façade.
        /// </summary>
        private static void AddBuilding(
            BuildingSurvey building, IReadOnlyList<BuildingSurvey> buildings, ShadowMeshBuilder mesh)
        {
            double x0 = building.X0;
            double x1 = building.X1 + 1;
            double foot = building.FootLevel;
            double front = building.FootRow - foot;
            double facade = building.FacadeHeight ?? DefaultFacadeHeight;
            switch (building.Roof)
            {
                case RoofKind.EastWestRidge:
                {
                    double depth = building.RoofRows;
                    if (building.FacadeHeight == null && building.RoofTopRow is int topRow)
                    {
                        // Pied hors de la carte : on part du toit, seul visible.
                        front = topRow + 1 - depth - facade - foot;
                    }

                    double eaves = foot + facade;
                    mesh.AddAlongX(
                        new[]
                        {
                            (front, foot), (front, eaves), (front + (depth / 2d), eaves + (depth / 2d)),
                            (front + depth, eaves), (front + depth, foot),
                        },
                        x0,
                        x1);
                    break;
                }

                case RoofKind.NorthSouthRidge:
                    AddGabled(building, buildings, mesh, front, foot, foot + facade);
                    break;

                case RoofKind.Terrace:
                    break;

                case RoofKind.Crenellated:
                case RoofKind.None:
                default:
                {
                    if (WallOutlines.TerraceOf(building.Id) is { } terrace)
                    {
                        mesh.AddUpright(ToGround(terrace, foot + facade), foot, foot + facade);
                        break;
                    }

                    double depth = building.Depth
                        ?? Math.Max(1d, (building.RoofTopRow ?? 0) + 1 - building.FootRow - facade);
                    mesh.AddBox(x0, x1, foot, foot + facade, front, front + depth);
                    break;
                }
            }
        }

        private static void AddGabled(
            BuildingSurvey building, IReadOnlyList<BuildingSurvey> buildings, ShadowMeshBuilder mesh, double front,
            double foot, double eaves)
        {
            double x0 = building.X0;
            double x1 = building.X1 + 1;
            double back = front + (building.Depth ?? 1);
            double lowest = eaves - 1d;

            // Maison coupée par le bord ouest de la carte : seul le rampant est existe en entier.
            int width = building.X1 + 1 - building.X0;
            bool cut = building.X0 == 0 && building.GableHeight > width / 2d;
            int rise = Math.Min(building.GableHeight, cut ? width : width / 2);
            bool stepped = !SteppedGable.EndsInAnotherBuilding(building, back, buildings);
            if (stepped)
            {
                SteppedGable.Add(mesh, x0, x1, foot, eaves, front, back, rise, !cut);
                SteppedGable.AddEavesShade(mesh, building, buildings, x1, eaves, front, back);
            }
            else
            {
                // Rampants à 45°, par le creux des marches du relief.
                var profile = new List<(double X, double Y)>
                {
                    (x0, foot), (x1, foot), (x1, lowest), (x1 - rise, lowest + rise),
                };
                if (x0 + rise < x1 - rise)
                {
                    profile.Add((x0 + rise, lowest + rise));
                }

                profile.Add((x0, lowest));
                mesh.AddLoft(At(profile, front), At(profile, back));
            }

            // Le bas de la rive est coupé en biais dans le dessin : elle n'a sa largeur qu'une ligne plus haut.
            double verge = front + 1d;
            if (verge + DeckThickness >= back)
            {
                return;
            }

            double east = x1 + GableOverhang;
            AddSlab(
                mesh, (verge, lowest), (back, lowest), cut ? x0 : x0 - GableOverhang, stepped ? x1 : east);
            if (stepped)
            {
                // Une tuile sous l'égout, le débord droit est dessiné derrière le pignon arrière, coupé en biais.
                double end = back + 1d - SteppedGable.OutlineMargin;
                mesh.AddLoft(
                    At(x1, SlabProfile((verge, lowest), (end, lowest))),
                    At(east, SlabProfile((verge, lowest), (end - GableOverhang, lowest))));
            }
        }

        /// <summary>
        /// Toit ou tablier mince, vide dessous, entre son bord avant et son bord arrière. Sa tranche avant fuit à 45° :
        /// la caméra ne la voit pas, elle ne dépasse donc pas du dessin.
        /// </summary>
        private static void AddSlab(
            ShadowMeshBuilder mesh, (double Z, double Y) front, (double Z, double Y) back, double x0, double x1) =>
            mesh.AddAlongX(SlabProfile(front, back), x0, x1);

        private static (double Z, double Y)[] SlabProfile((double Z, double Y) front, (double Z, double Y) back) =>
            new[] { front, (front.Z + DeckThickness, front.Y - DeckThickness), (back.Z, back.Y - DeckThickness), back };

        private static (double X, double Y, double Z)[] At(double x, (double Z, double Y)[] profile) =>
            Array.ConvertAll(profile, point => (x, point.Y, point.Z));

        private static void AddAwning(AwningSurvey awning, ShadowMeshBuilder mesh)
        {
            double front = awning.FootRow - awning.FootLevel;
            double eaves = awning.FootLevel + awning.Height;
            double rows = awning.RoofTopRow + 1 - (front + eaves);

            // À 45°, une tuile de profondeur se dessine sur deux lignes.
            double depth = awning.IsSloped ? rows / 2d : rows - FlatAwningGap;
            double rise = awning.IsSloped ? depth : 0d;
            AddSlab(mesh, (front, eaves), (front + depth, eaves + rise), awning.X0, awning.X1 + 1);
        }

        private static (double X, double Y, double Z)[] At(IReadOnlyList<(double X, double Y)> profile, double z)
        {
            var points = new (double X, double Y, double Z)[profile.Count];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = (profile[i].X, profile[i].Y, z);
            }

            return points;
        }

        private static void AddTower(TowerSurvey tower, ShadowMeshBuilder mesh)
        {
            double x0 = tower.X0;
            double x1 = tower.X1 + 1;
            double front = tower.FootRow - tower.FootLevel;
            double top = tower.FootLevel + tower.ShaftHeight;
            mesh.AddUpright(RoundTower(x0, x1, front, front + ShaftDepth), Bottom, top);
            if (!tower.HasCone)
            {
                mesh.AddUpright(RoundTower(x0, x1, front, front + CrownDepth), top, top + CrownHeight);
                return;
            }

            // Pan avant à 45° comme le toit du relief, et rien devant le fût, que le cône ombrerait. La base s'arrête
            // avant l'aplomb de la pointe : plus profonde, elle élargirait le haut du cône au-delà du dessin.
            double back = front + ConeBaseDepth;
            double overhang = tower.Id == "tour-chateau-ouest" ? WideConeOverhang : ConeOverhang;
            mesh.AddPyramid(
                new[]
                {
                    (x0 - overhang, top, front), (x1 + overhang, top, front),
                    (x1 + overhang, top, back), (x0 - overhang, top, back),
                },
                ((x0 + x1) / 2d, top + ConeHeight, front + ConeHeight));
        }

        /// <summary>
        /// Emprise au sol d'une tour, arrondie devant comme son pied dessiné. D'une seule colonne, c'est la moitié
        /// droite d'une tour : seul son coin est est rond.
        /// </summary>
        private static (double X, double Z)[] RoundTower(double x0, double x1, double front, double back)
        {
            var points = new List<(double X, double Z)>
            {
                (x1 - 0.7, front), (x1 - 0.25, front + 0.28), (x1, front + 0.6), (x1, back), (x0, back),
            };
            if (x1 - x0 < 2d)
            {
                points.Add((x0, front));
            }
            else
            {
                points.AddRange(new[] { (x0, front + 0.6), (x0 + 0.25, front + 0.28), (x0 + 0.7, front) });
            }

            return points.ToArray();
        }

        private static void AddWall(WallSurvey wall, BlockSet blocks)
        {
            WallOutline outline = WallOutlines.Resolve(wall);
            double top = wall.FootLevel + outline.Height;
            foreach (WallPiece piece in outline.Pieces)
            {
                blocks.At((int)piece.Points[0].X, (int)piece.Points[0].Row)
                    .AddUpright(ToGround(piece.Points, top), wall.FootLevel + piece.Bottom, top);
            }
        }

        /// <summary>Emprise au sol d'un dessus plat en <paramref name="top"/>, d'après son contour à l'écran.</summary>
        private static (double X, double Z)[] ToGround(IReadOnlyList<(double X, double Row)> outline, double top)
        {
            var footprint = new (double X, double Z)[outline.Count];
            for (int i = 0; i < footprint.Length; i++)
            {
                footprint[i] = (outline[i].X, outline[i].Row - top);
            }

            return footprint;
        }

        private static void AddObject(
            ObjectPlacement placement, GroundHeightField ground, BlockSet blocks, float setback)
        {
            if (!ObjectShadowCatalog.CastsShadow(placement.Id))
            {
                return;
            }

            double anchor = ObjectShadowCatalog.AnchorOf(placement.Id, placement.Width);
            double middle = placement.X + (placement.Mirrored ? placement.Width - anchor : anchor);
            float row = placement.FootRow + (placement.FootPixels / 48f);
            (float height, float z) = ground.StandAt((int)Math.Floor(middle), row);

            // Milieu à la limite de deux colonnes : l'objet est au pied du mur voisin, pas à son niveau.
            (float Height, float Z) west = ground.StandAt((int)Math.Ceiling(middle) - 1, row);
            if (west.Height < height)
            {
                (height, z) = west;
            }

            blocks.PlatesAt(placement.X, placement.FootRow).Add(new CutoutPlate(
                placement.Id,
                placement.X + (setback * SunGeometry.DirectionX),
                height - (placement.FootPixels / 48f) + (setback * SunGeometry.DirectionY),
                z + (setback * SunGeometry.DirectionZ),
                placement.Width,
                placement.Height,
                placement.Mirrored));
        }

        private sealed class BlockSet
        {
            private readonly int _size;
            private readonly double _setback;
            private readonly int _columns;
            private readonly int _rows;
            private readonly SortedDictionary<int, (ShadowMeshBuilder Mesh, List<CutoutPlate> Plates)> _blocks =
                new SortedDictionary<int, (ShadowMeshBuilder, List<CutoutPlate>)>();

            public BlockSet(int size, double setback, int width, int rows)
            {
                _size = size;
                _setback = setback;
                _columns = (width + size - 1) / size;
                _rows = (rows + size - 1) / size;
            }

            public ShadowMeshBuilder At(int x, int row) => Find(x, row).Mesh;

            public List<CutoutPlate> PlatesAt(int x, int row) => Find(x, row).Plates;

            public IReadOnlyList<ShadowBlock> Build()
            {
                var result = new List<ShadowBlock>(_blocks.Count);
                foreach (KeyValuePair<int, (ShadowMeshBuilder Mesh, List<CutoutPlate> Plates)> block in _blocks)
                {
                    result.Add(new ShadowBlock(
                        block.Key % _columns, block.Key / _columns, block.Value.Mesh.Build(), block.Value.Plates));
                }

                return result;
            }

            private (ShadowMeshBuilder Mesh, List<CutoutPlate> Plates) Find(int x, int row)
            {
                int key = (Math.Clamp(row / _size, 0, _rows - 1) * _columns) + Math.Clamp(x / _size, 0, _columns - 1);
                if (!_blocks.TryGetValue(key, out (ShadowMeshBuilder Mesh, List<CutoutPlate> Plates) block))
                {
                    block = (new ShadowMeshBuilder(_setback), new List<CutoutPlate>());
                    _blocks.Add(key, block);
                }

                return block;
            }
        }
    }
}
