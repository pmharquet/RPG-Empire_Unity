using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Newtonsoft.Json;
using UnityEditor;
using Debug = UnityEngine.Debug;

namespace RpgEmpire.Editor.Capture
{
    /// <summary>
    /// Bilan d'une session, lu par tools/captures. Le manifeste est écrit en dernier : sa présence dit que tout a été tenté.
    /// </summary>
    public sealed class CaptureReport
    {
        public CaptureReport(string folder)
        {
            Folder = folder;
        }

        public string Folder { get; }

        public List<string> Files { get; } = new List<string>();

        /// <summary>Message d'erreur par identifiant de vue ou d'écran.</summary>
        public Dictionary<string, string> Errors { get; } = new Dictionary<string, string>();

        /// <summary>Durée du rendu par identifiant, en secondes.</summary>
        public Dictionary<string, double> Seconds { get; } = new Dictionary<string, double>();

        /// <summary>Temps de jeu par image, en secondes, pour juger les tuiles animées.</summary>
        public Dictionary<string, double> Times { get; } = new Dictionary<string, double>();

        /// <summary>Rend une vue. Une erreur est notée et n'empêche pas les suivantes.</summary>
        public void Run(string id, Func<IEnumerable<string>> capture)
        {
            var watch = Stopwatch.StartNew();
            try
            {
                Files.AddRange(capture());
                Debug.Log($"[capture] {id} : OK");
            }
            catch (Exception exception)
            {
                Fail(id, exception);
            }

            Seconds[id] = Math.Round(watch.Elapsed.TotalSeconds, 2);
        }

        public void Fail(string id, Exception exception)
        {
            Errors[id] = exception.Message;
            Debug.LogError($"[capture] {id} : {exception.Message}");
            Debug.LogException(exception);
        }

        public string ToJson() => JsonConvert.SerializeObject(this, Formatting.Indented);

        public static CaptureReport FromJson(string json) =>
            JsonConvert.DeserializeObject<CaptureReport>(json) ?? throw new FormatException("Bilan de capture vide.");

        /// <summary>Écrit le manifeste et ferme l'éditeur.</summary>
        public void Finish()
        {
            File.WriteAllText(
                Path.Combine(Folder, "manifest.json"),
                JsonConvert.SerializeObject(
                    new { files = Files, errors = Errors, seconds = Seconds, times = Times }, Formatting.Indented));
            EditorApplication.Exit(Errors.Count == 0 ? 0 : 1);
        }
    }
}
