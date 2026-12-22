using System.IO;

namespace RpgEmpire.Runtime.Save
{
    /// <summary>Opérations disque de la sauvegarde. Les implémentations peuvent lever des exceptions.</summary>
    public interface ISaveFileSystem
    {
        bool Exists(string path);

        byte[] Read(string path);

        /// <summary>Écrit le fichier et force son transfert sur le disque avant de rendre la main.</summary>
        void Write(string path, byte[] content);

        void Move(string source, string destination);

        /// <summary>Remplace <paramref name="destination"/> d'un seul geste ; l'ancien contenu va dans <paramref name="backup"/> s'il est donné.</summary>
        void Replace(string source, string destination, string? backup);

        void Delete(string path);

        void CreateDirectory(string path);
    }

    public sealed class DiskSaveFileSystem : ISaveFileSystem
    {
        public bool Exists(string path) => File.Exists(path);

        public byte[] Read(string path) => File.ReadAllBytes(path);

        public void Write(string path, byte[] content)
        {
            using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(content, 0, content.Length);
                stream.Flush(true);
            }
        }

        public void Move(string source, string destination) => File.Move(source, destination);

        public void Replace(string source, string destination, string? backup) =>
            File.Replace(source, destination, backup);

        public void Delete(string path) => File.Delete(path);

        public void CreateDirectory(string path) => Directory.CreateDirectory(path);
    }
}
