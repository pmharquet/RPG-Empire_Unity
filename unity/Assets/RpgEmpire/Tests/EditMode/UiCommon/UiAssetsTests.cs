using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NUnit.Framework;

namespace RpgEmpire.Tests.EditMode.UiCommon
{
    /// <summary>
    /// Compare le code des vues aux UXML, USS et polices, lus comme du texte : une faute de frappe dans un nom
    /// échoue ici plutôt qu'à l'ouverture de l'écran. Tout nouvel écran s'ajoute à <see cref="Screens"/>.
    /// </summary>
    public sealed class UiAssetsTests
    {
        private const string CommonStyle = "Common/Common.uss";
        private const string TitleFont = "var(--rpg-font-title)";

        private static readonly string Root = FindRoot();
        private static readonly string Content = Path.Combine(Root, "Content", "UI");
        private static readonly string Code = Path.Combine(Root, "Runtime", "UI");

        // UXML, puis tous les fichiers qui y cherchent des éléments.
        private static readonly string[][] Screens =
        {
            new[] { "Hud/Hud.uxml", "Hud/HudView.cs" },
            new[] { "Inventory/InventoryScreen.uxml", "Inventory/CatalogScreenView.cs" },
            new[] { "Shop/ShopScreen.uxml", "Shop/ShopScreenView.cs", "Inventory/CatalogScreenView.cs" },
            new[] { "Quests/QuestBoard.uxml", "Quests/QuestBoardView.cs", "Quests/QuestListView.cs" },
            new[] { "Quests/QuestJournal.uxml", "Quests/QuestJournalView.cs", "Quests/QuestListView.cs" },
            new[] { "Dialogue/Dialogue.uxml", "Dialogue/DialogueView.cs" },
            new[]
            {
                "Menus/Menus.uxml", "Menus/MenusRoot.cs", "Menus/MainMenuView.cs", "Menus/PauseView.cs",
                "Menus/LoadFailureView.cs"
            },
            new[] { "Menus/LeaveConfirmation.uxml", "Menus/LeaveConfirmationView.cs" },
            new[] { "Options/Options.uxml", "Options/OptionsView.cs" }
        };

        // Textes affichés en police de titre depuis le code : les menus.
        private static readonly string[] TitleTexts =
        {
            "Menus/MainMenuPresenter.cs", "Menus/PausePresenter.cs", "Menus/LeaveConfirmationPresenter.cs",
            "Menus/LoadFailurePresenter.cs", "Options/OptionsPresenter.cs"
        };

        private static IEnumerable<string> Templates() => Screens.Select(screen => screen[0]);

        [Test]
        public void EveryTemplateAndViewIsChecked()
        {
            IEnumerable<string> templates = Files(Content, "*.uxml");
            IEnumerable<string> views = Files(Code, "*.cs").Where(file => ReadCode(file).Contains(".Require<"));

            Assert.That(templates, Is.EquivalentTo(Templates()));
            Assert.That(views, Is.EquivalentTo(Screens.SelectMany(screen => screen.Skip(1)).Distinct()));
        }

        [Test]
        public void ClassesSearchedByTheCode_Exist()
        {
            var classes = new HashSet<string>(
                Files(Content, "*.uxml").SelectMany(ReadTemplate).SelectMany(ClassesOf));
            IEnumerable<string> searched = Files(Code, "*.cs")
                .SelectMany(file => Matches(ReadCode(file), @"className: ""([^""]+)"""))
                .Select(match => match.Groups[1].Value);

            Assert.That(searched.Where(name => !classes.Contains(name)), Is.Empty);
        }

        [TestCaseSource(nameof(Templates))]
        public void ElementsRequiredByTheCode_Exist(string template)
        {
            var elements = new HashSet<string>();
            var names = new List<string>();
            foreach (XElement element in ReadTemplate(template))
            {
                string? name = element.Attribute("name")?.Value;
                if (name != null)
                {
                    names.Add(name);
                }

                elements.Add($"{element.Name.LocalName} {name}");
                elements.Add($"VisualElement {name}");
            }

            IEnumerable<string> required = ViewsOf(template).SelectMany(view =>
                Matches(ReadCode(view), @"Require<(\w+)>\(""([^""]+)""\)")
                    .Select(match => $"{match.Groups[1].Value} {match.Groups[2].Value}"));

            Assert.That(required.Where(name => !elements.Contains(name)), Is.Empty);
            Assert.That(names, Is.Unique, "Require rendrait le premier sans rien dire");
        }

        /// <summary>
        /// Un écran sans vue reste affiché. Dans UiStage, il cacherait aux captures tous ceux qu'il recouvre, et leur
        /// prendrait les clics.
        /// </summary>
        [Test]
        public void EveryMenuScreen_HasItsViewInTheCaptures()
        {
            string stage = File.ReadAllText(Path.Combine(Root, "Tests", "PlayMode", "UiCaptures", "UiStage.cs"));
            IEnumerable<string?> screens = XDocument.Load(Path.Combine(Content, "Menus", "Menus.uxml")).Root!.Elements()
                .Where(element => element.Name.LocalName != "Style")
                .Select(element => element.Attribute("name")?.Value);
            IEnumerable<string> views = Matches(
                    stage, @"new \w+View\(\s*menus\.Require<VisualElement>\(""([^""]+)""\)")
                .Select(match => match.Groups[1].Value);

            Assert.That(views, Is.EquivalentTo(screens));
        }

        [TestCaseSource(nameof(Templates))]
        public void Classes_AreStyled(string template)
        {
            var styled = new HashSet<string>(StylesOf(template).SelectMany(ClassesIn));
            IEnumerable<string> used = ReadTemplate(template)
                .SelectMany(ClassesOf)
                .Concat(ViewsOf(template).SelectMany(view => ClassLiterals(ReadCode(view))));

            Assert.That(used.Distinct().Where(name => !IsStyled(name, styled)), Is.Empty);
        }

        [Test]
        public void ClassesOfCommonViews_AreInTheCommonStyle()
        {
            var styled = new HashSet<string>(ClassesIn(CommonStyle));
            IEnumerable<string> used = Files(Code, "*.cs")
                .Where(file => file.StartsWith("Common/"))
                .SelectMany(file => ClassLiterals(ReadCode(file)));

            Assert.That(used.Distinct().Where(name => !IsStyled(name, styled)), Is.Empty);
        }

        [Test]
        public void Screens_DoNotRedefineCommonClasses()
        {
            var common = new HashSet<string>(Rules(CommonStyle).SelectMany(rule => rule.Selectors));
            IEnumerable<string> redefined = Files(Content, "*.uss")
                .Where(file => !file.StartsWith("Common/"))
                .SelectMany(file => Rules(file).SelectMany(rule => rule.Selectors).Select(name => $"{file} {name}"))
                .Where(name => common.Contains(name.Substring(name.IndexOf(' ') + 1)));

            Assert.That(redefined, Is.Empty);
        }

        [Test]
        public void Variables_AreDefined()
        {
            var defined = new HashSet<string>(
                Matches(ReadContent("Common/Variables.uss"), @"(--rpg-[\w-]+)\s*:")
                    .Select(match => match.Groups[1].Value));
            IEnumerable<string> used = Files(Content, "*.uss").Concat(Files(Content, "*.uxml")).Select(ReadContent)
                .Concat(Files(Code, "*.cs").Select(ReadCode))
                .SelectMany(text => Matches(text, @"--rpg-[\w-]+(?![\w-]|\s*:)").Select(match => match.Value));

            Assert.That(used.Distinct().Where(name => !defined.Contains(name)), Is.Empty);
        }

        [Test]
        public void ReferencedFiles_Exist()
        {
            // Comparaison à la casse près : Windows l'ignore, pas les autres systèmes.
            var existing = new HashSet<string>(Files(Content, "*"));
            List<string> sources = Files(Content, "*.uss").Concat(Files(Content, "*.uxml"))
                .Concat(Files(Content, "*.tss")).ToList();
            IEnumerable<string> cited = sources
                .SelectMany(file => Matches(ReadContent(file), @"(?:url\(\s*[""']?|src="")([^""'):]+)[""')]")
                    .Select(match => ToContentPath(Path.Combine(Path.GetDirectoryName(file)!, match.Groups[1].Value))));
            IEnumerable<string> citedByCode = Files(Code, "*.cs")
                .SelectMany(file => Matches(ReadCode(file), @"""(?:[^""]*/)?([^""/]+\.(?:uxml|uss|tss))"""))
                .Select(match => match.Groups[1].Value);

            Assert.That(cited.Where(path => !existing.Contains(path)), Is.Empty);
            Assert.That(citedByCode.Except(existing.Select(path => Path.GetFileName(path)!)), Is.Empty);
            Assert.That(sources.Where(file => ReadContent(file).Contains("resource(")), Is.Empty);
        }

        /// <summary>Une touche affichée se cite par son action : son nom dépend du clavier et de la manette.</summary>
        [Test]
        public void KeyNames_AreCitedByAction()
        {
            List<string> texts = Files(Content, "*.uxml").Select(ReadContent)
                .Concat(Files(Code, "*.cs").Select(ReadCode).Select(WithoutInterpolations))
                .ToList();
            string buttons = File.ReadAllText(Path.Combine(Root, "Runtime", "Input", "InputButtons.cs"));
            var actions = new HashSet<string>(
                Matches(buttons, @"(\w+) = 1 << \d+").Select(match => match.Groups[1].Value));
            IEnumerable<string> cited = texts.SelectMany(text => Matches(text, @"\{\{?([A-Z][\w|]*)\}\}?"))
                .SelectMany(match => match.Groups[1].Value.Split('|'));
            IEnumerable<string> written = texts
                .SelectMany(text => Matches(
                    text, @"\((?:[A-Z]|Entrée|Espace|Échap|Alt)\)""|SUR (?:&quot;)?\w+(?:&quot;)? POUR"))
                .Select(match => match.Value);

            Assert.That(cited, Is.Not.Empty);
            Assert.That(cited.Where(name => !actions.Contains(name)), Is.Empty);
            Assert.That(written, Is.Empty);
        }

        /// <summary>Le seul panneau du jeu, réglé dans Settings, utilise directement le thème de l'interface.</summary>
        [Test]
        public void Panel_UsesTheGameTheme()
        {
            string panel = File.ReadAllText(Path.Combine(Root, "..", "Settings", "GamePanel.asset"));
            string theme = File.ReadAllText(Path.Combine(Content, "Common", "RpgEmpire.tss.meta"));

            Assert.That(
                Regex.Match(panel, @"themeUss: \{[^}]*guid: (\w+)").Groups[1].Value,
                Is.Not.Empty.And.EqualTo(Regex.Match(theme, @"guid: (\w+)").Groups[1].Value));
        }

        /// <summary>
        /// Le clavier passe par UiAction. Seul le champ du nom prend le focus ; il écoute les touches pour ignorer Entrée.
        /// </summary>
        [Test]
        public void NothingTakesTheKeyboard()
        {
            IEnumerable<string> focusable = Files(Content, "*.uxml").SelectMany(file => ReadTemplate(file)
                .Where(element => element.Attribute("focusable")?.Value == "true"
                    || (element.Name.LocalName == "Button" && element.Attribute("focusable")?.Value != "false"))
                .Select(element => $"{file} {element.Attribute("name")?.Value}"));
            IEnumerable<string> listeners = Files(Code, "*.cs").SelectMany(file =>
                Matches(ReadCode(file), @"\bKey(Down|Up)Event\b|\bKeyCode\b|\bfocusable = true\b|[\w.]*\bFocus\(\)")
                    .Select(match => $"{file} {match.Value}"));

            Assert.That(focusable, Is.Empty);
            Assert.That(listeners, Is.EqualTo(new[]
            {
                "Menus/MainMenuView.cs KeyDownEvent", // abonnement d'IgnoreEnter
                "Menus/MainMenuView.cs KeyDownEvent", // IgnoreEnter
                "Menus/MainMenuView.cs _name.Focus()"
            }));
        }

        /// <summary>
        /// Les lettres de la police des textes sont huit fois plus petites que leur taille écrite : celle d'une police
        /// ne va jamais avec l'autre.
        /// </summary>
        [Test]
        public void Sizes_GoWithTheirFont()
        {
            var titleSizes = new[] { "font-size: var(--rpg-size-menu);", "font-size: var(--rpg-size-title);" };
            List<(string Name, string Body)> rules = Files(Content, "*.uss")
                .SelectMany(style => Rules(style).Select(rule => (
                    $"{style} {string.Join(", ", rule.Selectors)}", rule.Body)))
                .Where(rule => rule.Body.Contains("font-size:") || rule.Body.Contains(TitleFont))
                .ToList();

            Assert.That(rules.Count(rule => rule.Body.Contains(TitleFont)), Is.GreaterThan(5), "lecture des styles");
            Assert.That(rules.Where(rule =>
                rule.Body.Contains(TitleFont) != titleSizes.Any(rule.Body.Contains)), Is.Empty);
            Assert.That(rules.Where(rule => Regex.IsMatch(rule.Body, @"font-size:\s*\d")), Is.Empty);
        }

        [Test]
        public void Titles_UseOnlySignsOfTheTitleFont()
        {
            HashSet<int> glyphs = FontGlyphs.Read(Path.Combine(Content, "Common", "Fonts", "SinisterRegular.ttf"));
            Assert.That(glyphs, Does.Contain((int)'É').And.Not.Member((int)'«'), "lecture de la police");

            IEnumerable<string> templates = Files(Content, "*.uxml").SelectMany(file =>
            {
                var titles = new HashSet<string>(StylesOf(file).SelectMany(TitleClassesIn));
                return ReadTemplate(file)
                    .Where(element => element.AncestorsAndSelf().Any(parent => ClassesOf(parent).Any(titles.Contains)))
                    .SelectMany(element => new[] { element.Attribute("text"), element.Attribute("placeholder-text") })
                    .Where(text => text != null)
                    .Select(text => text!.Value);
            });
            IEnumerable<string> code = TitleTexts.SelectMany(file =>
                Matches(ReadCode(file), @"""([^""]*)""").Select(match => match.Groups[1].Value));
            List<string> texts = templates.Concat(code).ToList();

            Assert.That(texts, Does.Contain("MENU PRINCIPAL").And.Contain("MENU PAUSE").And.Contain("Reprendre"));
            Assert.That(texts.Where(text => text.Any(sign => !glyphs.Contains(sign))), Is.Empty);
        }

        // $"{Name}" n'est pas une touche citée ; $"{{Use}}" en est une.
        private static string WithoutInterpolations(string code) =>
            Regex.Replace(code, @"\$""(?:[^""\\]|\\.)*""", literal =>
                Regex.Replace(literal.Value, @"(?<!\{)\{[^{}]*\}(?!\})", string.Empty));

        private static string FindRoot([CallerFilePath] string path = "") =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", "..", ".."));

        private static IEnumerable<string> Files(string folder, string pattern) =>
            Directory.GetFiles(folder, pattern, SearchOption.AllDirectories)
                .Select(file => file.Substring(folder.Length + 1).Replace('\\', '/'))
                .OrderBy(file => file, System.StringComparer.Ordinal);

        private static string ToContentPath(string path) =>
            Path.GetFullPath(Path.Combine(Content, path)).Substring(Content.Length + 1).Replace('\\', '/');

        private static string ReadContent(string file) =>
            Regex.Replace(File.ReadAllText(Path.Combine(Content, file)), @"/\*.*?\*/", "", RegexOptions.Singleline);

        private static string ReadCode(string file) =>
            Regex.Replace(File.ReadAllText(Path.Combine(Code, file)), @"^\s*//.*$", "", RegexOptions.Multiline);

        private static List<XElement> ReadTemplate(string file) =>
            XDocument.Load(Path.Combine(Content, file)).Root!.Descendants().ToList();

        private static IEnumerable<Match> Matches(string text, string pattern) =>
            Regex.Matches(text, pattern).Cast<Match>();

        private static IEnumerable<string> ViewsOf(string template) =>
            Screens.Single(screen => screen[0] == template).Skip(1);

        /// <summary>USS chargés avec l'écran, thème commun compris.</summary>
        private static IEnumerable<string> StylesOf(string template) =>
            ReadTemplate(template)
                .Where(element => element.Name.LocalName == "Style")
                .Select(element => ToContentPath(
                    Path.Combine(Path.GetDirectoryName(template)!, element.Attribute("src")!.Value)))
                .Append(CommonStyle);

        private static IEnumerable<string> ClassesOf(XElement element) =>
            (element.Attribute("class")?.Value ?? "").Split(' ').Where(name => name.Length > 0);

        private static IEnumerable<string> ClassLiterals(string code) =>
            Matches(code, @"""(rpg-[\w-]+)").Select(match => match.Groups[1].Value);

        // Un nom terminé par un tiret est un préfixe complété à l'exécution.
        private static bool IsStyled(string name, HashSet<string> styled) =>
            name.EndsWith("-") ? styled.Any(other => other.StartsWith(name)) : styled.Contains(name);

        private static IEnumerable<string> ClassesIn(string style) =>
            Rules(style).SelectMany(rule => rule.Selectors)
                .SelectMany(selector => Matches(selector, @"\.([\w-]+)").Select(match => match.Groups[1].Value));

        private static IEnumerable<string> TitleClassesIn(string style) =>
            Rules(style).Where(rule => rule.Body.Contains(TitleFont))
                .SelectMany(rule => rule.Selectors)
                .Select(selector => selector.Split(' ').Last().TrimStart('.'));

        private static IEnumerable<(string[] Selectors, string Body)> Rules(string style) =>
            Matches(ReadContent(style), @"([^{}]+)\{([^}]*)\}").Select(match => (
                match.Groups[1].Value.Split(',').Select(selector => selector.Trim()).ToArray(),
                match.Groups[2].Value));
    }
}
