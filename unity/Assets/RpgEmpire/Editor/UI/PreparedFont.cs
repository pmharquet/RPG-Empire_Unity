using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;

namespace RpgEmpire.Editor.UI
{
    /// <summary>
    /// Écrit une police réglée à l'avance à côté de son fichier .ttf. Hors du réglage demandé, elle a ceux que
    /// l'interface d'Unity donne d'elle-même à un fichier .ttf : la forme des lettres ne change pas.
    /// </summary>
    internal static class PreparedFont
    {
        public const string Folder = "Assets/RpgEmpire/Content/UI/Common/Fonts/";

        private const int SamplingSize = 90;
        private const int Padding = 9;
        private const int AtlasSize = 1024;

        /// <summary>Sans effet si la police existe déjà : la supprimer pour la refaire.</summary>
        public static void Write(string sourcePath, string assetPath, Action<FontAsset> configure)
        {
            if (File.Exists(assetPath))
            {
                return;
            }

            Font source = AssetDatabase.LoadAssetAtPath<Font>(sourcePath);
            if (source == null)
            {
                throw new FileNotFoundException("Police introuvable.", sourcePath);
            }

            FontAsset font = FontAsset.CreateFontAsset(
                source, SamplingSize, Padding, GlyphRenderMode.DEFAULT, AtlasSize, AtlasSize);
            configure(font);

            string name = Path.GetFileNameWithoutExtension(assetPath);
            Texture2D atlas = font.atlasTexture;
            Material material = font.material;
            atlas.name = $"{name} Atlas";
            material.name = $"{name} Material";
            AssetDatabase.CreateAsset(font, assetPath);
            AssetDatabase.AddObjectToAsset(atlas, font);
            AssetDatabase.AddObjectToAsset(material, font);
            AssetDatabase.SaveAssets();
        }
    }
}
