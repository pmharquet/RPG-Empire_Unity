using System;

namespace RpgEmpire.Tiled
{
    /// <summary>Fichier TMX ou TSX illisible, invalide, ou utilisant une fonctionnalité non gérée.</summary>
    public sealed class TiledFormatException : Exception
    {
        public TiledFormatException(string file, string element, int line, string reason, Exception? inner = null)
            : base($"{file}{(line > 0 ? $"({line})" : "")} : {element} : {reason}", inner)
        {
            File = file;
            Element = element;
            Line = line;
        }

        public string File { get; }

        /// <summary>Élément fautif, par exemple <c>&lt;object id="12"&gt;</c>.</summary>
        public string Element { get; }

        /// <summary>Ligne dans le fichier, 0 si inconnue.</summary>
        public int Line { get; }
    }
}
