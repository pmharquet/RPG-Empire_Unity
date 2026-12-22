using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Lighting;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Audio;
using RpgEmpire.Runtime.UI;
using RpgEmpire.Runtime.UI.Shop;
using RpgEmpire.Tests.PlayMode.Journeys;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.App
{
    /// <summary>
    /// Gestes que les parcours ne font pas, joués dans le vrai jeu par des périphériques virtuels. Seul ce qui n'est
    /// pas un geste est posé directement : la place du joueur, ses PV, un objet.
    /// </summary>
    public sealed partial class PlayerGestureTests : JourneyFixture
    {
        private const string TypedName = "Edgar";
        private const string Merchant = "jean-benoit";
        private const string Coins = "piece-astrale";
        private const string Potion = "potion";
        private const string Sword = "epee-acier";

        /// <summary>Treizième arme de la boutique, qui en montre dix.</summary>
        private const string Arrow = "fleche-bois";
        private const int ArrowPrice = 30;
        private const int ArrowResale = 15;
        private const int MaxTries = 40;

        // Dans le repère de 1280×720, où aucune fenêtre ne descend sous 660.
        private static readonly Vector2 Middle = new Vector2(640f, 360f);
        private static readonly Vector2 OutsideWindow = new Vector2(60f, 690f);

        private EmptySaveFolder? _saves;
        private PlayerDevices _devices = null!;
        private int _strikes;

        private static GameBootstrap Game => Object.FindAnyObjectByType<GameBootstrap>();

        private static VisualElement Frame => Object.FindAnyObjectByType<GameScreen>().Frame;

        [SetUp]
        public void AddDevices()
        {
            _saves = new EmptySaveFolder();
            _devices = new PlayerDevices();
            _strikes = 0;
        }

        [TearDown]
        public void RemoveDevices()
        {
            // Sans dossier d'essai, le test est ignoré avant d'avoir rien créé.
            if (_saves != null)
            {
                _devices.Dispose();
                _saves.Dispose();
                _saves = null;
            }
        }

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Mouse_StartsAGameUnderTheTypedName() => PlayWithMouse("gestes-menu", StartByMouse);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Mouse_BuysThenSells() => PlayWithMouse("gestes-boutique", TradeByMouse);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Mouse_UsesAndEquipsItems() => PlayWithMouse("gestes-inventaire", UseItemsByMouse);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Mouse_LeavesTheGameThenLoadsIt() => PlayWithMouse("gestes-pause", LeaveThenLoadByMouse);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Options_ApplyAndSurviveARestart()
        {
            yield return PlayWithMouse("gestes-options", ChangeOptions);
            yield return Play("gestes-options-relance", CheckOptions);
        }

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Gamepad_ReachesEveryScreen() => Play("gestes-manette", PlayByGamepad);

        private IEnumerator StartByMouse(Pilot pilot)
        {
            yield return SkipIntroByMouse(pilot);
            yield return _devices.Click(Row("Nouvelle Partie"));
            yield return pilot.WaitUntil("champ de nom", () => pilot.View.IsEnteringName, 1f);
            yield return pilot.Wait(0.2f);
            yield return pilot.Type(TypedName);
            yield return _devices.Click(Row("Nouvelle Partie"));
            yield return pilot.WaitForScreen(ScreenKind.Playing);
            Pilot.CheckEqual(TypedName, pilot.View.Player.Name, "nom du joueur");
            yield return CheckOnlyTheNextClickStrikes(pilot);
        }

        private IEnumerator TradeByMouse(Pilot pilot)
        {
            yield return Opening.StartNewGame(pilot, name: null);
            yield return StandBeside(pilot, pilot.Npc(Merchant).Position);
            yield return pilot.Tap(PhysicalKey.F);
            yield return pilot.WaitForScreen(ScreenKind.Shop, 2f);
            string arrow = pilot.View.ItemName(Arrow);
            int coins = pilot.Count(Coins);

            Pilot.Check(FindRow(arrow) == null, "la flèche est plus bas que la liste affichée");
            for (int i = 0; FindRow(arrow) == null; i++)
            {
                Pilot.Check(i < MaxTries, "la molette fait défiler la boutique");
                yield return _devices.ScrollDown(Find("items"));
            }

            yield return _devices.Click(Row(arrow));
            Pilot.Check(
                pilot.View.SelectedText.StartsWith(arrow, StringComparison.Ordinal), "un clic choisit l'article");
            Pilot.CheckEqual(0, pilot.Count(Arrow), "flèches après un seul clic");

            yield return _devices.Click(Row(arrow), 2);
            Pilot.CheckEqual(1, pilot.Count(Arrow), "flèches achetées par un double-clic");
            Pilot.CheckEqual(coins - ArrowPrice, pilot.Count(Coins), "pièces après l'achat");

            yield return _devices.Click(Find("tab-sell"));
            Pilot.CheckEqual(ShopTab.Sell, CurrentTab(), "onglet");
            yield return _devices.Click(Row(arrow), 2);
            Pilot.CheckEqual(0, pilot.Count(Arrow), "flèches après la vente");
            Pilot.CheckEqual(coins - ArrowPrice + ArrowResale, pilot.Count(Coins), "pièces après la vente");

            yield return CloseByClickOutside(pilot);
        }

        private IEnumerator UseItemsByMouse(Pilot pilot)
        {
            yield return Opening.StartNewGame(pilot, name: null);
            Game.Session!.Inventory.Add(Sword, 1);
            Game.Session.Health.TakeDamage(40);
            string potion = pilot.View.ItemName(Potion);
            yield return pilot.OpenInventory();

            yield return _devices.Click(Row("Consommable"));
            yield return _devices.Click(Row(potion));
            Pilot.CheckEqual(1, pilot.Count(Potion), "potions après un seul clic");
            yield return _devices.Click(Row(potion), 2);
            Pilot.CheckEqual(0, pilot.Count(Potion), "potions après un double-clic");
            Pilot.CheckEqual(pilot.View.Player.MaxHealth, pilot.View.Player.Health, "PV après la potion");

            yield return _devices.Click(Row("Armes"));
            yield return _devices.Click(Row(pilot.View.ItemName(Sword)), 2);
            Pilot.Check(pilot.View.IsEquipped(Sword), "un double-clic équipe l'épée");

            yield return CloseByClickOutside(pilot);
        }

        private IEnumerator LeaveThenLoadByMouse(Pilot pilot)
        {
            yield return Opening.StartNewGame(pilot, name: null);

            // Sans rien à perdre, le jeu ne poserait pas la question.
            Game.Session!.Health.TakeDamage(10);
            int health = pilot.View.Player.Health;
            yield return Pause(pilot);

            yield return _devices.Click(Row("Retour au menu"));
            yield return pilot.WaitForScreen(ScreenKind.LeaveConfirmation, 2f);
            yield return _devices.Click(Row("Annuler"));
            yield return pilot.WaitForScreen(ScreenKind.Paused, 2f);
            Pilot.CheckEqual(health, pilot.View.Player.Health, "PV de la partie gardée");

            yield return _devices.Click(Row("Retour au menu"));
            yield return pilot.WaitForScreen(ScreenKind.LeaveConfirmation, 2f);
            yield return _devices.Click(Row("Sauvegarder et quitter"));
            yield return pilot.WaitForScreen(ScreenKind.MainMenu);
            yield return _devices.Click(Row("Charger la dernière partie"));
            yield return pilot.WaitForScreen(ScreenKind.Playing);
            Pilot.CheckEqual(health, pilot.View.Player.Health, "PV de la partie chargée");

            yield return Pause(pilot);
            yield return _devices.Click(Row("Reprendre"));
            yield return pilot.WaitForScreen(ScreenKind.Playing, 2f);
            yield return CheckOnlyTheNextClickStrikes(pilot);
        }

        /// <summary>Au menu, à la souris puis aux flèches du clavier.</summary>
        private IEnumerator ChangeOptions(Pilot pilot)
        {
            AudioService audio = Object.FindAnyObjectByType<AudioService>();
            yield return SkipIntroByMouse(pilot);
            yield return _devices.Click(Row("Options"));
            yield return pilot.WaitForScreen(ScreenKind.Options, 2f);

            for (int i = 0; i < 3; i++)
            {
                yield return _devices.Click(Arrows("Volume général")[0]);
            }

            Pilot.CheckEqual(0.7f, audio.MasterVolume, "volume général");
            yield return _devices.Tap(Key.DownArrow);
            yield return _devices.Tap(Key.LeftArrow);
            Pilot.CheckEqual(0.9f, audio.EffectsVolume, "volume des effets");
            Pilot.CheckEqual(1f, audio.AmbienceVolume, "volume de l'ambiance, pas touché");

            yield return _devices.Click(Arrows("Jour permanent")[1]);
            yield return _devices.Click(Row("Retour"));
            yield return pilot.WaitForScreen(ScreenKind.MainMenu, 2f);
        }

        /// <summary>Dans le jeu relancé, puis en pause.</summary>
        private IEnumerator CheckOptions(Pilot pilot)
        {
            AudioService audio = Object.FindAnyObjectByType<AudioService>();
            Pilot.CheckEqual(0.7f, audio.MasterVolume, "volume général relu");
            Pilot.CheckEqual(0.9f, audio.EffectsVolume, "volume des effets relu");

            yield return Opening.StartNewGame(pilot, name: null);
            GameClock clock = Game.Session!.Clock;
            float time = clock.TimeOfDay;
            yield return pilot.Wait(1f);
            Pilot.CheckEqual(time, clock.TimeOfDay, "heure en jour permanent");

            yield return Pause(pilot);
            yield return pilot.ChooseOption("Options");
            yield return pilot.WaitForScreen(ScreenKind.Options, 2f);
            yield return pilot.ChooseOption("Jour permanent");
            yield return pilot.Tap(PhysicalKey.Escape);
            yield return pilot.WaitForScreen(ScreenKind.Paused, 2f);
            yield return pilot.CloseWith(PhysicalKey.Escape);
            yield return pilot.Wait(1f);
            Pilot.Check(clock.TimeOfDay != time, "le temps repart une fois le jour permanent retiré");
        }

        private IEnumerator PlayByGamepad(Pilot pilot)
        {
            yield return Opening.StartNewGame(pilot, name: null);
            float start = pilot.View.Player.Position.X;
            _devices.Tilt(Vector2.right, Vector2.zero);
            yield return pilot.WaitUntil("une tuile au stick", () => pilot.View.Player.Position.X > start + 1f, 2f);
            _devices.Tilt(Vector2.zero, Vector2.zero);
            yield return pilot.Wait(0.2f);

            yield return ChooseWeaponByStick(pilot, Vector2.up, 2);
            yield return ChooseWeaponByStick(pilot, Vector2.right, 3);
            yield return ChooseWeaponByStick(pilot, Vector2.left, 1);
            yield return _devices.Tap(GamepadButton.RightShoulder);
            Pilot.CheckEqual(2, pilot.View.Player.WeaponSet, "arme après RB");
            yield return _devices.Tap(GamepadButton.LeftShoulder);
            Pilot.CheckEqual(1, pilot.View.Player.WeaponSet, "arme après LB");

            yield return OpenThenClose(pilot, GamepadButton.North, ScreenKind.Inventory);
            yield return OpenThenClose(pilot, GamepadButton.Select, ScreenKind.QuestJournal);
            yield return OpenThenClose(pilot, GamepadButton.Start, ScreenKind.Paused);

            yield return StandBeside(pilot, pilot.Npc(Merchant).Position);
            yield return _devices.Tap(GamepadButton.South);
            yield return pilot.WaitForScreen(ScreenKind.Shop, 2f);
            yield return _devices.Tap(GamepadButton.RightShoulder);
            Pilot.CheckEqual(ShopTab.Sell, CurrentTab(), "onglet après RB");
            yield return _devices.Tap(GamepadButton.LeftShoulder);
            Pilot.CheckEqual(ShopTab.Buy, CurrentTab(), "onglet après LB");
            yield return _devices.Tap(GamepadButton.East);
            yield return pilot.WaitForScreen(ScreenKind.Playing, 2f);
        }

        private IEnumerator ChooseWeaponByStick(Pilot pilot, Vector2 direction, int expected)
        {
            _devices.Tilt(Vector2.zero, direction);
            yield return pilot.Wait(0.1f);
            _devices.Tilt(Vector2.zero, Vector2.zero);
            yield return pilot.Wait(0.1f);
            Pilot.CheckEqual(expected, pilot.View.Player.WeaponSet, $"arme après le stick droit vers {direction}");
        }

        private IEnumerator OpenThenClose(Pilot pilot, GamepadButton button, ScreenKind screen)
        {
            yield return _devices.Tap(button);
            yield return pilot.WaitForScreen(screen, 2f);
            yield return _devices.Tap(button);
            yield return pilot.WaitForScreen(ScreenKind.Playing, 2f);
        }

        private IEnumerator SkipIntroByMouse(Pilot pilot)
        {
            for (int i = 0; pilot.View.Screen == ScreenKind.Intro; i++)
            {
                Pilot.Check(i < MaxTries, "un clic passe l'intro");
                yield return _devices.ClickAt(Frame, Middle);
            }

            yield return pilot.WaitForScreen(ScreenKind.MainMenu);
        }

        private IEnumerator CloseByClickOutside(Pilot pilot)
        {
            yield return _devices.ClickAt(Frame, OutsideWindow);
            yield return pilot.WaitForScreen(ScreenKind.Playing, 2f);
            yield return CheckOnlyTheNextClickStrikes(pilot);
        }

        /// <summary>
        /// Le bouton de la souris frappe aussi : le clic qui rend la main au jeu ne doit pas partir en coup.
        /// </summary>
        private IEnumerator CheckOnlyTheNextClickStrikes(Pilot pilot)
        {
            yield return pilot.Wait(0.5f);
            Pilot.CheckEqual(0, _strikes, "coups donnés par les clics sur les écrans");
            yield return _devices.ClickAt(Frame, Middle);
            yield return pilot.WaitUntil("un coup au clic suivant", () => _strikes == 1, 1f);
        }

        private static IEnumerator Pause(Pilot pilot)
        {
            yield return pilot.Tap(PhysicalKey.Escape);
            yield return pilot.WaitForScreen(ScreenKind.Paused, 2f);
        }

        /// <summary>Une tuile au sud, à portée de F.</summary>
        private static IEnumerator StandBeside(Pilot pilot, MapPosition place)
        {
            pilot.ForgetPosition();
            Game.World!.Player.Simulation.Place(new TileVector(place.X, place.Row - 1f));
            yield return pilot.Wait(0.2f);
        }

        /// <summary>
        /// Commence par un témoin. S'il ne reçoit pas le clic, l'essai lui-même est en cause : il ne conclut rien.
        /// </summary>
        private IEnumerator PlayWithMouse(string name, Func<Pilot, IEnumerator> gestures)
        {
            bool clicksArrive = false;
            yield return Play(name, Run);
            if (!clicksArrive)
            {
                Assert.Inconclusive($"Aucun clic n'arrive à l'interface. Unity a le focus : {Application.isFocused}.");
            }

            IEnumerator Run(Pilot pilot)
            {
                CountStrikes(pilot);
                yield return _devices.ClickWitness(Frame, arrives => clicksArrive = arrives);
                if (clicksArrive)
                {
                    yield return gestures(pilot);
                }
            }
        }

        private void CountStrikes(Pilot pilot)
        {
            bool wasStriking = false;
            pilot.FrameEnded += () =>
            {
                bool isStriking = pilot.View.HasGame && pilot.View.Player.AttackId.Length > 0;
                if (isStriking && !wasStriking)
                {
                    _strikes++;
                }

                wasStriking = isStriking;
            };
        }

        private static ShopTab CurrentTab() => ((ShopPresenter)Game.Screens.Current!).Tab;

        /// <summary>Élément affiché : l'inventaire et la boutique donnent les mêmes noms aux leurs.</summary>
        private static VisualElement Find(string name) =>
            Frame.Query(name).ToList().FirstOrDefault(IsShown)
                ?? throw new JourneyFailure($"« {name} » n'est pas affiché");

        private static VisualElement Row(string text) =>
            FindRow(text) ?? throw new JourneyFailure($"aucune ligne « {text} » affichée");

        /// <summary>Ligne de ce texte, choisie ou non, suivie ou non d'une quantité.</summary>
        private static VisualElement? FindRow(string text) =>
            Frame.Query(className: "rpg-list__row").ToList().FirstOrDefault(row =>
            {
                string label = row.Q<Label>(className: "rpg-list__label").text;
                label = label.StartsWith("-> ", StringComparison.Ordinal) ? label.Substring(3) : label;
                return IsShown(row) && (label == text || label.StartsWith($"{text} (", StringComparison.Ordinal));
            });

        /// <summary>Flèches d'une ligne des options : baisser, puis monter.</summary>
        private static VisualElement[] Arrows(string text) =>
            Row(text).Query(className: "rpg-options__arrow").ToList().ToArray();

        private static bool IsShown(VisualElement element)
        {
            for (VisualElement? part = element; part != null; part = part.parent)
            {
                if (part.resolvedStyle.display == DisplayStyle.None)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
