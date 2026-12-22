using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Save;

namespace RpgEmpire.Runtime.Save
{
    public enum SaveErrorCode
    {
        /// <summary>Aucune sauvegarde sur le disque.</summary>
        NotFound,

        /// <summary>Fichier vide, tronqué ou illisible.</summary>
        Corrupted,

        /// <summary>Sauvegarde écrite par une version plus récente du jeu.</summary>
        FutureVersion,

        /// <summary>Sauvegarde trop ancienne, sans migration.</summary>
        UnsupportedVersion,

        /// <summary>Une migration a échoué.</summary>
        MigrationFailed,

        /// <summary>Accès refusé par le système. Un nouvel essai peut suffire.</summary>
        AccessDenied,

        /// <summary>Disque plein, absent ou en erreur, ou fichier tenu par un autre programme.</summary>
        DiskFailure,

        /// <summary>État à sauvegarder absent ou impossible à écrire.</summary>
        InvalidState,
    }

    public sealed class SaveError
    {
        public SaveError(SaveErrorCode code, string message, Exception? cause = null)
        {
            Code = code;
            Message = message;
            Cause = cause;
        }

        public SaveErrorCode Code { get; }
        public string Message { get; }

        /// <summary>Exception d'origine, pour le journal seulement.</summary>
        public Exception? Cause { get; }

        public override string ToString() => Code + " : " + Message;
    }

    public sealed class SaveWriteResult
    {
        internal SaveWriteResult(SaveError? error, IReadOnlyList<SaveWarning>? warnings)
        {
            Error = error;
            Warnings = warnings ?? Array.Empty<SaveWarning>();
        }

        public bool Success => Error == null;

        /// <summary>Null en cas de succès.</summary>
        public SaveError? Error { get; }

        public IReadOnlyList<SaveWarning> Warnings { get; }
    }

    public sealed class SaveLoadResult
    {
        internal SaveLoadResult(SaveData? data, SaveError? error, bool fromBackup, IReadOnlyList<SaveWarning>? warnings)
        {
            Data = data;
            Error = error;
            FromBackup = fromBackup;
            Warnings = warnings ?? Array.Empty<SaveWarning>();
        }

        public bool Success => Data != null;

        /// <summary>Null en cas d'échec.</summary>
        public SaveData? Data { get; }

        /// <summary>Cause de l'échec ou, si <see cref="FromBackup"/> est vrai, défaut du fichier principal.</summary>
        public SaveError? Error { get; }

        /// <summary>Vrai si la copie de secours a été utilisée : la partie peut être un peu plus ancienne.</summary>
        public bool FromBackup { get; }

        public IReadOnlyList<SaveWarning> Warnings { get; }
    }
}
