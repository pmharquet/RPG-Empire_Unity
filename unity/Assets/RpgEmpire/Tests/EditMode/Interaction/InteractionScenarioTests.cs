#nullable enable

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Runtime.Interaction;

namespace RpgEmpire.Tests.EditMode.Interaction
{
    /// <summary>
    /// Touche F sur les vraies données, sans l'éditeur. <see cref="Frame"/> remplace InteractionDriver, un
    /// composant de scène que InteractionsRootTests vérifie dans l'éditeur.
    /// </summary>
    public sealed class InteractionScenarioTests
    {
        private List<NpcDefinition> _npcs = null!;
        private List<DialogueDefinition> _dialogues = null!;
        private HerbPatches _herbs = null!;
        private FakeItemStore _items = null!;
        private FakeInteractionUi _ui = null!;
        private InteractionController _controller = null!;
        private InteractionRouter _router = null!;

        [SetUp]
        public void SetUp()
        {
            _npcs = InteractionData.LoadNpcs();
            _dialogues = InteractionData.LoadDialogues();
            _herbs = InteractionData.LoadHerbs();
            _items = new FakeItemStore();
            _ui = new FakeInteractionUi();
            _controller = new InteractionController(
                new InteractionSelector(InteractionPlaces.CreateTargets(_npcs, _herbs)));
            _router = new InteractionRouter(_npcs, new DialogueCatalog(_dialogues), _herbs, _items, _ui, _ui);
        }

        [TestCase("duc-michel", "duc-michel-proposition")]
        [TestCase("damien", "damien")]
        [TestCase("morgane", "morgane")]
        [TestCase("fostine", "fostine")]
        [TestCase("pierre", "pierre")]
        [TestCase("marie", "marie")]
        [TestCase("jean", "jean")]
        [TestCase("luc", "luc")]
        [TestCase("paul", "paul")]
        [TestCase("claude", "claude")]
        [TestCase("gaspard", "gaspard")]
        public void F_DevantUnPnj_OuvreSonDialogue(string npcId, string dialogueId)
        {
            PressAt(InFrontOf(npcId));
            Assert.That(_ui.Calls, Is.EqualTo(new[] { $"parler {npcId}" }));
            Assert.That(_ui.Conversation!.CurrentText,
                Is.EqualTo(_dialogues.Single(dialogue => dialogue.Id == dialogueId).Lines[0].Text));
        }

        [Test]
        public void F_DevantJeanBenoit_OuvreLaBoutique()
        {
            PressAt(InFrontOf("jean-benoit"));
            Assert.That(_ui.Calls, Is.EqualTo(new[] { "boutique" }));
        }

        [Test]
        public void F_AuTableauEtAuDiaporama()
        {
            PressAt(InteractionPlaces.QuestBoard);
            PressAt(InteractionPlaces.Slideshow);
            Assert.That(_ui.Calls, Is.EqualTo(new[] { "tableau", "diaporama" }));
        }

        [Test]
        public void F_LoinDeTout_NeFaitRien()
        {
            PressAt(new MapPosition(1f, 1f));
            Assert.That(_controller.Current, Is.Null);
            Assert.That(_ui.Calls, Is.Empty);
        }

        [Test]
        public void HerbeCueillie_DisparaitPuisRepousseApres120Secondes()
        {
            HerbSpot spot = _herbs.Spots[0];
            PressAt(spot.Position);
            Assert.That(_ui.Calls, Is.EqualTo(new[] { $"cueillir {spot.Id}" }));
            Assert.That(_items.Count(HerbPatches.ItemId), Is.EqualTo(1));
            Assert.That(_herbs.Spots.Where(other => !_herbs.IsGrown(other.Id)), Is.EqualTo(new[] { spot }));

            PressAt(spot.Position);
            Assert.That(_controller.Current, Is.Null, "plus d'invite");
            Assert.That(_items.Count(HerbPatches.ItemId), Is.EqualTo(1));

            Frame(spot.Position, seconds: 119.5f);
            Assert.That(_herbs.IsGrown(spot.Id), Is.False);
            Frame(spot.Position, seconds: 0.5f);
            Assert.That(_herbs.IsGrown(spot.Id), Is.True);
            Assert.That(_controller.Current!.Id, Is.EqualTo(spot.Id));

            PressAt(spot.Position);
            Assert.That(_items.Count(HerbPatches.ItemId), Is.EqualTo(2));
        }

        [Test]
        public void EcranBloquant_AucuneCibleNeRepond()
        {
            List<InteractionTarget> targets = InteractionPlaces.CreateTargets(_npcs, _herbs);
            Assert.That(targets.Select(target => target.Kind).Distinct().Count(), Is.EqualTo(4));
            foreach (InteractionTarget target in targets)
            {
                Frame(target.Position);
                Assert.That(_controller.Current!.Id, Is.EqualTo(target.Id));

                Frame(target.Position, pressed: true, worldActive: false);
                Assert.That(_controller.Current, Is.Null, target.Id);
            }

            Assert.That(_ui.Calls, Is.Empty);
            Assert.That(_items.Count(HerbPatches.ItemId), Is.Zero);
        }

        private MapPosition InFrontOf(string npcId)
        {
            NpcDefinition npc = _npcs.Single(candidate => candidate.Id == npcId);
            return new MapPosition(npc.X, npc.Y - 0.5f);
        }

        // La première image du monde ignore l'appui : le joueur arrive, puis appuie.
        private void PressAt(MapPosition player)
        {
            Frame(player);
            Frame(player, pressed: true);
        }

        private void Frame(MapPosition player, bool pressed = false, bool worldActive = true, float seconds = 0f)
        {
            if (worldActive)
            {
                _herbs.Tick(seconds);
            }

            InteractionTarget? activated = _controller.Tick(player, worldActive, pressed);
            if (activated != null)
            {
                _router.Activate(activated);
            }
        }
    }
}
