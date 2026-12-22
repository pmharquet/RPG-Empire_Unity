#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.Data;
using UnityEngine;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.UiCaptures
{
    /// <summary>
    /// Photographie chaque écran dans l'état du même nom que l'image de référence du jeu Java, dans
    /// TestResults/interface : une image et la liste de ses éléments. La comparaison se fait ensuite avec
    /// <c>python unity/tools/reference/preuve_interface.py unity/TestResults/interface</c>, qui n'accepte que les
    /// captures d'un même lancement. Exige un GPU.
    /// </summary>
    [Timeout(60000)]
    public sealed class UiCaptureTests
    {
        private static readonly string Project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        private CaptureRun _run = null!;
        private UiStage? _stage;

        [OneTimeSetUp]
        public void StartRun() => _run = new CaptureRun(Path.Combine(Project, "TestResults", "interface"));

        [TearDown]
        public void TearDown()
        {
            _stage?.Dispose();
            _stage = null;
        }

        [UnityTest]
        public IEnumerator Screen_IsCaptured([ValueSource(nameof(StateNames))] string name)
        {
            _run.Discard(name);
            var game = new FixedGame();
            _stage = new UiStage(game);
            JObject file = ReadFile();
            var states = new UiStates(
                LoadData(), Path.Combine(Project, "..", "assets"), (JObject)file["inventaires"]!, _stage, game);
            states.Show(StatesOf(file).Single(state => (string?)state["nom"] == name));

            // Mise en page, police dynamique, puis dessin : WaitForEndOfFrame n'est jamais appelé en batchmode.
            for (int frame = 0; frame < 4; frame++)
            {
                yield return null;
            }

            JObject elements = UiDump.Read(_stage.Screen.Frame);
            Texture2D image = _stage.Photograph();
            Color32[] pixels = image.GetPixels32();
            _run.Save(name, image.EncodeToPNG(), elements);
            Object.Destroy(image);

            Assert.That(pixels.Any(pixel => !pixel.Equals(pixels[0])), Is.True, "image uniforme : rien n'est dessiné");
            Assert.That(elements["elements"], Is.Not.Empty);
        }

        private static IEnumerable<string> StateNames() =>
            StatesOf(ReadFile()).Select(state => (string)state["nom"]!);

        // L'invite F et l'exclamation du tableau, « monde », sont des sprites hors de l'interface.
        private static IEnumerable<JObject> StatesOf(JObject file) =>
            file["etats"]!.Children<JObject>().Where(state => !((bool?)state["monde"] ?? false));

        internal static GameDatabase LoadData() => GameDatabase.Load(new GameDataSources
        {
            Items = ReadData("items.json"),
            Shop = ReadData("shop.json"),
            Quests = ReadData("quests.json"),
            NewGame = ReadData("new-game.json"),
            Npcs = ReadData("npcs.json"),
            Monsters = ReadData("monsters.json"),
            Herbs = ReadData("herbs.json"),
            Dialogues = ReadData("dialogues.json"),
            Weapons = ReadData("weapons.json")
        });

        private static string ReadData(string name) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "RpgEmpire", "Data", name));

        private static JObject ReadFile() =>
            JObject.Parse(File.ReadAllText(Path.Combine(Project, "tools", "reference", "interface", "etats.json")));
    }
}
#endif
