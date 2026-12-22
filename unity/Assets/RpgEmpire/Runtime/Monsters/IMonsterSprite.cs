using System;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Runtime.Monsters
{
    public enum MonsterClip
    {
        Idle,
        Run,
        Attack,

        /// <summary>Facultatif : seuls les orcs, ogres et gobelins ont des planches de recul et de mort.</summary>
        Hurt,
        Death,
    }

    /// <summary>Un monstre à l'écran : corps, ombre et barre de vie. Réutilisable pour un autre du même type.</summary>
    public interface IMonsterSprite : IDisposable
    {
        /// <summary>Durée d'un passage du clip, 0 si le type n'en a pas.</summary>
        float DurationOf(MonsterClip clip);

        /// <summary>Allume ou éteint tout, à la sortie et au retour dans la réserve.</summary>
        void SetActive(bool isActive);

        /// <summary>
        /// Appelable à chaque frame : le clip ne repart que s'il change ou si <paramref name="restart"/> est vrai.
        /// </summary>
        void Show(MonsterClip clip, MonsterFacing facing, bool restart);

        void Animate(float deltaSeconds);

        void SetFlash(bool isFlashing);

        /// <summary>Montre ou cache le corps et son ombre (clignotement de la mort).</summary>
        void SetVisible(bool isVisible);

        /// <param name="ratio">Part des points de vie, de 0 à 1 ; à 0, la barre disparaît.</param>
        void SetHealth(float ratio);

        /// <param name="rank">
        /// Place parmi les monstres affichés, à partir de 0 : à même ligne de pieds, le plus grand passe devant, barre
        /// de vie comprise.
        /// </param>
        void PlaceAt(MapPosition feet, int rank);
    }

    public interface IMonsterSpriteFactory
    {
        /// <summary>Des pieds par rapport à la position du jeu Java, en tuiles.</summary>
        TileVector FeetOffsetOf(string typeId);

        /// <summary>Crée un monstre éteint.</summary>
        IMonsterSprite Create(MonsterDefinition definition);
    }
}
