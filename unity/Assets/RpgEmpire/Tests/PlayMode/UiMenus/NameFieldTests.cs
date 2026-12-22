#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Tests.PlayMode.UiCaptures;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RpgEmpire.Tests.PlayMode.UiMenus
{
    /// <summary>Le champ du nom garde le clavier tant que le nom est demandé, sur le vrai panneau du jeu.</summary>
    public sealed class NameFieldTests
    {
        private const int MaxMilliseconds = 60000;

        private GameObject _host = null!;
        private PanelSettings _panel = null!;
        private MainMenuPresenter _menu = null!;
        private MainMenuView _view = null!;
        private TextField _name = null!;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _panel = Object.Instantiate(Load<PanelSettings>("Assets/Settings/GamePanel.asset"));
            _host = new GameObject("Menu");
            _host.SetActive(false);
            UIDocument document = _host.AddComponent<UIDocument>();
            document.panelSettings = _panel;
            document.visualTreeAsset = Load<VisualTreeAsset>("Assets/RpgEmpire/Content/UI/Menus/Menus.uxml");
            _host.SetActive(true);

            VisualElement root = document.rootVisualElement;
            _name = root.Require<TextField>("player-name");
            var flow = new GameFlow(new UiScreenStack());
            flow.FinishIntro();
            var game = new FixedGame();
            _menu = new MainMenuPresenter(flow, game, game, game);
            _view = new MainMenuView(root.Require<VisualElement>("main-menu"), _menu);
            flow.Screens.Open(_menu);

            // Comme en jeu, où le menu s'affiche d'abord sans le champ : jamais dessiné, le champ prendrait le clavier
            // aussitôt.
            yield return Settle();
            _menu.Click(MainMenuPresenter.NewGame);
            yield return Settle();
        }

        [TearDown]
        public void TearDown()
        {
            _view.Dispose();
            Object.Destroy(_host);
            Object.Destroy(_panel);
        }

        /// <summary>Taper son nom remplace « Joueur », au lieu de s'y ajouter.</summary>
        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator TheProposedName_IsSelected_SoTheFirstLetterReplacesIt()
        {
            ITextSelection selection = _name.textSelection;
            Assert.That(_menu.PlayerName, Is.EqualTo(MainMenuPresenter.DefaultName));
            Assert.That(Mathf.Min(selection.cursorIndex, selection.selectIndex), Is.Zero, "début de la sélection");
            Assert.That(
                Mathf.Max(selection.cursorIndex, selection.selectIndex),
                Is.EqualTo(MainMenuPresenter.DefaultName.Length), "fin de la sélection");

            // En jeu, une lettre arrive en deux fois : la touche, puis le caractère.
            Press('\0', KeyCode.A);
            Press('A', KeyCode.None);
            Assert.That(_menu.PlayerName, Is.EqualTo("A"));
            yield break;
        }

        /// <summary>L'Entrée qui ouvre le champ peut rester tenue : elle s'y répète.</summary>
        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator EnterHeld_LeavesTheProposedNameSelected()
        {
            for (int i = 0; i < 3; i++)
            {
                Press('\0', KeyCode.Return);
                Press('\n', KeyCode.None);
                yield return Settle();
            }

            Press('A', KeyCode.None);
            Assert.That(_menu.PlayerName, Is.EqualTo("A"));
        }

        /// <summary>Échap referme le champ ; rouvert, il reprend le clavier.</summary>
        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator AfterBeingHidden_TheFieldTakesTheKeyboard()
        {
            _menu.CancelNameEntry();
            yield return Settle();
            _menu.Click(MainMenuPresenter.NewGame);
            yield return Settle();

            Press('A', KeyCode.None);
            Assert.That(_menu.PlayerName, Is.EqualTo("A"));
        }

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator AfterARefusedEmptyName_TheFieldStillTakesTheKeyboard()
        {
            // Unity ne reconnaît Retour arrière qu'avec FunctionKey, que porte la vraie touche.
            Press('\0', KeyCode.Backspace, EventModifiers.FunctionKey);
            Assert.That(_menu.PlayerName, Is.Empty, "Retour arrière efface la sélection");

            Press('\n', KeyCode.Return);
            _menu.Confirm();
            Assert.That(_menu.Message, Is.EqualTo(MainMenuPresenter.EmptyNameMessage));
            yield return Settle();

            Press('A', KeyCode.None);
            Assert.That(_menu.PlayerName, Is.EqualTo("A"));
        }

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator AfterAClickOutside_TypingContinuesTheName()
        {
            _name.panel.focusController.focusedElement.Blur();
            yield return Settle();

            Press('s', KeyCode.None);
            Assert.That(_menu.PlayerName, Is.EqualTo(MainMenuPresenter.DefaultName + "s"));
        }

        // Le panneau donne une touche sans cible à l'élément qui a le clavier.
        private void Press(char character, KeyCode key, EventModifiers modifiers = EventModifiers.None)
        {
            using KeyDownEvent press = KeyDownEvent.GetPooled(character, key, modifiers);
            _name.panel.visualTree.SendEvent(press);
        }

        // Le focus demandé pendant une image est pris à la suivante.
        private static IEnumerator Settle()
        {
            for (int i = 0; i < 3; i++)
            {
                yield return null;
            }
        }

        private static T Load<T>(string path)
            where T : Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(asset, Is.Not.Null, path);
            return asset;
        }
    }
}
#endif
