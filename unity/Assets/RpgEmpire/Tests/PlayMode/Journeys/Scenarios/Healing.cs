using System;
using System.Collections;
using System.Linq;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Potion et viande : refusées à pleine vie, puis consommées à la suite après de vrais coups. Le soin, la quantité
    /// et la jauge sont relevés à chaque fois. Couvre OBJ-01.
    /// </summary>
    public static class Healing
    {
        private const string Potion = "potion";
        private const int PotionHeal = 50;
        private const string Meat = "boeuf";
        private const int MeatHeal = 20;

        // Assez bas pour que la potion et une viande soignent en entier, et que la viande suivante dépasse le maximum.
        private const int Wounded = 20;
        private const float PackRadius = 9f;

        /// <param name="pilot">Joueur automatique.</param>
        /// <param name="readGauge">Part remplie de la jauge de vie affichée, de 0 à 1.</param>
        public static IEnumerator Run(Pilot pilot, Func<float> readGauge)
        {
            yield return Opening.StartNewGame(pilot);

            // Sinon le pilote mange de lui-même en chemin.
            pilot.HealBelow = 0;
            yield return pilot.OpenInventory();
            yield return BeRefused(pilot, readGauge, Potion);
            yield return BeRefused(pilot, readGauge, Meat);
            yield return pilot.CloseWith(PhysicalKey.E);

            yield return GetWounded(pilot);

            // L'inventaire arrête le monde : seuls les objets y changent la vie.
            yield return pilot.OpenInventory();
            Pilot.CheckEqual(0, pilot.Deaths, "morts avant de se soigner");
            yield return CheckGauge(pilot, readGauge);

            // À la suite : le soin de la viande s'ajoute à celui de la potion, puis s'arrête au maximum.
            yield return Consume(pilot, readGauge, Potion, PotionHeal);
            yield return Consume(pilot, readGauge, Meat, MeatHeal);
            yield return Consume(pilot, readGauge, Meat, MeatHeal);
            Pilot.CheckEqual(pilot.View.Player.MaxHealth, pilot.View.Player.Health, "PV après les trois soins");
            yield return BeRefused(pilot, readGauge, Meat);
            yield return pilot.CloseWith(PhysicalKey.E);
        }

        /// <summary>Rejoint le gobelin le moins entouré et se laisse frapper.</summary>
        private static IEnumerator GetWounded(Pilot pilot)
        {
            int goblin = pilot.FindNearest(monster => monster.Type == "goblin" && CountCompanions(pilot, monster) <= 1);
            Pilot.Check(goblin >= 0, "un gobelin avec un seul voisin au plus");
            yield return pilot.WalkUntil(
                "un gobelin",
                position => position.DistanceTo(pilot.View.Monsters[goblin].Center) < 5f
                    && pilot.IsOpen(position, pilot.View.Monsters[goblin].Center),
                pilot.View.Monsters[goblin].Center);

            pilot.Note("se laisse frapper");
            yield return pilot.WaitUntil($"{Wounded} PV ou moins", () => pilot.View.Player.Health <= Wounded, 60f);
        }

        private static int CountCompanions(Pilot pilot, MonsterView goblin)
        {
            return pilot.View.Monsters.Count(monster =>
            {
                float distance = monster.Spawn.DistanceTo(goblin.Spawn);
                return monster.IsAlive && monster.IsHostile && distance > 0f && distance < PackRadius;
            });
        }

        private static IEnumerator Consume(Pilot pilot, Func<float> readGauge, string itemId, int heal)
        {
            int health = pilot.View.Player.Health;
            int quantity = pilot.Count(itemId);
            pilot.Note($"consomme {itemId} à {health} PV");
            yield return pilot.SelectItem(itemId);
            CheckShownQuantity(pilot, itemId, quantity);
            yield return pilot.Tap(PhysicalKey.Space);

            Pilot.CheckEqual(quantity - 1, pilot.Count(itemId), $"{itemId} après en avoir consommé un");
            Pilot.CheckEqual(
                Math.Min(health + heal, pilot.View.Player.MaxHealth), pilot.View.Player.Health, $"PV après {itemId}");
            if (quantity > 1)
            {
                CheckShownQuantity(pilot, itemId, quantity - 1);
            }
            else
            {
                Pilot.Check(
                    !pilot.View.SelectedText.StartsWith(pilot.View.ItemName(itemId), StringComparison.Ordinal),
                    $"{itemId} épuisé quitte la liste");
            }

            yield return CheckGauge(pilot, readGauge);
        }

        /// <summary>À pleine vie, l'objet n'est pas gaspillé et l'écran dit pourquoi.</summary>
        private static IEnumerator BeRefused(Pilot pilot, Func<float> readGauge, string itemId)
        {
            Pilot.CheckEqual(pilot.View.Player.MaxHealth, pilot.View.Player.Health, "PV avant le refus");
            int quantity = pilot.Count(itemId);
            pilot.Note($"essaie {itemId} à pleine vie");
            yield return pilot.SelectItem(itemId);
            yield return pilot.Tap(PhysicalKey.Space);

            Pilot.CheckEqual(quantity, pilot.Count(itemId), $"{itemId} après un refus");
            Pilot.CheckEqual(pilot.View.Player.MaxHealth, pilot.View.Player.Health, "PV après le refus");
            CheckShownQuantity(pilot, itemId, quantity);
            Pilot.Check(pilot.View.Message.Length > 0, "un message explique le refus");
            yield return CheckGauge(pilot, readGauge);
        }

        private static void CheckShownQuantity(Pilot pilot, string itemId, int quantity) => Pilot.CheckEqual(
            $"{pilot.View.ItemName(itemId)} (x{quantity})", pilot.View.SelectedText, "ligne choisie");

        private static IEnumerator CheckGauge(Pilot pilot, Func<float> readGauge)
        {
            PlayerView player = pilot.View.Player;
            float expected = player.Health / (float)player.MaxHealth;
            return pilot.WaitUntil(
                $"jauge de vie à {player.Health} / {player.MaxHealth}",
                () => Math.Abs(readGauge() - expected) < 0.001f, 1f);
        }
    }
}
