namespace RpgEmpire.Domain.Relief
{
    /// <summary>
    /// Ordre de profondeur du jeu d'origine : calques du bas, personnages, calques du haut.
    /// À un pixel donné (x, S), un point de hauteur y est en z = S − y : sa profondeur ne dépend que de y et le
    /// plus haut est devant. Monter un point de d et l'avancer de d ne change donc que son ordre.
    /// Deux décalages de ce type sont utilisés : Lift, minuscule, est déjà dans les positions et sépare
    /// les tuiles d'une même case ; l'« avance » (DepthOffset), à n'appliquer qu'à la profondeur, remplace la
    /// hauteur réelle par le niveau de tri ci-dessous.
    /// </summary>
    public static class DepthOrder
    {
        /// <summary>Écart entre calques. Puissance de deux : les positions restent exactes en simple précision.</summary>
        public const float LayerStep = 1f / 256;

        /// <summary>Niveau de tri des pieds d'un personnage ; un point t au-dessus des pieds est au niveau + t.</summary>
        public const float CharacterLevel = 2;

        /// <summary>
        /// Niveau de tri constant de ce qui flotte au-dessus de tous les personnages mais sous les calques du haut
        /// (barres de vie). Ajouter des LayerStep pour empiler plusieurs éléments.
        /// </summary>
        public const float OverheadLevel = 7.5f;

        /// <summary>Niveau de tri du premier calque peint après les personnages.</summary>
        public const float AboveCharactersLevel = 8;

        /// <summary>Partie de sprite tolérée sous les pieds et au-dessus d'eux, en tuiles.</summary>
        public const float MaxBelowFeet = 1.9f;

        public const float MaxAboveFeet = 5;

        /// <summary>
        /// Départage de deux personnages aux pieds sur la même ligne, à ajouter à leur avance : comme dans le jeu
        /// d'origine, le joueur passe devant les PNJ, eux-mêmes devant les monstres.
        /// </summary>
        public const float MonsterBias = 0;

        public const float NpcBias = 1f / 1024;

        public const float PlayerBias = 2f / 1024;

        public static float Lift(int layer) => layer * LayerStep;

        public static float TileLevel(int layer, bool aboveCharacters) =>
            Lift(layer) + (aboveCharacters ? AboveCharactersLevel : 0);

        /// <summary>Avance de profondeur d'un personnage dont les pieds sont à la hauteur donnée.</summary>
        public static float CharacterOffset(float groundHeight) => CharacterLevel - groundHeight;
    }
}
