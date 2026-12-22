namespace RpgEmpire.Editor.Map.Planning
{
    /// <summary>
    /// Matériau d'un maillage (docs/rendu.md), dans l'ordre de dessin. Une tuile à alpha partiel est dessinée deux
    /// fois : ses texels opaques par Decor, les autres par l'un des deux mélanges. L'ombre ovale des personnages
    /// passe entre ces deux mélanges.
    /// </summary>
    public enum DecorSurface
    {
        Decor,

        /// <summary>Mélange des calques peints avant les personnages.</summary>
        BlendedBelow,

        /// <summary>Mélange des calques peints après les personnages.</summary>
        BlendedAbove,

        /// <summary>Invisible, seul à projeter une ombre.</summary>
        ShadowCaster,
    }
}
