using System;
using System.Collections.Generic;
using System.Text;
using RpgEmpire.Domain.Items;

namespace RpgEmpire.Domain.Save
{
    public enum SaveWarningCode
    {
        /// <summary>Valeur absente ou hors bornes, remplacée.</summary>
        ValueRepaired,

        /// <summary>Objet ou quête inconnu, ignoré.</summary>
        UnknownIdIgnored,

        /// <summary>Entrée vide, en double ou incohérente, ignorée ou fusionnée.</summary>
        EntryRepaired,
    }

    public sealed class SaveWarning
    {
        public SaveWarning(SaveWarningCode code, string field, string message)
        {
            Code = code;
            Field = field;
            Message = message;
        }

        public SaveWarningCode Code { get; }
        public string Field { get; }
        public string Message { get; }

        public override string ToString() => Field + " : " + Message;
    }

    public sealed class SaveValidationResult
    {
        public SaveValidationResult(SaveData data, IReadOnlyList<SaveWarning> warnings)
        {
            Data = data;
            Warnings = warnings;
        }

        public SaveData Data { get; }
        public IReadOnlyList<SaveWarning> Warnings { get; }
    }

    /// <summary>Produit une copie saine d'une sauvegarde et signale chaque réparation.</summary>
    public sealed class SaveValidator
    {
        public const float MapSizeInTiles = 200f;
        public const int MaxHealthLimit = 1000;
        public const int WeaponSetCount = 3;
        public const double HerbRegrowSeconds = 120d;
        public const string DefaultPlayerName = "Joueur";

        private readonly SaveCatalog catalog;
        private readonly Func<Guid> newPlayerId;

        /// <param name="catalog">Objets et quêtes à garder, ceux de <see cref="Session.GameDefinitions.SaveCatalog"/> en jeu.</param>
        /// <param name="newPlayerId">Remplace un identifiant de partie illisible.</param>
        public SaveValidator(SaveCatalog catalog, Func<Guid>? newPlayerId = null)
        {
            this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            this.newPlayerId = newPlayerId ?? Guid.NewGuid;
        }

        /// <summary>Ne modifie pas <paramref name="source"/>.</summary>
        public SaveValidationResult Repair(SaveData source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));

            var warnings = new List<SaveWarning>();
            var maxHealth = RepairMaxHealth(source.MaxHealth, warnings);
            var data = new SaveData
            {
                Version = SaveData.CurrentVersion,
                PlayerId = RepairPlayerId(source.PlayerId, warnings),
                PlayerName = RepairName(source.PlayerName, warnings),
                Position = RepairPosition(source.Position, warnings),
                Facing = RepairFacing(source.Facing, warnings),
                Health = RepairHealth(source.Health, maxHealth, warnings),
                MaxHealth = maxHealth,
                WeaponSet = RepairWeaponSet(source.WeaponSet, warnings),
                Inventory = RepairInventory(source.Inventory, warnings),
                Quests = RepairQuests(source.Quests, warnings),
                Herbs = RepairHerbs(source.Herbs, warnings),
                TimeOfDay = RepairTimeOfDay(source.TimeOfDay, warnings),
                PlayTimeSeconds = RepairPlayTime(source.PlayTimeSeconds, warnings),
            };
            return new SaveValidationResult(data, warnings);
        }

        private static void Repaired(List<SaveWarning> warnings, string field, string message) =>
            warnings.Add(new SaveWarning(SaveWarningCode.ValueRepaired, field, message));

        private static void EntryRepaired(List<SaveWarning> warnings, string field, string message) =>
            warnings.Add(new SaveWarning(SaveWarningCode.EntryRepaired, field, message));

        private static void UnknownId(List<SaveWarning> warnings, string field, string message) =>
            warnings.Add(new SaveWarning(SaveWarningCode.UnknownIdIgnored, field, message));

        private string RepairPlayerId(string? value, List<SaveWarning> warnings)
        {
            if (Guid.TryParse(value, out var id) && id != Guid.Empty) return id.ToString("D");

            Repaired(warnings, "playerId", "identifiant invalide, un nouveau est attribué");
            return newPlayerId().ToString("D");
        }

        private static string RepairName(string? value, List<SaveWarning> warnings)
        {
            var builder = new StringBuilder();
            var source = value ?? string.Empty;
            for (var i = 0; i < source.Length; i++)
            {
                if (char.IsSurrogatePair(source, i))
                {
                    builder.Append(source, i, 2);
                    i++;
                }
                else if (!char.IsControl(source[i]) && !char.IsSurrogate(source[i]))
                {
                    // Un demi-caractère isolé ne peut pas être écrit en UTF-8.
                    builder.Append(source[i]);
                }
            }

            var name = builder.ToString().Trim();
            if (name.Length == 0) name = DefaultPlayerName;
            if (name != value) Repaired(warnings, "playerName", "nom vide ou mal formé, remplacé par « " + name + " »");
            return name;
        }

        private static SavePosition RepairPosition(SavePosition? value, List<SaveWarning> warnings)
        {
            if (value != null && IsOnMap(value.X) && IsOnMap(value.Line))
            {
                return new SavePosition { X = value.X, Line = value.Line };
            }

            if (value != null && float.IsFinite(value.X) && float.IsFinite(value.Line))
            {
                // Seul le chargement connaît la carte : il cherche ensuite la place libre la plus proche.
                Repaired(warnings, "position", "position hors de la carte, ramenée au bord");
                return new SavePosition { X = ClampToMap(value.X), Line = ClampToMap(value.Line) };
            }

            Repaired(warnings, "position", "position absente ou non finie, retour au point d'apparition");
            return NewGame.SpawnPosition;
        }

        // Une comparaison avec NaN est toujours fausse : NaN est donc rejeté.
        private static bool IsOnMap(float value) => value >= 0f && value < MapSizeInTiles;

        // Le dernier pixel : le bord lui-même est hors de la carte.
        private static float ClampToMap(float value) => Math.Clamp(value, 0f, MapSizeInTiles - (1f / 48f));

        private static string RepairFacing(string? value, List<SaveWarning> warnings)
        {
            if (value != null && SaveFacing.IsKnown(value)) return value;

            Repaired(warnings, "facing", "orientation inconnue, remplacée par le bas");
            return SaveFacing.Down;
        }

        private static int RepairMaxHealth(int value, List<SaveWarning> warnings)
        {
            if (value >= 1 && value <= MaxHealthLimit) return value;

            var repaired = value < 1 ? NewGame.MaxHealth : MaxHealthLimit;
            Repaired(warnings, "maxHealth", "PV max hors bornes (" + value + "), remplacés par " + repaired);
            return repaired;
        }

        private static int RepairHealth(int value, int maxHealth, List<SaveWarning> warnings)
        {
            if (value >= 1 && value <= maxHealth) return value;

            Repaired(warnings, "health", "PV hors bornes (" + value + "), remplacés par " + maxHealth);
            return maxHealth;
        }

        private static int RepairWeaponSet(int value, List<SaveWarning> warnings)
        {
            if (value >= 1 && value <= WeaponSetCount) return value;

            Repaired(warnings, "weaponSet", "set d'armes inconnu (" + value + "), retour au premier");
            return NewGame.WeaponSet;
        }

        private static float RepairTimeOfDay(float value, List<SaveWarning> warnings)
        {
            if (value >= 0f && value < 1f) return value;

            Repaired(warnings, "timeOfDay", "heure du jour invalide, retour à l'heure de départ");
            return NewGame.TimeOfDay;
        }

        private static double RepairPlayTime(double value, List<SaveWarning> warnings)
        {
            if (value >= 0d && !double.IsPositiveInfinity(value)) return value;

            Repaired(warnings, "playTimeSeconds", "temps de jeu invalide, remis à zéro");
            return 0d;
        }

        private List<SaveItem> RepairInventory(List<SaveItem>? source, List<SaveWarning> warnings)
        {
            const string field = "inventory";
            var result = new List<SaveItem>();
            if (source == null)
            {
                Repaired(warnings, field, "inventaire absent, laissé vide");
                return result;
            }

            var byId = new Dictionary<string, SaveItem>(StringComparer.Ordinal);
            var usedSlots = new HashSet<EquipmentSlot>();
            foreach (var item in source)
            {
                if (item == null)
                {
                    EntryRepaired(warnings, field, "entrée vide ignorée");
                    continue;
                }

                if (!catalog.TryGetItemSlot(item.ItemId, out var slot))
                {
                    UnknownId(warnings, field, "objet inconnu ignoré : " + (item.ItemId ?? "(sans identifiant)"));
                    continue;
                }

                if (item.Quantity <= 0)
                {
                    EntryRepaired(warnings, field, "quantité nulle ou négative, objet ignoré : " + item.ItemId);
                    continue;
                }

                if (byId.TryGetValue(item.ItemId, out var kept))
                {
                    EntryRepaired(warnings, field, "objet en double, quantités additionnées : " + item.ItemId);
                }
                else
                {
                    kept = new SaveItem { ItemId = item.ItemId };
                    byId.Add(item.ItemId, kept);
                    result.Add(kept);
                }

                var total = (long)kept.Quantity + item.Quantity;
                if (total > ItemLimits.MaxQuantity)
                {
                    Repaired(warnings, field, "quantité ramenée à " + ItemLimits.MaxQuantity + " : " + item.ItemId);
                    total = ItemLimits.MaxQuantity;
                }

                kept.Quantity = (int)total;

                if (!item.Equipped || kept.Equipped) continue;
                if (slot != null && usedSlots.Add(slot.Value))
                {
                    kept.Equipped = true;
                }
                else
                {
                    EntryRepaired(warnings, field, "objet non équipable ou emplacement déjà pris, déséquipé : " + item.ItemId);
                }
            }

            return result;
        }

        private List<SaveQuest> RepairQuests(List<SaveQuest>? source, List<SaveWarning> warnings)
        {
            const string field = "quests";
            if (source == null) Repaired(warnings, field, "quêtes absentes, toutes remises à disposition");

            var byId = new Dictionary<int, SaveQuest>();
            foreach (var quest in source ?? new List<SaveQuest>())
            {
                if (quest == null)
                {
                    EntryRepaired(warnings, field, "entrée vide ignorée");
                    continue;
                }

                if (!catalog.TryGetQuestObjective(quest.QuestId, out var objective))
                {
                    UnknownId(warnings, field, "quête inconnue ignorée : " + quest.QuestId);
                    continue;
                }

                if (byId.ContainsKey(quest.QuestId))
                {
                    EntryRepaired(warnings, field, "quête en double, première entrée gardée : " + quest.QuestId);
                    continue;
                }

                var state = quest.State;
                if (!SaveQuestState.IsKnown(state))
                {
                    Repaired(warnings, field, "état inconnu, quête remise à disposition : " + quest.QuestId);
                    state = SaveQuestState.Available;
                }

                var progress = Math.Max(0, Math.Min(quest.Progress, objective));
                if (progress != quest.Progress)
                {
                    Repaired(warnings, field, "progression ramenée à " + progress + " : quête " + quest.QuestId);
                }

                var timesTurnedIn = Math.Max(0, quest.TimesTurnedIn);
                if (timesTurnedIn != quest.TimesTurnedIn)
                {
                    Repaired(warnings, field, "nombre de rendus négatif, remis à zéro : quête " + quest.QuestId);
                }

                byId.Add(quest.QuestId, new SaveQuest
                {
                    QuestId = quest.QuestId,
                    State = state,
                    Progress = progress,
                    TimesTurnedIn = timesTurnedIn,
                });
            }

            // Une quête ajoutée au jeu après la sauvegarde est simplement disponible.
            var result = new List<SaveQuest>();
            foreach (var id in catalog.QuestIds)
            {
                result.Add(byId.TryGetValue(id, out var quest)
                    ? quest
                    : new SaveQuest { QuestId = id, State = SaveQuestState.Available });
            }

            return result;
        }

        // Les identifiants ne sont pas vérifiés : une herbe retirée de la carte disparaît d'elle-même en repoussant.
        private static List<SaveHerb> RepairHerbs(List<SaveHerb>? source, List<SaveWarning> warnings)
        {
            const string field = "herbs";
            var result = new List<SaveHerb>();
            if (source == null)
            {
                Repaired(warnings, field, "herbes absentes, toutes considérées comme poussées");
                return result;
            }

            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var herb in source)
            {
                if (herb == null || string.IsNullOrWhiteSpace(herb.HerbId))
                {
                    EntryRepaired(warnings, field, "entrée vide ignorée");
                    continue;
                }

                if (!(herb.RemainingSeconds > 0d))
                {
                    EntryRepaired(warnings, field, "durée nulle ou invalide, herbe considérée comme poussée : " + herb.HerbId);
                    continue;
                }

                if (!ids.Add(herb.HerbId))
                {
                    EntryRepaired(warnings, field, "herbe en double, première entrée gardée : " + herb.HerbId);
                    continue;
                }

                var remaining = Math.Min(herb.RemainingSeconds, HerbRegrowSeconds);
                if (remaining != herb.RemainingSeconds)
                {
                    Repaired(warnings, field, "repousse ramenée à " + HerbRegrowSeconds + " s : " + herb.HerbId);
                }

                result.Add(new SaveHerb { HerbId = herb.HerbId, RemainingSeconds = remaining });
            }

            return result;
        }
    }
}
