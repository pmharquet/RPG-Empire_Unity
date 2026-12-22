using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RpgEmpire.Smoke
{
    /// <summary>Trouve un texte affiché par l'interface, pour cliquer dessus comme le ferait un joueur.</summary>
    internal static class ScreenText
    {
        /// <summary>Centre de ces mots à l'écran, en pixels depuis le coin haut gauche de la fenêtre.</summary>
        public static Vector2? Locate(string words)
        {
            List<Label> labels = Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None)
                .SelectMany(document => document.rootVisualElement.Query<Label>().ToList())
                .Where(IsShown)
                .ToList();
            Label? label = labels.FirstOrDefault(shown => Plain(shown) == words)
                ?? labels.FirstOrDefault(shown => Plain(shown).Contains(words));
            if (label == null)
            {
                return null;
            }

            string[] lines = Plain(label).Split('\n');
            int line = Array.FindIndex(lines, text => text.Contains(words));
            int start = lines[line].IndexOf(words, StringComparison.Ordinal);
            float from = WidthOf(label, lines[line].Substring(0, start));
            float to = WidthOf(label, lines[line].Substring(0, start + words.Length));
            Rect content = label.contentRect;

            // Un texte centré n'occupe pas toute la largeur de son étiquette.
            Vector2 center = lines.Length == 1 && start == 0 && words.Length == lines[0].Length
                ? content.center
                : new Vector2(content.x + ((from + to) / 2f), content.y + (content.height * (line + 0.5f) / lines.Length));
            Rect panel = label.panel.visualTree.worldBound;
            Vector2 place = label.LocalToWorld(center);
            return new Vector2(place.x / panel.width * Screen.width, place.y / panel.height * Screen.height);
        }

        private static string Plain(TextElement label) =>
            Regex.Replace(label.text ?? string.Empty, "<[^>]*>", string.Empty);

        private static float WidthOf(TextElement label, string text) =>
            label.MeasureTextSize(
                text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x;

        private static bool IsShown(VisualElement element)
        {
            for (VisualElement? parent = element; parent != null; parent = parent.parent)
            {
                if (parent.resolvedStyle.display == DisplayStyle.None)
                {
                    return false;
                }
            }

            return element.resolvedStyle.visibility == Visibility.Visible;
        }
    }
}
