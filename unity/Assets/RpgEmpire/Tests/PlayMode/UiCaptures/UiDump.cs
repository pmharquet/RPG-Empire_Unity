using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using RpgEmpire.Runtime.UI;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UIElements;

namespace RpgEmpire.Tests.PlayMode.UiCaptures
{
    /// <summary>
    /// Liste ce que l'interface affiche, dans le repère de <see cref="GameScreen"/>, origine en haut à gauche. Tout fond
    /// ou bordure visible y est, même sans équivalent dans le jeu Java. Le format est celui du comparateur de
    /// unity/tools/reference/interface, d'où les noms français.
    /// </summary>
    internal static class UiDump
    {
        // Taille à laquelle l'interface d'Unity relève les mesures d'une police, arrondies au pixel.
        private const int SampledSize = 90;

        // Unity va à la ligne après une espace ou un trait d'union.
        private static readonly char[] Breaks = { ' ', '-' };

        public static JObject Read(VisualElement frame)
        {
            var elements = new JArray();
            var dump = new JObject { ["elements"] = elements };
            foreach (VisualElement layer in frame.hierarchy.Children())
            {
                Visit(layer, layer.name, frame.worldBound, 1f, dump, elements);
            }

            return dump;
        }

        /// <param name="opacity">Produit des opacités de ses parents.</param>
        private static void Visit(
            VisualElement element, string id, Rect frame, float opacity, JObject dump, JArray elements)
        {
            IResolvedStyle style = element.resolvedStyle;
            opacity *= style.opacity;
            if (style.display == DisplayStyle.None || opacity <= 0f)
            {
                return;
            }

            if (style.visibility == Visibility.Visible)
            {
                // Un fond opaque sur tout le repère cache ce qui est dessous.
                if (style.backgroundColor.a * opacity >= 1f && Covers(element.worldBound, frame))
                {
                    elements.Clear();
                    dump["fond"] = ToHex(style.backgroundColor, opacity);
                }
                else
                {
                    AddBox(element, id, frame.position, opacity, elements);
                }

                AddParts(element, id, frame.position, elements);
            }

            int index = 0;
            foreach (VisualElement child in element.hierarchy.Children())
            {
                string childId = string.IsNullOrEmpty(child.name) ? $"{id}/{child.GetType().Name}-{index}" : child.name;
                Visit(child, childId, frame, opacity, dump, elements);
                index++;
            }
        }

        /// <summary>
        /// Cadre ou trait du jeu, quel que soit son fond, et tout autre élément dont le fond ou la bordure se voit : une
        /// ligne surlignée est un cadre que le Java n'a pas.
        /// </summary>
        private static void AddBox(VisualElement element, string id, Vector2 origin, float opacity, JArray elements)
        {
            IResolvedStyle style = element.resolvedStyle;
            string? border = BorderOf(style, opacity);
            bool isLine = element.ClassListContains("rpg-window__line");
            if (!isLine && !element.ClassListContains("rpg-window"))
            {
                bool isEmpty = element.worldBound.width <= 0f || element.worldBound.height <= 0f;
                if (isEmpty || (style.backgroundColor.a <= 0f && border == null))
                {
                    return;
                }
            }

            JObject box = Part(id, isLine ? "trait" : "cadre", element.worldBound, origin);
            box["couleur"] = ToHex(style.backgroundColor, opacity);
            if (border != null)
            {
                box["bordure"] = border;
                box["epaisseur"] = Mathf.Max(
                    style.borderTopWidth, style.borderRightWidth, style.borderBottomWidth, style.borderLeftWidth);
            }

            elements.Add(box);
        }

        /// <summary>
        /// Couleur de la bordure, ou null si rien ne s'en voit. Si ses côtés diffèrent, les quatre dans l'ordre haut,
        /// droite, bas, gauche, « - » pour un côté absent.
        /// </summary>
        private static string? BorderOf(IResolvedStyle style, float opacity)
        {
            string[] sides =
            {
                SideOf(style.borderTopWidth, style.borderTopColor, opacity),
                SideOf(style.borderRightWidth, style.borderRightColor, opacity),
                SideOf(style.borderBottomWidth, style.borderBottomColor, opacity),
                SideOf(style.borderLeftWidth, style.borderLeftColor, opacity)
            };
            if (sides.Distinct().Count() > 1)
            {
                return string.Join(" ", sides);
            }

            return sides[0] == "-" ? null : sides[0];
        }

        private static string SideOf(float width, Color color, float opacity) =>
            width > 0f && color.a > 0f ? ToHex(color, opacity) : "-";

        /// <summary>#RRGGBB si la couleur est opaque, sinon #RRGGBBAA.</summary>
        private static string ToHex(Color color, float opacity)
        {
            color.a *= opacity;
            return color.a >= 1f
                ? $"#{ColorUtility.ToHtmlStringRGB(color)}"
                : $"#{ColorUtility.ToHtmlStringRGBA(color)}";
        }

        private static void AddParts(VisualElement element, string id, Vector2 origin, JArray elements)
        {
            if (SourceOf(element.resolvedStyle.backgroundImage) is { } source)
            {
                JObject image = Part(id, "image", element.worldBound, origin);
                image["source"] = source;
                elements.Add(image);
            }

            if (element is TextElement label && !string.IsNullOrEmpty(label.text))
            {
                AddLines(label, id, origin, elements);
            }
        }

        // Une ligne par ligne affichée, retours ajoutés par Unity compris.
        private static void AddLines(TextElement label, string id, Vector2 origin, JArray elements)
        {
            string text = label.enableRichText ? Regex.Replace(label.text, "<[^>]*>", "") : label.text;
            string[] lines = text.Split('\n').SelectMany(line => Wrap(label, line)).ToArray();
            FontDefinition definition = label.resolvedStyle.unityFontDefinition;
            Font font = FileOf(definition);
            FaceInfo face = FaceOf(font);
            float fontSize = label.resolvedStyle.fontSize * ScaleOf(definition);
            float scale = fontSize / face.pointSize;
            float height = (face.ascentLine - face.descentLine) * scale;
            float step = face.lineHeight * scale;
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Length > 0)
                {
                    var size = new Vector2(Measure(label, lines[i]).x, height);
                    JObject part = Part(
                        id, "texte", LineBounds(label, size, i * step, ((lines.Length - 1) * step) + height), origin);
                    part["base"] = (float)part["y"]! + (face.ascentLine * scale);
                    part["texte"] = lines[i];
                    part["couleur"] = $"#{ColorUtility.ToHtmlStringRGB(label.resolvedStyle.color)}";
                    part["police"] = NameOf(font);
                    part["taille"] = fontSize;
                    elements.Add(part);
                }
            }
        }

        /// <summary>
        /// Lignes affichées d'un texte sans retour écrit. Unity ne les donne pas : chacune s'arrête au dernier mot avec
        /// lequel elle tient encore sur la hauteur d'une seule.
        /// </summary>
        private static IEnumerable<string> Wrap(TextElement label, string text)
        {
            float tooHigh = Measure(label, "X").y * 1.5f;
            int start = 0;
            int end = NextBreak(text, 0);
            while (end < text.Length)
            {
                int next = NextBreak(text, end + 1);
                if (Measure(label, text.Substring(start, next - start)).y < tooHigh)
                {
                    end = next;
                    continue;
                }

                yield return text.Substring(start, end - start);
                start = text[end] == ' ' ? end + 1 : end;
                end = NextBreak(text, start + 1);
            }

            yield return text.Substring(start);
        }

        /// <summary>Fin de la prochaine coupure possible : avant une espace, après un trait d'union.</summary>
        private static int NextBreak(string text, int from)
        {
            int index = from < text.Length ? text.IndexOfAny(Breaks, from) : -1;
            if (index < 0)
            {
                return text.Length;
            }

            return text[index] == '-' ? index + 1 : index;
        }

        private static FaceInfo FaceOf(Font font)
        {
            FontEngineError error = FontEngine.LoadFontFace(font, SampledSize);
            return error == FontEngineError.Success
                ? FontEngine.GetFaceInfo()
                : throw new InvalidOperationException($"{font.name} : {error}.");
        }

        private static JObject Part(string id, string type, Rect bounds, Vector2 origin) => new JObject
        {
            ["id"] = id,
            ["type"] = type,
            ["x"] = bounds.x - origin.x,
            ["y"] = bounds.y - origin.y,
            ["largeur"] = bounds.width,
            ["hauteur"] = bounds.height
        };

        private static bool Covers(Rect bounds, Rect frame) =>
            bounds.xMin <= frame.xMin + 0.5f && bounds.yMin <= frame.yMin + 0.5f
            && bounds.xMax >= frame.xMax - 0.5f && bounds.yMax >= frame.yMax - 0.5f;

        private static Vector2 Measure(TextElement label, string line) =>
            label.MeasureTextSize(
                line, label.contentRect.width, VisualElement.MeasureMode.AtMost,
                0f, VisualElement.MeasureMode.Undefined);

        /// <summary>Place d'une ligne, d'après sa taille mesurée et l'alignement du texte dans l'élément.</summary>
        private static Rect LineBounds(TextElement label, Vector2 size, float top, float textHeight)
        {
            // TextAnchor énumère trois lignes, haut, milieu, bas, de trois colonnes : gauche, centre, droite.
            int anchor = (int)label.resolvedStyle.unityTextAlign;
            Rect content = label.contentRect;
            float x = content.x + ((content.width - size.x) * (anchor % 3) * 0.5f);
            float y = content.y + ((content.height - textHeight) * (anchor / 3) * 0.5f) + top;
            return label.LocalToWorld(new Rect(x, y, size.x, size.y));
        }

        private static string? SourceOf(Background image)
        {
            if (image.texture != null)
            {
                return image.texture.name;
            }

            if (image.sprite != null)
            {
                return image.sprite.name;
            }

            if (image.vectorImage != null)
            {
                return image.vectorImage.name;
            }

            return image.renderTexture != null ? image.renderTexture.name : null;
        }

        /// <summary>Fichier .ttf d'où viennent les lettres, police préparée ou non.</summary>
        private static Font FileOf(FontDefinition definition) =>
            definition.fontAsset != null ? definition.fontAsset.sourceFontFile : definition.font;

        // Une police préparée peut réduire ses lettres : la taille affichée n'est alors pas celle du style.
        private static float ScaleOf(FontDefinition definition) =>
            definition.fontAsset != null ? definition.fontAsset.faceInfo.scale : 1f;

        private static string NameOf(Font font) => font.name == "RpgEmpireSans-Regular" ? "lsans" : font.name;
    }
}
