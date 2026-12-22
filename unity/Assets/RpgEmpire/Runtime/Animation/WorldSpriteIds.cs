using RpgEmpire.Domain.Relief;

namespace RpgEmpire.Runtime.Animation
{
    /// <summary>
    /// Petits objets du monde de <see cref="CharacterSpriteLibrary"/>. Les repères (exclamation, invite, barre de vie)
    /// ne sont pas éclairés et leur hauteur absolue est leur niveau dans <see cref="DepthOrder"/>.
    /// </summary>
    public static class WorldSpriteIds
    {
        /// <summary>Flèche en vol, quatre directions, à plat, origine au milieu.</summary>
        public const string Arrow = "arrow";

        /// <summary>Herbe de soin : clip « idle », puis <see cref="ClipIds.Picked"/> après la récolte.</summary>
        public const string HealingHerb = "healing-herb";

        /// <summary>Exclamation du tableau de quêtes, origine en bas au milieu, au-dessus des calques hauts.</summary>
        public const string Exclamation = "exclamation";

        /// <summary>Invite de la touche F, origine en bas au milieu, au-dessus des calques hauts.</summary>
        public const string KeyF = "key-f";

        /// <summary>Fond de la barre de vie des monstres, origine en bas à gauche, à caler au pixel.</summary>
        public const string HealthBar = "health-bar";

        /// <summary>Jauge pleine, origine en bas à gauche : échelle X = part de vie restante.</summary>
        public const string HealthBarFill = "health-bar-fill";
    }
}
