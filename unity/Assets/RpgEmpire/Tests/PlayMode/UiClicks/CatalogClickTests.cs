#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Items;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Inventory;
using RpgEmpire.Runtime.UI.Inventory.Contracts;
using RpgEmpire.Runtime.UI.Shop;
using RpgEmpire.Tests.PlayMode.UiCaptures;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RpgEmpire.Tests.PlayMode.UiClicks
{
    /// <summary>
    /// Souris dans l'inventaire (INV-03) et les deux onglets de la boutique (SHP-03) : un clic choisit, un double-clic
    /// agit, la molette défile (CHOIX-06).
    /// </summary>
    [Timeout(60000)]
    public sealed class CatalogClickTests
    {
        private const string Templates = "Assets/RpgEmpire/Content/UI/";
        private const int WeaponCount = 15;

        /// <summary>Plus long que le délai d'un double-clic, réglable dans Windows.</summary>
        private const float SeparateClicksSeconds = 1f;

        private readonly Stack<IDisposable> _parts = new Stack<IDisposable>();
        private RecordedActions _actions = null!;
        private FixedGame _game = null!;
        private UiStage _stage = null!;
        private VisualElement _root = null!;

        public enum Window
        {
            Inventory,
            Buying,
            Selling
        }

        [SetUp]
        public void SetUp()
        {
            _actions = new RecordedActions();
            _game = new FixedGame { Items = CreateItems("Objet"), Articles = CreateItems("Article") };
            _stage = new UiStage(_game);
            _stage.Flow.StartPlaying();
        }

        [TearDown]
        public void TearDown()
        {
            while (_parts.Count > 0)
            {
                _parts.Pop().Dispose();
            }

            _stage.Dispose();
        }

        [UnityTest]
        public IEnumerator OneClick_SelectsWithoutActing([Values] Window window)
        {
            yield return Open(window);

            Click(Row(2));
            AssertSelected(NameOf(window, 3));

            yield return new WaitForSecondsRealtime(SeparateClicksSeconds);
            Click(Row(2));
            AssertSelected(NameOf(window, 3));
            Assert.That(_actions.Done, Is.Empty);
        }

        [UnityTest]
        public IEnumerator DoubleClick_ActsOnce([Values] Window window)
        {
            yield return Open(window);

            Click(Row(2));
            Click(Row(2));

            string verb = window switch
            {
                Window.Inventory => "Équiper",
                Window.Buying => "Acheter",
                _ => "Vendre"
            };
            Assert.That(_actions.Done, Is.EqualTo(new[] { $"{verb} {NameOf(window, 3)}" }));
        }

        /// <summary>Une ligne par cran, sans dépasser la liste. Un clic vise ensuite la ligne affichée.</summary>
        [UnityTest]
        public IEnumerator Wheel_ScrollsTheList([Values] Window window)
        {
            yield return Open(window);
            int rowCount = window == Window.Inventory ? 11 : 10;
            AssertRows(window, 1, rowCount);

            Wheel(Row(0), 1);
            AssertRows(window, 2, rowCount);
            Click(Row(0));
            AssertSelected(NameOf(window, 2));

            Wheel(Row(0), WeaponCount);
            AssertRows(window, WeaponCount - rowCount + 1, rowCount);
            Wheel(Row(0), -WeaponCount);
            AssertRows(window, 1, rowCount);
            Assert.That(_actions.Done, Is.Empty);
        }

        [UnityTest]
        public IEnumerator ClickOnACategory_ShowsItsItems([Values] Window window)
        {
            yield return Open(window);

            Click(_root.Require<VisualElement>("categories").ElementAt((int)ItemCategory.Tool));

            AssertRows(window, WeaponCount + 1, 1);
        }

        /// <summary>Quinze armes, puis un outil.</summary>
        private static ItemEntry[] CreateItems(string name) =>
            Enumerable.Range(1, WeaponCount + 1)
                .Select(number => new ItemEntry(
                    $"{name} {number:00}",
                    $"{name} {number:00}",
                    "Description",
                    number > WeaponCount ? ItemCategory.Tool : ItemCategory.Weapon,
                    quantity: 2,
                    buyPrice: 10,
                    resalePrice: 5,
                    isEquippable: true))
                .ToArray();

        private static string NameOf(Window window, int number) =>
            $"{(window == Window.Buying ? "Article" : "Objet")} {number:00}";

        private static IEnumerator WaitForLayout()
        {
            for (int frame = 0; frame < 4; frame++)
            {
                yield return null;
            }
        }

        private static Event MouseEvent(EventType type, Vector2 position) =>
            new Event { type = type, mousePosition = position, button = 0, clickCount = 1 };

        private static string TextOf(VisualElement row) => row.Q<Label>(className: "rpg-list__label").text;

        /// <summary>Un écran à part : ceux d'<see cref="UiStage"/> refusent tout sans le noter.</summary>
        private IEnumerator Open(Window window)
        {
            UiHost host = _stage.Screen.GetComponent<UiHost>();
            if (window == Window.Inventory)
            {
                InventoryPresenter inventory = Own(new InventoryPresenter(host.Screens, _game, _actions));
                _root = Add(host, "Inventory/InventoryScreen.uxml");
                Own(new CatalogScreenView(_root, inventory));
                inventory.Open();
                yield return WaitForLayout();
                yield break;
            }

            ShopPresenter shop = Own(new ShopPresenter(host.Screens, _game, _game, _actions));
            _root = Add(host, "Shop/ShopScreen.uxml");
            Own(new ShopScreenView(_root, shop));
            shop.Open();
            yield return WaitForLayout();

            // La boutique s'ouvre sur l'achat : on en sort pour y revenir par un clic.
            Click(_root.Require<Label>("tab-sell"));
            if (window == Window.Buying)
            {
                Click(_root.Require<Label>("tab-buy"));
            }

            yield return WaitForLayout();
        }

        private static VisualElement Add(UiHost host, string template) =>
            host.Add(AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Templates + template), UiLayer.Screen);

        private T Own<T>(T part)
            where T : IDisposable
        {
            _parts.Push(part);
            return part;
        }

        private VisualElement Row(int index) => _root.Require<VisualElement>("items").ElementAt(index);

        private void AssertSelected(string name)
        {
            VisualElement row = _root.Require<VisualElement>("items").Q(className: "rpg-list__row--selected");
            Assert.That(row, Is.Not.Null, "Aucune ligne choisie.");
            Assert.That(TextOf(row), Is.EqualTo($"-> {name} (x2)"));
            Assert.That(_root.Require<Label>("detail-name").text, Is.EqualTo($"Nom : {name}"));
        }

        private void AssertRows(Window window, int first, int count)
        {
            IEnumerable<string> rows = _root.Require<VisualElement>("items").Children()
                .Where(row => row.ClassListContains("rpg-list__row") && !row.ClassListContains("rpg-hidden"))
                .Select(row => TextOf(row).Replace("-> ", ""));
            Assert.That(rows, Is.EqualTo(
                Enumerable.Range(first, count).Select(number => $"{NameOf(window, number)} (x2)")));
        }

        // L'élément visé n'est pas donné : le panneau le cherche sous le pointeur, comme pour une vraie souris.
        private void Click(VisualElement target)
        {
            Vector2 position = target.worldBound.center;
            using (PointerDownEvent down = PointerDownEvent.GetPooled(MouseEvent(EventType.MouseDown, position)))
            {
                Send(down);
            }

            using (PointerUpEvent up = PointerUpEvent.GetPooled(MouseEvent(EventType.MouseUp, position)))
            {
                Send(up);
            }
        }

        /// <param name="notches">Crans de molette, positifs vers le bas.</param>
        private void Wheel(VisualElement target, int notches)
        {
            Event notch = MouseEvent(EventType.ScrollWheel, target.worldBound.center);
            notch.delta = new Vector2(0f, Math.Sign(notches));
            for (int i = 0; i < Math.Abs(notches); i++)
            {
                using WheelEvent wheel = WheelEvent.GetPooled(notch);
                Send(wheel);
            }
        }

        private void Send(EventBase evt) => _stage.Screen.Frame.panel.visualTree.SendEvent(evt);

        private sealed class RecordedActions : IInventoryCommands, IShopCommands
        {
            public List<string> Done { get; } = new List<string>();

            public CommandResult Equip(string itemId) => Record("Équiper", itemId);

            public CommandResult Unequip(string itemId) => Record("Retirer", itemId);

            public CommandResult Consume(string itemId) => Record("Consommer", itemId);

            public CommandResult Buy(string itemId) => Record("Acheter", itemId);

            public CommandResult Sell(string itemId) => Record("Vendre", itemId);

            private CommandResult Record(string verb, string itemId)
            {
                Done.Add($"{verb} {itemId}");
                return CommandResult.Success;
            }
        }
    }
}
#endif
