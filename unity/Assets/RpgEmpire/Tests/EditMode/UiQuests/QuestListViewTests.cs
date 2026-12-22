using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Quests;
using UnityEditor;
using UnityEngine.UIElements;
using static RpgEmpire.Tests.EditMode.UiQuests.FakeQuests;

namespace RpgEmpire.Tests.EditMode.UiQuests
{
    /// <summary>Textes affichés par le tableau, lus dans son vrai modèle (TAB-03).</summary>
    public sealed class QuestListViewTests
    {
        [Test]
        public void Board_MarksOnlyTheSelectedQuestWithAnArrow()
        {
            var quests = new FakeQuests(Quest(2), Quest(3));
            VisualElement root = AssetDatabase
                .LoadAssetAtPath<VisualTreeAsset>("Assets/RpgEmpire/Content/UI/Quests/QuestBoard.uxml").Instantiate();
            var board = new QuestBoardPresenter(new UiScreenStack(), quests, quests);
            using var view = new QuestBoardView(root, board, new KeyHints());
            Assert.That(root.Q<Label>(className: "rpg-window__title").text, Is.EqualTo("TABLEAU DE QUÊTES"));

            board.Open();
            Assert.That(Rows(root), Is.EqualTo(new[] { "Quête 2", "Quête 3" }));

            board.SelectNext();
            Assert.That(Rows(root), Is.EqualTo(new[] { "-> Quête 2", "Quête 3" }));

            board.SelectNext();
            Assert.That(Rows(root), Is.EqualTo(new[] { "Quête 2", "-> Quête 3" }));
        }

        private static IEnumerable<string> Rows(VisualElement root) =>
            root.Q("list").Query<Label>(className: "rpg-list__label").ToList().Select(label => label.text);
    }
}
