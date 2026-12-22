using System;
using UnityEditor;
using UnityEngine;

namespace RpgEmpire.Editor.Sprites
{
    /// <summary>
    /// Règle l'import des atlas de personnages : pixels intacts, ni lissage, ni compression, ni redimensionnement.
    /// </summary>
    internal sealed class CharacterTextureImporter : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(CharacterSpriteImporter.TextureFolder + "/", StringComparison.Ordinal))
            {
                return;
            }

            var importer = (TextureImporter)assetImporter;

            // Texture simple et non Sprite : la découpe, l'échelle et le pivot sont dans CharacterSpriteAsset.
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Point;
            importer.anisoLevel = 0;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
