using System;
using System.Globalization;

namespace RpgEmpire.Runtime.UI.Dialogue
{
    /// <summary>Révélation progressive d'un texte, sans jamais couper une lettre de son accent.</summary>
    public sealed class TextReveal
    {
        private int[] _starts = Array.Empty<int>();
        private float _shown;

        public string Text { get; private set; } = string.Empty;

        public string Visible => Text.Substring(0, VisibleLength);

        public int HiddenLength => Text.Length - VisibleLength;

        public bool IsComplete => _shown >= _starts.Length;

        private int VisibleLength => IsComplete ? Text.Length : _starts[(int)_shown];

        public void Start(string value)
        {
            Text = value ?? string.Empty;
            _starts = StringInfo.ParseCombiningCharacters(Text);
            _shown = 0f;
        }

        /// <returns>Vrai si au moins une lettre de plus est révélée.</returns>
        public bool Advance(float characters)
        {
            int previous = VisibleLength;
            if (characters > 0f)
            {
                _shown = Math.Min(_shown + characters, _starts.Length);
            }

            return VisibleLength != previous;
        }

        public void Complete() => _shown = _starts.Length;
    }
}
