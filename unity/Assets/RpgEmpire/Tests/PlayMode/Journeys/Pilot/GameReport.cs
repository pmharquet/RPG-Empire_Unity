using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using RpgEmpire.Domain.Common;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Photographie de la partie : compare deux états et décrit le jeu en cas d'échec.</summary>
    public static class GameReport
    {
        public const int QuestCount = 8;

        private const string Absent = "absent";
        private const float NearbyDistance = 12f;

        /// <summary>État de la partie que la sauvegarde doit restituer.</summary>
        public static IReadOnlyDictionary<string, string> Capture(IGameView view)
        {
            PlayerView player = view.Player;
            var state = new SortedDictionary<string, string>(StringComparer.Ordinal)
            {
                ["nom"] = player.Name,
                ["position"] = Format(player.Position),
                ["orientation"] = player.Facing.ToString(),
                ["pv"] = $"{player.Health}/{player.MaxHealth}",
                ["set"] = player.WeaponSet.ToString(CultureInfo.InvariantCulture)
            };

            foreach (KeyValuePair<string, int> item in view.Items.Where(item => item.Value > 0))
            {
                state[$"objet {item.Key}"] = item.Value + (view.IsEquipped(item.Key) ? " (équipé)" : string.Empty);
            }

            for (int id = 1; id <= QuestCount; id++)
            {
                state[$"quête {id}"] = view.Quest(id).ToString();
            }

            return state;
        }

        /// <summary>Écarts entre deux états ; vide s'ils sont identiques.</summary>
        public static string Compare(
            IReadOnlyDictionary<string, string> before, IReadOnlyDictionary<string, string> after)
        {
            IEnumerable<string> differences = before.Keys.Union(after.Keys)
                .Select(key => (
                    Key: key,
                    Was: before.TryGetValue(key, out string was) ? was : Absent,
                    Now: after.TryGetValue(key, out string now) ? now : Absent))
                .Where(entry => entry.Was != entry.Now)
                .Select(entry => $"{entry.Key} : {entry.Was} -> {entry.Now}");
            return string.Join(" ; ", differences);
        }

        /// <summary>Ne lève jamais : un constat d'échec ne doit pas masquer l'échec.</summary>
        public static string Describe(IGameView view)
        {
            var text = new StringBuilder();
            try
            {
                text.AppendLine($"écran {view.Screen}, sélection « {view.SelectedText} », message « {view.Message} »");
                if (!view.HasGame)
                {
                    return text.AppendLine("aucune partie").ToString();
                }

                foreach (KeyValuePair<string, string> entry in Capture(view))
                {
                    text.AppendLine($"{entry.Key} : {entry.Value}");
                }

                MapPosition player = view.Player.Position;
                text.AppendLine($"zone : {view.ZoneAt(player) ?? "aucune"}, bannière « {view.Banner} »");
                text.AppendLine($"attaque en cours : « {view.Player.AttackId} »");
                foreach (MonsterView monster in view.Monsters
                    .Where(monster => monster.IsAlive && monster.Center.DistanceTo(player) < NearbyDistance))
                {
                    text.AppendLine($"{monster.Type} en {Format(monster.Center)}, {monster.Health} PV");
                }
            }
            catch (Exception exception)
            {
                text.AppendLine($"(état illisible : {exception.Message})");
            }

            return text.ToString();
        }

        private static string Format(MapPosition position)
        {
            return string.Format(CultureInfo.InvariantCulture, "({0:0.00} ; {1:0.00})", position.X, position.Row);
        }
    }
}
