#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.UiCaptures
{
    /// <summary>
    /// Les textes du jeu aux lignes les plus pleines restent dans leur cadre. Les images vont dans
    /// TestResults/textes-longs. Exige un GPU.
    /// </summary>
    [Timeout(60000)]
    public sealed class LongTextTests
    {
        // Place du bouclier en fer parmi les armes de la boutique.
        private const string IronShield =
            "{ 'onglet': 'achat', 'categorie': 'Armes', 'liste': true, 'selection': 10 }";

        private static readonly Dictionary<string, (string State, string Text)> Screens =
            new Dictionary<string, (string State, string Text)>
            {
                ["luc"] = ("{ 'pnj': 'Luc', 'replique': 2 }", "J'espère que les choses"),
                ["pierre"] = ("{ 'pnj': 'Pierre', 'replique': 1 }", "des milices pour nous protéger"),
                ["bouclier-fer"] = (IronShield, "Bouclier solide, qui arrête les coups")
            };

        private UiStage? _stage;

        [TearDown]
        public void TearDown()
        {
            _stage?.Dispose();
            _stage = null;
        }

        [UnityTest]
        public IEnumerator Text_StaysInItsFrame([Values("luc", "pierre", "bouclier-fer")] string name)
        {
            (string state, string text) = Screens[name];
            var game = new FixedGame();
            _stage = new UiStage(game);
            var inventories = new JObject { ["vide"] = new JArray() };
            JObject screen = JObject.Parse(state);
            screen["inventaire"] = "vide";
            new UiStates(UiCaptureTests.LoadData(), string.Empty, inventories, _stage, game).Show(screen);
            for (int frame = 0; frame < 4; frame++)
            {
                yield return null;
            }

            Texture2D image = _stage.Photograph();
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../TestResults/textes-longs"));
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, $"{name}.png"), image.EncodeToPNG());
            Object.Destroy(image);

            List<JObject> elements = UiDump.Read(_stage.Screen.Frame)["elements"]!.Children<JObject>().ToList();
            float right = elements
                .Where(element => (string?)element["type"] == "cadre" && element["epaisseur"] != null)
                .Max(element => Right(element) - (float)element["epaisseur"]!);
            List<JObject> lines = elements.Where(element => (string?)element["type"] == "texte").ToList();
            Assert.That(lines.Any(line => ((string)line["texte"]!).StartsWith(text)), Is.True, "texte absent");
            Assert.That(lines.Where(line => Right(line) > right).Select(line => $"{line["texte"]} : {Right(line)}"),
                Is.Empty, $"bord du cadre : {right}");
        }

        private static float Right(JObject element) => (float)element["x"]! + (float)element["largeur"]!;
    }
}
#endif
