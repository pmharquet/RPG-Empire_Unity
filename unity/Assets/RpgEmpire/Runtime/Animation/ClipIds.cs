namespace RpgEmpire.Runtime.Animation
{
    /// <summary>
    /// Identifiants des clips communs. Ceux des attaques du joueur sont les identifiants d'attaque
    /// de l'inventaire : ONE_SLASH1, ONE_SLASH2, ONE_DODGE, POL_SLASH1, BOW_SHOOT1.
    /// </summary>
    public static class ClipIds
    {
        public const string Idle = "idle";
        public const string Walk = "walk";
        public const string Run = "run";
        public const string Attack = "attack";

        /// <summary>Orcs seulement, non bouclés : tester <see cref="SpriteClipSet.Contains"/>.</summary>
        public const string Hurt = "hurt";
        public const string Death = "death";

        /// <summary>Herbe de soin après la récolte ; « idle » tant qu'elle est récoltable.</summary>
        public const string Picked = "picked";
    }
}
