using System;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Domain.World
{
    /// <summary>Obstacles fixes de la carte. Tout ce qui sort des bornes est bloqué (MAP-11).</summary>
    public sealed class CollisionMap
    {
        /// <summary>
        /// Jeu laissé devant un obstacle (0,048 px) : la position peut être arrondie en float sans jamais
        /// se retrouver dans le mur.
        /// </summary>
        public const double ContactSkin = 1e-3;

        private const double SweepPrecision = 1e-6;

        private readonly SpatialIndex _index;

        public CollisionMap(TileRect bounds, IEnumerable<CollisionShape> shapes)
        {
            Bounds = bounds;
            Shapes = shapes.ToArray();
            _index = new SpatialIndex(bounds, Shapes);
        }

        public TileRect Bounds { get; }

        public IReadOnlyList<CollisionShape> Shapes { get; }

        public bool IsBlocked(in TileRect rect) => !Bounds.Contains(rect) || _index.AnyOverlap(rect);

        /// <summary>Formes qui chevauchent le rectangle, hors bornes de carte.</summary>
        public void Query(in TileRect rect, List<CollisionShape> results) => _index.Query(rect, results);

        /// <summary>
        /// Déplace un rectangle selon X puis selon L (JOU-05). Un axe bloqué s'arrête au contact, l'autre continue.
        /// Le trajet entier est testé : aucun mur n'est traversé, quelle que soit la durée de la frame.
        /// </summary>
        public MoveResult Move(in TileRect rect, double deltaX, double deltaL)
        {
            double movedX = SweepAxis(rect, Axis.X, deltaX);
            TileRect afterX = rect.Translate(movedX, 0);
            double movedL = SweepAxis(afterX, Axis.L, deltaL);
            return new MoveResult(afterX.Translate(0, movedL), movedX, movedL, movedX != deltaX, movedL != deltaL);
        }

        private double SweepAxis(in TileRect rect, Axis axis, double delta)
        {
            if (delta == 0)
            {
                return 0;
            }

            if (IsBlocked(rect))
            {
                // Déjà dans un obstacle : seule une arrivée libre est acceptée, ce qui permet d'en sortir.
                TileRect target = axis == Axis.X ? rect.Translate(delta, 0) : rect.Translate(0, delta);
                return IsBlocked(target) ? 0 : delta;
            }

            double sign = Math.Sign(delta);
            double blockedAt = Math.Abs(delta) + ContactSkin;
            if (!IsBlocked(rect.Sweep(axis, sign * blockedAt)))
            {
                return delta;
            }

            // La surface balayée grandit avec la distance : le premier contact se trouve par dichotomie.
            double freeUntil = 0;
            while (blockedAt - freeUntil > SweepPrecision)
            {
                double middle = (freeUntil + blockedAt) / 2;
                if (IsBlocked(rect.Sweep(axis, sign * middle)))
                {
                    blockedAt = middle;
                }
                else
                {
                    freeUntil = middle;
                }
            }

            return sign * Math.Max(0, freeUntil - ContactSkin);
        }
    }

    public readonly struct MoveResult
    {
        public MoveResult(TileRect rect, double deltaX, double deltaL, bool blockedX, bool blockedL)
        {
            Rect = rect;
            DeltaX = deltaX;
            DeltaL = deltaL;
            BlockedX = blockedX;
            BlockedL = blockedL;
        }

        /// <summary>Rectangle à l'arrivée.</summary>
        public TileRect Rect { get; }

        /// <summary>Déplacement réellement effectué, à ajouter à la position de l'entité.</summary>
        public double DeltaX { get; }

        public double DeltaL { get; }

        public bool BlockedX { get; }

        public bool BlockedL { get; }
    }
}
