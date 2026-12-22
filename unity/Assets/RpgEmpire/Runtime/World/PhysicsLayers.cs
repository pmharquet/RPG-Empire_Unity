namespace RpgEmpire.Runtime.World
{
    /// <summary>
    /// Couches physiques, à garder identiques à ProjectSettings/TagManager.asset (un test le vérifie). Elles
    /// servent à des requêtes, sans dynamique ; les déplacements passent par <c>CollisionMap</c>.
    /// </summary>
    public static class PhysicsLayers
    {
        /// <summary>Volumes extrudés du calque <c>collision</c>, jamais la géométrie visible.</summary>
        public const int Obstacle = 6;
        public const int Player = 7;
        public const int Monster = 8;
        public const int Projectile = 9;
    }
}
