using System;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Runtime.UI.Common
{
    /// <summary>Ligne choisie d'une liste ou d'un menu ; les lignes désactivées sont sautées.</summary>
    public sealed class ListSelection
    {
        public const int None = -1;

        private readonly bool _wraps;
        private bool[] _enabled = Array.Empty<bool>();

        /// <param name="wraps">Vrai si la sélection passe de la dernière ligne à la première.</param>
        public ListSelection(bool wraps = true)
        {
            _wraps = wraps;
        }

        /// <summary><see cref="None"/> tant que rien n'est choisi.</summary>
        public int Index { get; private set; } = None;

        public bool HasSelection => Index != None;

        public bool IsEnabled(int index) => index >= 0 && index < _enabled.Length && _enabled[index];

        /// <summary>Remplace les lignes, décrites par leur état actif ou non. Retire la sélection.</summary>
        public void SetRows(IEnumerable<bool> enabled)
        {
            _enabled = enabled.ToArray();
            Clear();
        }

        public void Clear() => Index = None;

        /// <summary>Choisit la ligne active la plus proche, ou aucune s'il n'y en a pas.</summary>
        public void SelectNearest(int index)
        {
            int start = Math.Max(0, Math.Min(index, _enabled.Length - 1));
            for (int distance = 0; distance < _enabled.Length; distance++)
            {
                if (TrySelect(start + distance) || TrySelect(start - distance))
                {
                    return;
                }
            }

            Clear();
        }

        /// <returns>Faux si la ligne est désactivée ou n'existe pas ; la sélection ne change pas.</returns>
        public bool TrySelect(int index)
        {
            if (!IsEnabled(index))
            {
                return false;
            }

            Index = index;
            return true;
        }

        /// <summary>Sans sélection, descendre choisit la première ligne et monter la dernière.</summary>
        /// <param name="step">+1 pour la ligne suivante, -1 pour la précédente.</param>
        /// <returns>Vrai si la sélection a changé.</returns>
        public bool Move(int step)
        {
            int direction = Math.Sign(step);
            int previous = Index;
            int index = HasSelection || direction > 0 ? Index : _enabled.Length;
            for (int i = 0; i < _enabled.Length && direction != 0; i++)
            {
                index += direction;
                if (_wraps)
                {
                    index = (index + _enabled.Length) % _enabled.Length;
                }

                if (TrySelect(index))
                {
                    break;
                }
            }

            return Index != previous;
        }
    }
}
