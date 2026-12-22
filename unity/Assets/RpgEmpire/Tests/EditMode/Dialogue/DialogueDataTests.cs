#nullable enable

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using Newtonsoft.Json;
using NUnit.Framework;
using RpgEmpire.Domain.Dialogue;

namespace RpgEmpire.Tests.EditMode.Dialogue
{
    /// <summary>Valide Data/dialogues.json et Data/npcs.json.</summary>
    public sealed class DialogueDataTests
    {
        private static readonly string Root = Path.GetFullPath(Path.Combine(SourceFolder(), "..", "..", ".."));

        private List<DialogueDefinition> _dialogues = null!;
        private List<NpcDefinition> _npcs = null!;

        [OneTimeSetUp]
        public void Load()
        {
            _dialogues = Read<DialogueFile>("dialogues.json").Dialogues;
            _npcs = Read<NpcFile>("npcs.json").Npcs;
        }

        // Coin bas gauche en pixels dans le jeu Java.
        [TestCase("duc-michel", "Duc Michel", 8520, 3240, "michel", NpcRole.QuestGiver)]
        [TestCase("jean-benoit", "Jean-Benoit", 1265, 1831, "jean-benoit", NpcRole.Merchant)]
        [TestCase("damien", "Damien", 750, 2550, "damien", NpcRole.Villager)]
        [TestCase("morgane", "Morgane", 1200, 3145, "morgane", NpcRole.Villager)]
        [TestCase("fostine", "Fostine", 900, 580, "fostine", NpcRole.Villager)]
        [TestCase("pierre", "Pierre", 5300, 4600, "PNJ01", NpcRole.Villager)]
        [TestCase("marie", "Marie", 5700, 4250, "PNJ06", NpcRole.Villager)]
        [TestCase("jean", "Jean", 8250, 2800, "PNJ15", NpcRole.Villager)]
        [TestCase("luc", "Luc", 8400, 2350, "PNJ10", NpcRole.Villager)]
        [TestCase("paul", "Paul", 7950, 2600, "PNJ04", NpcRole.Villager)]
        [TestCase("claude", "Claude", 5350, 2400, "PNJ02", NpcRole.Villager)]
        [TestCase("gaspard", "Gaspard", 6350, 3000, "PNJ13", NpcRole.Villager)]
        public void Npc_ReprendLInventaire(string id, string name, int cornerX, int cornerY, string image, NpcRole role)
        {
            // Pieds dans l'image 48×48 : axe du corps à x = 32, semelles à 4 px du bas, échelle 2.
            var npc = _npcs.Single(n => n.Id == id);
            Assert.That(npc.DisplayName, Is.EqualTo(name));
            Assert.That(npc.X, Is.EqualTo((cornerX + 64) / 48f).Within(0.001f));
            Assert.That(npc.Y, Is.EqualTo((cornerY + 8) / 48f).Within(0.001f));
            Assert.That(npc.Image, Is.EqualTo($"PNJ/{image}.png"));
            Assert.That(npc.Role, Is.EqualTo(role));
        }

        [Test]
        public void Identifiants_UniquesEnKebabCaseEtCoherents()
        {
            Assert.That(_npcs.Count, Is.EqualTo(12));
            Assert.That(_npcs.Select(n => n.Id), Is.Unique);
            Assert.That(_npcs.Select(n => n.Id).Concat(_dialogues.Select(d => d.Id)),
                Has.All.Match("^[a-z0-9]+(-[a-z0-9]+)*$"));
            Assert.That(_dialogues.Where(d => !d.Unused).Select(d => d.NpcId).Distinct(),
                Is.EquivalentTo(_npcs.Select(n => n.Id)));
            Assert.That(_dialogues.Where(d => d.Unused).Select(d => d.Id), Is.EqualTo(new[] { "radagast" }));
        }

        [Test]
        public void Bug09_SeulLeDucProposeUnChoix_SurSaDerniereReplique()
        {
            var withChoice = _dialogues.Single(d => d.Lines.Any(l => l.Choice));
            Assert.That(withChoice.Id, Is.EqualTo("duc-michel-proposition"));
            Assert.That(withChoice.Lines.Count, Is.EqualTo(7));
            Assert.That(withChoice.Lines.FindIndex(l => l.Choice), Is.EqualTo(6));
        }

        [TestCase(DialogueQuestState.Available, DialogueResultKind.QuestOffer)]
        [TestCase(DialogueQuestState.InProgress, DialogueResultKind.Close)]
        [TestCase(DialogueQuestState.ReadyToTurnIn, DialogueResultKind.QuestTurnIn)]
        [TestCase(DialogueQuestState.TurnedIn, DialogueResultKind.Close)]
        public void Duc_ReagitALEtatDeLaQuete1(DialogueQuestState state, DialogueResultKind expected)
        {
            Assert.That(new DialogueCatalog(_dialogues).TryStart("duc-michel", id =>
            {
                Assert.That(id, Is.EqualTo(1));
                return state;
            }, out var conversation), Is.True);

            while (!conversation!.IsFinished)
            {
                if (!conversation.Accept())
                {
                    conversation.Advance();
                }
            }

            Assert.That(conversation.Result!.Value.Kind, Is.EqualTo(expected));
        }

        [Test]
        public void Marchand_OuvreLaBoutiqueImmediatement()
        {
            new DialogueCatalog(_dialogues).TryStart("jean-benoit", _ => DialogueQuestState.Available, out var conversation);
            Assert.That(conversation!.Result!.Value.Kind, Is.EqualTo(DialogueResultKind.OpenShop));
        }

        [Test]
        public void Textes_AccentsIntacts()
        {
            var texts = _dialogues.SelectMany(d => d.Lines).Select(l => l.Text).ToList();
            Assert.That(texts.Where(text => text.IndexOf('\uFFFD') >= 0), Is.Empty);
            Assert.That(texts, Has.None.Contains("Ã"));
            Assert.That(texts, Has.None.Contains("Â"));
            Assert.That(texts, Has.Member("...[Il marque une pause, le regard grave]"));
            Assert.That(texts, Has.Member(
                "La Cathédrale de la Lumière est plus qu'un simple bâtiment, c'est un symbole d'espoir pour tous les habitants du duché."));
        }

        [Test]
        public void Textes_IdentiquesAuJeuJava()
        {
            var original = Path.GetFullPath(Path.Combine(Root, "..", "..", "..", "assets", "dialogues.json"));
            if (!File.Exists(original))
            {
                Assert.Ignore("assets/dialogues.json n'est pas disponible.");
            }

            var expected = JsonConvert.DeserializeObject<Dictionary<string, List<string>>>(ReadUtf8(original))!;
            Assert.That(expected.Count, Is.EqualTo(12));

            // Seul écart voulu : l'interface affiche les boutons du choix.
            var duke = expected["Duc_Michel"];
            duke[6] = duke[6].Replace(" [O = Oui / N = Non]", "");
            foreach (var pair in expected)
            {
                var id = pair.Key == "Duc_Michel" ? "duc-michel-proposition" : pair.Key.ToLowerInvariant();
                Assert.That(_dialogues.Single(d => d.Id == id).Lines.Select(l => l.Text), Is.EqualTo(pair.Value), id);
            }
        }

        private static T Read<T>(string name) =>
            JsonConvert.DeserializeObject<T>(ReadUtf8(Path.Combine(Root, "Data", name)),
                new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error })!;

        // Lève une exception sur un octet UTF-8 invalide au lieu de le remplacer.
        private static string ReadUtf8(string path) => File.ReadAllText(path, new UTF8Encoding(false, true));

        private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
    }
}
