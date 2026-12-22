using System;
using System.Linq;
using System.Text.RegularExpressions;
using RpgEmpire.Runtime.Input;

namespace RpgEmpire.Runtime.UI.Common
{
    /// <summary>
    /// Remplace les actions citées dans un texte par le nom de leur touche : « Passer ({Use}) » donne
    /// « Passer (Espace) », et la parenthèse disparaît sans touche. Hors parenthèse, « SUR {Confirm} » donne
    /// « SUR ENTRÉE ». « {Use|Confirm} » prend la première action qui a une touche.
    /// </summary>
    public static class KeyLabels
    {
        private static readonly Regex Citation = new Regex(@" \(\{([\w|]+)\}\)|\{([\w|]+)\}");

        public static bool HasCitation(string text) => Citation.IsMatch(text);

        /// <param name="getLabel">Nom de la touche, vide si l'action n'en a pas sur le périphérique utilisé.</param>
        public static string Fill(string text, Func<InputButtons, string> getLabel) =>
            Citation.Replace(text, match =>
            {
                Group inParentheses = match.Groups[1];
                Group actions = inParentheses.Success ? inParentheses : match.Groups[2];
                string label = actions.Value.Split('|')
                    .Select(name => getLabel((InputButtons)Enum.Parse(typeof(InputButtons), name)))
                    .FirstOrDefault(found => found.Length > 0) ?? string.Empty;
                if (!inParentheses.Success)
                {
                    return label.ToUpperInvariant();
                }

                return label.Length == 0 ? string.Empty : $" ({label})";
            });
    }
}
