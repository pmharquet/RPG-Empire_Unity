using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RpgEmpire.Editor.UI
{
    /// <summary>
    /// Règle l'import des images d'interface. Sans lui, Unity les ramènerait à une puissance de deux et
    /// les lisserait. Forme et couleurs sont fixées aussi : leurs .meta ne portent qu'un guid, et au premier import
    /// Unity en a fait des cubemaps, que l'USS refuse, et a activé le gamma des PNG. Les pixels semi-transparents sont
    /// convertis par <see cref="UiBlend"/> ; le fichier, lui, reste celui du jeu d'origine.
    /// </summary>
    internal sealed class UiTextureImporter : AssetPostprocessor
    {
        private const string Root = "Assets/RpgEmpire/Content/UI/";

        public override uint GetVersion() => 3;

        private void OnPreprocessTexture()
        {
            if (!IsUiImage())
            {
                return;
            }

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.sRGBTexture = true;
            importer.ignorePngGamma = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }

        private void OnPostprocessTexture(Texture2D texture)
        {
            if (!IsUiImage())
            {
                return;
            }

            Color32[] pixels = texture.GetPixels32();
            if (!pixels.Any(pixel => pixel.a > 0 && pixel.a < 255))
            {
                return;
            }

            byte[] converted = UiBlend.Convert(
                pixels.SelectMany(pixel => new[] { pixel.r, pixel.g, pixel.b, pixel.a }).ToArray());
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32(
                    converted[i * 4], converted[(i * 4) + 1], converted[(i * 4) + 2], converted[(i * 4) + 3]);
            }

            texture.SetPixels32(pixels);
            texture.Apply();
        }

        private bool IsUiImage() => assetPath.StartsWith(Root, System.StringComparison.Ordinal);
    }
}
