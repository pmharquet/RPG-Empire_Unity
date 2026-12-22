using System;
using System.Collections;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Défense du joueur mesurée sur de vrais coups : bouclier et son arc, armures, retour visible et sonore. Couvre
    /// CBT-07, CBT-11, BUG-06 et BUG-12.
    /// </summary>
    public static class ShieldAndArmor
    {
        // Valeurs des données : gobelin de monsters.json, blocage de weapons.json. Aucune n'est lue dans le jeu, pour
        // qu'un jeu qui se trompe ne corrige pas aussi l'attendu.
        private const int GoblinDamage = 10;
        private const int BlockPercent = 60;
        private const float BlockHalfAngle = 45f;
        private const int BlockedDamage = 4;
        private const string BestArmor = "armure-carbone";
        private const int BestArmorPercent = 30;
        private const int BestArmorDamage = 7;

        // Le bouclier et l'armure en carbone coûtent 240 pièces, le joueur en a 150.
        private const int HuntId = 3;
        private const string HuntTitle = "Chasse aux lapins";
        private const int HuntReward = 150;
        private const int MaxRabbits = 15;
        private const int MaxBoardRows = 10;
        private const string Coins = "piece-astrale";

        private const string BlockSound = "ONE_DODGE";
        private const string ParrySound = "ONE_PARRY";
        private const string HurtSound = "HIT";

        private static readonly LookDirection[] Directions =
        {
            LookDirection.Down, LookDirection.Up, LookDirection.Left, LookDirection.Right
        };

        /// <summary>Même gobelin, même attaque : un coup sans défense, puis un, de ce côté, bouclier levé.</summary>
        public static IEnumerator Shield(Pilot pilot, IPlayerWitness witness, HitSide side)
        {
            yield return Opening.StartNewGame(pilot);
            var duel = new GoblinDuel(pilot, witness);
            yield return duel.Begin();
            yield return duel.TakeHit();
            CheckLoss(witness, duel.Last, GoblinDamage, 0, "sans défense");

            yield return duel.TakeHitWithShield(side);
            int expected = side == HitSide.Front ? BlockedDamage : GoblinDamage;
            CheckLoss(witness, duel.Last, expected, 0, $"bouclier levé, coup {side}");
            Pilot.CheckEqual(0, pilot.Deaths, "morts pendant la mesure");
        }

        /// <summary>Même gobelin, même attaque : sans rien, avec cette armure, puis avec le bouclier en plus.</summary>
        /// <param name="armorPercent">Réduction de l'armure, selon items.json.</param>
        /// <param name="worn">PV perdus attendus avec l'armure seule.</param>
        /// <param name="blocked">PV perdus attendus avec l'armure et le bouclier levé de face.</param>
        public static IEnumerator Armor(
            Pilot pilot, IPlayerWitness witness, string armor, int armorPercent, int worn, int blocked)
        {
            yield return Opening.StartNewGame(pilot);
            yield return Buy(pilot, armor);

            var duel = new GoblinDuel(pilot, witness);
            yield return duel.Begin();
            yield return duel.TakeHit();
            CheckLoss(witness, duel.Last, GoblinDamage, 0, $"{armor} dans le sac");

            yield return pilot.Equip(armor);
            yield return duel.TakeHit();
            CheckLoss(witness, duel.Last, worn, armorPercent, $"{armor} portée");

            yield return duel.TakeHitWithShield(HitSide.Front);
            CheckLoss(witness, duel.Last, blocked, armorPercent, $"{armor} portée et bouclier levé");
            Pilot.CheckEqual(0, pilot.Deaths, "morts pendant la mesure");
        }

        /// <summary>
        /// Un meilleur bouclier, contre le même gobelin : dans le sac, porté mais baissé, levé de face, puis levé avec
        /// la meilleure armure. Les PV perdus tombent si bas que l'arrondi décide du résultat.
        /// </summary>
        /// <param name="blockPercent">Réduction du bouclier, selon items.json.</param>
        /// <param name="blocked">PV perdus attendus bouclier levé, sans armure.</param>
        /// <param name="armored">PV perdus attendus bouclier levé, avec la meilleure armure.</param>
        public static IEnumerator BetterShield(
            Pilot pilot, IPlayerWitness witness, string shield, int blockPercent, int blocked, int armored)
        {
            yield return Opening.StartNewGame(pilot);
            yield return EarnFromHunting(pilot);
            yield return Buy(pilot, shield);
            yield return Buy(pilot, BestArmor);

            var duel = new GoblinDuel(pilot, witness);
            yield return duel.Begin();
            yield return duel.TakeHit();
            CheckLoss(witness, duel.Last, GoblinDamage, 0, $"{shield} et {BestArmor} dans le sac");

            yield return pilot.Equip(shield);
            yield return duel.TakeHit();
            CheckLoss(witness, duel.Last, GoblinDamage, 0, $"{shield} porté mais baissé", blockPercent);
            yield return duel.TakeHitWithShield(HitSide.Front);
            CheckLoss(witness, duel.Last, blocked, 0, $"{shield} levé", blockPercent);

            // L'inventaire arrête le monde : un coup témoin redonne le rythme du gobelin.
            yield return pilot.Equip(BestArmor);
            yield return duel.TakeHit();
            CheckLoss(
                witness, duel.Last, BestArmorDamage, BestArmorPercent, $"{BestArmor}, {shield} baissé", blockPercent);
            yield return duel.TakeHitWithShield(HitSide.Front);
            CheckLoss(witness, duel.Last, armored, BestArmorPercent, $"{BestArmor}, {shield} levé", blockPercent);
            Pilot.CheckEqual(0, pilot.Deaths, "morts pendant la mesure");
        }

        /// <summary>
        /// CBT-07 : le bouclier se lève et se voit dans les quatre directions, mais ni pendant un coup d'épée, ni avec
        /// la lance, ni avec l'arc.
        /// </summary>
        public static IEnumerator Raising(Pilot pilot, IPlayerWitness witness)
        {
            yield return Opening.StartNewGame(pilot);
            int bareLayers = witness.DrawnLayers;
            foreach (LookDirection direction in Directions)
            {
                if (pilot.View.Player.Facing != direction)
                {
                    yield return pilot.Face(direction);
                }

                yield return Raise(pilot);
                Pilot.CheckEqual(GoblinDuel.Block, witness.Clip, $"animation affichée, bouclier levé vers {direction}");
                Pilot.CheckEqual(direction, witness.Direction, "orientation affichée, bouclier levé");
                Pilot.Check(
                    witness.DrawnLayers > bareLayers,
                    $"le bouclier est dessiné vers {direction} : {witness.DrawnLayers} calques, {bareLayers} au repos");
                witness.Photograph($"bouclier-{direction}", pilot.View.Player.Position);
                yield return Lower(pilot);
                Pilot.CheckEqual(bareLayers, witness.DrawnLayers, "calques une fois le bouclier baissé");
            }

            pilot.Note("clic droit pendant un coup d'épée");
            bool wasRaised = false;
            Action watch = () => wasRaised |= pilot.View.Player.AttackId == GoblinDuel.Block;
            pilot.FrameEnded += watch;
            yield return pilot.Tap(PhysicalKey.MouseLeft);
            string strike = pilot.View.Player.AttackId;
            Pilot.Check(strike.Length > 0, "le coup d'épée dure encore au moment du clic droit");
            yield return pilot.Tap(PhysicalKey.MouseRight);
            yield return pilot.Wait(1f);
            Pilot.Check(!wasRaised, $"pas de bouclier pendant {strike}, ni juste après");

            // Le clic refusé n'a rien coûté : le suivant lève le bouclier.
            yield return Raise(pilot);
            yield return Lower(pilot);

            foreach (int weaponSet in new[] { 2, 3 })
            {
                yield return pilot.SelectWeapon(weaponSet);
                wasRaised = false;
                yield return pilot.Tap(PhysicalKey.MouseRight);
                yield return pilot.Wait(0.5f);
                Pilot.Check(!wasRaised, $"pas de bouclier avec le set {weaponSet}");
                Pilot.CheckEqual(
                    string.Empty, pilot.View.Player.AttackId, $"action du clic droit avec le set {weaponSet}");
            }

            yield return pilot.SelectWeapon(1);
            yield return Raise(pilot);
            pilot.FrameEnded -= watch;
        }

        /// <summary>
        /// Ce que le joueur voit et entend : coup reçu sans défense, bouclier levé, coup paré. À jouer en temps réel :
        /// le son ne suit pas un temps accéléré.
        /// </summary>
        public static IEnumerator Feedback(Pilot pilot, IPlayerWitness witness)
        {
            yield return Opening.StartNewGame(pilot);
            var duel = new GoblinDuel(pilot, witness);
            yield return duel.Begin();
            yield return duel.TakeHit();
            GoblinDuel.Hit bare = duel.Last;
            yield return pilot.Wait(0.1f);
            CheckLoss(witness, bare, GoblinDamage, 0, "sans défense, en temps réel");
            CheckSound(duel, HurtSound, bare.Frame, true, "coup reçu sans défense");
            CheckSound(duel, ParrySound, bare.Frame, false, "coup reçu sans défense");
            Pilot.Check(bare.Clip != GoblinDuel.Block, "le bouclier n'est pas affiché sans clic droit");

            yield return duel.TakeHitWithShield(HitSide.Front);
            GoblinDuel.Hit parried = duel.Last;
            yield return pilot.Wait(0.1f);
            CheckLoss(witness, parried, BlockedDamage, 0, "bouclier levé de face, en temps réel");
            CheckSound(duel, BlockSound, parried.GuardFrame, true, "bouclier levé");
            CheckSound(duel, ParrySound, parried.Frame, true, "coup paré");
            CheckSound(duel, HurtSound, parried.Frame, false, "coup paré");
            Pilot.CheckEqual(GoblinDuel.Block, parried.Clip, "animation affichée quand le coup porte");
            Pilot.CheckEqual(parried.Facing, parried.ShownDirection, "orientation affichée quand le coup porte");
            witness.Record($"Sons autour de la parade : {duel.SoundsAround(parried.Frame)}");
        }

        private static IEnumerator Buy(Pilot pilot, string item)
        {
            yield return pilot.TalkTo(pilot.Npc("jean-benoit"));
            yield return pilot.SelectItem(item);
            yield return pilot.Tap(PhysicalKey.Space);
            yield return pilot.WaitUntil($"achat de {item}", () => pilot.Count(item) == 1, 1f);
            yield return pilot.CloseWith(PhysicalKey.F);
            Pilot.Check(!pilot.View.IsEquipped(item), $"{item} dans le sac, pas encore porté");
        }

        /// <summary>Gagne de quoi tout acheter avec la chasse aux lapins du tableau, qui ne coûte aucun PV.</summary>
        private static IEnumerator EarnFromHunting(Pilot pilot)
        {
            int coins = pilot.Count(Coins);
            yield return ConfirmOnBoard(pilot);
            Pilot.CheckEqual(QuestStage.Accepted, pilot.View.Quest(HuntId), HuntTitle);
            for (int kills = 0; pilot.View.Quest(HuntId) == QuestStage.Accepted; kills++)
            {
                Pilot.Check(kills < MaxRabbits, $"« {HuntTitle} » finie en moins de {MaxRabbits} lapins");
                int rabbit = pilot.FindNearest(monster => monster.Type == "rabbit" && pilot.IsAlone(monster));
                Pilot.Check(rabbit >= 0, "il reste un lapin loin des monstres");
                yield return pilot.WalkTo("un lapin", pilot.View.Monsters[rabbit].Center, 4f);
                yield return pilot.Defeat(rabbit, 1);
            }

            yield return ConfirmOnBoard(pilot);
            yield return pilot.WaitUntil("récompense", () => pilot.Count(Coins) == coins + HuntReward, 1f);
        }

        /// <summary>Au tableau, accepte la chasse aux lapins, ou la rend si elle est finie.</summary>
        private static IEnumerator ConfirmOnBoard(Pilot pilot)
        {
            yield return pilot.WalkTo("le tableau de quêtes", pilot.View.QuestBoard, Pilot.InteractionReach);
            yield return pilot.Tap(PhysicalKey.F);
            yield return pilot.WaitForScreen(ScreenKind.QuestBoard, 2f);
            for (int i = 0; !IsHunt(pilot.View.SelectedText); i++)
            {
                Pilot.Check(i < MaxBoardRows, $"« {HuntTitle} » au tableau");
                yield return pilot.Tap(PhysicalKey.S);
            }

            yield return pilot.Tap(PhysicalKey.Enter);
            yield return pilot.CloseWith(PhysicalKey.F);
        }

        /// <summary>« Chasse aux lapins cornus » est une autre quête.</summary>
        private static bool IsHunt(string row)
        {
            return row == HuntTitle || row.StartsWith($"{HuntTitle} (", StringComparison.Ordinal);
        }

        private static IEnumerator Raise(Pilot pilot)
        {
            yield return pilot.Tap(PhysicalKey.MouseRight);
            Pilot.CheckEqual(GoblinDuel.Block, pilot.View.Player.AttackId, "action du clic droit avec l'épée");
        }

        /// <summary>Attend que le bouclier retombe, puis sa recharge.</summary>
        private static IEnumerator Lower(Pilot pilot)
        {
            yield return pilot.WaitUntil("bouclier baissé", () => pilot.View.Player.AttackId.Length == 0, 1f);
            yield return pilot.Wait(1f);
        }

        /// <summary>
        /// Compare les PV perdus à l'attendu, et l'attendu au calcul du domaine pour les mêmes positions : un cas mal
        /// posé (gobelin de biais, bouclier baissé) échoue aussi.
        /// </summary>
        private static void CheckLoss(
            IPlayerWitness witness, GoblinDuel.Hit hit, int expected, int armorPercent, string situation,
            int blockPercent = BlockPercent)
        {
            witness.Record(
                $"{situation} : {hit.Lost} PV perdus, attendu {expected} ; "
                + $"joueur {hit.Player} tourné vers {hit.Facing}, gobelin {hit.Goblin}");
            bool isFrontal = DamageReduction.IsFrontal(
                (Facing)hit.Facing, ToVector(hit.Player), ToVector(hit.Goblin), BlockHalfAngle);
            int computed = DamageReduction.Apply(
                GoblinDamage, hit.IsGuarded && isFrontal ? blockPercent : 0, armorPercent);
            Pilot.CheckEqual(expected, computed, $"calcul du domaine, {situation}");
            Pilot.CheckEqual(expected, hit.Lost, $"PV perdus, {situation}");
        }

        private static void CheckSound(GoblinDuel duel, string clip, int frame, bool isExpected, string moment)
        {
            Pilot.Check(
                duel.Heard(clip, frame) == isExpected,
                $"{moment} : {clip} {(isExpected ? "entendu" : "muet")} ; sons relevés : {duel.SoundsAround(frame)}");
        }

        private static TileVector ToVector(MapPosition position) => new TileVector(position.X, position.Row);
    }
}
