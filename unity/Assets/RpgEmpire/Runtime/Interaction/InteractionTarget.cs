#nullable enable

using System;
using RpgEmpire.Domain.Common;

namespace RpgEmpire.Runtime.Interaction
{
    public enum InteractionKind
    {
        /// <summary>PNJ, marchand compris : son dialogue ouvre la boutique (BUG-20).</summary>
        Npc,
        QuestBoard,
        Slideshow,
        Herb
    }

    /// <summary>Point du monde avec lequel la touche F interagit.</summary>
    public sealed class InteractionTarget
    {
        /// <summary>Un vingtième de pixel : absorbe l'arrondi d'un point posé sur le bord d'un carré.</summary>
        private const float SquareTolerance = 0.001f;

        private readonly Func<bool>? _isAvailable;
        private readonly bool _isSquare;

        public InteractionTarget(
            string id,
            InteractionKind kind,
            MapPosition position,
            float reach,
            float promptHeight,
            int priority = 0,
            Func<bool>? isAvailable = null,
            bool isSquare = false)
        {
            Id = id;
            Kind = kind;
            Position = position;
            Reach = reach;
            PromptHeight = promptHeight;
            Priority = priority;
            _isSquare = isSquare;
            _isAvailable = isAvailable;
        }

        /// <summary>Unique parmi les cibles d'un même <see cref="Kind"/>.</summary>
        public string Id { get; }

        public InteractionKind Kind { get; }

        /// <summary>Point au sol dont on mesure la distance aux pieds du joueur.</summary>
        public MapPosition Position { get; }

        /// <summary>Rayon de la zone en tuiles, ou demi-côté si elle est carrée.</summary>
        public float Reach { get; }

        /// <summary>Hauteur du bas de l'invite au-dessus de <see cref="Position"/>, en tuiles.</summary>
        public float PromptHeight { get; }

        /// <summary>La plus haute l'emporte, quelle que soit la distance.</summary>
        public int Priority { get; }

        public bool IsAvailable => _isAvailable == null || _isAvailable();

        /// <param name="player">Pieds du joueur.</param>
        /// <param name="margin">Tolérance ajoutée au rayon. Une zone carrée reste exacte, bords compris.</param>
        public bool IsReachedFrom(MapPosition player, float margin) => _isSquare
            ? Math.Abs(player.X - Position.X) <= Reach + SquareTolerance
                && Math.Abs(player.Row - Position.Row) <= Reach + SquareTolerance
            : Position.DistanceTo(player) < Reach + margin;
    }
}
