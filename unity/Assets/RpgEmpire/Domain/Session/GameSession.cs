using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Domain.Items;
using RpgEmpire.Domain.Lighting;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.Quests;
using RpgEmpire.Domain.Save;
using RpgEmpire.Domain.Shop;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Domain.Session
{
    /// <summary>
    /// État complet d'une partie et câblage entre les sous-domaines. Une instance vaut pour une seule partie :
    /// une nouvelle partie ou un chargement en crée une autre. Les règles restent dans chaque sous-domaine.
    /// </summary>
    public sealed class GameSession
    {
        private readonly GameDefinitions _definitions;
        private List<SaveHerb> _herbs;
        private List<QuestTransition>? _heldTransitions;

        private GameSession(GameDefinitions definitions, SaveData data)
        {
            _definitions = definitions;
            PlayerId = data.PlayerId;
            PlayerName = data.PlayerName;
            Position = new TileVector(data.Position.X, data.Position.Line);
            PlayTimeSeconds = data.PlayTimeSeconds;
            Clock.Restore(data.TimeOfDay);
            _herbs = SaveMapping.Copy(data.Herbs);
            Health = new Health(data.MaxHealth, data.Health);

            // Les quêtes d'objets se recalculent sur l'inventaire : il passe en premier.
            Inventory = new Inventory(definitions.Items);
            Inventory.RestoreState(SaveMapping.ToInventoryState(data.Inventory));
            Quests = new QuestJournal(definitions.Quests, Inventory);
            Quests.Restore(SaveMapping.ToQuestSnapshot(data.Quests));
            Shop = new ItemShop(Inventory, definitions.ShopItemIds);

            Combat = new PlayerCombat(definitions.Combat);
            SaveMapping.RestoreCombat(Combat, data.Facing, data.WeaponSet);
            RefreshModifiers();

            Inventory.QuantityChanged += _ => Quests.OnInventoryChanged();
            Inventory.EquipmentChanged += _ => RefreshModifiers();
            Quests.Transitioned += OnQuestTransitioned;
        }

        /// <summary>Un monstre est mort. Part avant les transitions de quêtes que cette mort provoque.</summary>
        public event Action<MonsterLooted>? MonsterLooted;

        public event Action<QuestTransition>? QuestChanged;

        public event Action<ZoneEntered>? ZoneEntered;

        public event Action<PlayerDied>? PlayerDied;

        public string PlayerId { get; }

        public string PlayerName { get; }

        /// <summary>Pieds du joueur, en tuiles.</summary>
        public TileVector Position { get; private set; }

        public double PlayTimeSeconds { get; private set; }

        /// <summary>Zone courante ; null avant le premier <see cref="Tick"/> et hors de toute zone.</summary>
        public string? ZoneName { get; private set; }

        public GameClock Clock { get; } = new GameClock();

        /// <summary>
        /// Herbes en train de repousser. La session ne fait que garder cet état : celui qui gère les herbes
        /// de la carte le lit au chargement et le met à jour avant <see cref="Export"/>.
        /// </summary>
        public IReadOnlyList<SaveHerb> Herbs
        {
            get => _herbs;
            set => _herbs = SaveMapping.Copy(value);
        }

        public Inventory Inventory { get; }

        public ItemShop Shop { get; }

        public QuestJournal Quests { get; }

        public Health Health { get; }

        /// <summary>
        /// Seul combat du joueur : états, orientation, set d'armes et bonus d'équipement. L'appelant l'avance
        /// lui-même avec les entrées du joueur ; <see cref="DamagePlayer"/> y lit le blocage.
        /// </summary>
        public PlayerCombat Combat { get; }

        public static GameSession StartNew(GameDefinitions definitions, string playerName, Guid playerId)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            return Restore(definitions, NewGame.Create(playerName, playerId, definitions.NewGame, definitions.SaveCatalog));
        }

        /// <param name="definitions">Données du jeu.</param>
        /// <param name="data">Sauvegarde déjà validée, telle que la rend <see cref="SaveValidator"/>.</param>
        public static GameSession Restore(GameDefinitions definitions, SaveData data)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            return new GameSession(definitions, data);
        }

        /// <summary>État à écrire. Une mort pas encore traitée l'est d'abord : on ne sauvegarde jamais un mort.</summary>
        public SaveData Export()
        {
            RespawnIfDead();
            return new SaveData
            {
                PlayerId = PlayerId,
                PlayerName = PlayerName,
                Position = new SavePosition { X = Position.X, Line = Position.Y },
                Facing = SaveMapping.ToSave(Combat.Facing),
                Health = Health.Current,
                MaxHealth = Health.Max,
                WeaponSet = Combat.SetIndex + 1,
                Inventory = SaveMapping.ToSave(Inventory.ExportState()),
                Quests = SaveMapping.ToSave(Quests.Export()),
                Herbs = SaveMapping.Copy(_herbs),
                TimeOfDay = Clock.TimeOfDay,
                PlayTimeSeconds = PlayTimeSeconds
            };
        }

        /// <summary>
        /// Fait réapparaître un joueur mort, avance le temps de la partie et détecte la zone. À appeler une fois
        /// par image, après le joueur et les monstres, et jamais en pause.
        /// </summary>
        public void Tick(float deltaSeconds)
        {
            if (!(deltaSeconds >= 0f) || float.IsInfinity(deltaSeconds))
            {
                throw new ArgumentOutOfRangeException(nameof(deltaSeconds), deltaSeconds, "Durée invalide.");
            }

            RespawnIfDead();
            PlayTimeSeconds += deltaSeconds;
            Clock.Tick(deltaSeconds);
            UpdateZone();
        }

        /// <summary>Enregistre la position des pieds, après collisions.</summary>
        public void MoveTo(TileVector position)
        {
            Position = position;
        }

        /// <summary>Blesse un monstre. S'il meurt : butin dans l'inventaire, puis quêtes.</summary>
        /// <returns>Vrai si ce coup l'a tué.</returns>
        public bool DamageMonster(Monster monster, int damage)
        {
            var drops = new List<LootDrop>();
            if (!monster.ApplyDamage(damage, drops))
            {
                return false;
            }

            string monsterId = monster.Definition.Id;
            var transitions = new List<QuestTransition>();
            _heldTransitions = transitions;
            try
            {
                foreach (LootDrop drop in drops)
                {
                    Inventory.Add(drop.ItemId, drop.Quantity);
                }

                Quests.OnMonsterKilled(monsterId);
            }
            finally
            {
                _heldTransitions = null;
            }

            MonsterLooted?.Invoke(new MonsterLooted(monsterId, drops));
            foreach (QuestTransition transition in transitions)
            {
                QuestChanged?.Invoke(transition);
            }

            return true;
        }

        /// <summary>
        /// Applique au joueur une attaque de monstre, blocage et armure compris. Un joueur tué reste mort jusqu'au
        /// prochain <see cref="Tick"/> : les autres coups de la même image ne touchent pas le joueur réapparu.
        /// </summary>
        /// <param name="damage">Dégâts de l'attaque.</param>
        /// <param name="attackerCenter">Centre de la boîte de l'attaquant.</param>
        /// <returns>PV réellement perdus, 0 si le joueur est déjà mort.</returns>
        public int DamagePlayer(int damage, TileVector attackerCenter)
        {
            TileVector center = PlayerMetrics.HitboxAt(Position).Center;
            return Health.TakeDamage(Combat.ReduceDamage(damage, center, attackerCenter));
        }

        /// <summary>Consomme un exemplaire et soigne. Tout refus laisse l'inventaire intact.</summary>
        public UseItemResult UseItem(string itemId)
        {
            if (Health.IsDead)
            {
                return UseItemResult.PlayerDead;
            }

            if (Inventory.Count(itemId) == 0 || Inventory.Catalog.Get(itemId).Category != ItemCategory.Consumable)
            {
                return UseItemResult.NotUsable;
            }

            if (Health.Current == Health.Max)
            {
                return UseItemResult.HealthFull;
            }

            if (!Inventory.TryConsume(itemId, out int healAmount))
            {
                return UseItemResult.NotUsable;
            }

            Health.Heal(healAmount);
            return UseItemResult.Used;
        }

        /// <summary>Commence le dialogue adapté à l'état des quêtes ; faux si le PNJ n'a rien à dire.</summary>
        public bool TryStartDialogue(string npcId, out Conversation? conversation)
        {
            return _definitions.Dialogues.TryStart(npcId, GetDialogueState, out conversation);
        }

        /// <summary>
        /// Applique aux quêtes l'issue d'une conversation finie. C'est le seul endroit qui le fait. L'ouverture de la
        /// boutique revient à l'appelant, qui la lit dans <see cref="Conversation.Result"/>.
        /// </summary>
        /// <returns>Vrai si une quête a été acceptée ou rendue.</returns>
        public bool ApplyDialogue(Conversation conversation)
        {
            if (!(conversation.Result is DialogueResult result) || !(result.QuestId is int questId))
            {
                return false;
            }

            QuestPlace npc = QuestPlace.Npc(conversation.NpcId);
            switch (result.Kind)
            {
                case DialogueResultKind.QuestOffer:
                    return Quests.Accept(questId, npc) == QuestAcceptResult.Accepted;
                case DialogueResultKind.QuestTurnIn:
                    return Quests.TurnIn(questId, npc) == QuestTurnInResult.TurnedIn;
                default:
                    return false;
            }
        }

        /// <summary>État d'une quête tel que les dialogues le lisent. Seule conversion entre les deux énumérations.</summary>
        public DialogueQuestState GetDialogueState(int questId)
        {
            switch (Quests.GetStatus(questId).State)
            {
                case QuestState.Accepted: return DialogueQuestState.InProgress;
                case QuestState.Ready: return DialogueQuestState.ReadyToTurnIn;
                case QuestState.TurnedIn: return DialogueQuestState.TurnedIn;
                default: return DialogueQuestState.Available;
            }
        }

        private void OnQuestTransitioned(QuestTransition transition)
        {
            if (_heldTransitions != null)
            {
                _heldTransitions.Add(transition);
            }
            else
            {
                QuestChanged?.Invoke(transition);
            }
        }

        private void RefreshModifiers()
        {
            // Sans bouclier, le combat applique son propre blocage par défaut.
            bool hasShield = Inventory.GetEquipped(EquipmentSlot.Shield) != null;
            Combat.Modifiers = new CombatModifiers(
                oneHandedBonus: Inventory.GetDamageBonus(ItemStyle.Sword),
                polearmBonus: Inventory.GetDamageBonus(ItemStyle.Spear),

                // Ce bonus contient déjà celui des flèches.
                bowBonus: Inventory.GetDamageBonus(ItemStyle.Bow),
                blockPercent: hasShield ? Inventory.BlockPercent : (int?)null,
                armorPercent: Inventory.ArmorReductionPercent);
        }

        /// <summary>Retour au Port avec tous les PV et le premier set ; inventaire et quêtes sont gardés.</summary>
        private void RespawnIfDead()
        {
            if (!Health.IsDead)
            {
                return;
            }

            var died = new PlayerDied(Position);
            SavePosition spawn = NewGame.SpawnPosition;
            Position = new TileVector(spawn.X, spawn.Line);
            Combat.Reset();
            Health.Revive();
            PlayerDied?.Invoke(died);
        }

        private void UpdateZone()
        {
            // Comme dans le jeu Java, c'est le centre du sprite qui change de zone, pas les pieds.
            var center = new TilePoint(Position.X, Position.Y + PlayerMetrics.FeetToCenter);
            string? name = _definitions.Zones.FindAt(center)?.Name;
            if (name == ZoneName)
            {
                return;
            }

            ZoneName = name;
            if (name != null)
            {
                ZoneEntered?.Invoke(new ZoneEntered(name));
            }
        }
    }
}
