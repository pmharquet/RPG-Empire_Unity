using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace RpgEmpire.Tiled
{
    /// <summary>Élément XML associé à son fichier : lecture typée et erreurs localisées.</summary>
    internal readonly struct TiledNode
    {
        private readonly XElement _element;

        private TiledNode(string file, XElement element)
        {
            File = file;
            _element = element;
        }

        public string File { get; }

        public string Tag => _element.Name.LocalName;

        public string Text => _element.Value;

        public IEnumerable<TiledNode> Children
        {
            get
            {
                string file = File;
                return _element.Elements().Select(child => new TiledNode(file, child));
            }
        }

        public static TiledNode LoadRoot(string file, Stream stream, string expectedTag)
        {
            XElement root;
            try
            {
                root = XDocument.Load(stream, LoadOptions.SetLineInfo).Root;
            }
            catch (XmlException e)
            {
                throw new TiledFormatException(file, $"<{expectedTag}>", e.LineNumber, "XML invalide : " + e.Message, e);
            }

            var node = new TiledNode(file, root);
            return node.Tag == expectedTag ? node : throw node.Error($"élément racine <{expectedTag}> attendu");
        }

        public TiledFormatException Error(string reason, Exception? inner = null)
        {
            int line = ((IXmlLineInfo)_element).LineNumber;
            return new TiledFormatException(File, Describe(), line, reason, inner);
        }

        /// <summary>Refuse tout attribut hors de la liste : une fonctionnalité ignorée fausserait la carte.</summary>
        public void AllowAttributes(params string[] allowed)
        {
            foreach (XAttribute attribute in _element.Attributes())
            {
                if (Array.IndexOf(allowed, attribute.Name.LocalName) < 0)
                {
                    throw Error($"attribut non géré {attribute.Name.LocalName}=\"{attribute.Value}\"");
                }
            }
        }

        public void RequireValue(string attribute, string expected)
        {
            string value = String(attribute);
            if (value != expected)
            {
                throw Error($"{attribute}=\"{value}\" non géré, seul \"{expected}\" l'est");
            }
        }

        public TiledFormatException Unsupported() => Error("élément non géré");

        public string? OptionalString(string attribute) => _element.Attribute(attribute)?.Value;

        public string String(string attribute) =>
            OptionalString(attribute) ?? throw Error($"attribut {attribute} manquant");

        public int Int(string attribute, int minimum)
        {
            int value = ParseInt(attribute, String(attribute));
            return value >= minimum ? value : throw Error($"{attribute}={value} inférieur à {minimum}");
        }

        public int ParseInt(string what, string text) =>
            int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int value)
                ? value
                : throw Error($"{what} : entier attendu, « {text} » trouvé");

        public double Double(string attribute) => ParseDouble(attribute, String(attribute));

        public double OptionalSize(string attribute)
        {
            string? text = OptionalString(attribute);
            double value = text == null ? 0 : ParseDouble(attribute, text);
            return value >= 0 ? value : throw Error($"{attribute} négatif : {text}");
        }

        public double ParseDouble(string what, string text) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
            && !double.IsNaN(value) && !double.IsInfinity(value)
                ? value
                : throw Error($"{what} : nombre attendu, « {text} » trouvé");

        public bool Visible()
        {
            switch (OptionalString("visible"))
            {
                case null:
                case "1":
                    return true;
                case "0":
                    return false;
                default:
                    throw Error($"visible=\"{OptionalString("visible")}\" invalide, 0 ou 1 attendu");
            }
        }

        private string Describe()
        {
            string description = "<" + Tag;
            foreach (string key in new[] { "id", "name", "source" })
            {
                string? value = OptionalString(key);
                if (value != null)
                {
                    description += $" {key}=\"{value}\"";
                }
            }

            description += ">";
            return _element.Parent?.Parent == null
                ? description
                : new TiledNode(File, _element.Parent).Describe() + " / " + description;
        }
    }
}
