using System;
using System.Collections.Generic;
using System.IO;

namespace RpgEmpire.Editor.Map.Planning
{
    /// <summary>
    /// Seul accès de l'import aux fichiers. Il retient chaque chemin demandé, pour que l'importeur puisse déclarer
    /// toutes ses dépendances à Unity.
    /// </summary>
    public sealed class SourceFiles
    {
        private readonly string _root;
        private readonly SortedSet<string> _paths = new SortedSet<string>(StringComparer.Ordinal);

        /// <param name="root">Racine du dépôt : les chemins sont relatifs à elle, séparés par « / ».</param>
        public SourceFiles(string root)
        {
            _root = root;
        }

        /// <summary>Fichiers demandés jusqu'ici, y compris ceux qui n'existent pas encore.</summary>
        public IReadOnlyCollection<string> Paths => _paths;

        public bool Exists(string path) => File.Exists(Resolve(path));

        public Stream Open(string path) => File.OpenRead(Resolve(path));

        public byte[] ReadBytes(string path) => File.ReadAllBytes(Resolve(path));

        public string ReadText(string path) => File.ReadAllText(Resolve(path));

        private string Resolve(string path)
        {
            _paths.Add(path);
            return Path.Combine(_root, path);
        }
    }
}
