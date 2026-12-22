using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace RpgEmpire.Tests.EditMode.Sprites
{
    /// <summary>
    /// JOU-15 et MOB-04 à 06 : planche, lignes, colonnes, durées et boucle de chaque animation du jeu Java,
    /// comparées à Data/animations.json. Lignes dans l'ordre bas, haut, gauche, droite.
    /// </summary>
    public sealed class JavaAnimationsTests
    {
        private static readonly string[] Directions = { "down", "up", "left", "right" };

        private JObject _file = null!;

        [OneTimeSetUp]
        public void Load()
        {
            string path = Path.Combine(SourceFolder(), "../../../Data/animations.json");
            _file = JObject.Parse(File.ReadAllText(path));
        }

        [TestCase("idle", "char_a_p1", "0 1 3 2", "0", "1", true)]
        [TestCase("walk", "char_a_p1", "4 5 7 6", "0 1 2 3 4 5", "0.135 0.135 0.135 0.135 0.135 0.135", true)]
        [TestCase("run", "char_a_p1", "4 5 7 6", "0 1 6 3 4 7", "0.08 0.055 0.115 0.08 0.055 0.115", true)]
        [TestCase("ONE_SLASH1", "char_a_pONE3", "0 1 3 2", "0 1 2 3", "0.075 0.075 0.075 0.075", false)]
        [TestCase("ONE_SLASH2", "char_a_pONE3", "0 1 3 2", "4 5 6 7", "0.075 0.075 0.075 0.075", false)]
        [TestCase("ONE_DODGE", "char_a_pONE1", "0 1 3 2", "4", "1", false)]
        [TestCase("POL_SLASH1", "char_a_pPOL3", "0 1 3 2", "0 1 2 3", "0.075 0.075 0.075 0.075", false)]
        [TestCase("BOW_SHOOT1", "char_a_pBOW3", "4 5 7 6", "0 1 2 3 4 5 6 7", "0.18 0.1 0.1 0.1 0.4 0.05 0.05 0.1", false)]
        public void Joueur(string clip, string sheet, string rows, string columns, string durations, bool loop) =>
            Check("player", clip, sheet + "_0bas_humn_v00.png", 64, rows, columns, durations, loop);

        [Test]
        public void GobelinOgreEtOrc([Values("goblin orc1", "ogre orc2", "orc orc3")] string monster)
        {
            string id = monster.Split(' ')[0];
            string sheet = monster.Split(' ')[1];
            const string rows = "0 1 2 3";
            const string columns = "0 1 2 3 4 5 6 7";
            const string durations = "0.05 0.05 0.05 0.05 0.05 0.05 0.05 0.05";

            Check(id, "idle", sheet + "_idle_full.png", 64, rows, "0 1 2 3", "0.1 0.1 0.1 0.1", true);
            Check(id, "run", sheet + "_run_full.png", 64, rows, columns, durations, true);
            Check(id, "attack", sheet + "_attack_full.png", 64, rows, columns, durations, true);
        }

        // La course du Java montre 0, 1, 3, 3, 4, 5 : la 2 sautée est un défaut corrigé, BUG-34.
        [TestCase("idle", "0 1 3 2", "0 1", "0.5 0.5")]
        [TestCase("run", "4 5 7 6", "0 1 2 3 4 5", "0.083 0.083 0.083 0.083 0.083 0.083")]
        [TestCase("attack", "0 1 3 2", "2 3 4 5 6 7", "0.083 0.083 0.083 0.083 0.083 0.083")]
        public void Lucas(string clip, string rows, string columns, string durations) =>
            Check("lucas", clip, "lucas.png", 64, rows, columns, durations, true);

        [TestCase("rabbit", "Rabbit_Brown")]
        [TestCase("rabbit-horned", "Rabbit_Horned")]
        public void Lapins(string id, string sheet)
        {
            Check(id, "idle", sheet + "_Idle.png", 128, "0 3 1 2", "0 1 2 3", "0.1 0.1 0.1 0.1", true);
            Check(id, "run", sheet + "_Move.png", 128, "0 3 1 2", "0 1 2 3 4 5", "0.05 0.05 0.05 0.05 0.05 0.05", true);
        }

        private void Check(
            string character, string clip, string sheet, int cellSize, string rows, string columns, string durations, bool loop)
        {
            JToken animation = Entry(Entry(_file["characters"]!, character)["clips"]!, clip);
            JToken body = Entry(_file["sheets"]!, (string)animation["sheets"]!["body"]!);
            string label = $"{character}, {clip} : ";

            Assert.That(Path.GetFileName((string)body["source"]!), Is.EqualTo(sheet), label + "planche");
            Assert.That((int)body["cellSize"]!, Is.EqualTo(cellSize), label + "cellule");
            Assert.That((bool)animation["loop"]!, Is.EqualTo(loop), label + "boucle");
            Assert.That(Numbers(animation["durations"]!), Is.EqualTo(Numbers(durations)).Within(1e-6), label + "durées");

            double[] expectedRows = Numbers(rows);
            for (int i = 0; i < Directions.Length; i++)
            {
                JToken cells = animation["cells"]![Directions[i]]!;
                Assert.That(cells.Select(cell => (double)cell[0]!), Is.All.EqualTo(expectedRows[i]), label + "ligne " + Directions[i]);
                Assert.That(cells.Select(cell => (double)cell[1]!), Is.EqualTo(Numbers(columns)), label + "colonnes " + Directions[i]);
            }
        }

        /// <summary>Entrée d'une liste d'objets portant un « id », ou d'un objet dont les clés sont les identifiants.</summary>
        private static JToken Entry(JToken container, string id) => container is JArray list
            ? list.Single(item => (string)item["id"]! == id)
            : container[id]!;

        private static double[] Numbers(JToken list) => list.Select(value => (double)value).ToArray();

        private static double[] Numbers(string list) => Numbers(new JArray(list.Split(' ').Select(JToken.Parse)));

        private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
    }
}
