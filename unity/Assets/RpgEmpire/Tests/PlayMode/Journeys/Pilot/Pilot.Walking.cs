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
        private const float RunSpeed = 6.25f;
        private const float WalkSpeed = RunSpeed / 2f;

        private const float StuckSeconds = 0.5f;
        private const float StuckDistance = 0.1f;
        private const int MaxStuck = 5;

        // Un arrêt plus loin est un autre monstre, pas le même obstacle.
        private const float StuckArea = 1.5f;

        // Le parcours juge les morts, mais seulement une fois arrivé : sans limite, la marche ne finirait pas.
        private const int MaxDeathsPerWalk = 10;

        // Le monstre est au contact : le joueur s'arrête contre lui, à une case près.
        private const double ContactGap = WalkMap.Step;

        // Au pas, le temps de dépasser ce qui a arrêté le joueur.
        private const float CarefulDistance = 1f;

        // Les monstres bougent : le chemin est refait souvent quand il y en a près.
        private const float RerouteSeconds = 1.5f;
        private const float RerouteDistance = 10f;

        private WalkMap? _map;
        private RouteFinder? _routes;

        /// <summary>PV sous lesquels le pilote mange, s'il a de quoi ; 0 pour ne jamais s'arrêter.</summary>
        public int HealBelow { get; set; } = 45;

        private WalkMap Map => _map ??= new WalkMap(View.Collisions, Footprint.Player);

        private RouteFinder Routes => _routes ??= new RouteFinder(Map);

        private float RunTolerance => Tolerance(RunSpeed);

        private bool IsHungry => View.Player.Health <= HealBelow && Foods().Any();

        /// <summary>Court jusqu'à moins de <paramref name="reach"/> tuiles d'un point.</summary>
        public IEnumerator WalkTo(string name, MapPosition target, float reach = 0.8f)
        {
            return WalkUntil(name, position => position.DistanceTo(target) <= reach, target);
        }

        /// <summary>
        /// Court jusqu'à la plus proche position qui convient, comme un joueur pressé : en évitant les monstres, en
        /// mangeant au besoin et en repartant après une mort. Échoue si le chemin n'existe pas, reste bloqué au même
        /// endroit sans que le joueur meure, ou le tue trop souvent.
        /// </summary>
        public IEnumerator WalkUntil(string name, Func<MapPosition, bool> isGoal, MapPosition? towards = null)
        {
            Note($"marche vers {name}");
            var stops = new List<MapPosition>();
            bool careful = false;
            int firstDeaths = Deaths;
            int deaths = Deaths;
            while (!isGoal(View.Player.Position))
            {
                int start = Frame;
                List<MapPosition> route = Routes.Find(
                    View.Player.Position, position => IsWellInside(position, isGoal), towards, Threats(), Bodies())
                    ?? throw new JourneyFailure($"Aucun chemin à pied de {View.Player.Position} vers {name}");
                var walk = new WalkResult();
                yield return Follow(route, isGoal, careful, walk);
                if (Frame == start)
                {
                    walk.IsStuck = true;
                    yield return null;
                }

                if (Deaths != deaths)
                {
                    // Le joueur repart du Port : repasser au même endroit n'est pas y rester bloqué.
                    deaths = Deaths;
                    stops.Clear();
                    Check(
                        deaths - firstDeaths <= MaxDeathsPerWalk,
                        $"moins de {MaxDeathsPerWalk + 1} morts en allant vers {name}");
                }

                careful = walk.IsStuck;
                if (walk.IsStuck)
                {
                    MapPosition here = View.Player.Position;
                    stops.Add(here);
                    if (stops.Count(stop => stop.DistanceTo(here) < StuckArea) > MaxStuck)
                    {
                        throw new JourneyFailure($"Bloqué en {here} en allant vers {name}");
                    }

                    int blocker = FindNearest(monster => monster.IsHostile && IsTouching(monster));
                    if (blocker >= 0)
                    {
                        yield return ClearTheWay(blocker);
                    }
                }

                if (IsHungry)
                {
                    yield return Eat();
                }
            }

            StopWalking();
            yield return null;
        }

        /// <summary>
        /// Combat le monstre hostile qui tient le passage : il ne s'écartera pas, et frappe le joueur qui pousse contre
        /// lui. Reprend ensuite l'arme que le parcours avait choisie.
        /// </summary>
        private IEnumerator ClearTheWay(int monster)
        {
            const int Halberd = 2;
            int weaponSet = View.Player.WeaponSet;
            int deaths = Deaths;
            yield return Defeat(monster, Halberd);
            if (Deaths == deaths && View.Player.WeaponSet != weaponSet)
            {
                yield return SelectWeapon(weaponSet);
            }
        }

        private bool IsTouching(MonsterView monster)
        {
            TileRect body = View.Player.Box;
            return TileRect.FromBounds(
                body.MinX - ContactGap, body.MinL - ContactGap, body.MaxX + ContactGap, body.MaxL + ContactGap)
                .Overlaps(monster.Box);
        }

        /// <summary>Tourne le joueur, d'un pas au plus.</summary>
        public IEnumerator Face(LookDirection direction)
        {
            StopWalking();
            PhysicalKey key = Controls.Towards(direction);
            Hold(key, true);
            yield return WaitUntil($"regard vers {direction}", () => View.Player.Facing == direction, 3f);
            Hold(key, false);
        }

        public void StopWalking()
        {
            Steer(0, 0, false);
        }

        /// <summary>Vrai si l'arrivée convient aussi quand le pilote s'arrête à côté du point visé.</summary>
        private bool IsWellInside(MapPosition position, Func<MapPosition, bool> isGoal)
        {
            return isGoal(position)
                && isGoal(new MapPosition(position.X - RunTolerance, position.Row - RunTolerance))
                && isGoal(new MapPosition(position.X + RunTolerance, position.Row - RunTolerance))
                && isGoal(new MapPosition(position.X - RunTolerance, position.Row + RunTolerance))
                && isGoal(new MapPosition(position.X + RunTolerance, position.Row + RunTolerance));
        }

        /// <summary>
        /// La fenêtre d'arrivée dépasse d'un cheveu le pas d'une image : le pilote ne peut pas osciller autour. En temps
        /// réel, une image lente fait plusieurs pas.
        /// </summary>
        private float Tolerance(float speed) => 0.56f * speed * Math.Max(FrameSeconds, 1f / FramesPerSecond);

        private static int Direction(float delta, float tolerance)
        {
            return Math.Abs(delta) <= tolerance ? 0 : Math.Sign(delta);
        }

        private IEnumerator Follow(
            List<MapPosition> route, Func<MapPosition, bool> isGoal, bool careful, WalkResult result)
        {
            int deaths = Deaths;
            int reroute = Frame + (int)(RerouteSeconds * FramesPerSecond);
            int checkpointFrame = Frame;
            MapPosition start = View.Player.Position;
            MapPosition checkpoint = start;
            foreach (MapPosition waypoint in route)
            {
                while (true)
                {
                    float tolerance = Tolerance(careful ? WalkSpeed : RunSpeed);
                    MapPosition here = View.Player.Position;
                    int dx = Direction(waypoint.X - here.X, tolerance);
                    int dy = Direction(waypoint.Row - here.Row, tolerance);
                    if (dx == 0 && dy == 0)
                    {
                        break;
                    }

                    Steer(dx, dy, !careful);
                    yield return null;
                    here = View.Player.Position;
                    if (Deaths != deaths || isGoal(here) || IsHungry)
                    {
                        yield break;
                    }

                    if (View.Screen != ScreenKind.Playing)
                    {
                        throw new JourneyFailure($"Écran {View.Screen} ouvert pendant la marche");
                    }

                    if (Frame - checkpointFrame >= StuckSeconds * FramesPerSecond)
                    {
                        if (checkpoint.DistanceTo(here) < StuckDistance)
                        {
                            Note($"arrêté en {here}, nouvel essai au pas");
                            result.IsStuck = true;
                            yield break;
                        }

                        checkpoint = here;
                        checkpointFrame = Frame;
                    }

                    if (careful && start.DistanceTo(here) > CarefulDistance)
                    {
                        yield break;
                    }

                    if (Frame >= reroute && Threats().Any(threat => threat.DistanceTo(here) < RerouteDistance))
                    {
                        yield break;
                    }
                }
            }
        }

        private void Steer(int dx, int dy, bool run)
        {
            Hold(Controls.Run, run && (dx != 0 || dy != 0));
            Hold(Controls.Left, dx < 0);
            Hold(Controls.Right, dx > 0);
            Hold(Controls.Down, dy < 0);
            Hold(Controls.Up, dy > 0);
        }

        private IEnumerable<MapPosition> Threats()
        {
            return View.Monsters
                .Where(monster => monster.IsAlive && monster.IsHostile)
                .Select(monster => monster.Center);
        }

        /// <summary>Place des monstres proches, élargie de ce que le pilote rate en s'arrêtant.</summary>
        private IEnumerable<TileRect> Bodies(int except = -1)
        {
            const double Margin = 0.1;
            MapPosition here = View.Player.Position;
            for (int i = 0; i < View.Monsters.Count; i++)
            {
                MonsterView monster = View.Monsters[i];
                if (i != except && monster.IsAlive && monster.Center.DistanceTo(here) < RerouteDistance)
                {
                    yield return TileRect.FromBounds(
                        monster.Box.MinX - Margin, monster.Box.MinL - Margin,
                        monster.Box.MaxX + Margin, monster.Box.MaxL + Margin);
                }
            }
        }

        private sealed class WalkResult
        {
            public bool IsStuck { get; set; }
        }
    }
}
