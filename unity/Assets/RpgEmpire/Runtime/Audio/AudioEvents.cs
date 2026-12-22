namespace RpgEmpire.Runtime.Audio
{
    /// <summary>
    /// Événements de audio.json. Le son d'une attaque porte l'identifiant de l'attaque (CBT-13) :
    /// ONE_SLASH1, ONE_SLASH2, ONE_DODGE, POL_SLASH1, BOW_SHOOT1.
    /// </summary>
    public static class AudioEvents
    {
        public const string Intro = "intro";

        /// <summary>Monstre blessé.</summary>
        public const string Hit = "hit";

        /// <summary>Mort d'un monstre.</summary>
        public const string Death = "death";

        // Les sons du joueur sont à part : un monstre touché au même instant ne doit ni les remplacer ni les retarder.

        /// <summary>Joueur blessé.</summary>
        public const string Hurt = "hurt";

        /// <summary>Coup reçu et bloqué par le joueur.</summary>
        public const string Parry = "parry";

        public const string PlayerDeath = "playerDeath";
    }
}
