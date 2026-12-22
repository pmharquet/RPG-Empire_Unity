using System;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Runtime.Monsters
{
    /// <summary>Un monstre sur la carte : son état de domaine, sa position réelle et ce qu'il montre.</summary>
    public sealed class MonsterActor
    {
        internal MonsterActor(int id, Monster monster)
        {
            Id = id;
            Monster = monster;
            Body = new Footprint(monster.Definition.BoxSize);
            Place(monster.Position);
        }

        /// <summary>Rang du point d'apparition, stable pendant toute la partie.</summary>
        public int Id { get; }

        public MonsterDefinition Definition => Monster.Definition;

        public int Health => Monster.Health;

        public bool IsAlive => Monster.IsAlive;

        public MonsterState State => Monster.State;

        public TileVector SpawnPosition => Monster.SpawnPosition;

        /// <inheritdoc cref="Monster.RemainingPath"/>
        public ReadOnlySpan<TileVector> RemainingPath => Monster.RemainingPath;

        /// <summary>Pieds, et centre de la boîte de collision, à la fin du dernier pas.</summary>
        public TileVector Position { get; internal set; }

        public MonsterFacing Facing { get; internal set; }

        public MonsterAnimation Animation { get; internal set; }

        /// <summary>Attaques lancées depuis la création : un changement signale un nouveau coup.</summary>
        public int AttackCount { get; internal set; }

        /// <summary>Coups reçus depuis la création.</summary>
        public int HitCount { get; internal set; }

        internal Monster Monster { get; }

        internal Footprint Body { get; }

        internal float Radius => Definition.BoxSize.X * 0.5f;

        internal TileVector PreviousPosition { get; set; }

        /// <summary>Déplacement demandé pour ce pas.</summary>
        internal TileVector Wish { get; set; }

        internal float BlockedSeconds { get; set; }

        /// <summary>Traverse les autres monstres, le temps de sortir d'un face-à-face sans issue.</summary>
        internal bool IsPassingThrough { get; set; }

        /// <summary>Côté choisi pour contourner : 1 à droite du déplacement, -1 à gauche.</summary>
        internal int BypassSide { get; set; } = 1;

        /// <summary>
        /// Sens choisi pour faire le tour du joueur : 1 inverse des aiguilles d'une montre, -1 l'autre, 0 aucun.
        /// </summary>
        internal int PlayerTurn { get; set; }

        /// <summary>Secondes pendant lesquelles le monstre attend au lieu de contourner.</summary>
        internal float BypassRest { get; set; }

        /// <summary>Essai en cours : lieu de départ, durée et longueur des déplacements demandés.</summary>
        internal TileVector TrialStart { get; private set; }

        internal float TrialSeconds { get; set; }

        internal float TrialWanted { get; set; }

        /// <summary>Position affichée entre les deux derniers pas.</summary>
        /// <param name="alpha">0 : pas précédent ; 1 : dernier pas.</param>
        public TileVector PositionAt(float alpha) => PreviousPosition + ((Position - PreviousPosition) * alpha);

        /// <summary>Pose le monstre sans que l'affichage n'interpole depuis l'ancien lieu.</summary>
        internal void Place(TileVector position)
        {
            Position = position;
            PreviousPosition = position;
            Wish = TileVector.Zero;
            BlockedSeconds = 0f;
            IsPassingThrough = false;
            PlayerTurn = 0;
            ResetBypass();
        }

        internal void ResetBypass()
        {
            BypassRest = 0f;
            StartTrial();
        }

        internal void StartTrial()
        {
            TrialStart = Position;
            TrialSeconds = 0f;
            TrialWanted = 0f;
        }
    }
}
