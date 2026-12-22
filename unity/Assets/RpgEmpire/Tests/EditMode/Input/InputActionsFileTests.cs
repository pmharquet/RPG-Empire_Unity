using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.Input;

namespace RpgEmpire.Tests.EditMode.Input
{
    public class InputActionsFileTests
    {
        /// <summary>Touches à deux rôles dans une même carte. Toute entrée ajoutée ici doit dire pourquoi c'est sans danger.</summary>
        private static readonly string[] SharedKeys =
        {
            // InputRouter tranche : E referme l'inventaire, et ne change d'onglet que dans les autres écrans.
            "Interface <Keyboard>/e : OngletSuivant, RefermerInventaire",

            // Même effet, SubmitPressed : Entrée et Espace n'ont pas besoin de deux boutons.
            "Interface <Gamepad>/buttonSouth : Valider, Utiliser",

            // Même effet, CancelPressed : le bouton qui a ouvert l'écran, A, y sert déjà à valider.
            "Interface <Gamepad>/buttonEast : Retour, RefermerInteraction"
        };

        private JObject _file = null!;

        [OneTimeSetUp]
        public void Load()
        {
            string path = Path.Combine(TestFolder(), "../../../Runtime/Input/RpgEmpire.inputactions");
            _file = JObject.Parse(File.ReadAllText(path));
        }

        [Test]
        public void ContientLesTroisCartes()
        {
            Assert.That(_file["maps"]!.Select(m => (string)m["name"]!), Is.EqualTo(new[] { "Jeu", "Interface", "Debug" }));
        }

        [Test]
        public void ToutesLesLiaisonsSontPhysiques()
        {
            // « <Keyboard>/#(w) » viserait le caractère affiché et casserait ZQSD.
            Assert.That(Bindings().Select(b => (string)b["path"]!), Has.None.Contains("#("));
        }

        [TestCase("Jeu", "Deplacement")]
        [TestCase("Interface", "Naviguer")]
        public void LesDirectionsUtilisentLesPositionsWasdEtLesFleches(string map, string action)
        {
            string[] paths = Bindings(map).Where(b => (string)b["action"]! == action).Select(b => (string)b["path"]!).ToArray();

            Assert.That(paths, Is.SupersetOf(new[]
            {
                "<Keyboard>/w", "<Keyboard>/a", "<Keyboard>/s", "<Keyboard>/d",
                "<Keyboard>/upArrow", "<Keyboard>/downArrow", "<Keyboard>/leftArrow", "<Keyboard>/rightArrow",
                "<Gamepad>/leftStick"
            }));
        }

        /// <summary>JOU-01, comme dans le Java. PlayerInputReaderTests appuie sur chacune dans l'éditeur.</summary>
        [Test]
        public void LaCourseEstSurLesDeuxMaj()
        {
            IEnumerable<string> keys = Inputs("Jeu").Where(b => Action(b) == "Course").Select(b => (string)b["path"]!);

            Assert.That(keys, Is.SupersetOf(new[] { "<Keyboard>/leftShift", "<Keyboard>/rightShift" }));
        }

        [Test]
        public void ChaqueActionSeFaitAuClavierEtALaManette(
            [Values("Jeu", "Interface")] string map,
            [Values(PlayerInputReader.KeyboardGroup, PlayerInputReader.GamepadGroup)] string group)
        {
            IEnumerable<string> bound = Inputs(map).Where(b => (string)b["groups"]! == group).Select(Action);

            Assert.That(ActionNames(map).Except(bound), Is.Empty, $"actions sans liaison {group}");
        }

        [TestCase("Jeu")]
        [TestCase("Interface")]
        [TestCase("Debug")]
        public void UneToucheNaQuUnRoleParCarte(string map)
        {
            string[] shared = Inputs(map)
                .GroupBy(b => (string)b["path"]!)
                .Select(g => (Path: g.Key, Actions: g.Select(Action).Distinct().ToArray()))
                .Where(g => g.Actions.Length > 1)
                .Select(g => $"{map} {g.Path} : {string.Join(", ", g.Actions)}")
                .ToArray();

            Assert.That(shared, Is.EquivalentTo(SharedKeys.Where(key => key.StartsWith(map + " "))));
        }

        [TestCase("Jeu")]
        [TestCase("Interface")]
        [TestCase("Debug")]
        public void AucuneActionNEstSurUneToucheDeWindows(string map)
        {
            // Alt+Tab et la touche Windows quittent la fenêtre : l'action partirait dès l'appui (BUG-37).
            string[] reserved = { "/alt", "/leftAlt", "/rightAlt", "/leftMeta", "/rightMeta" };

            Assert.That(
                Inputs(map).Select(b => (string)b["path"]!).Where(path => reserved.Any(path.EndsWith)), Is.Empty);
        }

        [TestCase("Jeu")]
        [TestCase("Interface")]
        public void UneDirectionNEstPasReprisePourUneAutreAction(string map)
        {
            // « dpad/left » répondrait en même temps que « dpad », sans être la même touche pour le test ci-dessus.
            JToken[] inputs = Inputs(map).ToArray();
            IEnumerable<string> overlaps =
                from whole in inputs
                from part in inputs
                where Action(whole) != Action(part) && ((string)part["path"]!).StartsWith((string)whole["path"]! + "/")
                select $"{part["path"]} : {Action(whole)}, {Action(part)}";

            Assert.That(overlaps, Is.Empty);
        }

        [Test]
        public void ChaqueLiaisonViseUneActionDeSaCarte()
        {
            foreach (JToken map in _file["maps"]!)
            {
                string[] actions = ActionNames((string)map["name"]!).ToArray();
                Assert.That(actions, Is.Unique);
                Assert.That(map["bindings"]!.Select(b => (string)b["action"]!).Distinct(), Is.EquivalentTo(actions));
            }
        }

        [Test]
        public void LesIdentifiantsSontUniques()
        {
            IEnumerable<string> ids = _file["maps"]!.SelectMany(m =>
                m["actions"]!.Concat(m["bindings"]!).Select(x => (string)x["id"]!).Append((string)m["id"]!));
            Assert.That(ids, Is.Unique);
        }

        private IEnumerable<JToken> Bindings(string? map = null) =>
            _file["maps"]!.Where(m => map == null || (string)m["name"]! == map).SelectMany(m => m["bindings"]!);

        /// <summary>Liaisons vers une vraie touche, sans les en-têtes de composites.</summary>
        private IEnumerable<JToken> Inputs(string map) => Bindings(map).Where(b => !(bool)b["isComposite"]!);

        private IEnumerable<string> ActionNames(string map) =>
            _file["maps"]!.Single(m => (string)m["name"]! == map)["actions"]!.Select(a => (string)a["name"]!);

        private static string Action(JToken binding) => (string)binding["action"]!;

        private static string TestFolder([CallerFilePath] string file = "") => Path.GetDirectoryName(Path.GetFullPath(file))!;
    }
}
