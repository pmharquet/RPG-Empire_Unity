using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using RpgEmpire.Domain.Save;

namespace RpgEmpire.Runtime.Save
{
    /// <summary>
    /// Emplacement de sauvegarde unique. Aucune méthode ne lève d'exception : les échecs sont décrits dans le résultat.
    /// </summary>
    public sealed class SaveRepository
    {
        public const string FileName = "savegame.json";
        public const string BackupFileName = "savegame.bak.json";
        public const string TemporaryFileName = "savegame.tmp.json";

        private const int SharingViolation = unchecked((int)0x80070020);
        private const int LockViolation = unchecked((int)0x80070021);

        private readonly string directory;
        private readonly string mainPath;
        private readonly string backupPath;
        private readonly string temporaryPath;
        private readonly ISaveFileSystem files;
        private readonly SaveValidator validator;
        private readonly SaveSerializer serializer;

        /// <param name="directory">Dossier de sauvegarde, donné en jeu par <see cref="SaveDirectory"/>.</param>
        /// <param name="validator">Répare ce qui est lu et ce qui est écrit.</param>
        public SaveRepository(
            string directory,
            SaveValidator validator,
            ISaveFileSystem? files = null,
            SaveMigrationChain? migrations = null)
        {
            if (string.IsNullOrWhiteSpace(directory)) throw new ArgumentException("Dossier requis.", nameof(directory));

            this.directory = directory;
            mainPath = Path.Combine(directory, FileName);
            backupPath = Path.Combine(directory, BackupFileName);
            temporaryPath = Path.Combine(directory, TemporaryFileName);
            this.files = files ?? new DiskSaveFileSystem();
            this.validator = validator ?? throw new ArgumentNullException(nameof(validator));
            serializer = new SaveSerializer(migrations ?? SaveMigrationChain.Default);
        }

        /// <summary>Vrai si un fichier existe, même illisible : seul <see cref="Load"/> dit s'il est utilisable.</summary>
        public bool HasSave() => Exists(mainPath) || Exists(backupPath);

        /// <summary>Vrai si la copie de secours existe, même illisible.</summary>
        public bool HasBackup() => Exists(backupPath);

        /// <summary>Valide puis écrit l'état. En cas d'échec, la sauvegarde précédente reste en place.</summary>
        public SaveWriteResult Save(SaveData data)
        {
            if (data == null)
            {
                return new SaveWriteResult(new SaveError(SaveErrorCode.InvalidState, "Aucun état à sauvegarder."), null);
            }

            SaveValidationResult validated;
            byte[] content;
            try
            {
                validated = validator.Repair(data);
                content = serializer.Serialize(validated.Data);
            }
            catch (Exception exception)
            {
                return new SaveWriteResult(
                    new SaveError(SaveErrorCode.InvalidState, "L'état du jeu ne peut pas être écrit.", exception), null);
            }

            try
            {
                files.CreateDirectory(directory);
                files.Write(temporaryPath, content);
                if (files.Exists(mainPath))
                {
                    files.Replace(temporaryPath, mainPath, ChooseBackupPath());
                }
                else
                {
                    files.Move(temporaryPath, mainPath);
                }

                return new SaveWriteResult(null, validated.Warnings);
            }
            catch (Exception exception)
            {
                DeleteTemporaryFile();
                return new SaveWriteResult(DiskError(exception, "L'écriture de la sauvegarde a échoué."), validated.Warnings);
            }
        }

        /// <summary>
        /// Lit la sauvegarde, ou la copie de secours si le fichier principal est absent ou abîmé. Une version future
        /// ou un fichier tenu par un autre programme ne sont jamais remplacés par la copie : les enregistrements
        /// suivants effaceraient la progression la plus récente. Un fichier sans inventaire ou sans quêtes laisse sa
        /// place à une copie complète ; sans elle, il est réparé.
        /// </summary>
        public SaveLoadResult Load()
        {
            if (TryRead(mainPath, out var data, out _, out var error))
            {
                if (IsComplete(data)) return Validated(data, null, false);
                error = new SaveError(SaveErrorCode.Corrupted, "Il manque l'inventaire ou les quêtes.");
            }
            else if (error.Code == SaveErrorCode.FutureVersion || IsUnavailable(error))
            {
                return new SaveLoadResult(null, error, false, null);
            }

            if (TryRead(backupPath, out var backup, out _, out var backupError))
            {
                return data == null || IsComplete(backup) ? Validated(backup, error, true) : Validated(data, null, false);
            }

            // Une copie tenue par un autre programme est peut-être complète : le joueur peut réessayer.
            if (data != null && !IsUnavailable(backupError)) return Validated(data, null, false);

            var reported = error.Code == SaveErrorCode.NotFound || IsUnavailable(backupError) ? backupError : error;
            return new SaveLoadResult(null, reported, false, null);
        }

        /// <summary>
        /// Lit la copie de secours sans regarder le fichier principal. Elle est plus ancienne : à n'appeler qu'à la
        /// demande du joueur, quand <see cref="Load"/> a refusé de la prendre d'office.
        /// </summary>
        public SaveLoadResult LoadBackup() =>
            TryRead(backupPath, out var backup, out _, out var error)
                ? Validated(backup, null, true)
                : new SaveLoadResult(null, error, false, null);

        private bool Exists(string path)
        {
            try
            {
                return files.Exists(path);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private SaveLoadResult Validated(SaveData data, SaveError? error, bool fromBackup)
        {
            try
            {
                var result = validator.Repair(data);
                return new SaveLoadResult(result.Data, error, fromBackup, result.Warnings);
            }
            catch (Exception exception)
            {
                return new SaveLoadResult(
                    null, new SaveError(SaveErrorCode.Corrupted, "Le contenu de la sauvegarde est invalide.", exception), false, null);
            }
        }

        private bool TryRead(
            string path,
            [NotNullWhen(true)] out SaveData? data,
            out int version,
            [NotNullWhen(false)] out SaveError? error)
        {
            data = null;
            version = 0;
            byte[] content;
            try
            {
                if (!files.Exists(path))
                {
                    error = new SaveError(SaveErrorCode.NotFound, "Aucune sauvegarde trouvée.");
                    return false;
                }

                content = files.Read(path);
            }
            catch (Exception exception)
            {
                error = DiskError(exception, "La lecture de la sauvegarde a échoué.");
                return false;
            }

            return serializer.TryDeserialize(content, out data, out version, out error);
        }

        /// <summary>
        /// Un fichier principal abîmé ou incomplet n'écrase pas une bonne copie de secours ; un format que cette
        /// version du jeu ne sait pas lire est mis de côté sous son numéro. Un fichier tenu par un autre programme,
        /// donc impossible à vérifier, fait échouer l'enregistrement plutôt que d'être remplacé.
        /// </summary>
        private string? ChooseBackupPath()
        {
            if (TryRead(mainPath, out var data, out var version, out var error))
            {
                return IsComplete(data) || !MayBackupBeComplete() ? backupPath : null;
            }

            if (IsUnavailable(error)) throw error.Cause!;

            switch (error.Code)
            {
                case SaveErrorCode.FutureVersion:
                case SaveErrorCode.UnsupportedVersion:
                case SaveErrorCode.MigrationFailed:
                    return Path.Combine(directory, "savegame.v" + version + ".json");
                default:
                    return null;
            }
        }

        /// <summary>Vrai aussi pour une copie impossible à vérifier : tenue par un autre programme, ou d'un autre format.</summary>
        private bool MayBackupBeComplete() =>
            TryRead(backupPath, out var backup, out _, out var error)
                ? IsComplete(backup)
                : error.Code != SaveErrorCode.NotFound && error.Code != SaveErrorCode.Corrupted;

        /// <summary>Le jeu écrit toujours ces deux sections, même vides : sans elles, le fichier a été abîmé.</summary>
        private static bool IsComplete(SaveData data) => data.Inventory != null && data.Quests != null;

        private void DeleteTemporaryFile()
        {
            try
            {
                files.Delete(temporaryPath);
            }
            catch (Exception)
            {
                // Sans conséquence : le prochain enregistrement réécrit ce fichier.
            }
        }

        /// <summary>Le contenu est peut-être intact : un nouvel essai peut suffire.</summary>
        private static bool IsUnavailable(SaveError error) =>
            error.Code == SaveErrorCode.AccessDenied
            || error.Cause is IOException { HResult: SharingViolation or LockViolation };

        private static SaveError DiskError(Exception exception, string message)
        {
            var denied = exception is UnauthorizedAccessException || exception is System.Security.SecurityException;
            return new SaveError(denied ? SaveErrorCode.AccessDenied : SaveErrorCode.DiskFailure, message, exception);
        }
    }
}
