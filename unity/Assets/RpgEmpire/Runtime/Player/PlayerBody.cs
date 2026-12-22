using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Runtime.Player
{
    /// <summary>Emprise au sol du joueur, 30×20 px à partir des pieds.</summary>
    public static class PlayerBody
    {
        public static TileRect At(TileVector feet) => PlayerMetrics.HitboxAt(feet);
    }
}
