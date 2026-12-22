namespace RpgEmpire.Domain.Monsters
{
    /// <summary>Réaction d'un type de monstre à la proximité du joueur.</summary>
    public enum MonsterBehaviour
    {
        /// <summary>Ignore le joueur, même s'il est touché.</summary>
        Wander,

        /// <summary>Poursuit et attaque le joueur.</summary>
        Pursue,

        /// <summary>Fuit le joueur.</summary>
        Flee,
    }
}
