using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    public sealed partial class Pilot
    {
        /// <summary>Portée d'interaction du jeu (70 px), moins une marge pour ne pas s'arrêter à sa limite.</summary>
        public const float InteractionReach = 1.2f;

        private const int CategoryCount = 6;
        private const int MaxMenuOptions = 10;
        private const int MaxRows = 40;
        private const int MaxDialogueLines = 20;

        /// <summary>De la plus à la moins nourrissante.</summary>
        private static readonly string[] FoodIds = { "potion", "boeuf", "porc", "poulet" };

        public int Count(string itemId)
        {
            return View.Items.TryGetValue(itemId, out int quantity) ? quantity : 0;
        }

        public PlaceView Npc(string id)
        {
            return View.Npcs.Single(npc => npc.Id == id);
        }

        /// <summary>Descend jusqu'à l'option du menu qui commence par ce texte, puis valide.</summary>
        public IEnumerator ChooseOption(string text)
        {
            Note($"menu : {text}");
            for (int i = 0; !View.SelectedText.StartsWith(text, StringComparison.OrdinalIgnoreCase); i++)
            {
                Check(i < MaxMenuOptions, $"option « {text} » présente et active au menu");
                yield return Tap(Controls.MenuDown);
            }

            yield return Tap(Controls.Confirm);
        }

        /// <summary>Marche jusqu'au PNJ et lui parle ; la boutique s'ouvre chez le marchand.</summary>
        public IEnumerator TalkTo(PlaceView npc)
        {
            yield return WalkTo(npc.DisplayName, npc.Position, InteractionReach);
            yield return Tap(Controls.Interact);
            yield return WaitForScreen(npc.IsMerchant ? ScreenKind.Shop : ScreenKind.Dialogue, 2f);
        }

        /// <summary>Lit le dialogue ouvert jusqu'à sa fermeture ou jusqu'à une question.</summary>
        public IEnumerator ReadDialogue()
        {
            // Valider affiche d'abord la réplique entière, puis passe à la suivante.
            for (int i = 0; View.Screen == ScreenKind.Dialogue && !View.CanAnswer; i++)
            {
                Check(i < 2 * MaxDialogueLines, "le dialogue se termine");
                yield return Tap(Controls.Confirm);
            }
        }

        /// <summary>Ferme l'écran ouvert avec cette touche et attend le retour au jeu.</summary>
        public IEnumerator CloseWith(PhysicalKey key)
        {
            yield return Tap(key);
            yield return WaitForScreen(ScreenKind.Playing, 2f);
        }

        public IEnumerator OpenInventory()
        {
            StopWalking();
            yield return Tap(PhysicalKey.E);
            yield return WaitForScreen(ScreenKind.Inventory, 2f);
        }

        /// <summary>
        /// Parcourt les catégories de l'inventaire ou de la boutique jusqu'à la ligne de cet objet, sans supposer où
        /// il est rangé.
        /// </summary>
        public IEnumerator SelectItem(string itemId)
        {
            string name = View.ItemName(itemId);
            yield return Tap(PhysicalKey.A);
            for (int category = 0; category < CategoryCount; category++)
            {
                string title = View.SelectedText;
                yield return Tap(PhysicalKey.D);

                // Une catégorie vide garde le focus sur son titre.
                if (View.SelectedText != title)
                {
                    for (int row = 0; row < MaxRows; row++)
                    {
                        string current = View.SelectedText;
                        if (current == name || current.StartsWith(name + " (", StringComparison.Ordinal))
                        {
                            yield break;
                        }

                        yield return Tap(PhysicalKey.S);
                        if (View.SelectedText == current)
                        {
                            break;
                        }
                    }

                    yield return Tap(PhysicalKey.A);
                }

                yield return Tap(PhysicalKey.S);
            }

            throw new JourneyFailure($"« {name} » absent de l'écran {View.Screen}");
        }

        public IEnumerator Equip(string itemId)
        {
            Note($"équipe {itemId}");
            yield return OpenInventory();
            yield return SelectItem(itemId);
            yield return Tap(PhysicalKey.Space);
            yield return WaitUntil($"{itemId} équipé", () => View.IsEquipped(itemId), 1f);
            yield return CloseWith(PhysicalKey.E);
        }

        /// <summary>Mange jusqu'à ne plus gaspiller, tant qu'il reste de quoi.</summary>
        public IEnumerator Eat()
        {
            Note($"mange à {View.Player.Health} PV");
            yield return OpenInventory();
            while (View.Player.Health <= View.Player.MaxHealth - 20 && Foods().Any())
            {
                string food = Foods().First();
                int quantity = Count(food);
                int health = View.Player.Health;
                yield return SelectItem(food);
                yield return Tap(PhysicalKey.Space);
                yield return WaitUntil($"{food} consommé", () => Count(food) == quantity - 1, 1f);
                Check(View.Player.Health > health, $"{food} rend des PV");
            }

            yield return CloseWith(PhysicalKey.E);
        }

        private IEnumerable<string> Foods()
        {
            return FoodIds.Where(id => Count(id) > 0);
        }
    }
}
