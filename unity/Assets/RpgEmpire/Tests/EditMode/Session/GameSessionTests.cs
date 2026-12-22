using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Domain.Items;
using RpgEmpire.Domain.Lighting;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.Quests;
using RpgEmpire.Domain.Save;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using static RpgEmpire.Tests.EditMode.Session.SessionFixtures;

namespace RpgEmpire.Tests.EditMode.Session
{
    public sealed class GameSessionTests
    {
        private GameSession _session = null!;
        private List<string> _log = null!;

        [SetUp]
        public void SetUp()
        {
            _session = NewSession();
            _log = new List<string>();
            Listen(_session, _log);
        }

        [Test]
        public void StartNew_HasStartingState()
        {
            Assert.That(_session.PlayerName, Is.EqualTo("Pol"));
            Assert.That(_session.Inventory.Money, Is.EqualTo(150));
            Assert.That(_session.Inventory.Count("boeuf"), Is.EqualTo(3));
            Assert.That(_session.Health.Current, Is.EqualTo(100));
            Assert.That(_session.Combat.SetIndex, Is.Zero);
            Assert.That(_session.Quests.GetJournalQuests(), Is.Empty);
            Assert.That(_session.PlayTimeSeconds, Is.Zero);
            Assert.That(_session.Clock.Hour, Is.EqualTo(GameClock.DefaultStartHour).Within(1e-3));
            Assert.That(_session.Position, Is.EqualTo(Spawn));
        }

        [Test]
        public void StartNew_SharesNothingWithPreviousGame()
        {
            _session.Inventory.Add("peau-gobelin", 4);
            _session.Quests.Accept(3, QuestPlace.Board);

            GameSession other = NewSession();

            Assert.That(other.Inventory.Count("peau-gobelin"), Is.Zero);
            Assert.That(other.Quests.GetJournalQuests(), Is.Empty);
        }

        [Test]
        public void MonsterDeath_GivesLootBeforeAnnouncingQuests()
        {
            _session.Quests.Accept(3, QuestPlace.Board);
            _session.Quests.Accept(1, QuestPlace.Npc(DukeId));
            _session.Inventory.Add("peau-gobelin", 9);
            for (int i = 0; i < 4; i++)
            {
                _session.Quests.OnMonsterKilled("rabbit");
            }

            _log.Clear();
            int hidesSeen = -1;
            _session.MonsterLooted += _ => hidesSeen = _session.Inventory.Count("peau-gobelin");
            Monster rabbit = Monster("rabbit", Loot("peau-gobelin"));

            Assert.That(_session.DamageMonster(rabbit, 49), Is.False);
            Assert.That(_log, Is.Empty);
            Assert.That(_session.DamageMonster(rabbit, 1), Is.True);

            Assert.That(_log, Is.EqualTo(new[] { "butin:rabbit:peau-gobelin", "quête:1:BecameReady", "quête:3:BecameReady" }));
            Assert.That(hidesSeen, Is.EqualTo(10));
        }

        [Test]
        public void DeadMonster_IsLootedOnce()
        {
            Monster goblin = Monster("goblin", Loot("peau-gobelin"));
            _session.DamageMonster(goblin, 50);

            Assert.That(_session.DamageMonster(goblin, 50), Is.False);
            Assert.That(_session.Inventory.Count("peau-gobelin"), Is.EqualTo(1));
        }

        [Test]
        public void InventoryChange_UpdatesQuests()
        {
            _session.Quests.Accept(2, QuestPlace.Board);
            _session.Inventory.Add("herbe-soin", 5);
            _session.Inventory.TryRemove("herbe-soin", 1);

            Assert.That(_log, Is.EqualTo(new[] { "quête:2:Accepted", "quête:2:BecameReady", "quête:2:LostReady" }));
        }

        [Test]
        public void Dialogue_DeclinedOrUnfinished_AcceptsNothing()
        {
            Conversation declined = Talk(DukeId);
            Assert.That(_session.ApplyDialogue(declined), Is.False);
            declined.Advance();
            declined.Decline();
            Assert.That(_session.ApplyDialogue(declined), Is.False);

            Conversation merchant = Talk("jean-benoit");
            Assert.That(merchant.Result?.Kind, Is.EqualTo(DialogueResultKind.OpenShop));
            Assert.That(_session.ApplyDialogue(merchant), Is.False);
            Assert.That(_session.TryStartDialogue("inconnu", out _), Is.False);
            Assert.That(_session.Quests.GetStatus(1).State, Is.EqualTo(QuestState.Available));
        }

        [Test]
        public void Dialogue_AppliedTwice_AcceptsOnce()
        {
            Conversation conversation = Talk(DukeId);
            conversation.Advance();
            conversation.Accept();

            Assert.That(_session.ApplyDialogue(conversation), Is.True);
            Assert.That(_session.ApplyDialogue(conversation), Is.False);
            Assert.That(Talk(DukeId).CurrentText, Is.EqualTo("en-cours"));
        }

        [Test]
        public void UseItem_HealsAndConsumes()
        {
            _session.Health.TakeDamage(60);

            Assert.That(_session.UseItem("potion"), Is.EqualTo(UseItemResult.Used));
            Assert.That(_session.Health.Current, Is.EqualTo(90));
            Assert.That(_session.UseItem("potion"), Is.EqualTo(UseItemResult.NotUsable));
            Assert.That(_session.UseItem("boeuf"), Is.EqualTo(UseItemResult.Used));
            Assert.That(_session.Health.Current, Is.EqualTo(100));
            Assert.That(_session.UseItem("boeuf"), Is.EqualTo(UseItemResult.HealthFull));
            Assert.That(_session.Inventory.Count("boeuf"), Is.EqualTo(2));
            Assert.That(_session.UseItem("piece-astrale"), Is.EqualTo(UseItemResult.NotUsable));
        }

        [Test]
        public void Equipment_DrivesDamageBonuses()
        {
            Equip("epee-acier");
            Equip("lance-carbone");
            Equip("arc-fer");
            Equip("fleche-carbone");

            CombatModifiers modifiers = _session.Combat.Modifiers;
            Assert.That(modifiers.DamageBonus(WeaponStyle.OneHanded), Is.EqualTo(5));
            Assert.That(modifiers.DamageBonus(WeaponStyle.Polearm), Is.EqualTo(10));
            Assert.That(modifiers.DamageBonus(WeaponStyle.Bow), Is.EqualTo(15));

            _session.Shop.Sell("epee-acier");
            Assert.That(_session.Combat.Modifiers.DamageBonus(WeaponStyle.OneHanded), Is.Zero);
        }

        [Test]
        public void DamagePlayer_AppliesArmorAndFrontalBlock()
        {
            TileVector front = _session.Position + new TileVector(0f, -1f);
            TileVector back = _session.Position + new TileVector(0f, 1f);
            Assert.That(_session.DamagePlayer(20, front), Is.EqualTo(20));

            Block();
            Assert.That(_session.DamagePlayer(20, front), Is.EqualTo(8));
            Assert.That(_session.DamagePlayer(20, back), Is.EqualTo(20));

            Equip("bouclier-carbone");
            Assert.That(_session.DamagePlayer(20, front), Is.EqualTo(2));
            Equip("armure-fer");
            Assert.That(_session.DamagePlayer(20, back), Is.EqualTo(18));
        }

        [Test]
        public void PlayerDeath_RespawnsAtPortAndKeepsProgress()
        {
            _session.DamageMonster(Monster("goblin"), 50);
            _session.Quests.Accept(3, QuestPlace.Board);
            _session.Quests.OnMonsterKilled("rabbit");
            _session.Combat.Tick(0f, new PlayerInput(selectedSet: 2), default);
            var position = new TileVector(3f, 4f);
            _session.MoveTo(position);
            var deaths = new List<TileVector>();
            _session.PlayerDied += died =>
            {
                deaths.Add(died.Position);
                Assert.That(_session.Health.Current, Is.EqualTo(100), "déjà réapparu");
            };

            Assert.That(_session.DamagePlayer(500, position), Is.EqualTo(100));
            Assert.That(_session.DamagePlayer(10, position), Is.Zero, "second coup de la même image");
            Assert.That(deaths, Is.Empty);
            _session.Tick(0f);
            _session.Tick(0f);

            Assert.That(deaths, Is.EqualTo(new[] { position }));
            Assert.That(_session.Position, Is.EqualTo(Spawn));
            Assert.That(_session.Combat.SetIndex, Is.Zero);
            Assert.That(_session.Export().WeaponSet, Is.EqualTo(1));
            Assert.That(_session.Inventory.Money, Is.EqualTo(150));
            Assert.That(_session.Quests.GetStatus(3).Progress, Is.EqualTo(1));

            _session.DamagePlayer(100, Spawn);
            _session.Tick(0f);
            Assert.That(deaths.Count, Is.EqualTo(2), "une seconde mort est encore annoncée");
        }

        [Test]
        public void Export_NeverSavesADeadPlayer()
        {
            _session.MoveTo(new TileVector(3f, 4f));
            _session.DamagePlayer(500, new TileVector(3f, 5f));

            SaveData data = _session.Export();

            Assert.That(data.Health, Is.EqualTo(100));
            Assert.That(data.Position.X, Is.EqualTo(Spawn.X));
        }

        [Test]
        public void UseItem_IsRefusedWhileDead()
        {
            _session.DamagePlayer(500, Spawn);

            Assert.That(_session.UseItem("potion"), Is.EqualTo(UseItemResult.PlayerDead));
            Assert.That(_session.Inventory.Count("potion"), Is.EqualTo(1));
            Assert.That(_session.Health.IsDead, Is.True);
        }

        [Test]
        public void Combat_IsTheOneThatAttacksAndDefends()
        {
            Equip("epee-acier");
            PlayerTick attack = _session.Combat.Tick(0f, new PlayerInput(primaryPressed: true), default);
            Assert.That(attack.StartedAttacks.Single().Damage, Is.EqualTo(15), "bonus d'équipement");
            _session.Combat.Tick(1f, default, default);

            Block();

            // De face vu du centre du corps, mais pas vu des pieds.
            TileVector attacker = _session.Position + new TileVector(0.3f, -0.15f);
            Assert.That(_session.DamagePlayer(20, attacker), Is.EqualTo(8), "blocage lu sur la même instance");
        }

        [Test]
        public void StartNew_TakesInventoryFromData()
        {
            GameDefinitions definitions = Definitions();
            definitions.NewGame.Inventory.Clear();
            definitions.NewGame.Inventory.Add(new SaveItem { ItemId = "herbe-soin", Quantity = 2 });

            GameSession session = GameSession.StartNew(definitions, "Pol", PlayerId);

            Assert.That(session.Inventory.Money, Is.Zero);
            Assert.That(session.Inventory.Count("herbe-soin"), Is.EqualTo(2));
        }

        [Test]
        public void DialogueState_FollowsTheQuest()
        {
            Assert.That(_session.GetDialogueState(1), Is.EqualTo(DialogueQuestState.Available));

            _session.Quests.Accept(1, QuestPlace.Npc(DukeId));
            Assert.That(_session.GetDialogueState(1), Is.EqualTo(DialogueQuestState.InProgress));

            _session.Inventory.Add("peau-gobelin", 10);
            Assert.That(_session.GetDialogueState(1), Is.EqualTo(DialogueQuestState.ReadyToTurnIn));

            _session.Quests.TurnIn(1, QuestPlace.Npc(DukeId));
            Assert.That(_session.GetDialogueState(1), Is.EqualTo(DialogueQuestState.TurnedIn));
        }

        [Test]
        public void Dialogue_OutcomeIsAppliedForEachQuestState()
        {
            Conversation offer = Talk(DukeId);
            offer.Advance();
            offer.Accept();
            Assert.That(_session.ApplyDialogue(offer), Is.True);
            Assert.That(_session.Quests.GetStatus(1).State, Is.EqualTo(QuestState.Accepted));

            Conversation waiting = Talk(DukeId);
            waiting.Advance();
            waiting.Advance();
            Assert.That(_session.ApplyDialogue(waiting), Is.False);

            _session.Inventory.Add("peau-gobelin", 10);
            Conversation turnIn = Talk(DukeId);
            _session.Inventory.TryRemove("peau-gobelin", 1);
            turnIn.Advance();
            turnIn.Advance();
            Assert.That(_session.ApplyDialogue(turnIn), Is.False, "objets vendus pendant la conversation");
            _session.Inventory.Add("peau-gobelin", 1);
            Assert.That(_session.ApplyDialogue(turnIn), Is.True);
            Assert.That(_session.Quests.GetStatus(1).State, Is.EqualTo(QuestState.TurnedIn));
        }

        [Test]
        public void FullPurse_StillTurnsTheQuestIn()
        {
            _session.Quests.Accept(1, QuestPlace.Npc(DukeId));
            _session.Inventory.Add("peau-gobelin", 12);
            _session.Inventory.Add("piece-astrale", ItemLimits.MaxQuantity - _session.Inventory.Money);
            Conversation turnIn = Talk(DukeId);
            turnIn.Advance();
            turnIn.Advance();

            Assert.That(_session.ApplyDialogue(turnIn), Is.True);

            Assert.That(_session.Quests.GetStatus(1).State, Is.EqualTo(QuestState.TurnedIn));
            Assert.That(_session.Inventory.Money, Is.EqualTo(ItemLimits.MaxQuantity));
            Assert.That(_session.Inventory.Count("peau-gobelin"), Is.EqualTo(2));
        }

        [Test]
        public void FullStack_StillCountsTheKill()
        {
            _session.Quests.Accept(3, QuestPlace.Board);
            _session.Inventory.Add("peau-gobelin", ItemLimits.MaxQuantity);

            Assert.That(_session.DamageMonster(Monster("rabbit", Loot("peau-gobelin")), 50), Is.True);

            Assert.That(_session.Inventory.Count("peau-gobelin"), Is.EqualTo(ItemLimits.MaxQuantity));
            Assert.That(_session.Quests.GetStatus(3).Progress, Is.EqualTo(1));
            Assert.That(_log.Last(), Is.EqualTo("butin:rabbit:peau-gobelin"));
        }

        [Test]
        public void Zone_IsAnnouncedOnEntryOnly()
        {
            _session.Tick(0.1f);
            _session.Tick(0.1f);
            Assert.That(_log, Is.EqualTo(new[] { "zone:Port" }));
            _log.Clear();

            Walk(5f, 5f);
            Walk(15f, 5f);
            Assert.That(_log, Is.EqualTo(new[] { "zone:Forêt" }), "deux zones voisines de même nom");

            Walk(100f, 5f);
            Assert.That(_session.ZoneName, Is.Null);
            Walk(5f, 5f);
            Assert.That(_log, Is.EqualTo(new[] { "zone:Forêt", "zone:Forêt" }));
        }

        // « Port » s'étend de 5 tuiles sous le point d'apparition à 5 au-dessus, le centre du sprite est à 0,5.
        [TestCase(-5.6f, null)]
        [TestCase(-5.4f, "Port")]
        [TestCase(4.4f, "Port")]
        [TestCase(4.6f, null)]
        public void Zone_ChangesWithTheSpriteCenter_NotTheFeet(float feetAboveSpawn, string? expected)
        {
            Walk(Spawn.X, Spawn.Y + feetAboveSpawn);

            Assert.That(_session.ZoneName, Is.EqualTo(expected));
        }

        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void Tick_RejectsInvalidDuration(float delta)
        {
            Assert.That(() => _session.Tick(delta), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(_session.PlayTimeSeconds, Is.Zero);
        }

        [Test]
        public void Restore_RecomputesItemQuestsFromInventory()
        {
            SaveData data = NewGame.Create("Pol", PlayerId, Start(), Definitions().SaveCatalog);
            data.Inventory.Add(new SaveItem { ItemId = "peau-gobelin", Quantity = 10 });
            data.Quests = new List<SaveQuest>
            {
                new SaveQuest { QuestId = 1, State = SaveQuestState.Accepted },
                new SaveQuest { QuestId = 2, State = SaveQuestState.Ready, Progress = 5 }
            };

            GameSession session = GameSession.Restore(Definitions(), data);

            Assert.That(session.Quests.GetStatus(1).State, Is.EqualTo(QuestState.Ready));
            Assert.That(session.Quests.GetStatus(2).State, Is.EqualTo(QuestState.Accepted));
        }

        [Test]
        public void TimesTurnedIn_SurvivesSaveAndReload()
        {
            SaveData data = NewGame.Create("Pol", PlayerId, Start(), Definitions().SaveCatalog);
            data.Quests = new List<SaveQuest>
            {
                new SaveQuest { QuestId = 1, State = SaveQuestState.Completed, TimesTurnedIn = 3 },
                new SaveQuest { QuestId = 2, State = SaveQuestState.Accepted, TimesTurnedIn = 2 }
            };

            GameSession session = GameSession.Restore(Definitions(), data);
            SaveData saved = session.Export();

            Assert.That(session.Quests.GetStatus(1).TimesTurnedIn, Is.EqualTo(3));
            Assert.That(session.Quests.GetStatus(2).TimesTurnedIn, Is.EqualTo(2));
            Assert.That(saved.Quests.Single(quest => quest.QuestId == 1).TimesTurnedIn, Is.EqualTo(3));
            Assert.That(saved.Quests.Single(quest => quest.QuestId == 2).TimesTurnedIn, Is.EqualTo(2));
        }

        [Test]
        public void FullGame_SurvivesSaveAndReload()
        {
            // Quête du Duc
            Conversation offer = Talk(DukeId);
            offer.Advance();
            offer.Accept();
            Assert.That(_session.ApplyDialogue(offer), Is.True);

            // Dix gobelins, avec leur butin
            for (int i = 0; i < 10; i++)
            {
                Assert.That(_session.DamageMonster(Monster("goblin", Loot("peau-gobelin")), 50), Is.True);
            }

            Assert.That(_log.Count(entry => entry.StartsWith("butin")), Is.EqualTo(10));
            Assert.That(_log.Last(), Is.EqualTo("quête:1:BecameReady"));

            // Rendu
            Conversation turnIn = Talk(DukeId);
            Assert.That(turnIn.CurrentText, Is.EqualTo("a-rendre"));
            turnIn.Advance();
            turnIn.Advance();
            Assert.That(_session.ApplyDialogue(turnIn), Is.True);
            Assert.That(_session.Inventory.Count("peau-gobelin"), Is.Zero);
            Assert.That(_session.Inventory.Money, Is.EqualTo(330));

            // Achat et équipement
            Assert.That(_session.Shop.Buy("epee-acier").Success, Is.True);
            Assert.That(_session.Shop.Buy("bouclier-carbone").Success, Is.True);
            Assert.That(_session.Inventory.Money, Is.EqualTo(150));
            _session.Inventory.Equip("epee-acier");
            _session.Inventory.Equip("bouclier-carbone");

            // Reste de l'état
            _session.Quests.Accept(3, QuestPlace.Board);
            _session.Quests.OnMonsterKilled("rabbit");
            _session.Quests.OnMonsterKilled("rabbit");
            _session.DamagePlayer(30, Spawn);
            _session.MoveTo(new TileVector(12.25f, 7.5f));
            _session.Herbs = new[] { new SaveHerb { HerbId = "herbe-1", RemainingSeconds = 42.5 } };
            _session.Combat.Tick(0f, new PlayerInput(new TileVector(-1f, 0f), selectedSet: 1), default);
            for (int i = 0; i < 600; i++)
            {
                _session.Tick(1f / 60f);
            }

            // Sauvegarde et rechargement
            SaveValidationResult saved = new SaveValidator(Definitions().SaveCatalog).Repair(_session.Export());
            Assert.That(
                saved.Warnings.Select(warning => warning.ToString()),
                Is.Empty,
                "la sauvegarde exportée est saine");
            GameSession reloaded = GameSession.Restore(Definitions(), saved.Data);

            AssertSameSave(reloaded.Export(), _session.Export());
            Assert.That(
                reloaded.Inventory.Stacks.Select(stack => stack.Item.Id),
                Is.EqualTo(new[] { "piece-astrale", "boeuf", "potion", "epee-acier", "bouclier-carbone" }),
                "ordre d'obtention");
            Assert.That(reloaded.Combat.State, Is.EqualTo(PlayerState.Standing));
            Assert.That(reloaded.Combat.Facing, Is.EqualTo(Facing.Left));
            Assert.That(reloaded.Combat.Modifiers, Is.EqualTo(_session.Combat.Modifiers));
            Assert.That(reloaded.Clock.TimeOfDay, Is.EqualTo(_session.Clock.TimeOfDay));
            Assert.That(reloaded.Herbs.Single().RemainingSeconds, Is.EqualTo(42.5));
            Assert.That(reloaded.Quests.GetStatus(1).State, Is.EqualTo(QuestState.TurnedIn));
            Assert.That(reloaded.Quests.GetStatus(1).TimesTurnedIn, Is.EqualTo(1));
            Assert.That(reloaded.Quests.GetStatus(3).Progress, Is.EqualTo(2));

            // Le câblage vaut aussi pour la partie rechargée
            var log = new List<string>();
            Listen(reloaded, log);
            reloaded.DamageMonster(Monster("rabbit"), 50);
            reloaded.DamageMonster(Monster("rabbit"), 50);
            reloaded.DamageMonster(Monster("rabbit"), 50);
            Assert.That(log.Last(), Is.EqualTo("quête:3:BecameReady"));
        }

        private static TileVector Spawn =>
            new TileVector(NewGame.SpawnPosition.X, NewGame.SpawnPosition.Line);

        private static void Listen(GameSession session, List<string> log)
        {
            session.MonsterLooted += e => log.Add("butin:" + e.MonsterId + ":" + string.Join(",", e.Drops.Select(d => d.ItemId)));
            session.QuestChanged += e => log.Add("quête:" + e.Quest.Id + ":" + e.Kind);
            session.ZoneEntered += e => log.Add("zone:" + e.Name);
        }

        private static void AssertSameSave(SaveData actual, SaveData expected)
        {
            Assert.That(actual.Version, Is.EqualTo(expected.Version));
            Assert.That(actual.PlayerId, Is.EqualTo(expected.PlayerId));
            Assert.That(actual.PlayerName, Is.EqualTo(expected.PlayerName));
            Assert.That(actual.Position.X, Is.EqualTo(expected.Position.X));
            Assert.That(actual.Position.Line, Is.EqualTo(expected.Position.Line));
            Assert.That(actual.Facing, Is.EqualTo(expected.Facing));
            Assert.That(actual.Health, Is.EqualTo(expected.Health));
            Assert.That(actual.MaxHealth, Is.EqualTo(expected.MaxHealth));
            Assert.That(actual.WeaponSet, Is.EqualTo(expected.WeaponSet));
            Assert.That(actual.PlayTimeSeconds, Is.EqualTo(expected.PlayTimeSeconds));
            Assert.That(actual.TimeOfDay, Is.EqualTo(expected.TimeOfDay));
            Assert.That(
                actual.Herbs.Select(h => (h.HerbId, h.RemainingSeconds)),
                Is.EqualTo(expected.Herbs.Select(h => (h.HerbId, h.RemainingSeconds))));
            Assert.That(
                actual.Inventory.Select(i => (i.ItemId, i.Quantity, i.Equipped)),
                Is.EqualTo(expected.Inventory.Select(i => (i.ItemId, i.Quantity, i.Equipped))));
            Assert.That(
                actual.Quests.Select(q => (q.QuestId, q.State, q.Progress, q.TimesTurnedIn)),
                Is.EqualTo(expected.Quests.Select(q => (q.QuestId, q.State, q.Progress, q.TimesTurnedIn))));
        }

        private Conversation Talk(string npcId)
        {
            Assert.That(_session.TryStartDialogue(npcId, out Conversation? conversation), Is.True);
            return conversation!;
        }

        private void Equip(string itemId)
        {
            _session.Inventory.Add(itemId, 1);
            Assert.That(_session.Inventory.Equip(itemId), Is.EqualTo(EquipResult.Equipped));
        }

        private void Block()
        {
            _session.Combat.Tick(0f, new PlayerInput(secondaryPressed: true), default);
            Assert.That(_session.Combat.IsBlocking, Is.True);
        }

        private void Walk(float x, float line)
        {
            _session.MoveTo(new TileVector(x, line));
            _session.Tick(0.1f);
        }
    }
}
