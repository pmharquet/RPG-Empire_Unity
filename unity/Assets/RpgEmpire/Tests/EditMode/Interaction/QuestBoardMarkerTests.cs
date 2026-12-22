#nullable enable

using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.Input;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.World;
using RpgEmpire.Tests.EditMode.UiHud;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Interaction
{
    /// <summary>BUG-27 : le jeu Java dessinait deux points d'exclamation quand le tableau de quêtes était ouvert.</summary>
    public sealed class QuestBoardMarkerTests
    {
        private TestSprites _sprites = null!;
        private GameObject _parent = null!;

        [SetUp]
        public void SetUp()
        {
            _sprites = new TestSprites();
            _parent = new GameObject("World");
        }

        [TearDown]
        public void TearDown()
        {
            TestSprites.DestroyViews(_parent);
            _sprites.Dispose();
        }

        [TestCase(InputMode.Game)]
        [TestCase(InputMode.Interface)]
        public void Tableau_NAQuUnPointDExclamation(InputMode mode)
        {
            var input = new FakePlayerInput();
            input.SwitchTo(InputMode.Game);
            var ui = new FakeInteractionUi();
            InteractionsRoot root = InteractionsRoot.Create(
                _parent.transform,
                InteractionData.LoadNpcs(),
                new DialogueCatalog(InteractionData.LoadDialogues()),
                InteractionData.LoadHerbs(),
                new FakeItemStore(),
                _sprites.CreateLibrary(),
                TestSprites.LoadShadow(),
                TestSprites.LoadPromptFont(),
                new FlatGround(),
                input,
                () => InteractionPlaces.QuestBoard,
                ui,
                ui);
            root.Tick(0f);

            // Le tableau ouvert met les entrées en mode Interface.
            input.SwitchTo(mode);
            root.Tick(0f);

            CharacterSpriteRenderer[] shown = _parent.GetComponentsInChildren<CharacterSpriteRenderer>()
                .Where(sprite => sprite.Asset.CharacterId == WorldSpriteIds.Exclamation && sprite.GetComponent<MeshRenderer>().enabled)
                .ToArray();
            Assert.That(shown, Has.Length.EqualTo(1));
            Assert.That(WorldProjection.ToMap(shown[0].transform.position), Is.EqualTo(InteractionPlaces.QuestBoardMarker));
        }

        private sealed class FlatGround : IGroundHeight
        {
            public float HeightAt(MapPosition ground) => 0f;
        }
    }
}
