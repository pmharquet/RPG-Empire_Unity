using System;

namespace RpgEmpire.Domain.Lighting
{
    public enum LightActivation
    {
        Night,
        Always,
    }

    /// <summary>Réglages communs à un type de source (lampadaire, fenêtre, lave...).</summary>
    public sealed class LightKind
    {
        public LightKind(
            string name,
            string color,
            float range,
            float intensity,
            float flickerAmplitude,
            float flickerSpeed,
            bool castsShadows,
            LightActivation activation,
            float forward,
            float lift)
        {
            if (!(range > 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(range), name);
            }

            Name = name ?? throw new ArgumentNullException(nameof(name));
            Color = color ?? throw new ArgumentNullException(nameof(color));
            Range = range;
            Intensity = intensity;
            FlickerAmplitude = flickerAmplitude;
            FlickerSpeed = flickerSpeed;
            CastsShadows = castsShadows;
            Activation = activation;
            Forward = forward;
            Lift = lift;
        }

        public string Name { get; }

        /// <summary>Couleur sRGB, « #RRGGBB ».</summary>
        public string Color { get; }

        public float Range { get; }
        public float Intensity { get; }
        public float FlickerAmplitude { get; }
        public float FlickerSpeed { get; }
        public bool CastsShadows { get; }
        public LightActivation Activation { get; }

        /// <summary>Décalage de la lumière vers la caméra, en tuiles, pour ne pas brûler l'objet ni sa façade.</summary>
        public float Forward { get; }

        /// <summary>Décalage vers le haut, en tuiles : positif pour ne pas brûler le sol, négatif pour resserrer le halo.</summary>
        public float Lift { get; }

        /// <summary>Poids de la source selon l'heure, de 0 (éteinte) à 1.</summary>
        public float Weight(float nightFactor) => Activation == LightActivation.Always ? 1f : nightFactor;
    }

    /// <summary>Source posée sur la carte. Positions en tuiles.</summary>
    public sealed class PointLightDefinition
    {
        private const float Sqrt2 = 1.41421356f;

        /// <param name="intensity">Remplace l'intensité du type, pour une source gênée par un mur voisin.</param>
        /// <param name="forward">Remplace le décalage du type.</param>
        public PointLightDefinition(
            string id, LightKind kind, float x, float y, float height, float? intensity = null, float? forward = null)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Kind = kind ?? throw new ArgumentNullException(nameof(kind));
            X = x;
            Y = y;
            Height = height;
            Intensity = intensity ?? kind.Intensity;
            Forward = forward ?? kind.Forward;
            Seed = Flicker.SeedFrom(id);
        }

        public string Id { get; }
        public LightKind Kind { get; }
        public float X { get; }

        /// <summary>Ligne au pied de l'objet, axe vers le haut depuis le bas de la carte.</summary>
        public float Y { get; }

        public float Height { get; }
        public float Intensity { get; }
        public float Forward { get; }
        public int Seed { get; }

        /// <summary>Ligne où lire la hauteur du sol : juste devant le pied, pour ne pas lire le mur qui porte la source.</summary>
        public float GroundRow => Y - 0.05f;

        /// <summary>
        /// Position de la lumière dans le monde. Un sol surélevé la monte et la rapproche d'autant : sa place à
        /// l'écran ne change pas.
        /// </summary>
        public (float X, float Height, float Depth) PositionAbove(float groundHeight) =>
            (X, groundHeight + Height + Kind.Lift, Y - groundHeight - Forward);

        /// <summary>Ordonnée de la source à l'écran : y_écran = hauteur + profondeur.</summary>
        public float ScreenY => Y + Height;

        /// <summary>
        /// Distance, en tuiles d'écran, entre le halo et une image centrée ici. Négative si le halo la touche :
        /// vue à 45°, une sphère de rayon r couvre r en largeur et r√2 en hauteur.
        /// </summary>
        public float GapToView(float centerX, float centerScreenY, float viewWidth, float viewHeight)
        {
            var across = Math.Abs(X - centerX) - Kind.Range - (viewWidth / 2f);
            var up = Math.Abs(ScreenY + Kind.Lift - Forward - centerScreenY) - (Kind.Range * Sqrt2) - (viewHeight / 2f);
            return Math.Max(across, up);
        }
    }
}
