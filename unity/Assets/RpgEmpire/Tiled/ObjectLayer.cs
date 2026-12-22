using System.Collections.Generic;

namespace RpgEmpire.Tiled
{
    public enum TiledShape
    {
        Rectangle,
        Ellipse,
        Polygon,
        Point,
    }

    public sealed class ObjectLayer : TiledLayer
    {
        internal ObjectLayer(
            int id, string name, bool visible, TiledProperties properties, IReadOnlyList<TiledObject> objects)
            : base(id, name, visible, properties) => Objects = objects;

        public IReadOnlyList<TiledObject> Objects { get; }
    }

    /// <summary>Objet en coordonnées logiques (tuiles, axe vers le haut).</summary>
    public sealed class TiledObject
    {
        internal TiledObject(
            int id, string name, bool visible, TiledShape shape, TiledRect bounds,
            IReadOnlyList<TiledVector> vertices, TiledProperties properties)
        {
            Id = id;
            Name = name;
            Visible = visible;
            Shape = shape;
            Bounds = bounds;
            Vertices = vertices;
            Properties = properties;
        }

        public int Id { get; }

        /// <summary>Nom, vide si l'objet n'en a pas.</summary>
        public string Name { get; }

        public bool Visible { get; }

        public TiledShape Shape { get; }

        /// <summary>Boîte englobante ; de taille nulle pour un point.</summary>
        public TiledRect Bounds { get; }

        /// <summary>
        /// Sommets absolus d'un polygone, dans l'ordre du fichier ; vide pour les autres formes.
        /// Un premier sommet répété en fin de liste est conservé.
        /// </summary>
        public IReadOnlyList<TiledVector> Vertices { get; }

        public TiledProperties Properties { get; }
    }
}
