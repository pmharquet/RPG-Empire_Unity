using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    public sealed partial class Pilot
    {
        public const int Bow = 3;

        private const float FightTimeout = 90f;

        // En deçà, un monstre rechargé peut frapper (portée de 50 px, plus l'élan d'une image).
        private const float UnsafeGap = 1.3f;

        // À l'arc, le monstre avance de 3,4 tuiles pendant un tir : il faut partir de plus loin.
        private const float UnsafeGapWithBow = 5f;

        // Un gobelin seul qui vient de frapper laisse 2 s ; reculer d'ici là ferait perdre un coup.
        private const float RespiteSeconds = 1.7f;
        private const float MeleeRadius = 3f;

        // Au-delà, un monstre ne remarque pas le joueur venu frapper son voisin.
        private const float LoneRadius = 7.5f;

        // Se tourner avance le joueur d'un pas de marche (0,05 tuile) : un coup qui frôle la cible la raterait.
        private const double TurnMargin = 0.1;

        private static readonly LookDirection[] Directions =
        {
            LookDirection.Left, LookDirection.Right, LookDirection.Up, LookDirection.Down
        };

        /// <summary>Allonge et cadence de chaque set, en tuiles et en secondes.</summary>
        private static readonly WeaponReach[] Weapons =
        {
            new WeaponReach(40f / 48f, 80f / 48f, 1.02f),
            new WeaponReach(50f / 48f, 150f / 48f, 1.02f),

            // Tir à 6 tuiles, sous les 8 de portée : la cible bouge pendant la visée.
            new WeaponReach(6f, 0.2f, 2.25f)
        };

        private int _readyToAttack;

        public IEnumerator SelectWeapon(int weaponSet)
        {
            yield return Tap(PhysicalKey.Digit1 + (weaponSet - 1));
            yield return WaitUntil($"set {weaponSet} en main", () => View.Player.WeaponSet == weaponSet, 2f);
        }

        /// <summary>Indice du plus proche monstre vivant qui convient, ou -1.</summary>
        public int FindNearest(Func<MonsterView, bool> isWanted)
        {
            MapPosition player = View.Player.Position;
            float bestDistance = float.PositiveInfinity;
            int best = -1;
            for (int i = 0; i < View.Monsters.Count; i++)
            {
                MonsterView monster = View.Monsters[i];
                if (monster.IsAlive && monster.Center.DistanceTo(player) < bestDistance && isWanted(monster))
                {
                    bestDistance = monster.Center.DistanceTo(player);
                    best = i;
                }
            }

            return best;
        }

        /// <summary>Vrai si aucun monstre hostile n'est assez près de celui-ci pour gêner la chasse.</summary>
        public bool IsAlone(MonsterView monster)
        {
            return Threats().All(threat =>
                threat.DistanceTo(monster.Center) > LoneRadius || threat.DistanceTo(monster.Center) == 0f);
        }

        /// <summary>
        /// Approche, vise, frappe, puis recule le temps de la recharge. Se termine à la mort du monstre, ou du joueur.
        /// </summary>
        public IEnumerator Defeat(int monster, int weaponSet)
        {
            string type = View.Monsters[monster].Type;
            Note($"combat contre {type} avec le set {weaponSet}");
            if (View.Player.WeaponSet != weaponSet)
            {
                yield return SelectWeapon(weaponSet);
            }

            int end = Frame + (int)(FightTimeout * FramesPerSecond);
            int deaths = Deaths;
            while (View.Monsters[monster].IsAlive && Deaths == deaths)
            {
                if (Frame > end)
                {
                    throw new JourneyFailure($"{type} toujours debout après {FightTimeout} s");
                }

                if (IsHungry)
                {
                    yield return Eat();
                }
                else if (Frame < _readyToAttack && View.Monsters[monster].IsHostile && !HasRespite())
                {
                    yield return StepBack(monster);
                }
                else if (FindAim(monster) is LookDirection aim)
                {
                    if (Frame >= _readyToAttack)
                    {
                        yield return Strike(aim);
                    }
                    else
                    {
                        StopWalking();
                        yield return null;
                    }
                }
                else
                {
                    yield return Approach(monster);
                }
            }

            StopWalking();
        }

        /// <summary>S'approche jusqu'à ce qu'un coup porte, sans frapper.</summary>
        public IEnumerator GetInReach(int monster)
        {
            int end = Frame + (int)(FightTimeout * FramesPerSecond);
            while (FindAim(monster) == null)
            {
                Check(Frame < end, $"{View.Monsters[monster].Type} rattrapé en {FightTimeout} s");
                yield return Approach(monster);
            }

            StopWalking();
        }

        /// <summary>Frappe une fois dans cette direction et attend la fin du geste.</summary>
        public IEnumerator Strike(LookDirection aim)
        {
            if (View.Player.Facing != aim)
            {
                yield return Face(aim);
            }

            StopWalking();
            float cooldown = Weapons[View.Player.WeaponSet - 1].Cooldown;
            _readyToAttack = Frame + (int)Math.Ceiling(cooldown * FramesPerSecond);
            yield return Tap(PhysicalKey.MouseLeft);
            yield return WaitUntil("fin de l'attaque", () => View.Player.AttackId.Length == 0, 2f);
        }

        /// <summary>Direction dans laquelle un coup couvre le mieux le monstre, ou null si aucun ne porte.</summary>
        public LookDirection? FindAim(int monster)
        {
            WeaponReach weapon = Weapons[View.Player.WeaponSet - 1];
            TileRect target = View.Monsters[monster].Box;
            TileRect player = View.Player.Box;
            LookDirection? best = null;
            double bestCover = 0;
            foreach (LookDirection direction in Directions)
            {
                TileRect hitbox = weapon.HitboxFrom(player, direction);
                double width = Math.Min(hitbox.MaxX, target.MaxX) - Math.Max(hitbox.MinX, target.MinX);
                double depth = Math.Min(hitbox.MaxL, target.MaxL) - Math.Max(hitbox.MinL, target.MinL);
                bool isSideways = direction == LookDirection.Left || direction == LookDirection.Right;
                bool reaches = width > 0 && depth > 0 && (isSideways ? width : depth) >= TurnMargin;
                if (reaches && width * depth > bestCover)
                {
                    best = direction;
                    bestCover = width * depth;
                }
            }

            return best;
        }

        /// <summary>Vrai au corps à corps quand le seul monstre proche vient de frapper.</summary>
        private bool HasRespite()
        {
            MapPosition here = View.Player.Position;
            return View.Player.WeaponSet != Bow
                && Frame - _lastHurt < RespiteSeconds * FramesPerSecond
                && Threats().Count(threat => threat.DistanceTo(here) < MeleeRadius) <= 1;
        }

        private IEnumerator Approach(int monster)
        {
            MapPosition player = View.Player.Position;
            MapPosition target = View.Monsters[monster].Center;
            double dx = View.Monsters[monster].Box.Center.X - View.Player.Box.Center.X;
            double dy = View.Monsters[monster].Box.Center.L - View.Player.Box.Center.L;
            if (Math.Abs(dx) + Math.Abs(dy) > 4 || !IsOpen(player, target))
            {
                yield return ApproachByRoute(monster, target);
                yield break;
            }

            // À l'arc, s'aligner suffit : seul le plus petit des deux écarts est corrigé.
            bool aligns = View.Player.WeaponSet == Bow && Math.Max(Math.Abs(dx), Math.Abs(dy)) > 1.5;
            bool movesX = !aligns || Math.Abs(dx) < Math.Abs(dy);
            bool movesY = !aligns || !movesX;
            Steer(
                movesX ? Direction((float)dx, RunTolerance) : 0, movesY ? Direction((float)dy, RunTolerance) : 0, !aligns);
            yield return null;
        }

        /// <summary>Quelques pas vers le monstre, loin des autres : il bouge, le chemin est refait ensuite.</summary>
        private IEnumerator ApproachByRoute(int monster, MapPosition target)
        {
            List<MapPosition>? route = Routes.Find(
                View.Player.Position, position => position.DistanceTo(target) <= 1.2f, target,
                Threats().Where(threat => threat.DistanceTo(target) > 0f), Bodies(monster));
            if (route == null)
            {
                yield return Wait(0.2f);
                yield break;
            }

            int end = Frame + (FramesPerSecond / 2);
            foreach (MapPosition waypoint in route)
            {
                while (Frame < end && FindAim(monster) == null)
                {
                    MapPosition here = View.Player.Position;
                    int stepX = Direction(waypoint.X - here.X, RunTolerance);
                    int stepY = Direction(waypoint.Row - here.Row, RunTolerance);
                    if (stepX == 0 && stepY == 0)
                    {
                        break;
                    }

                    Steer(stepX, stepY, true);
                    yield return null;
                }
            }

            // Chemin fini sans cible à portée : une image passe quoi qu'il arrive.
            yield return null;
        }

        /// <summary>S'éloigne par la direction la plus dégagée, ou attend si le monstre est assez loin.</summary>
        private IEnumerator StepBack(int monster)
        {
            TileRect threat = View.Monsters[monster].Box;
            TileRect body = View.Player.Box;
            double gapX = Math.Max(threat.MinX - body.MaxX, body.MinX - threat.MaxX);
            double gapY = Math.Max(threat.MinL - body.MaxL, body.MinL - threat.MaxL);
            bool shoots = View.Player.WeaponSet == Bow;
            if (Math.Max(gapX, gapY) > (shoots ? UnsafeGapWithBow : UnsafeGap))
            {
                StopWalking();
                yield return null;
                yield break;
            }

            MapPosition here = View.Player.Position;
            MapPosition[] threats = Threats().Where(position => position.DistanceTo(here) < 8f).ToArray();
            int bestX = 0;
            int bestY = 0;
            float bestScore = float.NegativeInfinity;
            foreach (float stride in new[] { 3f, 1.5f })
            {
                foreach ((int x, int y) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    var there = new MapPosition(here.X + (stride * x), here.Row + (stride * y));
                    float score = threats.Select(position => position.DistanceTo(there)).DefaultIfEmpty(0f).Min();
                    if (score > bestScore && IsOpen(here, there))
                    {
                        bestX = x;
                        bestY = y;
                        bestScore = score;
                    }
                }
            }

            int end = Frame + (FramesPerSecond / 6);
            while (Frame < end)
            {
                Steer(bestX, bestY, true);
                yield return null;
            }
        }

        /// <summary>Vrai si rien n'arrête le joueur entre ces deux positions.</summary>
        public bool IsOpen(MapPosition from, MapPosition to)
        {
            return Map.IsOpen(from, to);
        }

        private readonly struct WeaponReach
        {
            // La cible bouge entre la décision et le coup.
            private const double Margin = 0.15;

            private readonly double _depth;
            private readonly double _halfWidth;

            public WeaponReach(double depth, double width, float cooldown)
            {
                _depth = depth - Margin;
                _halfWidth = width / 2;
                Cooldown = cooldown;
            }

            public float Cooldown { get; }

            public TileRect HitboxFrom(TileRect body, LookDirection direction)
            {
                TilePoint center = body.Center;
                switch (direction)
                {
                    case LookDirection.Up:
                        return TileRect.FromBounds(center.X - _halfWidth, body.MaxL, center.X + _halfWidth, body.MaxL + _depth);
                    case LookDirection.Down:
                        return TileRect.FromBounds(center.X - _halfWidth, body.MinL - _depth, center.X + _halfWidth, body.MinL);
                    case LookDirection.Left:
                        return TileRect.FromBounds(body.MinX - _depth, center.L - _halfWidth, body.MinX, center.L + _halfWidth);
                    default:
                        return TileRect.FromBounds(body.MaxX, center.L - _halfWidth, body.MaxX + _depth, center.L + _halfWidth);
                }
            }
        }
    }
}
