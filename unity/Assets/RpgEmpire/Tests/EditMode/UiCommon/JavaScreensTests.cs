using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NUnit.Framework;
using RpgEmpire.Tests.EditMode.World;

namespace RpgEmpire.Tests.EditMode.UiCommon
{
    /// <summary>
    /// Places, sizes and backgrounds of the original screens, compared with the styles read as text: HUD-01, DIA-02,
    /// DIA-03, MEN-01, UI-02, PPT-01 and BUG-23. Numbers are the pixels of the original in a 1280×720 image, from the
    /// top left.
    /// The rendered screens are compared by unity/tools/reference/comparer_interface.py, which needs Unity.
    /// </summary>
    public sealed class JavaScreensTests
    {
        private const float ScreenWidth = 1280f;
        private const float Tolerance = 0.05f;
        private const string OpaqueBlack = "rgb(0, 0, 0)";

        private static readonly string Content = Path.GetFullPath(Path.Combine(SourceFolder(), "../../../Content/UI"));

        private static readonly string Styles = Regex.Replace(
            string.Concat(Directory.GetFiles(Content, "*.uss", SearchOption.AllDirectories).OrderBy(file => file).Select(File.ReadAllText)),
            @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);

        // HUD-01
        [TestCase("rpg-hud__status-frame", 0f, 0f, 332f, 140f)]
        [TestCase("rpg-hud__health-track", 132f, 48f, 180f, 20f)]
        [TestCase("rpg-hud__weapon", 46f, 36f, 48f, 48f)]
        [TestCase("rpg-zone-banner", 528f, 0f, 672f, 112f)]

        // DIA-02
        [TestCase("rpg-window rpg-dialogue", 302.76f, 472.5f, 674.47f, 187.5f)]

        // UI-02
        [TestCase("rpg-window", 115.41f, 60f, 1049.18f, 600f)]

        // MEN-01
        [TestCase("rpg-main-menu__logo", 700f, 220f, 366.67f, 333.33f)]
        public void Box_IsWhereTheOriginalDrawsIt(string classes, float left, float top, float width, float height)
        {
            string rule = string.Concat(classes.Split(' ').Select(name => Rule("." + name)));
            float x = Has(rule, "left") ? Pixels(rule, "left") : ScreenWidth - Pixels(rule, "right") - Pixels(rule, "width");

            Assert.That(Value(rule, "position"), Is.EqualTo("absolute"));
            Assert.That(new[] { x, Pixels(rule, "top"), Pixels(rule, "width"), Pixels(rule, "height") },
                Is.EqualTo(new[] { left, top, width, height }).Within(Tolerance));
        }

        /// <summary>UI-02: the four 700×400 frames share one size.</summary>
        [TestCase("Inventory/InventoryScreen.uxml")]
        [TestCase("Shop/ShopScreen.uxml")]
        [TestCase("Quests/QuestBoard.uxml")]
        [TestCase("Quests/QuestJournal.uxml")]
        public void LargeFrame_KeepsTheCommonSize(string template)
        {
            foreach (string name in Classes(Frame(template)).Where(name => name != "rpg-window"))
            {
                string rule = Rule("." + name);
                Assert.That(new[] { "left", "top", "width", "height", "right", "bottom" }.Where(side => Has(rule, side)), Is.Empty, name);
            }
        }

        /// <summary>TAB-03, JRN-01, INV-04 and SHP-03.</summary>
        [TestCase("Quests/QuestBoard.uxml", "TABLEAU DE QUÊTES")]
        [TestCase("Quests/QuestJournal.uxml", "QUÊTES EN COURS")]
        [TestCase("Inventory/InventoryScreen.uxml", "Inventaire")]
        [TestCase("Shop/ShopScreen.uxml", "Magasin")]
        public void Title_IsTheOriginalText(string template, string text)
        {
            XElement title = Load(template).Descendants().Single(child => Classes(child).Contains("rpg-window__title"));
            Assert.That((string?)title.Attribute("text"), Is.EqualTo(text));
        }

        /// <summary>
        /// DIA-03, before the 1.5 enlargement: the capitals, 11 px high, start 10 px under the top of the frame for the
        /// name and 40 px under it for the text, with one line every 20 px. The new font has the same baselines.
        /// </summary>
        [Test]
        public void DialogueText_IsWhereTheOriginalDrawsIt()
        {
            const float enlargement = 1.5f;
            const float left = 316.25f - 302.76f;
            float border = Pixels(Rule(".rpg-window"), "border-width");
            float size = Pixels(Resolve(Value(Rule(".rpg-window .unity-label"), "font-size")));
            TextFont font = TextFont.Read(Path.Combine(Content, "Common", Resolve("var(--rpg-font-text)").Split('"')[1]));
            float baseline = border + (font.Ascender * size);

            Assert.That(baseline + Pixels(Rule(".rpg-dialogue__speaker"), "top"), Is.EqualTo((10f + 11f) * enlargement).Within(Tolerance));
            Assert.That(baseline + Pixels(Rule(".rpg-dialogue__text"), "top"), Is.EqualTo((40f + 11f) * enlargement).Within(Tolerance));
            Assert.That(border + Pixels(Rule(".rpg-dialogue__speaker"), "left"), Is.EqualTo(left).Within(Tolerance));
            Assert.That(border + Pixels(Rule(".rpg-dialogue__text"), "left"), Is.EqualTo(left).Within(Tolerance));
            Assert.That(font.LineHeight * size, Is.EqualTo(20f * enlargement).Within(Tolerance));
        }

        /// <summary>MEN-01: red title, yellow choice, white lines, every 40 px. Baselines are at the bottom of the capitals.</summary>
        [Test]
        public void MainMenuText_IsWhereTheOriginalDrawsIt()
        {
            string title = Rule(".rpg-menu__title");
            string rows = Rule(".rpg-menu__rows");
            float rowHeight = Pixels(Rule(".rpg-menu .rpg-menu__rows .rpg-list__row"), "height");

            Assert.That(Pixels(title, "left"), Is.EqualTo(384.67f).Within(Tolerance));
            Assert.That(Baseline(Pixels(title, "top"), Pixels(title, "height"), "--rpg-size-title"), Is.EqualTo(302f).Within(Tolerance));
            Assert.That(Pixels(rows, "left"), Is.EqualTo(351.33f).Within(Tolerance));
            Assert.That(Baseline(Pixels(rows, "top"), rowHeight, "--rpg-size-menu"), Is.EqualTo(390.67f).Within(Tolerance));
            Assert.That(rowHeight, Is.EqualTo(40f).Within(Tolerance));
            Assert.That(Value(Rule(".rpg-menu"), "--rpg-color-title"), Is.EqualTo("rgb(255, 0, 0)"));
            Assert.That(Value(Rule(".rpg-menu"), "--rpg-color-selection"), Is.EqualTo("rgb(255, 255, 0)"));
            Assert.That(Resolve("var(--rpg-size-title)"), Is.EqualTo("48px"));
            Assert.That(Resolve("var(--rpg-size-menu)"), Is.EqualTo("32px"));
        }

        /// <summary>BUG-23: the original paints every frame and the pause menu opaque black, and the port keeps that look.</summary>
        [TestCase("Dialogue/Dialogue.uxml", "")]
        [TestCase("Inventory/InventoryScreen.uxml", "")]
        [TestCase("Shop/ShopScreen.uxml", "")]
        [TestCase("Quests/QuestBoard.uxml", "")]
        [TestCase("Quests/QuestJournal.uxml", "")]
        [TestCase("Menus/Menus.uxml", "main-menu")]
        [TestCase("Menus/Menus.uxml", "pause")]
        public void Background_IsOpaqueBlack(string template, string name)
        {
            XElement element = name.Length == 0
                ? Frame(template)
                : Load(template).Descendants().Single(child => (string?)child.Attribute("name") == name);

            string[] colors = Classes(element)
                .Select(value => Rule("." + value))
                .Where(rule => Has(rule, "background-color"))
                .Select(rule => Resolve(Value(rule, "background-color")))
                .ToArray();

            Assert.That(colors, Is.EqualTo(new[] { OpaqueBlack }));
            Assert.That(element.Attribute("style"), Is.Null);
        }

        /// <summary>
        /// PPT-01: slide n is the file n of the original, stretched over the whole screen. UiImportTests checks that the
        /// import keeps its pixels.
        /// </summary>
        [Test]
        public void Slide_IsTheOriginalImage([Range(1, 6)] int number)
        {
            XElement slide = Load("Menus/Menus.uxml").Descendants()
                .Where(element => Classes(element).Contains("rpg-slideshow__slide"))
                .ElementAt(number - 1);
            string rule = string.Concat(Classes(slide).Select(name => Rule("." + name)));
            string image = Value(rule, "background-image");
            string file = Regex.Match(image, @"^url\(""([^""]+)""\)$").Groups[1].Value;

            Assert.That(
                Hash(Path.Combine(Content, "Menus", file)),
                Is.EqualTo(Hash(TmxTestMap.FindInRepository($"assets/PPT/{number}.png"))));
            Assert.That(
                new[] { "left", "top", "right", "bottom" }.Select(side => Pixels(rule, side)),
                Is.EqualTo(new[] { 0f, 0f, 0f, 0f }));
            Assert.That(Regex.IsMatch(rule, "opacity|tint|background-(size|position|repeat)"), Is.False);
        }

        private static string Hash(string file)
        {
            using SHA256 algorithm = SHA256.Create();
            return BitConverter.ToString(algorithm.ComputeHash(File.ReadAllBytes(file)));
        }

        /// <summary>The title font puts its baseline 0.3 em under the middle of the line.</summary>
        private static float Baseline(float top, float height, string sizeVariable) =>
            top + (height / 2f) + (0.3f * Pixels(Resolve($"var({sizeVariable})")));

        private static XElement Frame(string template) =>
            Load(template).Descendants().Single(element => Classes(element).Contains("rpg-window"));

        private static XDocument Load(string template) => XDocument.Load(Path.Combine(Content, template));

        private static string[] Classes(XElement element) =>
            ((string?)element.Attribute("class") ?? string.Empty).Split(' ');

        /// <summary>Bodies of the rules that list exactly this selector, in the order of the files.</summary>
        private static string Rule(string selector) => string.Concat(
            Regex.Matches(Styles, @"(?<selectors>[^{}]*)\{(?<body>[^}]*)\}")
                .Cast<Match>()
                .Where(rule => rule.Groups["selectors"].Value.Split(',').Any(entry => entry.Trim() == selector))
                .Select(rule => rule.Groups["body"].Value));

        private static bool Has(string rule, string property) => Find(rule, property).Success;

        private static string Value(string rule, string property)
        {
            Match match = Find(rule, property);
            Assert.That(match.Success, Is.True, property);
            return match.Groups["value"].Value;
        }

        /// <summary>The last declaration wins.</summary>
        private static Match Find(string rule, string property) =>
            Regex.Match(rule, $@"(?<![\w-]){Regex.Escape(property)}:\s*(?<value>[^\s;][^;]*);", RegexOptions.RightToLeft);

        /// <summary>Replaces a variable by its value in :root.</summary>
        private static string Resolve(string value)
        {
            Match variable = Regex.Match(value, @"^var\((?<name>[\w-]+)\)$");
            return variable.Success ? Resolve(Value(Rule(":root"), variable.Groups["name"].Value)) : value;
        }

        private static float Pixels(string rule, string property) => Pixels(Value(rule, property));

        private static float Pixels(string value) => value == "0"
            ? 0f
            : float.Parse(Regex.Match(value, @"^(-?[\d.]+)px$").Groups[1].Value, CultureInfo.InvariantCulture);

        private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

        /// <summary>Vertical metrics of a prepared font (TextFont in the editor), in fractions of its size.</summary>
        private sealed class TextFont
        {
            private TextFont(float ascender, float lineHeight)
            {
                Ascender = ascender;
                LineHeight = lineHeight;
            }

            public float Ascender { get; }

            public float LineHeight { get; }

            public static TextFont Read(string path)
            {
                string file = File.ReadAllText(path);
                float unit = Number(file, "m_PointSize") / Number(file, "m_Scale");
                return new TextFont(Number(file, "m_AscentLine") / unit, Number(file, "m_LineHeight") / unit);
            }

            private static float Number(string file, string field) => float.Parse(
                Regex.Match(file, $@"(?m)^ *{field}: (?<value>-?[\d.]+)\r?$").Groups["value"].Value,
                CultureInfo.InvariantCulture);
        }
    }
}
