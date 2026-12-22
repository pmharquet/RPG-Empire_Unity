using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Suivre ses quêtes : annonces (CHOIX-15) et journal (JRN-01, JRN-02), puis progression retrouvée au chargement
    /// (SAV-01, SAV-02).
    /// </summary>
    public static class QuestTracking
    {
        private const int RabbitQuest = 3;
        private const int PestQuest = 7;
        private const int PickaxeQuest = 8;
        private const int RabbitGoal = 5;
        private const int PestGoal = 10;
        private const int PickaxeGoal = 5;
        private const int Halberd = 2;
        private const string Coins = "piece-astrale";
        private const string Pickaxe = "pioche";
        private const string Ready = "Prête à rendre";

        /// <summary>Deux quêtes du tableau au rendu, chaque étape annoncée une fois et lue au journal.</summary>
        public static IEnumerator Follow(Pilot pilot, IQuestWatch quests)
        {
            yield return Opening.StartNewGame(pilot);
            var notices = new QuestNoticeLog(pilot, quests);
            var rabbits = new KillCount(pilot, "rabbit");
            yield return CheckJournal(pilot, quests, null);

            // Les pioches déjà en poche : la quête 8 est prête dès qu'elle est acceptée.
            yield return Buy(pilot, Pickaxe, PickaxeGoal);
            yield return pilot.OpenQuestBoard();
            yield return Confirm(pilot, QuestSheet.Rabbits.Title);
            yield return Confirm(pilot, QuestSheet.Pickaxes.Title);
            yield return CloseBoard(
                pilot,
                notices,
                $"Quête acceptée : {QuestSheet.Rabbits.Title}",
                $"Quête acceptée : {QuestSheet.Pickaxes.Title}",
                $"Quête prête à rendre : {QuestSheet.Pickaxes.Title}");
            yield return CheckJournal(
                pilot, quests, null, (QuestSheet.Rabbits, string.Empty), (QuestSheet.Pickaxes, Ready));

            while (rabbits.Count < RabbitGoal)
            {
                notices.Check(pilot.Frame);
                yield return Hunt(pilot, rabbits);
                if (rabbits.Count < RabbitGoal)
                {
                    yield return CheckJournal(
                        pilot,
                        quests,
                        QuestSheet.Pickaxes,
                        (QuestSheet.Rabbits, $"{rabbits.Count}/{RabbitGoal}"),
                        (QuestSheet.Pickaxes, Ready));
                }
            }

            yield return pilot.Wait(QuestNoticeLog.ReadingSeconds);
            notices.Check(rabbits.LastFrame, $"Quête prête à rendre : {QuestSheet.Rabbits.Title}");
            yield return CheckJournal(
                pilot, quests, QuestSheet.Pickaxes, (QuestSheet.Rabbits, Ready), (QuestSheet.Pickaxes, Ready));

            yield return pilot.OpenQuestBoard();
            yield return Confirm(pilot, $"{QuestSheet.Rabbits.Title} (à rendre)");
            yield return Confirm(pilot, $"{QuestSheet.Pickaxes.Title} (à rendre)");
            yield return CloseBoard(
                pilot,
                notices,
                $"Quête rendue : {QuestSheet.Rabbits.Title}",
                $"Quête rendue : {QuestSheet.Pickaxes.Title}");
            yield return CheckJournal(pilot, quests, null);
        }

        /// <summary>
        /// Sauvegarde au milieu de trois quêtes, perd un lapin non sauvegardé, recharge, puis finit : la quête est
        /// prête au cinquième lapin compté depuis la sauvegarde.
        /// </summary>
        public static IEnumerator ReloadMidway(Pilot pilot, IQuestWatch quests)
        {
            yield return Opening.StartNewGame(pilot);
            var notices = new QuestNoticeLog(pilot, quests);
            var rabbits = new KillCount(pilot, "rabbit");
            yield return Buy(pilot, Pickaxe, 2);
            yield return pilot.OpenQuestBoard();
            yield return Confirm(pilot, QuestSheet.Rabbits.Title);
            yield return Confirm(pilot, QuestSheet.Pests.Title);
            yield return Confirm(pilot, QuestSheet.Pickaxes.Title);
            yield return CloseBoard(
                pilot,
                notices,
                $"Quête acceptée : {QuestSheet.Rabbits.Title}",
                $"Quête acceptée : {QuestSheet.Pests.Title}",
                $"Quête acceptée : {QuestSheet.Pickaxes.Title}");
            while (rabbits.Count < 2)
            {
                yield return Hunt(pilot, rabbits);
            }

            int saved = rabbits.Count;
            Pilot.Check(saved < RabbitGoal, "la sauvegarde tombe avant la fin de la chasse");
            yield return CheckProgress(pilot, quests, null, saved, 2);
            yield return pilot.Tap(PhysicalKey.Escape);
            yield return pilot.WaitForScreen(ScreenKind.Paused, 2f);
            IReadOnlyDictionary<string, string> state = GameReport.Capture(pilot.View);
            yield return pilot.ChooseOption("Sauvegarder");
            yield return pilot.WaitUntil("message de sauvegarde", () => pilot.View.Message == "Partie sauvegardée !");
            yield return pilot.Tap(PhysicalKey.Escape);
            yield return pilot.WaitForScreen(ScreenKind.Playing, 2f);

            // Sans ce lapin de trop, une progression restée en mémoire passerait pour une progression rechargée.
            yield return Hunt(pilot, rabbits);
            Pilot.Check(rabbits.Count > saved, "un lapin de plus, non sauvegardé");
            yield return pilot.Wait(QuestNoticeLog.ReadingSeconds);
            yield return LeaveWithoutSaving(pilot);
            notices.Check(pilot.Frame);
            yield return pilot.ChooseOption("Charger");
            yield return pilot.WaitForScreen(ScreenKind.Playing);
            rabbits.Count = saved;
            Pilot.CheckEqual(
                string.Empty, GameReport.Compare(state, GameReport.Capture(pilot.View)), "écarts après le chargement");
            yield return CheckProgress(pilot, quests, null, saved, 2);
            yield return pilot.Wait(QuestNoticeLog.ReadingSeconds);

            // Charger n'annonce rien : ces quêtes étaient déjà acceptées.
            notices.Check(pilot.Frame);
            while (rabbits.Count < RabbitGoal)
            {
                notices.Check(pilot.Frame);
                yield return Hunt(pilot, rabbits);
            }

            yield return pilot.Wait(QuestNoticeLog.ReadingSeconds);
            notices.Check(rabbits.LastFrame, $"Quête prête à rendre : {QuestSheet.Rabbits.Title}");
            yield return Buy(pilot, Pickaxe, PickaxeGoal - 2);
            int closed = pilot.Frame;
            yield return pilot.Wait(QuestNoticeLog.ReadingSeconds);
            notices.Check(closed, $"Quête prête à rendre : {QuestSheet.Pickaxes.Title}");
            yield return CheckProgress(pilot, quests, QuestSheet.Pickaxes, rabbits.Count, PickaxeGoal);

            int coins = pilot.Count(Coins);
            yield return pilot.OpenQuestBoard();
            yield return Confirm(pilot, $"{QuestSheet.Rabbits.Title} (à rendre)");
            yield return Confirm(pilot, $"{QuestSheet.Pickaxes.Title} (à rendre)");
            Pilot.CheckEqual(
                coins + QuestSheet.Rabbits.Reward + QuestSheet.Pickaxes.Reward, pilot.Count(Coins), "pièces reçues");
            Pilot.CheckEqual(QuestStage.Available, pilot.View.Quest(RabbitQuest), "quête des lapins rendue");
            Pilot.CheckEqual(QuestStage.Accepted, pilot.View.Quest(PestQuest), "quête des nuisibles en cours");
            Pilot.CheckEqual(QuestStage.TurnedIn, pilot.View.Quest(PickaxeQuest), "quête des pioches rendue");
            yield return pilot.CloseWith(PhysicalKey.F);
        }

        private static IEnumerator CheckProgress(
            Pilot pilot, IQuestWatch quests, QuestSheet? lastRead, int rabbits, int pickaxes)
        {
            return CheckJournal(
                pilot,
                quests,
                lastRead,
                (QuestSheet.Rabbits, rabbits < RabbitGoal ? $"{rabbits}/{RabbitGoal}" : Ready),
                (QuestSheet.Pests, $"{rabbits}/{PestGoal}"),
                (QuestSheet.Pickaxes, pickaxes < PickaxeGoal ? $"{pickaxes}/{PickaxeGoal}" : Ready));
        }

        /// <summary>Lit tout le journal, qui ne change rien à la partie : ses lignes, puis chaque détail.</summary>
        /// <param name="lastRead">
        /// Quête choisie à la lecture précédente de cette partie : comme dans le Java, le journal rouvre dessus. Null à
        /// la première lecture et après un chargement.
        /// </param>
        /// <param name="expected">Quêtes en cours et leur étape, vide tant que rien n'a commencé.</param>
        private static IEnumerator CheckJournal(
            Pilot pilot, IQuestWatch quests, QuestSheet? lastRead, params (QuestSheet Quest, string Step)[] expected)
        {
            pilot.Note($"lit le journal, {expected.Length} quêtes attendues");
            pilot.StopWalking();
            yield return pilot.Tap(PhysicalKey.G);
            yield return pilot.WaitForScreen(ScreenKind.QuestJournal, 2f);
            IReadOnlyDictionary<string, string> before = GameReport.Capture(pilot.View);
            CheckRows(lastRead);
            foreach ((QuestSheet quest, string step) in expected)
            {
                yield return pilot.Tap(PhysicalKey.S);
                CheckRows(quest);
                CheckDetails(string.Empty);
                yield return pilot.Tap(PhysicalKey.D);
                string shown = step.Length == 0 ? string.Empty : $"Étapes : | - {step} | ";
                CheckDetails($"Description : | {quest.Description} | {shown}Astrales: {quest.Reward}");

                // Une quête se rend au tableau, pas ici.
                yield return pilot.Tap(PhysicalKey.Enter);
                CheckRows(quest);
                yield return pilot.Tap(PhysicalKey.D);
            }

            if (expected.Length == 0)
            {
                yield return pilot.Tap(PhysicalKey.S);
                yield return pilot.Tap(PhysicalKey.D);
                yield return pilot.Tap(PhysicalKey.Enter);
                CheckRows(null);
            }

            CheckDetails(string.Empty);
            Pilot.CheckEqual(ScreenKind.QuestJournal, pilot.View.Screen, "journal toujours ouvert");
            Pilot.CheckEqual(
                string.Empty, GameReport.Compare(before, GameReport.Capture(pilot.View)), "écarts après la lecture");
            yield return pilot.CloseWith(PhysicalKey.G);

            void CheckRows(QuestSheet? selected) => Pilot.CheckEqual(
                string.Join(" | ", expected.Select(line =>
                    line.Quest == selected ? $"-> {line.Quest.Title}" : line.Quest.Title)),
                string.Join(" | ", quests.Rows),
                "lignes du journal");

            void CheckDetails(string details) =>
                Pilot.CheckEqual(details, string.Join(" | ", quests.Details), "détail du journal");
        }

        /// <summary>Accepte ou rend la quête de cette ligne, qui change alors aussitôt au tableau.</summary>
        private static IEnumerator Confirm(Pilot pilot, string row)
        {
            pilot.Note($"tableau : {row}");
            yield return pilot.SelectQuest(row);
            yield return pilot.Tap(PhysicalKey.Enter);
            yield return pilot.WaitUntil($"« {row} » validée", () => pilot.View.SelectedText.Length == 0, 1f);
        }

        /// <summary>Ferme le tableau, qui cachait ces annonces, et attend qu'elles aient toutes disparu.</summary>
        private static IEnumerator CloseBoard(Pilot pilot, QuestNoticeLog notices, params string[] expected)
        {
            yield return pilot.Wait(1f);
            notices.Check(pilot.Frame);
            yield return pilot.Tap(PhysicalKey.F);
            yield return pilot.WaitUntil("tableau fermé", () => pilot.View.Screen == ScreenKind.Playing, 2f);
            int closed = pilot.Frame;
            yield return pilot.Wait(QuestNoticeLog.ReadingSeconds);
            notices.Check(closed, expected);
        }

        private static IEnumerator Buy(Pilot pilot, string item, int quantity)
        {
            yield return pilot.TalkTo(pilot.Npc("jean-benoit"));
            yield return pilot.SelectItem(item);
            for (int i = 0; i < quantity; i++)
            {
                int owned = pilot.Count(item);
                yield return pilot.Tap(PhysicalKey.Space);
                yield return pilot.WaitUntil($"{item} acheté", () => pilot.Count(item) == owned + 1, 1f);
            }

            yield return pilot.CloseWith(PhysicalKey.F);
        }

        /// <summary>Tue le lapin le plus proche, isolé de préférence. Mourir fait seulement recommencer.</summary>
        private static IEnumerator Hunt(Pilot pilot, KillCount kills)
        {
            int before = kills.Count;
            for (int tries = 0; kills.Count == before; tries++)
            {
                Pilot.Check(tries < 5, $"un {kills.Type} tué en 5 essais");
                int prey = -1;
                yield return pilot.WaitUntil(
                    $"un {kills.Type} vivant", () => (prey = Find(pilot, kills.Type)) >= 0, 180f);
                yield return pilot.WalkTo(kills.Type, pilot.View.Monsters[prey].Center, 7f);
                yield return pilot.Defeat(prey, Halberd);
                yield return pilot.Wait(0.1f);
            }
        }

        private static int Find(Pilot pilot, string type)
        {
            int alone = pilot.FindNearest(monster => monster.Type == type && pilot.IsAlone(monster));
            return alone >= 0 ? alone : pilot.FindNearest(monster => monster.Type == type);
        }

        private static IEnumerator LeaveWithoutSaving(Pilot pilot)
        {
            pilot.StopWalking();
            yield return pilot.Tap(PhysicalKey.Escape);
            yield return pilot.WaitForScreen(ScreenKind.Paused, 2f);
            yield return pilot.ChooseOption("Retour au menu");
            yield return pilot.WaitForScreen(ScreenKind.LeaveConfirmation, 2f);
            yield return pilot.ChooseOption("Quitter sans sauvegarder");
            yield return pilot.WaitForScreen(ScreenKind.MainMenu);
            yield return pilot.WaitUntil("menu prêt", () => pilot.View.SelectedText.Length > 0);
        }

        /// <summary>Compte à chaque image les monstres d'un type qui viennent de mourir.</summary>
        private sealed class KillCount
        {
            private readonly Pilot _pilot;
            private bool[] _wasAlive = Array.Empty<bool>();

            public KillCount(Pilot pilot, string type)
            {
                _pilot = pilot;
                Type = type;
                pilot.FrameEnded += Read;
            }

            public string Type { get; }

            public int Count { get; set; }

            /// <summary>Image de la dernière mort.</summary>
            public int LastFrame { get; private set; }

            private void Read()
            {
                // Au menu, il n'y a plus de monde ; un chargement en crée un autre, monstres vivants.
                if (!_pilot.View.HasGame)
                {
                    _wasAlive = Array.Empty<bool>();
                    return;
                }

                IReadOnlyList<MonsterView> monsters = _pilot.View.Monsters;
                for (int i = 0; i < _wasAlive.Length; i++)
                {
                    if (_wasAlive[i] && !monsters[i].IsAlive && monsters[i].Type == Type)
                    {
                        Count++;
                        LastFrame = _pilot.Frame;
                    }
                }

                _wasAlive = monsters.Select(monster => monster.IsAlive).ToArray();
            }
        }
    }
}
