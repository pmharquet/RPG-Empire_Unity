using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RpgEmpire.Runtime.Save;
using RpgEmpire.Tests.PlayMode.Journeys;
using UnityEngine;

namespace RpgEmpire.Tests.PlayMode.App
{
    /// <summary>
    /// Vide le dossier d'essai, puis le remet comme il était : une partie ou un réglage laissé là changerait les essais
    /// suivants. À créer avant de charger la scène.
    /// </summary>
    internal sealed class EmptySaveFolder : IDisposable
    {
        private readonly Dictionary<string, byte[]> _files;

        public EmptySaveFolder()
        {
            SaveSandbox.Require();
            Path = SaveDirectory.Resolve(
                Environment.GetCommandLineArgs(), Application.persistentDataPath, Application.isEditor);
            _files = Directory.GetFiles(Path).ToDictionary(file => file, File.ReadAllBytes);
            Clear();
        }

        public string Path { get; }

        public void Dispose()
        {
            Clear();
            foreach (KeyValuePair<string, byte[]> file in _files)
            {
                File.WriteAllBytes(file.Key, file.Value);
            }
        }

        private void Clear()
        {
            foreach (string file in Directory.GetFiles(Path))
            {
                File.Delete(file);
            }
        }
    }
}
