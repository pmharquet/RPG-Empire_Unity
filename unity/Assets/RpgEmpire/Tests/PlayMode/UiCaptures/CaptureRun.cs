#if UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace RpgEmpire.Tests.PlayMode.UiCaptures
{
    /// <summary>
    /// Captures d'un seul lancement. Son manifeste, lancement.json, donne l'empreinte de chaque fichier écrit : une
    /// capture restée d'un lancement précédent n'y est pas, et la comparaison la refuse.
    /// </summary>
    internal sealed class CaptureRun
    {
        private static readonly string[] Extensions = { ".png", ".json" };

        private readonly string _folder;
        private readonly JObject _states = new JObject();
        private readonly JObject _manifest;

        public CaptureRun(string folder)
        {
            _folder = folder;
            _manifest = new JObject
            {
                ["debut"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                ["monde"] = $"#{ColorUtility.ToHtmlStringRGB(UiStage.WorldColor)}",
                ["etats"] = _states
            };
            Directory.CreateDirectory(folder);
            WriteManifest();
        }

        /// <summary>À appeler avant de préparer l'écran : s'il échoue, il ne reste aucune image de lui.</summary>
        public void Discard(string state)
        {
            foreach (string extension in Extensions)
            {
                File.Delete(PathOf(state, extension));
            }
        }

        public void Save(string state, byte[] image, JObject elements)
        {
            var hashes = new JObject();
            byte[][] contents = { image, Encoding.UTF8.GetBytes(elements.ToString()) };
            for (int i = 0; i < Extensions.Length; i++)
            {
                File.WriteAllBytes(PathOf(state, Extensions[i]), contents[i]);
                hashes[Extensions[i]] = HashOf(contents[i]);
            }

            _states[state] = hashes;
            WriteManifest();
        }

        private static string HashOf(byte[] content)
        {
            using SHA256 algorithm = SHA256.Create();
            return BitConverter.ToString(algorithm.ComputeHash(content)).Replace("-", string.Empty).ToLowerInvariant();
        }

        private string PathOf(string state, string extension) => Path.Combine(_folder, state + extension);

        private void WriteManifest() => File.WriteAllText(PathOf("lancement", ".json"), _manifest.ToString());
    }
}
#endif
