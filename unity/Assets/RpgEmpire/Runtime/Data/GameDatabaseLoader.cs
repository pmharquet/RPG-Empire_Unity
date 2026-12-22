using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Domain.Items;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.Quests;
using RpgEmpire.Domain.Save;
using RpgEmpire.Domain.Shop;
using RpgEmpire.Runtime.Interaction;

namespace RpgEmpire.Runtime.Data
{
    /// <summary>
    /// Lit chaque fichier, puis contrôle les références entre fichiers. Sert une seule fois.
    /// Un ensemble d'identifiants reste nul si son fichier est illisible : ses références ne sont alors pas
    /// contrôlées, pour ne pas noyer la vraie erreur.
    /// </summary>
    internal sealed class GameDatabaseLoader
    {
        private const int FormatVersion = 1;

        private static readonly Dictionary<string, ItemCategory> Categories = new Dictionary<string, ItemCategory>
        {
            ["armes"] = ItemCategory.Weapon,
            ["tenue"] = ItemCategory.Outfit,
            ["consommable"] = ItemCategory.Consumable,
            ["outil"] = ItemCategory.Tool,
            ["objet-de-quete"] = ItemCategory.Quest,
            ["divers"] = ItemCategory.Misc
        };

        private static readonly Dictionary<string, EquipmentSlot> Slots = new Dictionary<string, EquipmentSlot>
        {
            ["lance"] = EquipmentSlot.Spear,
            ["epee"] = EquipmentSlot.Sword,
            ["arc"] = EquipmentSlot.Bow,
            ["bouclier"] = EquipmentSlot.Shield,
            ["carquois"] = EquipmentSlot.Quiver,
            ["tenue"] = EquipmentSlot.Outfit
        };

        private static readonly Dictionary<EquipmentSlot, ItemStyle> Styles = new Dictionary<EquipmentSlot, ItemStyle>
        {
            [EquipmentSlot.Spear] = ItemStyle.Spear,
            [EquipmentSlot.Sword] = ItemStyle.Sword,
            [EquipmentSlot.Bow] = ItemStyle.Bow,
            [EquipmentSlot.Shield] = ItemStyle.Shield,
            [EquipmentSlot.Quiver] = ItemStyle.Quiver,
            [EquipmentSlot.Outfit] = ItemStyle.None
        };

        private static readonly Dictionary<string, QuestObjectiveKind> Objectives = new Dictionary<string, QuestObjectiveKind>
        {
            ["collect"] = QuestObjectiveKind.OwnItems,
            ["kill"] = QuestObjectiveKind.KillMonsters
        };

        private static readonly Dictionary<string, QuestPlaceKind> Places = new Dictionary<string, QuestPlaceKind>
        {
            ["board"] = QuestPlaceKind.Board,
            ["npc"] = QuestPlaceKind.Npc
        };

        private static readonly Dictionary<string, NpcRole> Roles = CamelCaseNames<NpcRole>();
        private static readonly Dictionary<string, DialogueQuestState> QuestStates = CamelCaseNames<DialogueQuestState>();
        private static readonly Dictionary<string, DialogueResultKind> Outcomes = CamelCaseNames<DialogueResultKind>();
        private static readonly Dictionary<string, AttackKind> AttackKinds = CamelCaseNames<AttackKind>("none");
        private static readonly Dictionary<string, WeaponStyle> WeaponStyles = CamelCaseNames<WeaponStyle>("none");

        private readonly List<string> _errors = new List<string>();

        private readonly List<ItemDefinition> _items = new List<ItemDefinition>();
        private readonly Dictionary<ItemCategory, string> _categoryNames = new Dictionary<ItemCategory, string>();
        private readonly HashSet<string> _buyable = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<HerbSpot> _herbSpots = new List<HerbSpot>();
        private readonly List<string> _articles = new List<string>();
        private readonly List<QuestDefinition> _quests = new List<QuestDefinition>();
        private readonly Dictionary<int, string> _questSummaries = new Dictionary<int, string>();
        private readonly List<SaveItem> _startingItems = new List<SaveItem>();
        private readonly List<NpcDefinition> _npcs = new List<NpcDefinition>();

        private HashSet<string>? _itemIds;
        private HashSet<string>? _monsterIds;
        private HashSet<string>? _npcIds;
        private HashSet<int>? _questIds;
        private string _merchantId = "";
        private MonsterCatalog? _monsters;
        private DialogueCatalog? _dialogues;
        private CombatCatalog? _combat;

        public GameDatabase Load(GameDataSources sources)
        {
            // Les fichiers cités par d'autres se lisent en premier.
            Read("items.json", sources.Items, "schemaVersion", ReadItems);
            Read("monsters.json", sources.Monsters, null, ReadMonsters);
            Read("herbs.json", sources.Herbs, null, ReadHerbs);
            Read("npcs.json", sources.Npcs, "version", ReadNpcs);
            Read("shop.json", sources.Shop, "schemaVersion", ReadShop);
            Read("quests.json", sources.Quests, "schemaVersion", ReadQuests);
            Read("dialogues.json", sources.Dialogues, "version", ReadDialogues);
            Read("new-game.json", sources.NewGame, "schemaVersion", ReadNewGame);
            Read("weapons.json", sources.Weapons, null, ReadWeapons);

            if (_errors.Count > 0)
            {
                throw new GameDataException(_errors.AsReadOnly());
            }

            return new GameDatabase(
                new ItemCatalog(_items),
                new ReadOnlyDictionary<ItemCategory, string>(_categoryNames),
                _monsters!,
                _herbSpots.AsReadOnly(),
                _merchantId,
                _articles.AsReadOnly(),
                new QuestCatalog(_quests),
                new ReadOnlyDictionary<int, string>(_questSummaries),
                new NewGameData { SchemaVersion = FormatVersion, Inventory = _startingItems },
                _npcs.AsReadOnly(),
                _dialogues!,
                _combat!);
        }

        private void Read(string file, string? text, string? versionField, Action<DataObject> read)
        {
            var root = DataObject.Parse(file, text, _errors);
            if (root == null)
            {
                return;
            }

            if (versionField != null)
            {
                var version = root.OptionalInt(versionField);
                if (version != FormatVersion)
                {
                    // Un autre format rendrait toutes les erreurs suivantes trompeuses.
                    root.Error(versionField, $"version {FormatVersion} attendue");
                    return;
                }
            }

            read(root);
            root.End();
        }

        // --- items.json ---

        private void ReadItems(DataObject root)
        {
            foreach (var node in root.Objects("categories"))
            {
                var category = node.Choice("id", Categories);
                var name = node.Text("name");
                node.End();
                if (!node.HasErrors && !_categoryNames.TryAdd(category, name))
                {
                    node.Error("id", "catégorie en double");
                }
            }

            foreach (var category in Categories.Where(pair => !_categoryNames.ContainsKey(pair.Value)))
            {
                root.Error("categories", $"« {category.Key} » manquante ou invalide");
            }

            _itemIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var node in root.Objects("items"))
            {
                ReadItem(node, _itemIds);
            }
        }

        private void ReadItem(DataObject node, HashSet<string> itemIds)
        {
            var id = node.Text("id");
            var name = node.Text("name");
            var description = node.Text("description");
            var category = node.Choice("category", Categories);
            var value = node.Int("value", 0);
            var buyable = node.Flag("buyable");
            var slot = node.OptionalChoice("equipSlot", Slots);
            var tier = node.OptionalInt("tier") ?? 0;
            var damageBonus = node.OptionalInt("damageBonus");
            var blockPercent = node.OptionalInt("blockPercent");
            var armorPercent = node.OptionalInt("damageReductionPercent");
            var healAmount = node.OptionalInt("healAmount") ?? 0;
            node.End();

            if (id.Length > 0 && !itemIds.Add(id))
            {
                node.Error("id", $"objet « {id} » en double");
            }

            if (buyable && id.Length > 0)
            {
                _buyable.Add(id);
            }

            var item = Build(node, () => new ItemDefinition(
                id, name, category, slot == null ? ItemStyle.None : Styles[slot.Value], tier, value, healAmount, description));
            if (item == null)
            {
                return;
            }

            _items.Add(item);
            if (item.Slot != slot)
            {
                node.Error("equipSlot", "ne correspond pas à la catégorie");
                return;
            }

            // Le domaine calcule les effets depuis le palier : les données doivent annoncer les mêmes.
            var isWeapon = slot != null && slot != EquipmentSlot.Shield && slot != EquipmentSlot.Outfit;
            CheckEffect(node, "damageBonus", damageBonus, isWeapon, EquipmentRules.DamageBonus(tier));
            CheckEffect(node, "blockPercent", blockPercent, slot == EquipmentSlot.Shield, EquipmentRules.BlockPercent(tier));
            CheckEffect(node, "damageReductionPercent", armorPercent, slot == EquipmentSlot.Outfit,
                EquipmentRules.ArmorReductionPercent(tier));
        }

        private static void CheckEffect(DataObject node, string field, int? actual, bool applies, int rule)
        {
            if (!applies)
            {
                if (actual != null)
                {
                    node.Error(field, "sans effet sur cet objet");
                }
            }
            else if (actual != rule)
            {
                node.Error(field, $"{rule} attendu selon EquipmentRules, {actual?.ToString() ?? "rien"} trouvé");
            }
        }

        // --- monsters.json ---

        private void ReadMonsters(DataObject root)
        {
            var data = new MonsterCatalogData();
            var aiNode = root.Object("ai");
            if (aiNode != null)
            {
                data.Ai = ReadAi(aiNode);
            }

            // Sans réglages valides, le domaine ne peut juger aucun monstre.
            var aiIsValid = aiNode != null
                && Build(aiNode, () => new MonsterCatalog(new MonsterCatalogData { Ai = data.Ai })) != null;

            _monsterIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var node in root.Objects("monsters"))
            {
                var monster = ReadMonster(node);
                if (monster.Id.Length > 0)
                {
                    _monsterIds.Add(monster.Id);
                }

                // Seul, d'abord : le catalogue s'arrête à sa première erreur.
                if (aiIsValid)
                {
                    Build(node, () => new MonsterCatalog(new MonsterCatalogData { Ai = data.Ai, Monsters = { monster } }));
                }

                data.Monsters.Add(monster);
            }

            _monsters = Build(root, () => new MonsterCatalog(data));
        }

        private static MonsterAiData ReadAi(DataObject node)
        {
            var ai = new MonsterAiData
            {
                AggroRadius = (float)node.Number("aggroRadius"),
                LoseAggroRadius = (float)node.Number("loseAggroRadius"),
                LeashRadius = (float)node.Number("leashRadius"),
                ReturnStopRadius = (float)node.Number("returnStopRadius"),
                StopDistance = (float)node.Number("stopDistance"),
                RepathSeconds = (float)node.Number("repathSeconds"),
                WanderPauseSeconds = (float)node.Number("wanderPauseSeconds"),
                WanderRadius = (float)node.Number("wanderRadius"),
                FleeDistance = (float)node.Number("fleeDistance"),
                ActiveMargin = (float)node.Number("activeMargin"),
                DeathSeconds = (float)node.Number("deathSeconds"),
                RespawnSeconds = (float)node.Number("respawnSeconds")
            };
            node.End();
            return ai;
        }

        private MonsterData ReadMonster(DataObject node)
        {
            var monster = new MonsterData
            {
                Id = node.Text("id"),
                Name = node.Text("name"),
                Behaviour = node.Text("behaviour"),
                MaxHealth = node.Int("maxHealth"),
                Speed = (float)node.Number("speed"),
                BoxWidth = (float)node.Number("boxWidth"),
                BoxHeight = (float)node.Number("boxHeight")
            };

            var attack = node.OptionalObject("attack");
            if (attack != null)
            {
                monster.Attack = new MonsterAttackData
                {
                    Damage = attack.Int("damage"),
                    CooldownSeconds = (float)attack.Number("cooldownSeconds"),
                    DurationSeconds = (float)attack.Number("durationSeconds"),
                    Range = (float)attack.Number("range")
                };
                attack.End();
            }

            foreach (var entry in node.Objects("loot"))
            {
                monster.Loot.Add(new LootEntryData
                {
                    ItemId = Reference(entry, "itemId", _itemIds, "objet"),
                    Quantity = entry.Int("quantity"),
                    Chance = entry.Number("chance")
                });
                entry.End();
            }

            node.End();
            return monster;
        }

        // --- herbs.json ---

        private void ReadHerbs(DataObject root)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var node in root.Objects("herbs"))
            {
                var id = node.Text("id");
                var itemId = Reference(node, "itemId", _itemIds, "objet");
                node.Text("zone"); // Indicative : la zone se déduit de la position.
                var position = new MapPosition((float)node.Number("x"), (float)node.Number("l"));
                node.End();
                if (id.Length > 0 && !ids.Add(id))
                {
                    node.Error("id", $"herbe « {id} » en double");
                }

                // Fixé dans HerbPatches : un autre objet dans les données serait ignoré sans bruit.
                if (itemId.Length > 0 && itemId != HerbPatches.ItemId)
                {
                    node.Error("itemId", $"« {HerbPatches.ItemId} » attendu selon HerbPatches");
                }

                _herbSpots.Add(new HerbSpot(id, position));
            }
        }

        // --- npcs.json ---

        private void ReadNpcs(DataObject root)
        {
            _npcIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var node in root.Objects("npcs"))
            {
                var npc = new NpcDefinition
                {
                    Id = node.Text("id"),
                    DisplayName = node.Text("displayName"),
                    X = (float)node.Number("x"),
                    Y = (float)node.Number("y"),
                    Image = node.Text("image"),
                    Role = node.Choice("role", Roles)
                };
                node.End();
                if (npc.Id.Length > 0 && !_npcIds.Add(npc.Id))
                {
                    node.Error("id", $"PNJ « {npc.Id} » en double");
                }

                _npcs.Add(npc);
            }
        }

        // --- shop.json ---

        private void ReadShop(DataObject root)
        {
            _merchantId = Reference(root, "merchantId", _npcIds, "PNJ");
            var merchant = _npcs.Find(npc => npc.Id.Length > 0 && npc.Id == _merchantId);
            if (merchant != null && merchant.Role != NpcRole.Merchant)
            {
                root.Error("merchantId", $"« {_merchantId} » n'a pas le rôle de marchand");
            }

            // Fixés dans le domaine : une autre valeur dans les données serait ignorée sans bruit.
            var currency = root.Text("currencyItemId");
            if (currency.Length > 0 && currency != ItemIds.AstralCoin)
            {
                root.Error("currencyItemId", $"« {ItemIds.AstralCoin} » attendu selon ItemIds");
            }

            if (_itemIds != null && !_itemIds.Contains(ItemIds.AstralCoin))
            {
                root.Error("currencyItemId", $"objet inconnu « {ItemIds.AstralCoin} »");
            }

            if (root.Int("resalePercent") != ItemShop.ResalePercent)
            {
                root.Error("resalePercent", $"{ItemShop.ResalePercent} attendu selon ItemShop");
            }

            var ids = root.Texts("itemIds");
            foreach (var id in ids)
            {
                if (_articles.Contains(id))
                {
                    root.Error("itemIds", $"article « {id} » en double");
                    continue;
                }

                _articles.Add(id);
                if (_itemIds == null)
                {
                    continue;
                }

                if (!_itemIds.Contains(id))
                {
                    root.Error("itemIds", $"objet inconnu « {id} »");
                }
                else if (!_buyable.Contains(id))
                {
                    root.Error("itemIds", $"« {id} » n'est pas buyable dans items.json");
                }

                if (_items.Exists(item => item.Id == id && item.Value == 0))
                {
                    root.Error("itemIds", $"« {id} » n'a pas de prix");
                }
            }

            foreach (var id in _buyable.Where(id => !ids.Contains(id)))
            {
                root.Error("itemIds", $"« {id} » est buyable dans items.json mais absent");
            }
        }

        // --- quests.json ---

        private void ReadQuests(DataObject root)
        {
            _questIds = new HashSet<int>();
            foreach (var node in root.Objects("quests"))
            {
                var id = node.Int("id", 1);
                var title = node.Text("title");
                var description = node.Text("description");
                var author = node.Text("giver");
                var offer = ReadPlace(node.Object("offer"));
                var turnIn = ReadPlace(node.Object("turnIn"));
                var repeatable = node.Flag("repeatable");
                var objective = ReadObjective(node.Object("objective"), out var summary);
                var reward = ReadReward(node.Object("reward"));
                node.End();
                if (id > 0 && !_questIds.Add(id))
                {
                    node.Error("id", $"quête {id} en double");
                }

                var quest = Build(node, () => new QuestDefinition(
                    id, title, description, author, !repeatable, offer!, turnIn!, objective!, reward!));
                if (quest != null)
                {
                    _quests.Add(quest);
                    _questSummaries.Add(id, summary);
                }
            }
        }

        private QuestPlace? ReadPlace(DataObject? node)
        {
            if (node == null)
            {
                return null;
            }

            var kind = node.Choice("type", Places);
            var npcId = node.OptionalText("npcId");
            node.End();
            CheckReference(node, "npcId", npcId, _npcIds, "PNJ");
            return Build(node, () => new QuestPlace(kind, npcId!));
        }

        private QuestObjective? ReadObjective(DataObject? node, out string summary)
        {
            summary = "";
            if (node == null)
            {
                return null;
            }

            var kind = node.Choice("type", Objectives);
            var targetId = node.Text("targetId");
            var quantity = node.Int("quantity", 1);
            summary = node.Text("summary");
            node.End();
            if (!node.HasErrors)
            {
                var kills = kind == QuestObjectiveKind.KillMonsters;
                CheckReference(node, "targetId", targetId, kills ? _monsterIds : _itemIds, kills ? "monstre" : "objet");
            }

            return Build(node, () => new QuestObjective(kind, targetId, quantity));
        }

        private QuestReward? ReadReward(DataObject? node)
        {
            if (node == null)
            {
                return null;
            }

            var itemId = Reference(node, "itemId", _itemIds, "objet");
            var quantity = node.Int("quantity", 1);
            node.End();
            return Build(node, () => new QuestReward(itemId, quantity));
        }

        // --- dialogues.json ---

        private void ReadDialogues(DataObject root)
        {
            var dialogues = new List<DialogueDefinition>();
            foreach (var node in root.Objects("dialogues"))
            {
                var dialogue = new DialogueDefinition
                {
                    Id = node.Text("id"),
                    NpcId = node.Text("npcId"),
                    Unused = node.OptionalFlag("unused"),
                    QuestId = node.OptionalInt("questId"),
                    QuestState = node.OptionalChoice("questState", QuestStates),
                    Outcome = node.Choice("outcome", Outcomes)
                };
                foreach (var line in node.Objects("lines"))
                {
                    dialogue.Lines.Add(new DialogueLine { Text = line.Text("text"), Choice = line.OptionalFlag("choice") });
                    line.End();
                }

                node.End();
                if (!dialogue.Unused)
                {
                    CheckReference(node, "npcId", dialogue.NpcId, _npcIds, "PNJ");
                }

                if (dialogue.QuestId != null && _questIds != null && !_questIds.Contains(dialogue.QuestId.Value))
                {
                    node.Error("questId", $"quête inconnue « {dialogue.QuestId} »");
                }

                // Seul, d'abord : le catalogue s'arrête à sa première erreur.
                if (Build(node, () => new DialogueCatalog(new[] { dialogue })) != null)
                {
                    dialogues.Add(dialogue);
                }
            }

            _dialogues = Build(root, () => new DialogueCatalog(dialogues));
        }

        // --- new-game.json ---

        private void ReadNewGame(DataObject root)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var node in root.Objects("inventory"))
            {
                var itemId = Reference(node, "itemId", _itemIds, "objet");
                var quantity = node.Int("quantity", 1);
                node.End();
                if (itemId.Length > 0 && !ids.Add(itemId))
                {
                    node.Error("itemId", $"objet « {itemId} » en double");
                }

                _startingItems.Add(new SaveItem { ItemId = itemId, Quantity = quantity });
            }
        }

        // --- weapons.json ---

        private void ReadWeapons(DataObject root)
        {
            var data = new WeaponsData
            {
                PixelsPerTile = root.Int("pixelsPerTile"),
                ComboWindowSeconds = root.Number("comboWindowSeconds"),
                Attacks = new List<AttackData>(),
                Tools = new List<ToolData>(),
                Sets = new List<WeaponSetData>()
            };

            var block = root.Object("block");
            if (block != null)
            {
                data.Block = new BlockData
                {
                    DefaultReductionPercent = block.Int("defaultReductionPercent"),
                    FrontHalfAngleDegrees = (float)block.Number("frontHalfAngleDegrees")
                };
                block.End();
                var rule = EquipmentRules.BlockPercent(0);
                if (!block.HasErrors && data.Block.DefaultReductionPercent != rule)
                {
                    block.Error("defaultReductionPercent", $"{rule} attendu selon EquipmentRules");
                }
            }

            foreach (var node in root.Objects("attacks"))
            {
                data.Attacks.Add(new AttackData
                {
                    Id = node.Text("id"),
                    Name = node.Text("name"),
                    Kind = node.Choice("kind", AttackKinds),
                    DurationSeconds = node.Number("durationSeconds"),
                    Damage = node.Int("damage"),
                    CooldownSeconds = node.Number("cooldownSeconds"),
                    HitboxPixels = ReadHitbox(node.Object("hitboxPixels"))!,
                    Projectile = ReadProjectile(node.OptionalObject("projectile"))!
                });
                node.End();
            }

            foreach (var node in root.Objects("tools"))
            {
                data.Tools.Add(new ToolData
                {
                    Id = node.Text("id"),
                    Name = node.Text("name"),
                    Style = node.Choice("style", WeaponStyles),
                    Attacks = node.Texts("attacks")
                });
                node.End();
            }

            foreach (var node in root.Objects("sets"))
            {
                data.Sets.Add(new WeaponSetData
                {
                    Primary = node.Text("primary"),
                    Secondary = node.OptionalText("secondary")!
                });
                node.End();
            }

            _combat = Build(root, () => new CombatCatalog(data));
        }

        private static HitboxData? ReadHitbox(DataObject? node)
        {
            if (node == null)
            {
                return null;
            }

            var hitbox = new HitboxData { Width = (float)node.Number("width"), Height = (float)node.Number("height") };
            node.End();
            return hitbox;
        }

        private static ProjectileData? ReadProjectile(DataObject? node)
        {
            if (node == null)
            {
                return null;
            }

            var projectile = new ProjectileData
            {
                Damage = node.Int("damage"),
                RangeTiles = (float)node.Number("rangeTiles"),
                SpeedTilesPerSecond = (float)node.Number("speedTilesPerSecond"),
                RadiusTiles = (float)node.Number("radiusTiles"),
                FrameDurationsSeconds = node.Numbers("frameDurationsSeconds"),
                ReleaseFrame = node.Int("releaseFrame")
            };
            node.End();
            return projectile;
        }

        // --- Outils ---

        private static string Reference(DataObject node, string field, HashSet<string>? known, string label)
        {
            var id = node.Text(field);
            CheckReference(node, field, id, known, label);
            return id;
        }

        private static void CheckReference(
            DataObject node, string field, string? id, HashSet<string>? known, string label)
        {
            if (!string.IsNullOrEmpty(id) && known != null && !known.Contains(id!))
            {
                node.Error(field, $"{label} inconnu « {id} »");
            }
        }

        /// <summary>Construit une définition validée par le domaine ; null si sa lecture ou sa validation échoue.</summary>
        private static T? Build<T>(DataObject node, Func<T> create) where T : class
        {
            if (node.HasErrors)
            {
                return null;
            }

            try
            {
                return create();
            }
            catch (ArgumentException exception)
            {
                node.Error(exception.Message);
                return null;
            }
        }

        private static Dictionary<string, T> CamelCaseNames<T>(params string[] excluded) where T : struct, Enum
        {
            return ((T[])Enum.GetValues(typeof(T)))
                .Select(value => (Name: value.ToString(), Value: value))
                .Select(pair => (Name: char.ToLowerInvariant(pair.Name[0]) + pair.Name.Substring(1), pair.Value))
                .Where(pair => !excluded.Contains(pair.Name))
                .ToDictionary(pair => pair.Name, pair => pair.Value);
        }
    }
}
