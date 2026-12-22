namespace RpgEmpire.Domain.Monsters
{
    public enum MonsterState
    {
        Wander,
        Chase,
        Attack,
        Flee,

        /// <summary>Trop loin de son apparition : y retourne en ignorant le joueur.</summary>
        Return,

        /// <summary>Vient de mourir, encore affichable pendant la durée de mort.</summary>
        Dead,
        AwaitingRespawn,
    }
}
