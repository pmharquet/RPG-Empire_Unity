#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Dialogue.Contracts;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Runtime.UI.Quests;
using RpgEmpire.Runtime.UI.Quests.Contracts;
using RpgEmpire.Tests.PlayMode.UiCaptures;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RpgEmpire.Tests.PlayMode.UiClicks
{
    /// <summary>Clics de souris sur les textes et les cadres du jeu Java, qui n'a pas de bouton (CHOIX-06).</summary>
    [Timeout(60000)]
    public sealed class WindowClickTests
    {
        private const string BoardTemplate = "Assets/RpgEmpire/Content/UI/Quests/QuestBoard.uxml";

        // Dans le repère de 1280×720, où les fenêtres des quêtes vont de (115, 60) à (1165, 660).
        private static readonly Vector2 OutsideWindow = new Vector2(60f, 690f);
        private static readonly Vector2 BesideFooter = new Vector2(200f, 630f);

        private FixedGame _game = null!;
        private UiStage _stage = null!;

        [SetUp]
        public void SetUp()
        {
            _game = new FixedGame
            {
                Quests = new[] { Quest(2, QuestUiStatus.Available), Quest(3, QuestUiStatus.Accepted) }
            };
            _stage = new UiStage(_game);
            _stage.Flow.StartPlaying();
        }

        [TearDown]
        public void TearDown() => _stage.Dispose();

        [UnityTest]
        public IEnumerator Answer_IsGivenByItsText([Values("Oui", "Non")] string answer)
        {
            var question = new Question();
            _stage.Dialogue.Open(question);
            yield return WaitForLayout();

            Click(CenterOf(Find<Label>("text"), answer));

            Assert.That(question.Outcome, Is.EqualTo(answer));
            Assert.That(_stage.Dialogue.IsOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator Dialogue_AdvancesOnAnyOtherClick()
        {
            var question = new Question();
            _stage.Dialogue.Open(question);
            yield return WaitForLayout();

            Click(ToPanel(OutsideWindow));

            Assert.That(question.Outcome, Is.EqualTo("Suite"));
        }

        [UnityTest]
        public IEnumerator QuestWindow_ClosesOnlyOnAClickOutside([Values] bool isJournal)
        {
            QuestListPresenter window = isJournal ? (QuestListPresenter)_stage.QuestJournal : _stage.QuestBoard;
            window.Open();
            yield return WaitForLayout();

            Click(ToPanel(BesideFooter));
            Assert.That(window.IsOpen, Is.True);

            Click(ToPanel(OutsideWindow));
            Assert.That(window.IsOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator JournalFooter_ClosesTheJournal()
        {
            _stage.QuestJournal.Open();
            yield return WaitForLayout();

            Click(Find<Label>("close").worldBound.center);

            Assert.That(_stage.QuestJournal.IsOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator BoardFooter_AcceptsTheClickedQuest()
        {
            var actions = new RecordedActions();
            UiHost host = _stage.Screen.GetComponent<UiHost>();
            using var board = new QuestBoardPresenter(host.Screens, _game, actions);
            VisualElement root = host.Add(
                AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(BoardTemplate), UiLayer.Screen);
            using var view = new QuestBoardView(root, board, host.Hints);
            board.Open();
            yield return WaitForLayout();

            Click(root.Q(className: "rpg-list__row").worldBound.center);
            yield return WaitForLayout();
            Assert.That(board.Detailed?.Id, Is.EqualTo(2));

            Click(ToPanel(BesideFooter));
            Assert.That(actions.Accepted, Is.Empty);

            Click(root.Require<Label>("action").worldBound.center);
            Assert.That(actions.Accepted, Is.EqualTo(new[] { 2 }));
        }

        [UnityTest]
        public IEnumerator Slideshow_ShowsNextSlideThenCloses()
        {
            Assert.That(_stage.Slideshow.TryOpen(), Is.True);
            yield return WaitForLayout();

            for (int slide = 1; slide < SlideshowPresenter.SlideCount; slide++)
            {
                Click(ToPanel(OutsideWindow));
                Assert.That(_stage.Slideshow.Index, Is.EqualTo(slide));
            }

            Click(ToPanel(OutsideWindow));
            Assert.That(_stage.Slideshow.IsOpen, Is.False);
        }

        private static QuestEntry Quest(int id, QuestUiStatus status) =>
            new QuestEntry(id, $"Quête {id}", "Description", "Auteur", 100, status, current: 0, target: 5);

        // La place des mots n'est connue qu'une fois le texte dessiné.
        private static IEnumerator WaitForLayout()
        {
            for (int frame = 0; frame < 4; frame++)
            {
                yield return null;
            }
        }

        private static Vector2 CenterOf(Label label, string word)
        {
            string text = Regex.Replace(label.text, "<[^>]*>", "");
            int start = text.IndexOf(word, StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), text);

            float middle = (WidthOf(label, text.Substring(0, start))
                + WidthOf(label, text.Substring(0, start + word.Length))) / 2f;
            Rect content = label.contentRect;
            return label.LocalToWorld(new Vector2(content.x + middle, content.center.y));
        }

        private static float WidthOf(Label label, string text) =>
            label.MeasureTextSize(
                text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x;

        private T Find<T>(string name)
            where T : VisualElement => _stage.Screen.Frame.Require<T>(name);

        private Vector2 ToPanel(Vector2 position) => _stage.Screen.Frame.LocalToWorld(position);

        // L'élément visé n'est pas nommé : le panneau le cherche sous le pointeur, comme pour une vraie souris.
        private void Click(Vector2 position)
        {
            VisualElement panel = _stage.Screen.Frame.panel.visualTree;
            using (PointerDownEvent down = PointerDownEvent.GetPooled(MouseEvent(EventType.MouseDown, position)))
            {
                panel.SendEvent(down);
            }

            using (PointerUpEvent up = PointerUpEvent.GetPooled(MouseEvent(EventType.MouseUp, position)))
            {
                panel.SendEvent(up);
            }
        }

        private static Event MouseEvent(EventType type, Vector2 position) =>
            new Event { type = type, mousePosition = position, button = 0, clickCount = 1 };

        private sealed class Question : IConversation
        {
            public string Speaker => "Duc Michel";

            public string? CurrentText => Outcome == null ? "Acceptez-vous cette mission ?" : null;

            public bool HasChoice => true;

            public string? Outcome { get; private set; }

            public void Advance() => Outcome = "Suite";

            public void Accept() => Outcome = "Oui";

            public void Refuse() => Outcome = "Non";
        }

        private sealed class RecordedActions : IQuestBoardActions
        {
            public List<int> Accepted { get; } = new List<int>();

            public bool TryAccept(int questId)
            {
                Accepted.Add(questId);
                return true;
            }

            public bool TryTurnIn(int questId) => false;
        }
    }
}
#endif
