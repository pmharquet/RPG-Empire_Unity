using System;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using RpgEmpire.Runtime.Save;

namespace RpgEmpire.Runtime.Settings
{
    /// <summary>
    /// Réglages en JSON, à côté de la sauvegarde mais dans leur propre fichier. Mêmes garanties d'écriture que
    /// <see cref="SaveRepository"/> : fichier temporaire, remplacement d'un seul geste, copie de secours, aucune
    /// exception. À la lecture, une valeur absente ou fausse reprend sa valeur par défaut sans toucher aux autres.
    /// </summary>
    public sealed class SettingsRepository : ISettingsStore
    {
        public const string FileName = "settings.json";
        public const string BackupFileName = "settings.bak.json";
        public const string TemporaryFileName = "settings.tmp.json";

        private const string MasterVolumeKey = "masterVolume";
        private const string EffectsVolumeKey = "effectsVolume";
        private const string AmbienceVolumeKey = "ambienceVolume";
        private const string PermanentDayKey = "permanentDay";
        private const string ProgressiveTextKey = "progressiveText";
        private const string FullscreenKey = "fullscreen";

        private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, true);

        private readonly string _directory;
        private readonly string _mainPath;
        private readonly string _backupPath;
        private readonly string _temporaryPath;
        private readonly ISaveFileSystem _files;

        /// <param name="directory">Le même dossier que <see cref="SaveRepository"/>.</param>
        public SettingsRepository(string directory, ISaveFileSystem files = null)
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                throw new ArgumentException("Dossier requis.", nameof(directory));
            }

            _directory = directory;
            _mainPath = Path.Combine(directory, FileName);
            _backupPath = Path.Combine(directory, BackupFileName);
            _temporaryPath = Path.Combine(directory, TemporaryFileName);
            _files = files ?? new DiskSaveFileSystem();
        }

        public GameSettings Load()
        {
            var json = Read(_mainPath) ?? Read(_backupPath);
            return json == null ? GameSettings.Default : FromJson(json);
        }

        public bool TrySave(GameSettings settings)
        {
            try
            {
                _files.CreateDirectory(_directory);
                _files.Write(_temporaryPath, StrictUtf8.GetBytes(ToJson(settings).ToString(Formatting.Indented)));
                if (_files.Exists(_mainPath))
                {
                    // Un fichier principal abîmé n'écrase pas une bonne copie de secours.
                    _files.Replace(_temporaryPath, _mainPath, Read(_mainPath) != null ? _backupPath : null);
                }
                else
                {
                    _files.Move(_temporaryPath, _mainPath);
                }

                return true;
            }
            catch (Exception)
            {
                DeleteTemporaryFile();
                return false;
            }
        }

        private static JObject ToJson(GameSettings settings) => new JObject
        {
            [MasterVolumeKey] = settings.MasterVolume,
            [EffectsVolumeKey] = settings.EffectsVolume,
            [AmbienceVolumeKey] = settings.AmbienceVolume,
            [PermanentDayKey] = settings.PermanentDay,
            [ProgressiveTextKey] = settings.ProgressiveText,
            [FullscreenKey] = settings.Fullscreen
        };

        private static GameSettings FromJson(JObject json)
        {
            var defaults = GameSettings.Default;
            return new GameSettings
            {
                MasterVolume = ReadVolume(json, MasterVolumeKey, defaults.MasterVolume),
                EffectsVolume = ReadVolume(json, EffectsVolumeKey, defaults.EffectsVolume),
                AmbienceVolume = ReadVolume(json, AmbienceVolumeKey, defaults.AmbienceVolume),
                PermanentDay = ReadFlag(json, PermanentDayKey, defaults.PermanentDay),
                ProgressiveText = ReadFlag(json, ProgressiveTextKey, defaults.ProgressiveText),
                Fullscreen = ReadFlag(json, FullscreenKey, defaults.Fullscreen)
            };
        }

        private static int ReadVolume(JObject json, string key, int fallback) =>
            json[key] is JValue { Value: long value } && value >= 0 && value <= GameSettings.MaxVolume
                ? (int)value
                : fallback;

        private static bool ReadFlag(JObject json, string key, bool fallback) =>
            json[key] is JValue { Value: bool value } ? value : fallback;

        /// <summary>Nul si le fichier est absent, illisible ou n'est pas un objet JSON complet.</summary>
        private JObject Read(string path)
        {
            try
            {
                if (!_files.Exists(path))
                {
                    return null;
                }

                using (var stream = new MemoryStream(_files.Read(path), false))
                using (var text = new StreamReader(stream, StrictUtf8))
                using (var reader = new JsonTextReader(text) { MaxDepth = 8 })
                {
                    return JObject.Load(reader);
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        private void DeleteTemporaryFile()
        {
            try
            {
                _files.Delete(_temporaryPath);
            }
            catch (Exception)
            {
                // Sans conséquence : le prochain enregistrement réécrit ce fichier.
            }
        }
    }
}
