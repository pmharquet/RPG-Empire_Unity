using System;
using System.Collections.Generic;

namespace RpgEmpire.Domain.Shadows
{
    /// <summary>
    /// Relevés dont naissent les volumes. Coordonnées logiques : colonne x, ligne L depuis le bas, bornes incluses,
    /// là où les choses sont dessinées. La lecture des JSON se fait hors du domaine (voir docs/volumes-ombre.md).
    /// </summary>
    public sealed class ShadowSources
    {
        /// <summary>relief.json, « niveaux » : une chaîne par ligne L, un symbole par colonne.</summary>
        public IReadOnlyList<string> Levels { get; set; } = Array.Empty<string>();

        /// <summary>
        /// Une chaîne par ligne L, mêmes dimensions que <see cref="Levels"/> : voir <see cref="GroundCover"/>.
        /// Obligatoire : sans elle, l'eau enfoncée serait à l'ombre de son propre plateau.
        /// </summary>
        public IReadOnlyList<string> Cover { get; set; } = Array.Empty<string>();

        /// <summary>Enfoncement de l'eau et de la lave sous le niveau de leur berge.</summary>
        public float WaterDepth { get; set; } = 0.25f;

        public IReadOnlyList<SlopeSurvey> Slopes { get; set; } = Array.Empty<SlopeSurvey>();

        public IReadOnlyList<BridgeSurvey> Bridges { get; set; } = Array.Empty<BridgeSurvey>();

        public IReadOnlyList<BuildingSurvey> Buildings { get; set; } = Array.Empty<BuildingSurvey>();

        public IReadOnlyList<TowerSurvey> Towers { get; set; } = Array.Empty<TowerSurvey>();

        public IReadOnlyList<WallSurvey> Walls { get; set; } = Array.Empty<WallSurvey>();

        public IReadOnlyList<AwningSurvey> Awnings { get; set; } = Array.Empty<AwningSurvey>();

        public IReadOnlyList<ObjectPlacement> Objects { get; set; } = Array.Empty<ObjectPlacement>();
    }

    /// <summary>Symboles de <see cref="ShadowSources.Cover"/>, déduits des tuiles posées.</summary>
    public static class GroundCover
    {
        public const char None = '.';

        /// <summary>Eau ou lave dessinée sous le niveau de sa berge (pas le canal, déjà relevé à −1).</summary>
        public const char SunkenWater = '~';
    }

    /// <summary>Escalier ou pente praticable entre deux paliers, montant ou descendant vers le nord.</summary>
    public sealed class SlopeSurvey
    {
        public int X0 { get; set; }

        public int X1 { get; set; }

        public int Row0 { get; set; }

        public int Row1 { get; set; }

        /// <summary>Niveau au sud de la première ligne.</summary>
        public int SouthLevel { get; set; }

        /// <summary>Niveau au nord de la dernière ligne.</summary>
        public int NorthLevel { get; set; }
    }

    public sealed class BridgeSurvey
    {
        public string Id { get; set; } = string.Empty;

        public int X0 { get; set; }

        public int X1 { get; set; }

        public int Row0 { get; set; }

        public int Row1 { get; set; }

        public int DeckLevel { get; set; }

        public int UnderLevel { get; set; }

        public bool OverWater { get; set; }
    }

    public enum RoofKind
    {
        None,

        /// <summary>Faîtage parallèle à la façade, pentes de 45°.</summary>
        EastWestRidge,

        /// <summary>Pignon en façade, faîtage vers le fond.</summary>
        NorthSouthRidge,

        /// <summary>Toit plat praticable : son sol est déjà dans le relief.</summary>
        Terrace,

        Crenellated,
    }

    public sealed class BuildingSurvey
    {
        public string Id { get; set; } = string.Empty;

        public int X0 { get; set; }

        public int X1 { get; set; }

        /// <summary>Dernière ligne de mur, en bas.</summary>
        public int FootRow { get; set; }

        public int FootLevel { get; set; }

        /// <summary>Hors pignon ; nul si le bord de la carte coupe la façade.</summary>
        public int? FacadeHeight { get; set; }

        public RoofKind Roof { get; set; }

        /// <summary>Dernière ligne du toit, en haut.</summary>
        public int? RoofTopRow { get; set; }

        /// <summary>Lignes de toit visibles (faîtage est-ouest).</summary>
        public int RoofRows { get; set; }

        /// <summary>Hauteur du pignon (faîtage nord-sud).</summary>
        public int GableHeight { get; set; }

        public int? Depth { get; set; }
    }

    public sealed class TowerSurvey
    {
        public string Id { get; set; } = string.Empty;

        public int X0 { get; set; }

        public int X1 { get; set; }

        public int FootRow { get; set; }

        public int FootLevel { get; set; }

        /// <summary>Hauteur du fût, hors couronne ou cône.</summary>
        public int ShaftHeight { get; set; }

        /// <summary>Toit conique ; sinon couronne de créneaux.</summary>
        public bool HasCone { get; set; }
    }

    /// <summary>Tronçon de rempart : boîte du chemin de ronde à l'écran.</summary>
    public sealed class WallSurvey
    {
        public string Id { get; set; } = string.Empty;

        public int X0 { get; set; }

        public int X1 { get; set; }

        public int Row0 { get; set; }

        public int Row1 { get; set; }

        public int FootLevel { get; set; }

        public int Height { get; set; }
    }

    /// <summary>Toit sur poteaux, ouvert dessous : halle, appentis, auvent.</summary>
    public sealed class AwningSurvey
    {
        public string Id { get; set; } = string.Empty;

        public int X0 { get; set; }

        public int X1 { get; set; }

        /// <summary>Ligne du pied des poteaux.</summary>
        public int FootRow { get; set; }

        public int FootLevel { get; set; }

        /// <summary>Hauteur du bord avant du toit.</summary>
        public int Height { get; set; }

        /// <summary>Pan à 45° montant vers le fond ; sinon toit plat.</summary>
        public bool IsSloped { get; set; }

        /// <summary>Dernière ligne du toit, en haut.</summary>
        public int RoofTopRow { get; set; }
    }

    /// <summary>Occurrence d'un motif d'objets.json.</summary>
    public sealed class ObjectPlacement
    {
        public string Id { get; set; } = string.Empty;

        /// <summary>Colonne de gauche du motif.</summary>
        public int X { get; set; }

        /// <summary>Ligne L de la rangée des pieds.</summary>
        public int FootRow { get; set; }

        /// <summary>Vide sous les pieds dans cette rangée, en pixels.</summary>
        public int FootPixels { get; set; }

        public int Width { get; set; }

        public int Height { get; set; }

        public bool Mirrored { get; set; }
    }
}
