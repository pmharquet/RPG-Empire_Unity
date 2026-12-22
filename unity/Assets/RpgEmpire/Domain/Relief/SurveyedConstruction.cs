using System;

namespace RpgEmpire.Domain.Relief
{
    /// <summary>Haut d'une construction relevée.</summary>
    public enum ConstructionTop : byte
    {
        /// <summary>Façade seule.</summary>
        None,

        /// <summary>Terrasse : sa hauteur est déjà dans le relevé des niveaux, la construction est sans effet.</summary>
        Terrace,

        /// <summary>Toit à deux pans, faîtage est-ouest : pan avant à 45°.</summary>
        EastWestRidge,

        /// <summary>Toit à deux pans, faîtage nord-sud, derrière un pignon.</summary>
        NorthSouthRidge,

        Cone,

        /// <summary>Couronne de créneaux, haute d'une tuile.</summary>
        Crown,

        /// <summary>Chemin de ronde.</summary>
        Walkway,
    }

    /// <summary>
    /// Construction de Data/relief/constructions.json. Elle fait foi : ses murs, son toit et son chemin de ronde
    /// prennent la hauteur relevée, pas celle que les tuiles laissent deviner.
    /// </summary>
    public sealed class SurveyedConstruction
    {
        private const float RoofPitch = 0.5f;
        private const int UsualFacade = 4;
        private const int ConeLines = 6;
        private const int CrownLines = 3;

        private readonly ConstructionTop _top;
        private readonly int _x0;
        private readonly int _x1;
        private readonly int _footLevel;

        /// <summary>Profondeur z de la façade : ligne moins hauteur.</summary>
        private readonly int _plane;

        /// <summary>Hauteur absolue du haut des murs, ou du chemin de ronde.</summary>
        private readonly int _eave;

        private readonly int _gable;
        private readonly bool _hasWalls;
        private readonly bool _hasHorns;
        private readonly bool _isOpen;
        private readonly int _firstLine;
        private readonly int _lastLine;

        private SurveyedConstruction(
            ConstructionTop top, int x0, int x1, int footLevel, int plane, int eave, int lastLine, int gable,
            bool hasWalls, bool hasHorns = false, bool isOpen = false)
        {
            _top = top;
            _x0 = x0;
            _x1 = x1;
            _footLevel = footLevel;
            _plane = plane;
            _eave = eave;
            _gable = gable;
            _hasWalls = hasWalls;
            _hasHorns = hasHorns;
            _isOpen = isOpen;
            _firstLine = plane + eave;
            _lastLine = lastLine;
        }

        /// <summary>Entrée de « batiments ». Les colonnes et les lignes sont incluses, comptées depuis le bas.</summary>
        /// <param name="facadeHeight">Null si la carte coupe la façade : le toit seul la situe.</param>
        /// <param name="lastRoofLine">« toitL1 ».</param>
        /// <param name="roofLines">« lignesToit », pour un faîtage est-ouest.</param>
        /// <param name="gableHeight">« hauteurPignon », pour un faîtage nord-sud.</param>
        public static SurveyedConstruction Building(
            ConstructionTop top, int x0, int x1, int footLine, int footLevel, int? facadeHeight,
            int? lastRoofLine = null, int? roofLines = null, int? gableHeight = null)
        {
            if (top == ConstructionTop.Cone || top == ConstructionTop.Walkway)
            {
                throw new ArgumentOutOfRangeException(nameof(top), top, "Ni une tour ni un rempart.");
            }

            // La couronne est comprise dans la façade relevée d'un bâtiment, pas dans le fût d'une tour.
            int eave = footLevel + (facadeHeight ?? UsualFacade) - (top == ConstructionTop.Crown ? 1 : 0);
            int plane = facadeHeight == null && lastRoofLine is int last
                ? last + 1 - (roofLines ?? 0) - eave : footLine - footLevel;
            return new SurveyedConstruction(
                top, x0, x1, footLevel, plane, eave, lastRoofLine ?? plane + eave, gableHeight ?? 0,
                top != ConstructionTop.Terrace, top == ConstructionTop.Crown);
        }

        /// <summary>Entrée de « tours ».</summary>
        public static SurveyedConstruction Tower(
            int x0, int x1, int footLine, int footLevel, int shaftHeight, bool cone) => new SurveyedConstruction(
            cone ? ConstructionTop.Cone : ConstructionTop.Crown, x0, x1, footLevel, footLine - footLevel,
            footLevel + shaftHeight, footLine + shaftHeight + (cone ? ConeLines : CrownLines) - 1, 0, true);

        /// <summary>Entrée de « remparts » : boîte du chemin de ronde à l'écran.</summary>
        /// <param name="hasFacade">Vrai si « pied » est relevé : le mur est vu de face, juste sous la boîte.</param>
        public static SurveyedConstruction Rampart(
            int x0, int x1, int firstLine, int lastLine, int footLevel, int height, bool hasFacade = false) =>
            new SurveyedConstruction(
                ConstructionTop.Walkway, x0, x1, footLevel, firstLine - footLevel - height, footLevel + height,
                lastLine, 0, hasFacade);

        /// <summary>
        /// Entrée de « auvents » : toit sur poteaux, sans façade. Son bord avant est au-dessus de sa ligne de pied.
        /// </summary>
        /// <param name="sloped">Pan avant à 45°, sinon toit plat.</param>
        public static SurveyedConstruction Canopy(
            int x0, int x1, int footLine, int footLevel, int height, bool sloped, int lastLine) =>
            new SurveyedConstruction(
                sloped ? ConstructionTop.EastWestRidge : ConstructionTop.NorthSouthRidge, x0, x1, footLevel,
                footLine - footLevel, footLevel + height, lastLine, sloped ? 0 : 1, false, isOpen: true);

        internal bool IsCone => _top == ConstructionTop.Cone;

        /// <summary>Profondeur de la façade : la plus petite est devant.</summary>
        internal int Plane => _plane;

        internal int LastLine => _lastLine;

        /// <summary>Case du haut des murs, première colonne.</summary>
        internal (int X, int Line) Eave => (_x0, _firstLine);

        /// <summary>Hauteur du chemin de ronde, null si la case n'en fait pas partie.</summary>
        internal float? WalkwayAt(int x, int line) =>
            _top == ConstructionTop.Walkway && Spans(x) && line >= _firstLine && line <= _lastLine
                ? _eave : (float?)null;

        /// <summary>Dernière ligne du fût d'une tour à cône, où son anneau est peint à plat.</summary>
        internal TileSurface? RingAt(int x, int line) =>
            IsCone && line == _firstLine - 1 ? WallAt(x, line) : null;

        /// <summary>Poteau d'un auvent.</summary>
        internal TileSurface? PostAt(int x, int line)
        {
            int height = line - _plane;
            return _isOpen && Spans(x) && height >= _footLevel && height < _eave
                ? TileSurface.Slope(height, height + 1) : (TileSurface?)null;
        }

        /// <summary>Toit d'un auvent.</summary>
        internal TileSurface? CanopyAt(int x, int line) =>
            _isOpen && Spans(x) && line >= _firstLine ? RoofShapeAt(x, line, out _) : null;

        /// <summary>Façade et pignon.</summary>
        internal TileSurface? WallAt(int x, int line)
        {
            int height = line - _plane;
            return _hasWalls && Spans(x) && height >= _footLevel && height < _eave + _gable
                ? TileSurface.Slope(height, height + 1) : (TileSurface?)null;
        }

        /// <summary>Versant d'un bâtiment à faîtage est-ouest, hors débords.</summary>
        internal TileSurface? SlopeAt(int x, int line) =>
            _top == ConstructionTop.EastWestRidge && RoofAt(x, line, out bool overhang) is TileSurface roof && !overhang
                ? roof : (TileSurface?)null;

        /// <summary>Mur d'un bâtiment à pignon.</summary>
        internal TileSurface? GableAt(int x, int line) =>
            _top == ConstructionTop.NorthSouthRidge ? WallAt(x, line) : null;

        /// <summary>Créneaux de face, puis dessus de la tour.</summary>
        internal TileSurface? CrownAt(int x, int line)
        {
            if (_top != ConstructionTop.Crown || !Spans(x) || line < _firstLine || line > _lastLine)
            {
                return null;
            }

            return line == _firstLine ? TileSurface.Slope(_eave, _eave + 1) : TileSurface.Flat(_eave + 1);
        }

        /// <summary>
        /// Pointes et cornes d'un bâtiment crénelé, peintes une colonne à côté de ses murs et une ligne au-dessus de
        /// son toit : elles suivent le plan de la façade.
        /// </summary>
        internal TileSurface? HornAt(int x, int line)
        {
            int height = line - _plane;
            return _hasHorns && (x == _x0 - 1 || x == _x1 + 1) && height >= _footLevel && line <= _lastLine + 1
                ? TileSurface.Slope(height, height + 1) : (TileSurface?)null;
        }

        /// <param name="overhang">
        /// Vrai dans le débord, une colonne de part et d'autre des murs, et sur la ligne qui mord sur la façade.
        /// </param>
        internal TileSurface? RoofAt(int x, int line, out bool overhang)
        {
            overhang = false;
            return _isOpen ? null : RoofShapeAt(x, line, out overhang);
        }

        private TileSurface? RoofShapeAt(int x, int line, out bool overhang)
        {
            overhang = !Spans(x);
            if (x < _x0 - 1 || x > _x1 + 1 || line > _lastLine)
            {
                return null;
            }

            switch (_top)
            {
                case ConstructionTop.EastWestRidge:
                case ConstructionTop.Cone:
                    // Le bas du toit mord d'une ligne sur la façade : il en suit le plan.
                    overhang |= line < _firstLine;
                    float bottom = _eave + (line - _firstLine) * (line < _firstLine ? 1 : RoofPitch);
                    return line < _firstLine - 1 ? (TileSurface?)null
                        : TileSurface.Slope(bottom, line < _firstLine ? _eave : bottom + RoofPitch);
                case ConstructionTop.NorthSouthRidge:
                    return GabledRoofAt(x, line);
                default:
                    return CrownAt(x, line);
            }
        }

        /// <summary>
        /// Une hauteur par colonne, d'une tuile de plus à chaque pas vers le faîte. Le débord est au niveau du bas
        /// du rampant, une tuile sous l'égout.
        /// </summary>
        private TileSurface? GabledRoofAt(int x, int line)
        {
            // Maison coupée par le bord ouest de la carte : seul son versant est existe en entier.
            bool cut = _x0 == 0 && _gable * 2 > _x1 - _x0 + 1;
            int step = Math.Min(cut ? _x1 - x : Math.Min(x - _x0, _x1 - x), _gable - 1);
            return line < _firstLine - 1 + Math.Max(step, 0) || line > _lastLine - (_gable - 1 - step)
                ? (TileSurface?)null : TileSurface.Flat(_eave + step);
        }

        private bool Spans(int x) => x >= _x0 && x <= _x1;
    }
}
