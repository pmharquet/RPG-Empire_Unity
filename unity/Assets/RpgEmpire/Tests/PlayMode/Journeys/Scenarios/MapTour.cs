using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Traversée de toutes les zones accessibles, chacune annoncée par sa bannière.</summary>
    public static class MapTour
    {
        private const int MaxDeaths = 5;

        // Sans l'Île, que rien ne relie au reste de la carte (MAP-12).
        private static readonly string[] Zones =
        {
            "Port", "Ville", "Village", "Champs", "Plaine", "Petite Île", "Forêt", "Cimetière", "Montagne Ardente",
            "Forêt Sanglante", "Forêt Interdite"
        };

        public static IEnumerator Run(Pilot pilot)
        {
            yield return Opening.StartNewGame(pilot);
            IGameView view = pilot.View;
            var remaining = new HashSet<string>(Zones);
            yield return Enter(pilot, remaining);
            yield return pilot.WaitUntil("bannière effacée", () => view.Banner.Length == 0, 6f);

            while (remaining.Count > 0)
            {
                yield return pilot.WalkUntil(
                    $"une zone parmi {string.Join(", ", remaining.OrderBy(zone => zone))}",
                    position => view.ZoneAt(position) is string zone && remaining.Contains(zone));
                Pilot.Check(pilot.Deaths <= MaxDeaths, $"moins de {MaxDeaths + 1} morts pendant la traversée");
                yield return Enter(pilot, remaining);
            }
        }

        private static IEnumerator Enter(Pilot pilot, HashSet<string> remaining)
        {
            string zone = pilot.View.ZoneAt(pilot.View.Player.Position) ?? string.Empty;
            Pilot.Check(remaining.Remove(zone), $"« {zone} » est une zone attendue");
            pilot.Note($"arrive dans la zone {zone}");
            yield return pilot.WaitUntil($"bannière « {zone} »", () => pilot.View.Banner == zone, 1f);
        }
    }
}
