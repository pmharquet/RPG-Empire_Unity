using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Editor.Sprites;
using RpgEmpire.Runtime.Animation;
using UnityEditor;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Sprites
{
    /// <summary>Ce qu'Unity fabrique à l'import de CharacterSprites.spritelibrary.</summary>
    public sealed class CharacterSpriteImporterTests
    {
        [Test]
        public void BibliothequeSuitLeCatalogue()
        {
            SpriteCatalog catalog = SpriteCatalog.Parse(File.ReadAllText(CharacterSpriteImporter.CatalogPath));
            CharacterSpriteLibrary library = CharacterSpriteImporter.LoadLibrary();

            Assert.That(
                library.Characters.Select(character => character.CharacterId),
                Is.EqualTo(catalog.Characters.Select(entry => entry.Id)));
            foreach (CharacterEntry entry in catalog.Characters)
            {
                Material material = library.Get(entry.Id).Material;
                Texture texture = material.GetTexture("_BaseMap");
                Assert.That(
                    AssetDatabase.GetAssetPath(texture),
                    Is.EqualTo($"{CharacterSpriteImporter.TextureFolder}/{entry.Id}.png"));
                Assert.That(texture.filterMode, Is.EqualTo(FilterMode.Point), entry.Id);
                Assert.That(texture.mipmapCount, Is.EqualTo(1), entry.Id);
                Assert.That(
                    material.shader.name,
                    Is.EqualTo(entry.Lit ? "RpgEmpire/Character" : "Universal Render Pipeline/Unlit"), entry.Id);
                Assert.That(material.IsKeywordEnabled("_ALPHATEST_ON"), Is.EqualTo(!entry.Lit), entry.Id);
                if (entry.Lit)
                {
                    Assert.That(material.GetFloat("_SortBias"), Is.EqualTo(entry.SortBias), entry.Id);
                }
            }
        }

        [Test]
        public void ReimporterGardeLesIdentifiantsDontLaSceneDepend()
        {
            Dictionary<string, long> before = LocalIdentifiers();

            AssetDatabase.ImportAsset(CharacterSpriteImporter.LibraryPath, ImportAssetOptions.ForceUpdate);

            Assert.That(before, Is.Not.Empty);
            Assert.That(LocalIdentifiers(), Is.EquivalentTo(before));
        }

        private static Dictionary<string, long> LocalIdentifiers() =>
            AssetDatabase.LoadAllAssetsAtPath(CharacterSpriteImporter.LibraryPath).ToDictionary(
                asset => $"{asset.GetType().Name} {asset.name}",
                asset => AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string _, out long id) ? id : 0L);
    }
}
