using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Les quêtes 2 à 8 (QST-01), prises au tableau, accomplies puis rendues à pied. Titres et récompenses sont ceux de
    /// l'inventaire du jeu Java, avec CHOIX-25 et CHOIX-32.
    /// </summary>
    public static class BoardQuests
    {
        private const string Coins = "piece-astrale";
        private const string Merchant = "jean-benoit";
        private const string GoblinSkin = "peau-gobelin";
        private const string Runaway = "rabbit-horned";
        private const int Halberd = 2;
        private const int DukeQuestId = 1;
        private const int DukeSkins = 10;
        private const int DukeReward = 180;

        // Tout ce que l'argent des quêtes 1 à 3 permet, une fois l'armure et la lance achetées.
        private const int Potions = 13;

        // Un coup de Lucas retire 45 PV sans armure : en dessous, deux coups de suite tuent.
        private const int CautiousHealth = 50;

        // Mourir ne coûte que le retour depuis le Port, mais un joueur qui y passe sa partie ne progresse pas.
        private const int MaxDeaths = 10;

        // À une chance sur deux, 5 objets demandent plus de 40 combats moins d'une fois sur un million.
        private const int MaxFights = 40;

        // Réapparition des monstres comprise (120 s), pour les espèces peu nombreuses.
        private const float PreySeconds = 180f;

        private static readonly Goal HerbGathering =
            new Goal(2, "La Cueillette des Herbes de Soin", 5, 100, item: Herbs.Item);

        private static readonly Goal RabbitHunt = new Goal(3, "Chasse aux lapins", 5, 150);
        private static readonly Goal HornedRabbitHunt = new Goal(4, "Chasse aux lapins cornus", 5, 250);
        private static readonly Goal GoblinEars = new Goal(5, "Une ouïe Gobeline", 5, 380, item: "oreille-gobelin");
        private static readonly Goal OrcSkins = new Goal(6, "Une odeur d'orc", 5, 850, item: "peau-orc");
        private static readonly Goal Pests = new Goal(7, "Invasion de nuisibles", 10, 50);
        private static readonly Goal Pickaxes =
            new Goal(8, "Des pioches pour les mineurs", 5, 200, item: "pioche", isUnique: true);

        // Celles que le tableau propose à une partie neuve : la quête 1 vient du Duc.
        private static readonly Goal[] AllGoals =
        {
            HerbGathering, RabbitHunt, HornedRabbitHunt, GoblinEars, OrcSkins, Pests, Pickaxes
        };

        /// <summary>Une herbe de trop : seules les cinq demandées partent au rendu.</summary>
        public static IEnumerator GatherHerbs(Pilot pilot, IHerbWatch herbs)
        {
            yield return Opening.StartNewGame(pilot);
            yield return Accept(pilot, HerbGathering);
            while (pilot.Count(Herbs.Item) <= HerbGathering.Quantity)
            {
                bool isReady = pilot.Count(Herbs.Item) == HerbGathering.Quantity;
                CheckStage(pilot, HerbGathering, isReady ? QuestStage.Ready : QuestStage.Accepted);
                CheckDeaths(pilot);
                yield return Herbs.Harvest(pilot, herbs, Herbs.FindNearest(pilot, herbs));
            }

            yield return TurnIn(pilot, HerbGathering);
        }

        /// <summary>
        /// Un même lapin compte pour les deux quêtes, la 3 et la 7. La 3 se refait et repart de zéro (CHOIX-33), sans que
        /// la 7 perde ses lapins.
        /// </summary>
        public static IEnumerator HuntRabbits(Pilot pilot)
        {
            yield return Opening.StartNewGame(pilot);
            using var rabbits = new KillCount(pilot, "rabbit");
            yield return KillOne(pilot, rabbits);
            yield return Accept(pilot, RabbitHunt, Pests);
            int start = rabbits.Total;
            yield return Hunt(pilot, rabbits, (RabbitHunt, start), (Pests, start));
            yield return TurnIn(pilot, RabbitHunt);
            yield return Accept(pilot, RabbitHunt);
            yield return Hunt(pilot, rabbits, (RabbitHunt, rabbits.Total), (Pests, start));
            yield return TurnIn(pilot, RabbitHunt, Pests);
        }

        /// <summary>
        /// Un lapin ordinaire ne compte pas. Les lapins cornus vivent parmi les orcs et les Lucas : un joueur y va après
        /// les quêtes 1 à 3, équipé avec ce qu'elles rapportent.
        /// </summary>
        /// <param name="pilot">Joueur automatique.</param>
        /// <param name="receive">
        /// Remet au joueur les pièces des quêtes 1 à 3, que d'autres parcours gagnent pour de vrai.
        /// </param>
        public static IEnumerator HuntHornedRabbits(Pilot pilot, Action<string, int> receive)
        {
            yield return Opening.StartNewGame(pilot);
            int coins = pilot.Count(Coins);
            int earned = DukeReward + HerbGathering.Reward + RabbitHunt.Reward;
            receive(Coins, earned);
            Pilot.CheckEqual(coins + earned, pilot.Count(Coins), "pièces après les quêtes 1 à 3");
            pilot.HealBelow = CautiousHealth;
            yield return Buy(pilot, "potion", Potions);
            yield return Equip(pilot, "armure-carbone", "lance-carbone");
            yield return Accept(pilot, HornedRabbitHunt);
            using var rabbits = new KillCount(pilot, "rabbit");
            yield return KillOne(pilot, rabbits);
            using var hornedRabbits = new KillCount(pilot, Runaway);
            yield return Hunt(pilot, hornedRabbits, (HornedRabbitHunt, 0));
            yield return TurnIn(pilot, HornedRabbitHunt);
        }

        /// <summary>
        /// Une oreille tombe une fois sur deux (CHOIX-35). La quête 1 se fait sur les mêmes gobelins : rendre l'une n'ôte
        /// rien à l'autre.
        /// </summary>
        public static IEnumerator CollectGoblinEars(Pilot pilot)
        {
            yield return Opening.StartNewGame(pilot);
            yield return GoblinQuest.AcceptFromDuke(pilot);
            yield return Accept(pilot, GoblinEars);
            yield return Collect(pilot, "goblin", GoblinEars);
            for (int fights = 0; pilot.Count(GoblinSkin) < DukeSkins; fights++)
            {
                Pilot.Check(fights < MaxFights, $"{DukeSkins} {GoblinSkin} en {MaxFights} combats au plus");
                yield return DefeatNearest(pilot, "goblin");
                yield return pilot.Wait(0.1f);
            }

            int skins = pilot.Count(GoblinSkin);
            yield return TurnIn(pilot, GoblinEars);
            Pilot.CheckEqual(skins, pilot.Count(GoblinSkin), "peaux de gobelin après la quête 5");
            Pilot.CheckEqual(QuestStage.Ready, pilot.View.Quest(DukeQuestId), "quête 1 après la quête 5");

            int ears = pilot.Count(GoblinEars.Item!);
            yield return GoblinQuest.TurnIn(pilot);
            Pilot.CheckEqual(ears, pilot.Count(GoblinEars.Item!), "oreilles de gobelin après la quête 1");
        }

        /// <summary>Les orcs demandent l'équipement de niveau 2, que l'argent de départ permet d'acheter.</summary>
        public static IEnumerator CollectOrcSkins(Pilot pilot)
        {
            yield return Opening.StartNewGame(pilot);
            yield return Equip(pilot, "armure-acier", "lance-acier");
            yield return Accept(pilot, OrcSkins);
            yield return Collect(pilot, "orc", OrcSkins);
            yield return TurnIn(pilot, OrcSkins);
        }

        /// <summary>
        /// Les pioches s'achètent avant de prendre la quête : elle est prête dès qu'elle est acceptée. Une fois rendue,
        /// elle quitte le tableau (CHOIX-33).
        /// </summary>
        public static IEnumerator BringPickaxes(Pilot pilot)
        {
            yield return Opening.StartNewGame(pilot);
            yield return Buy(pilot, "pioche", Pickaxes.Quantity);
            yield return pilot.CloseWith(PhysicalKey.F);
            yield return Accept(pilot, Pickaxes);
            yield return TurnIn(pilot, Pickaxes);

            var rows = new List<string>();
            yield return pilot.OpenQuestBoard();
            yield return pilot.ReadQuestBoard(rows);
            Pilot.CheckEqual(
                string.Join(" ; ", AllGoals.Where(goal => !goal.IsUnique).Select(goal => goal.Title)),
                string.Join(" ; ", rows),
                "lignes du tableau après la quête 8");
            yield return pilot.CloseWith(PhysicalKey.F);
        }

        /// <summary>Achète ces objets, ferme la boutique et les porte.</summary>
        private static IEnumerator Equip(Pilot pilot, params string[] items)
        {
            foreach (string item in items)
            {
                yield return Buy(pilot, item, 1);
            }

            yield return pilot.CloseWith(PhysicalKey.F);
            foreach (string item in items)
            {
                yield return pilot.Equip(item);
            }
        }

        private static IEnumerator Accept(Pilot pilot, params Goal[] goals)
        {
            yield return pilot.OpenQuestBoard();
            foreach (Goal goal in goals)
            {
                pilot.Note($"accepte « {goal.Title} »");
                CheckStage(pilot, goal, QuestStage.Available);
                yield return pilot.SelectQuest(goal.Title);
                yield return pilot.Tap(PhysicalKey.Enter);
                yield return pilot.WaitUntil(
                    $"quête {goal.Id} acceptée", () => pilot.View.Quest(goal.Id) != QuestStage.Available, 1f);
            }

            yield return pilot.CloseWith(PhysicalKey.F);
        }

        private static IEnumerator TurnIn(Pilot pilot, params Goal[] goals)
        {
            yield return pilot.OpenQuestBoard();
            foreach (Goal goal in goals)
            {
                pilot.Note($"rend « {goal.Title} »");
                CheckStage(pilot, goal, QuestStage.Ready);
                int coins = pilot.Count(Coins);
                int items = goal.Item == null ? 0 : pilot.Count(goal.Item);
                yield return pilot.SelectQuest($"{goal.Title} (à rendre)");
                yield return pilot.Tap(PhysicalKey.Enter);

                // Au tableau, seule la quête 8 ne se refait pas (CHOIX-33).
                QuestStage after = goal.IsUnique ? QuestStage.TurnedIn : QuestStage.Available;
                yield return pilot.WaitUntil($"quête {goal.Id} rendue", () => pilot.View.Quest(goal.Id) == after, 1f);
                Pilot.CheckEqual(coins + goal.Reward, pilot.Count(Coins), $"pièces après la quête {goal.Id}");
                if (goal.Item != null)
                {
                    Pilot.CheckEqual(items - goal.Quantity, pilot.Count(goal.Item), $"{goal.Item} après la quête {goal.Id}");
                }

                // Un second appui ne paie pas deux fois, et ne reprend pas la quête.
                yield return pilot.Tap(PhysicalKey.Enter);
                yield return pilot.Wait(0.2f);
                Pilot.CheckEqual(coins + goal.Reward, pilot.Count(Coins), $"pièces après un second Entrée, quête {goal.Id}");
                CheckStage(pilot, goal, after);
            }

            yield return pilot.CloseWith(PhysicalKey.F);
        }

        /// <summary>Achète sans fermer la boutique, ouverte au besoin.</summary>
        private static IEnumerator Buy(Pilot pilot, string item, int quantity)
        {
            if (pilot.View.Screen != ScreenKind.Shop)
            {
                yield return pilot.TalkTo(pilot.Npc(Merchant));
            }

            int count = pilot.Count(item);
            yield return pilot.SelectItem(item);
            for (int bought = 1; bought <= quantity; bought++)
            {
                yield return pilot.Tap(PhysicalKey.Space);
                yield return pilot.WaitUntil($"{item} acheté", () => pilot.Count(item) == count + bought, 1f);
            }
        }

        /// <summary>
        /// Tue des monstres jusqu'à ce que la première quête soit prête. Chacune l'est au nombre exact, compté depuis son
        /// acceptation, et pas avant.
        /// </summary>
        private static IEnumerator Hunt(Pilot pilot, KillCount kills, params (Goal Goal, int Since)[] hunts)
        {
            while (kills.Total - hunts[0].Since < hunts[0].Goal.Quantity)
            {
                yield return DefeatNearest(pilot, kills.Type);

                // La mort et le compte de la quête tombent dans la même image du jeu, pas forcément la lecture.
                yield return pilot.Wait(0.1f);
                foreach ((Goal goal, int since) in hunts)
                {
                    CheckStage(
                        pilot, goal, kills.Total - since >= goal.Quantity ? QuestStage.Ready : QuestStage.Accepted);
                }
            }
        }

        private static IEnumerator KillOne(Pilot pilot, KillCount kills)
        {
            while (kills.Total == 0)
            {
                yield return DefeatNearest(pilot, kills.Type);
                yield return pilot.Wait(0.1f);
            }
        }

        private static IEnumerator Collect(Pilot pilot, string type, Goal goal)
        {
            for (int fights = 0; pilot.Count(goal.Item!) < goal.Quantity; fights++)
            {
                Pilot.Check(fights < MaxFights, $"{goal.Quantity} {goal.Item} en {MaxFights} combats au plus");
                CheckStage(pilot, goal, QuestStage.Accepted);
                yield return DefeatNearest(pilot, type);
                yield return pilot.Wait(0.1f);
            }
        }

        /// <summary>Affronte le plus proche, isolé de préférence. S'arrête aussi à la mort du joueur.</summary>
        private static IEnumerator DefeatNearest(Pilot pilot, string type)
        {
            CheckDeaths(pilot);
            int prey = -1;
            yield return pilot.WaitUntil($"un {type} vivant", () => (prey = Find(pilot, type)) >= 0, PreySeconds);
            MonsterView monster = pilot.View.Monsters[prey];
            if (type == Runaway)
            {
                // Plus rapide que le joueur, il fuit à l'opposé puis revient d'une traite à son point de départ : partir de
                // là, c'est se trouver sur son retour.
                yield return pilot.WalkTo($"le terrier d'un {type}", monster.Spawn, 1.5f);
            }
            else
            {
                yield return pilot.WalkTo(type, monster.Center, 7f);
            }

            yield return pilot.Defeat(prey, Halberd);
        }

        private static int Find(Pilot pilot, string type)
        {
            int alone = pilot.FindNearest(monster => monster.Type == type && pilot.IsAlone(monster));
            return alone >= 0 ? alone : pilot.FindNearest(monster => monster.Type == type);
        }

        private static void CheckStage(Pilot pilot, Goal goal, QuestStage expected)
        {
            Pilot.CheckEqual(expected, pilot.View.Quest(goal.Id), $"quête {goal.Id}, « {goal.Title} »");
        }

        private static void CheckDeaths(Pilot pilot)
        {
            Pilot.Check(pilot.Deaths <= MaxDeaths, $"moins de {MaxDeaths + 1} morts");
        }

        /// <summary>Morts d'une espèce, vues à l'écran depuis sa création.</summary>
        private sealed class KillCount : IDisposable
        {
            private readonly Pilot _pilot;
            private readonly bool[] _wasAlive;

            public KillCount(Pilot pilot, string type)
            {
                _pilot = pilot;
                Type = type;
                _wasAlive = pilot.View.Monsters.Select(monster => monster.IsAlive).ToArray();
                pilot.FrameEnded += Update;
            }

            public string Type { get; }

            public int Total { get; private set; }

            public void Dispose() => _pilot.FrameEnded -= Update;

            private void Update()
            {
                IReadOnlyList<MonsterView> monsters = _pilot.View.Monsters;
                for (int i = 0; i < _wasAlive.Length; i++)
                {
                    Total += _wasAlive[i] && !monsters[i].IsAlive && monsters[i].Type == Type ? 1 : 0;
                    _wasAlive[i] = monsters[i].IsAlive;
                }
            }
        }

        private sealed class Goal
        {
            /// <param name="item">Objet à rapporter, ou null pour une chasse.</param>
            public Goal(int id, string title, int quantity, int reward, string? item = null, bool isUnique = false)
            {
                Id = id;
                Title = title;
                Quantity = quantity;
                Reward = reward;
                Item = item;
                IsUnique = isUnique;
            }

            public int Id { get; }

            public string Title { get; }

            public int Quantity { get; }

            public int Reward { get; }

            public string? Item { get; }

            public bool IsUnique { get; }
        }
    }
}
