using System;
using System.Collections;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Achat, équipement, effet mesuré sur les dégâts, revente. Couvre BUG-12, BUG-16 et BUG-20.</summary>
    public static class Shopping
    {
        private const string Sword = "epee-acier";
        private const int SwordPrice = 60;
        private const int SwordResale = 30;
        private const int SwordBonus = 5;
        private const string Meat = "boeuf";
        private const int MeatPrice = 10;
        private const string Coins = "piece-astrale";
        private const int MaxStrikes = 15;

        public static IEnumerator Run(Pilot pilot)
        {
            yield return Opening.StartNewGame(pilot);
            int baseDamage = 0;
            yield return MeasureDamage(pilot, damage => baseDamage = damage);

            yield return pilot.TalkTo(pilot.Npc("jean-benoit"));
            int coins = pilot.Count(Coins);
            yield return pilot.SelectItem(Sword);
            yield return pilot.Tap(PhysicalKey.Space);
            yield return pilot.WaitUntil("épée achetée", () => pilot.Count(Sword) == 1, 1f);
            Pilot.CheckEqual(coins - SwordPrice, pilot.Count(Coins), "pièces après l'achat");

            // Plus assez pour une seconde fois deux : le refus ne coûte rien et s'explique.
            yield return pilot.Tap(PhysicalKey.Space);
            yield return pilot.WaitUntil("seconde épée achetée", () => pilot.Count(Sword) == 2, 1f);
            yield return pilot.Tap(PhysicalKey.Space);
            Pilot.CheckEqual(2, pilot.Count(Sword), "épées après un achat trop cher");
            Pilot.CheckEqual(coins - (2 * SwordPrice), pilot.Count(Coins), "pièces après un achat trop cher");
            Pilot.Check(pilot.View.Message.Length > 0, "un message explique le refus");
            yield return Sell(pilot, Sword, SwordResale);
            yield return pilot.CloseWith(PhysicalKey.F);

            yield return pilot.Equip(Sword);
            int armedDamage = 0;
            yield return MeasureDamage(pilot, damage => armedDamage = damage);
            Pilot.CheckEqual(baseDamage + SwordBonus, armedDamage, "dégâts avec l'épée en acier");

            yield return pilot.TalkTo(pilot.Npc("jean-benoit"));
            yield return Sell(pilot, Sword, SwordResale);
            Pilot.Check(!pilot.View.IsEquipped(Sword), "la dernière épée vendue n'est plus équipée");
            yield return BuyAfterSelling(pilot);
            yield return pilot.CloseWith(PhysicalKey.F);
        }

        /// <summary>BUG-16 : l'achat qui suit une vente ne rend pas l'objet vendu et garde le gain.</summary>
        private static IEnumerator BuyAfterSelling(Pilot pilot)
        {
            int coins = pilot.Count(Coins);
            int meat = pilot.Count(Meat);
            yield return pilot.Tap(PhysicalKey.Q);
            yield return pilot.SelectItem(Meat);
            yield return pilot.Tap(PhysicalKey.Space);
            yield return pilot.WaitUntil("viande achetée", () => pilot.Count(Meat) == meat + 1, 1f);
            Pilot.CheckEqual(coins - MeatPrice, pilot.Count(Coins), "pièces après une vente puis un achat");
            Pilot.CheckEqual(0, pilot.Count(Sword), "épées après une vente puis un achat");
        }

        private static IEnumerator Sell(Pilot pilot, string itemId, int price)
        {
            int coins = pilot.Count(Coins);
            int quantity = pilot.Count(itemId);
            yield return pilot.Tap(PhysicalKey.E);
            yield return pilot.SelectItem(itemId);
            yield return pilot.Tap(PhysicalKey.Space);
            yield return pilot.WaitUntil($"{itemId} vendu", () => pilot.Count(itemId) == quantity - 1, 1f);
            Pilot.CheckEqual(coins + price, pilot.Count(Coins), "pièces après la vente");
        }

        /// <summary>PV retirés par un seul coup d'épée sur un monstre neuf.</summary>
        private static IEnumerator MeasureDamage(Pilot pilot, Action<int> report)
        {
            pilot.Note("mesure les dégâts d'un coup");
            yield return pilot.SelectWeapon(1);
            for (int i = 0; i < MaxStrikes; i++)
            {
                int target = pilot.FindNearest(
                    monster => monster.Type == "rabbit" && monster.Health == monster.MaxHealth && pilot.IsAlone(monster));
                Pilot.Check(target >= 0, "il reste un lapin intact, loin des monstres");
                yield return pilot.GetInReach(target);
                int health = pilot.View.Monsters[target].Health;
                if (pilot.FindAim(target) is LookDirection aim)
                {
                    yield return pilot.Strike(aim);
                }

                int damage = health - pilot.View.Monsters[target].Health;
                if (damage > 0)
                {
                    report(damage);
                    yield break;
                }

                yield return pilot.Wait(1f);
            }

            throw new JourneyFailure($"Aucun lapin touché en {MaxStrikes} coups");
        }
    }
}
