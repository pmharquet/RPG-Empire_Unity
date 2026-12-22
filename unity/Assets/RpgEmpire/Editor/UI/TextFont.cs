using UnityEditor;
using UnityEngine.TextCore;

namespace RpgEmpire.Editor.UI
{
    /// <summary>
    /// Fabrique la police des textes, dont les lettres sont <see cref="Enlargement"/> fois plus petites que la taille
    /// écrite dans le style. Unity arrondit cette taille au pixel d'écran : un texte de 22,5 px s'affichait à 23, et
    /// ses lignes dépassaient de 2 % celles du jeu Java. Écrite 180, elle est juste au huitième de pixel près.
    /// </summary>
    public static class TextFont
    {
        public const string AssetPath = PreparedFont.Folder + "RpgEmpireSans.asset";
        public const int Enlargement = 8;

        private const string SourcePath = PreparedFont.Folder + "RpgEmpireSans-Regular.ttf";

        [MenuItem("RPG Empire/Fabriquer la police des textes")]
        public static void Write() => PreparedFont.Write(SourcePath, AssetPath, font =>
        {
            FaceInfo face = font.faceInfo;
            face.scale = 1f / Enlargement;
            font.faceInfo = face;
        });
    }
}
