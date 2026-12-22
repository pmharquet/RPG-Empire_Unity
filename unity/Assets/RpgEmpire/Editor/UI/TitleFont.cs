using UnityEditor;

namespace RpgEmpire.Editor.UI
{
    /// <summary>
    /// Fabrique la police des titres sans le crénage de SinisterRegular, que le jeu Java ignore.
    /// RpgEmpireSans n'en a pas besoin : son crénage est celui du Java.
    /// </summary>
    public static class TitleFont
    {
        public const string AssetPath = PreparedFont.Folder + "SinisterRegular.asset";

        private const string SourcePath = PreparedFont.Folder + "SinisterRegular.ttf";

        [MenuItem("RPG Empire/Fabriquer la police des titres")]
        public static void Write() =>
            PreparedFont.Write(SourcePath, AssetPath, font => font.getFontFeatures = false);
    }
}
