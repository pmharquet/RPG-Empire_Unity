#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using RpgEmpire.Runtime.UI;
using RpgEmpire.Tests.PlayMode.UiCaptures;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using FontAsset = UnityEngine.TextCore.Text.FontAsset;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.UiMenus
{
    /// <summary>Page noire où essayer une police. Les images vont dans TestResults/police.</summary>
    internal sealed class FontPage : IDisposable
    {
        private const string Folder = "Assets/RpgEmpire/Content/UI/Common/Fonts/";

        private VisualElement? _page;

        public FontPage(float zoom = 1f) => Stage = new UiStage(new FixedGame(), zoom);

        public UiStage Stage { get; }

        public static FontDefinition LoadFile(string name) =>
            FontDefinition.FromFont(AssetDatabase.LoadAssetAtPath<Font>(Folder + name));

        /// <summary>
        /// Fabrique la police si elle manque. L'assembly d'éditeur n'est pas visible d'ici : son script est appelé par
        /// son nom.
        /// </summary>
        public static FontAsset LoadAsset(string script, string name)
        {
            Type.GetType($"RpgEmpire.Editor.UI.{script}, RpgEmpire.Editor", throwOnError: true)!
                .GetMethod("Write")!.Invoke(null, null);
            return AssetDatabase.LoadAssetAtPath<FontAsset>(Folder + name);
        }

        // Unity lit le crénage après le premier dessin d'un texte : il ne compte qu'à l'image suivante.
        public static IEnumerator WaitForDrawing()
        {
            for (int frame = 0; frame < 4; frame++)
            {
                yield return null;
            }
        }

        public static Vector2 Measure(Label label) => label.MeasureTextSize(
            label.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);

        public static string ResultPath(string name)
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../TestResults/police"));
            Directory.CreateDirectory(folder);
            return Path.Combine(folder, name);
        }

        public Label AddLabel(string text, float size, FontDefinition font)
        {
            var label = new Label(text);
            label.style.position = Position.Absolute;
            label.style.color = Color.white;
            label.style.fontSize = size;
            label.style.whiteSpace = WhiteSpace.Pre;
            label.style.unityFontDefinition = font;
            _page ??= AddPage();
            _page.Add(label);
            return label;
        }

        public Color32[] Photograph(string name)
        {
            Texture2D image = Stage.Photograph();
            Color32[] pixels = image.GetPixels32();
            File.WriteAllBytes(ResultPath(name), image.EncodeToPNG());
            Object.Destroy(image);
            return pixels;
        }

        public void Dispose() => Stage.Dispose();

        private VisualElement AddPage()
        {
            var page = new VisualElement();
            page.style.position = Position.Absolute;
            page.style.width = GameScreen.ReferenceWidth;
            page.style.height = GameScreen.ReferenceHeight;
            page.style.backgroundColor = Color.black;
            Stage.Screen.Frame.Add(page);
            return page;
        }
    }
}
#endif
