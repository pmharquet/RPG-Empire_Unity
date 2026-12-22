using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RpgEmpire.Tests.EditMode.Reference
{
    /// <summary>Ce qu'un geste laisse : écrans, quêtes, sac et joueur, écrits comme par rejouer.py.</summary>
    internal sealed class MenuState
    {
        /// <summary>Le Java écrit les positions au centième de pixel.</summary>
        private const float PixelTolerance = 0.05f;

        private static readonly string[] Titles = { "écrans", "quêtes", "sac", "joueur" };

        private readonly string[] _columns;

        public MenuState(params string[] columns)
        {
            if (columns.Length != Titles.Length)
            {
                throw new ArgumentException("Quatre colonnes attendues : " + string.Join(" | ", columns));
            }

            _columns = columns;
        }

        /// <summary>Remplace les colonnes données ; « = » garde celle-ci.</summary>
        public MenuState With(IReadOnlyList<string> columns) =>
            new MenuState(_columns.Select((column, index) => columns[index] == "=" ? column : columns[index]).ToArray());

        /// <returns>Colonnes différentes, ou une chaîne vide.</returns>
        public string Compare(MenuState actual) => string.Join(
            " ; ",
            Titles.Where((_, index) => !Same(index, _columns[index], actual._columns[index]))
                .Select(title => Array.IndexOf(Titles, title))
                .Select(index => $"{Titles[index]} attendu « {_columns[index]} », obtenu « {actual._columns[index]} »"));

        private static bool Same(int column, string expected, string actual)
        {
            if (expected == actual)
            {
                return true;
            }

            string[] left = expected.Split(' ');
            string[] right = actual.Split(' ');
            return column == Titles.Length - 1
                && left.Length == right.Length
                && left.Zip(right, SameNumber).All(same => same);
        }

        private static bool SameNumber(string left, string right) =>
            left == right
            || (float.TryParse(left, NumberStyles.Float, CultureInfo.InvariantCulture, out float a)
                && float.TryParse(right, NumberStyles.Float, CultureInfo.InvariantCulture, out float b)
                && Math.Abs(a - b) <= PixelTolerance);
    }

    /// <summary>Un geste du joueur et l'état du jeu Java après lui.</summary>
    internal sealed class MenuStep
    {
        public MenuStep(string gesture, MenuState java, float x, float y)
        {
            Gesture = gesture;
            Java = java;
            X = x;
            Y = y;
        }

        public string Gesture { get; }

        public MenuState Java { get; }

        /// <summary>Centre du sprite du joueur en Java, en pixels, y vers le haut.</summary>
        public float X { get; }

        public float Y { get; }
    }

    /// <summary>Suite de gestes jouée dans le vrai jeu Java.</summary>
    internal sealed class MenuRecording
    {
        /// <summary>Le Java ne répondrait plus après ce geste (BUG-15).</summary>
        private static readonly MenuState Blocked = new MenuState("BLOQUE", "-", "-", "-");

        private readonly List<MenuStep> _steps = new List<MenuStep>();

        private MenuRecording(string name, string startingItems)
        {
            Name = name;
            StartingItems = startingItems;
        }

        public string Name { get; }

        /// <summary>« objet=quantité » séparés par des espaces, « * » s'il est équipé, « - » pour un sac vide.</summary>
        public string StartingItems { get; }

        public IReadOnlyList<MenuStep> Steps => _steps;

        /// <param name="subject">« quetes », « sac » ou « zones ».</param>
        public static List<MenuRecording> Read(string subject)
        {
            var recordings = new List<MenuRecording>();
            foreach (string line in ReferenceFiles.ReadRecording(subject))
            {
                string[] fields = line.Substring(Math.Min(2, line.Length)).Split(new[] { " | " }, StringSplitOptions.None);
                if (line.StartsWith("S ", StringComparison.Ordinal))
                {
                    recordings.Add(new MenuRecording(fields[0], fields[1]));
                }
                else if (line.StartsWith("G ", StringComparison.Ordinal))
                {
                    recordings[recordings.Count - 1]._steps.Add(ReadStep(fields));
                }
            }

            return recordings;
        }

        /// <returns>Colonnes attendues chez nous, par suite et rang de geste.</returns>
        public static Dictionary<(string Name, int Step), string[]> ReadDifferences(string subject)
        {
            var differences = new Dictionary<(string Name, int Step), string[]>();
            string name = "";
            foreach (string line in ReferenceFiles.ReadDifferences(subject))
            {
                if (line.StartsWith("S ", StringComparison.Ordinal))
                {
                    name = line.Substring(2);
                    continue;
                }

                string[] fields = line.Split(new[] { " | " }, StringSplitOptions.None);
                int step = int.Parse(fields[0].Split(' ')[0], CultureInfo.InvariantCulture);
                differences.Add((name, step), fields.Skip(1).ToArray());
            }

            return differences;
        }

        private static MenuStep ReadStep(string[] fields)
        {
            if (fields.Length < 5)
            {
                return new MenuStep(fields[0], Blocked, 0f, 0f);
            }

            string[] player = fields[4].Split(' ');
            return new MenuStep(
                fields[0],
                new MenuState(RenameSpeaker(fields[1]), fields[2], fields[3], fields[4]),
                float.Parse(player[1], CultureInfo.InvariantCulture),
                float.Parse(player[2], CultureInfo.InvariantCulture));
        }

        /// <summary>« Duc_Michel » en Java ; chez nous le dialogue porte aussi l'état de la quête (CHOIX-27).</summary>
        private static string RenameSpeaker(string screens)
        {
            const string Prefix = "dialogue ";
            if (!screens.StartsWith(Prefix, StringComparison.Ordinal))
            {
                return screens;
            }

            int end = screens.IndexOf(' ', Prefix.Length);
            string speaker = screens.Substring(Prefix.Length, end - Prefix.Length).ToLowerInvariant().Replace('_', '-');
            return Prefix + (speaker == "duc-michel" ? "duc-michel-proposition" : speaker) + screens.Substring(end);
        }
    }
}
