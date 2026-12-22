using System;
using System.Collections.Generic;

namespace RpgEmpire.Runtime.Data
{
    /// <summary>Données invalides. Porte toutes les erreurs trouvées, chacune avec son fichier et son champ.</summary>
    public sealed class GameDataException : Exception
    {
        internal GameDataException(IReadOnlyList<string> errors)
            : base($"Données du jeu invalides ({errors.Count}) :\n- {string.Join("\n- ", errors)}")
        {
            Errors = errors;
        }

        public IReadOnlyList<string> Errors { get; }
    }
}
