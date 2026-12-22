using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Runtime.Input;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.UI.Common
{
    /// <summary>
    /// Textes affichés qui citent une touche, tenus à jour quand le joueur passe du clavier à la manette.
    /// </summary>
    public sealed class KeyHints
    {
        private readonly Dictionary<TextElement, Hint> _hints = new Dictionary<TextElement, Hint>();
        private Func<InputButtons, string> _getLabel = _ => string.Empty;

        /// <summary>Prend en charge les textes de ce modèle qui citent une touche.</summary>
        public void Attach(VisualElement root) =>
            root.Query<TextElement>().ForEach(element =>
            {
                if (KeyLabels.HasCitation(element.text))
                {
                    SetText(element, element.text);
                }
            });

        /// <summary>Oublie les textes d'un modèle retiré.</summary>
        public void Detach(VisualElement root)
        {
            foreach (TextElement element in _hints.Keys.Where(root.Contains).ToList())
            {
                _hints.Remove(element);
            }
        }

        /// <summary>Affiche un texte composé par une vue, touches comprises.</summary>
        /// <param name="format">Mise en forme qui dépend du nom des touches, comme les retours à la ligne.</param>
        public void SetText(TextElement element, string text, Func<string, string>? format = null)
        {
            var hint = new Hint(text, format);
            _hints[element] = hint;
            element.text = hint.Fill(_getLabel);
        }

        /// <summary>Change de périphérique et récrit tous les textes.</summary>
        public void Use(Func<InputButtons, string> getLabel)
        {
            _getLabel = getLabel ?? throw new ArgumentNullException(nameof(getLabel));
            foreach (KeyValuePair<TextElement, Hint> entry in _hints)
            {
                entry.Key.text = entry.Value.Fill(_getLabel);
            }
        }

        private readonly struct Hint
        {
            private readonly string _text;
            private readonly Func<string, string>? _format;

            public Hint(string text, Func<string, string>? format)
            {
                _text = text;
                _format = format;
            }

            public string Fill(Func<InputButtons, string> getLabel)
            {
                string filled = KeyLabels.Fill(_text, getLabel);
                return _format == null ? filled : _format(filled);
            }
        }
    }
}
