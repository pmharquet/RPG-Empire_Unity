#nullable enable

using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Runtime.Input;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.Npc;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.World;
using RpgEmpire.Tests.EditMode.UiHud;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Interaction
{
    /// <summary>Le composant complet dans une scène, piloté comme en jeu : position du joueur, touches et mode.</summary>
    public sealed class InteractionsRootTests
    {
        private const float GroundHeight = 1.5f;

        private static readonly MapPosition FarAway = new MapPosition(1f, 1f);

        private TestSprites _sprites = null!;
        private FakePlayerInput _input = null!;
        private FakeInteractionUi _ui = null!;
        private FakeItemStore _items = null!;
        private HerbPatches _herbs = null!;
        private GameObject _parent = null!;
        private InteractionsRoot _root = null!;
        private MapPosition _player;

        [SetUp]
        public void SetUp()
        {
            _sprites = new TestSprites();
            _input = new FakePlayerInput();
            _input.SwitchTo(InputMode.Game);
            _ui = new FakeInteractionUi();
            _items = new FakeItemStore();
            _herbs = InteractionData.LoadHerbs();
            _player = FarAway;
            _parent = new GameObject("World");
            _root = InteractionsRoot.Create(
                _parent.transform,
                InteractionData.LoadNpcs(),
                new DialogueCatalog(InteractionData.LoadDialogues()),
                _herbs,
                _items,
                _sprites.CreateLibrary(),
                TestSprites.LoadShadow(),
                TestSprites.LoadPromptFont(),
                new FlatGround(),
                _input,
                () => _player,
                _ui,
                _ui);
        }

        [TearDown]
        public void TearDown()
        {
            TestSprites.DestroyViews(_parent);
            _sprites.Dispose();
        }

        [Test]
        public void Create_PoseToutAuSolSousLeParent()
        {
            NpcView[] npcs = _parent.GetComponentsInChildren<NpcView>();
            HerbView[] herbs = _parent.GetComponentsInChildren<HerbView>();
            Assert.That(npcs.Select(npc => npc.name), Is.EquivalentTo(InteractionData.LoadNpcs().Select(npc => npc.Id)));
            Assert.That(herbs.Select(herb => herb.name), Is.EquivalentTo(_herbs.Spots.Select(spot => spot.Id)));
            Assert.That(npcs.Select(npc => npc.transform.position.y), Is.All.EqualTo(GroundHeight));
            Assert.That(herbs.Select(herb => herb.transform.position.y), Is.All.EqualTo(GroundHeight));
            Assert.That(IsShown("Prompt"), Is.False);
            Assert.That(IsShown("QuestBoardMarker"), Is.False);
        }

        [Test]
        public void F_OuvreCeQuiEstDevantLeJoueur()
        {
            NpcDefinition jean = InteractionData.LoadNpcs().Single(npc => npc.Id == "jean");
            PressAt(new MapPosition(jean.X, jean.Y));
            PressAt(InteractionPlaces.QuestBoard);
            PressAt(InteractionPlaces.Slideshow);
            Assert.That(_ui.Calls, Is.EqualTo(new[] { "parler jean", "tableau", "diaporama" }));
        }

        [Test]
        public void Cibles_LisiblesPourLeDebug()
        {
            Assert.That(_root.Targets.Count, Is.EqualTo(InteractionData.LoadNpcs().Count + _herbs.Spots.Count + 2));
            Assert.That(_root.Current, Is.Null);

            _player = InteractionPlaces.QuestBoard;
            _root.Tick(0f);
            Assert.That(_root.Current, Is.Not.Null);
            Assert.That(_root.Targets, Has.Member(_root.Current));
        }

        [Test]
        public void Reperes_SuiventLeJoueur()
        {
            _player = InteractionPlaces.QuestBoard;
            _root.Tick(0f);
            Assert.That(IsShown("Prompt"), Is.True);
            Assert.That(IsShown("QuestBoardMarker"), Is.True);
            MapPosition prompt = WorldProjection.ToMap(Find("Prompt").transform.position);
            Assert.That(prompt.X, Is.EqualTo(_player.X).Within(0.02f));
            Assert.That(prompt.Row, Is.EqualTo(_player.Row + NpcInteraction.PromptHeight).Within(0.02f));

            _player = FarAway;
            _root.Tick(0f);
            Assert.That(IsShown("Prompt"), Is.False);
            Assert.That(IsShown("QuestBoardMarker"), Is.False);
        }

        [Test]
        public void Invite_SuitLePeripheriqueEtLaToucheAffectee()
        {
            InteractionPrompt prompt = _parent.GetComponentInChildren<InteractionPrompt>();
            _input.KeyboardLabel = "F";
            _player = InteractionPlaces.QuestBoard;
            _root.Tick(0f);
            Assert.That(prompt.Label, Is.EqualTo("F"));

            _input.UsesGamepad = true;
            _root.Tick(0f);
            Assert.That(prompt.Label, Is.EqualTo("manette"), "invite déjà affichée");

            _input.UsesGamepad = false;
            _root.Tick(0f);
            Assert.That(prompt.Label, Is.EqualTo("F"));

            // Un changement de touche se fait dans un écran, qui cache l'invite.
            _input.SwitchTo(InputMode.Interface);
            _root.Tick(0f);
            _input.KeyboardLabel = "U";
            _input.SwitchTo(InputMode.Game);
            _root.Tick(0f);
            Assert.That(prompt.Label, Is.EqualTo("U"));
        }

        [Test]
        public void Invite_DejaAffichee_EstRecriteUneFoisQuandLaManetteChange()
        {
            InteractionPrompt prompt = _parent.GetComponentInChildren<InteractionPrompt>();
            _input.UsesGamepad = true;
            _player = InteractionPlaces.QuestBoard;
            _root.Tick(0f);
            int reads = _input.LabelReads;

            _root.Tick(0f);
            _root.Tick(0f);
            Assert.That(_input.LabelReads, Is.EqualTo(reads), "rien n'a changé");
            Assert.That(prompt.Label, Is.EqualTo("manette"));

            _input.GamepadLabel = "autre";
            _input.LabelsVersion++;
            _root.Tick(0f);
            _root.Tick(0f);
            Assert.That(prompt.Label, Is.EqualTo("autre"));
            Assert.That(_input.LabelReads, Is.EqualTo(reads + 1), "une seule récriture");
        }

        [Test]
        public void EcranBloquant_CacheLInvite_IgnoreF_EtArreteLaRepousse()
        {
            HerbSpot picked = _herbs.Spots[0];
            PressAt(picked.Position);
            Assert.That(_herbs.IsGrown(picked.Id), Is.False);

            _player = _herbs.Spots[1].Position;
            _root.Tick(0f);
            Assert.That(IsShown("Prompt"), Is.True);

            _input.SwitchTo(InputMode.Interface);
            _input.Press(InputButtons.Interact);
            _root.Tick(HerbPatches.RegrowthSeconds + 1f);
            Assert.That(IsShown("Prompt"), Is.False);
            Assert.That(_items.Count(HerbPatches.ItemId), Is.EqualTo(1));
            Assert.That(_herbs.IsGrown(picked.Id), Is.False);

            _input.SwitchTo(InputMode.Game);
            _root.Tick(HerbPatches.RegrowthSeconds + 1f);
            Assert.That(IsShown("Prompt"), Is.True);
            Assert.That(_herbs.IsGrown(picked.Id), Is.True);
        }

        private void PressAt(MapPosition player)
        {
            _player = player;
            _root.Tick(0f);
            _input.Press(InputButtons.Interact);
            _root.Tick(0f);
            _input.Release();
        }

        private bool IsShown(string name) => Find(name).GetComponent<MeshRenderer>().enabled;

        private OverheadSprite Find(string name) =>
            _parent.GetComponentsInChildren<OverheadSprite>().Single(overhead => overhead.name == name);

        private sealed class FlatGround : IGroundHeight
        {
            public float HeightAt(MapPosition ground) => GroundHeight;
        }
    }
}
