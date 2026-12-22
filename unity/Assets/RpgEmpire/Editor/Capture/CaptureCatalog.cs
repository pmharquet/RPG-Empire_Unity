using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.World;

namespace RpgEmpire.Editor.Capture
{
    /// <summary>Contenu de Data/captures.json, partagé avec tools/captures. Voir docs/validation-visuelle.md.</summary>
    public sealed class CaptureCatalog
    {
        /// <summary>Depuis Application.dataPath : le dossier courant n'est pas toujours celui du projet.</summary>
        public const string PathInAssets = "RpgEmpire/Data/captures.json";

        public const string Neutral = "neutral";
        public const string Day = "day";
        public const string Night = "night";

        /// <summary>Au-delà, une lumière fausse de 10 % serait acceptée.</summary>
        private const float MaxPointTolerance = 0.1f;

        public int Version { get; set; }

        /// <summary>Scène ouverte avant les captures.</summary>
        public string Scene { get; set; } = "";

        /// <summary>Prefabs ajoutés à la scène, si la carte n'y est pas et ne vient pas de Preparing.</summary>
        public List<string> Content { get; set; } = new List<string>();

        /// <summary>Seuils, lus par tools/captures seulement.</summary>
        public JObject Criteria { get; set; } = new JObject();

        /// <summary>Lumière du ciel par éclairage, loin des lampes : ce que vaut <c>DayNightCurve</c> à cette heure.</summary>
        public Dictionary<string, CaptureSky> Skies { get; set; } = new Dictionary<string, CaptureSky>();

        public List<CaptureView> Views { get; set; } = new List<CaptureView>();

        /// <summary>Écrans du jeu en marche, interface comprise. À montrer, sans image attendue.</summary>
        public List<CaptureScreen> Screens { get; set; } = new List<CaptureScreen>();

        /// <exception cref="FormatException">JSON illisible, champ inconnu ou valeur incohérente.</exception>
        public static CaptureCatalog Parse(string json)
        {
            CaptureCatalog? catalog;
            try
            {
                catalog = JsonConvert.DeserializeObject<CaptureCatalog>(
                    json, new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error });
            }
            catch (JsonException exception)
            {
                throw new FormatException($"captures.json illisible : {exception.Message}", exception);
            }

            if (catalog == null)
            {
                throw new FormatException("captures.json est vide.");
            }

            catalog.Validate();
            return catalog;
        }

        /// <summary>
        /// Heure d'un éclairage, de 0 à 24 : midi pour « day », minuit pour « night », sinon « HH:MM ». Faux pour la
        /// capture neutre, sans heure, et pour un éclairage inconnu.
        /// </summary>
        public static bool TryGetHour(string lighting, out float hour)
        {
            string text = lighting == Day ? "12:00" : lighting == Night ? "00:00" : lighting;
            Match match = Regex.Match(text, "^([01][0-9]|2[0-3]):([0-5][0-9])$");
            hour = match.Success ? int.Parse(match.Groups[1].Value) + (int.Parse(match.Groups[2].Value) / 60f) : 0f;
            return match.Success;
        }

        private void Validate()
        {
            Require(Version == 1, $"version {Version} non gérée");
            Require(Scene.Length > 0, "scene manquante");
            Require(Views.Count > 0, "aucune vue");

            foreach (KeyValuePair<string, CaptureSky> sky in Skies)
            {
                Require(TryGetHour(sky.Key, out _), $"ciel {sky.Key} : heure inconnue");
                Require(sky.Value.IsValid, $"ciel {sky.Key} : 0 < shade < lit ≤ 1 attendu sur trois canaux");
            }

            var ids = new HashSet<string>();
            foreach (CaptureView view in Views)
            {
                string id = view.Id;
                Require(Regex.IsMatch(view.Id, "^[a-z0-9]+(-[a-z0-9]+)*$"), $"identifiant invalide : « {id} »");
                Require(ids.Add(view.Id), $"vue en double : {id}");
                Require(view.Center.SnappedToPixel().DistanceTo(view.Center) < 0.001f, $"{id} : centre hors pixel");
                Require(IsEvenPixels(view.Width) && IsEvenPixels(view.Height), $"{id} : taille hors pixel");
                Require(view.Lightings.Count > 0, $"{id} : aucun éclairage");
                foreach (string lighting in view.Lightings)
                {
                    bool timed = TryGetHour(lighting, out _);
                    Require(timed || lighting == Neutral, $"{id} : éclairage {lighting} inconnu");
                }

                // Toute mesure de lumière divise par la capture neutre.
                Require(view.Lightings.Contains(Neutral), $"{id} : la capture neutre est obligatoire");
                foreach (string lighting in view.Lightings.Where(l => l != Neutral))
                {
                    bool measured = Skies.ContainsKey(lighting) || view.Points.Any(p => p.Lighting == lighting);
                    Require(measured, $"{id} : ni ciel ni points pour juger {lighting}");
                }

                foreach (CapturePoint point in view.Points)
                {
                    ValidatePoint(view, point);
                }

                var witnessIds = new HashSet<string>();
                foreach (CaptureWitness witness in view.Witnesses)
                {
                    bool named = witness.Id.Length > 0 && witnessIds.Add(witness.Id);
                    Require(named, $"{id} : témoin sans nom ou en double");
                    Require(witness.Width > 0f && witness.Height > 0f, $"{id} : témoin {witness.Id} sans taille");
                    Require(view.Shows(witness), $"{id} : témoin {witness.Id} hors de l'image");
                }
            }

            foreach (CaptureScreen screen in Screens)
            {
                Require(Regex.IsMatch(screen.Id, "^[a-z0-9]+(-[a-z0-9]+)*$"), $"identifiant invalide : « {screen.Id} »");
                Require(ids.Add(screen.Id), $"écran en double : {screen.Id}");
                Require(TryGetHour(screen.Lighting, out _), $"{screen.Id} : heure {screen.Lighting} inconnue");
                Require(screen.Width > 0 && screen.Height > 0, $"{screen.Id} : taille d'écran invalide");
            }
        }

        private static void ValidatePoint(CaptureView view, CapturePoint point)
        {
            string name = $"{view.Id} : point {point.Id} ({point.Lighting})";
            Require(point.Id.Length > 0 && view.Points.Count(p => p.Id == point.Id && p.Lighting == point.Lighting) == 1,
                $"{name} sans nom ou en double");
            Require(point.Lighting != Neutral && view.Lightings.Contains(point.Lighting), $"{name} sans éclairage");
            Require(point.Radius >= 0 && view.Shows(point), $"{name} hors de l'image");
            Require(point.Color.Count == 3 && point.Color.All(c => c >= 0f && c <= 255f), $"{name} : couleur invalide");
            Require(point.Tolerance > 0f && point.Tolerance < MaxPointTolerance,
                $"{name} : tolérance hors de ]0 ; 0,1[");
            Require(point.Reason.Length > 0, $"{name} : raison manquante");
        }

        /// <summary>Nombre pair de pixels : les bords tombent alors juste, le centre étant calé.</summary>
        private static bool IsEvenPixels(float tiles)
        {
            float half = tiles * MapPosition.PixelsPerTile / 2f;
            return half > 0f && Math.Abs(half - Math.Round(half)) < 0.01;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new FormatException($"captures.json : {message}.");
            }
        }
    }

    /// <summary>Image centrée sur (<see cref="X"/>, <see cref="Row"/>), en tuiles ; l'écran du jeu par défaut.</summary>
    public sealed class CaptureView
    {
        public string Id { get; set; } = "";

        public string Title { get; set; } = "";

        public float X { get; set; }

        public float Row { get; set; }

        public float Width { get; set; } = (float)WorldCamera.ImageWidth / MapPosition.PixelsPerTile;

        public float Height { get; set; } = (float)WorldCamera.ImageHeight / MapPosition.PixelsPerTile;

        public List<string> Lightings { get; set; } = new List<string>();

        /// <summary>Ajoute monstres, PNJ et joueur, à leur position de départ.</summary>
        public bool Characters { get; set; }

        /// <summary>Ajoute une image décalée d'une fraction de pixel, pour vérifier que rien ne tremble.</summary>
        public bool Shake { get; set; }

        /// <summary>Ajoute une image neutre prise un peu plus tard, pour vérifier que les tuiles animées avancent.</summary>
        public bool Animated { get; set; }

        public List<CaptureWitness> Witnesses { get; set; } = new List<CaptureWitness>();

        /// <summary>Lampe mesurée de nuit.</summary>
        public CaptureLamp? Lamp { get; set; }

        /// <summary>Couleurs attendues. Un éclairage qui en a est jugé par elles seules, lampe exceptée.</summary>
        public List<CapturePoint> Points { get; set; } = new List<CapturePoint>();

        [JsonIgnore]
        public MapPosition Center => new MapPosition(X, Row);

        [JsonIgnore]
        public int PixelWidth => (int)Math.Round(Width * MapPosition.PixelsPerTile);

        [JsonIgnore]
        public int PixelHeight => (int)Math.Round(Height * MapPosition.PixelsPerTile);

        public bool Shows(CaptureWitness witness) =>
            Math.Abs(witness.X - X) + (witness.Width / 2f) <= Width / 2f
            && witness.Row >= Row - (Height / 2f)
            && witness.Row + witness.Height <= Row + (Height / 2f);

        public bool Shows(CapturePoint point)
        {
            float margin = (point.Radius + 1f) / MapPosition.PixelsPerTile;
            return Math.Abs(point.X - X) + margin <= Width / 2f && Math.Abs(point.Row - Row) + margin <= Height / 2f;
        }
    }

    /// <summary>
    /// Rectangle vertical uni qui tient lieu de personnage : pieds au centre du bas, taille en tuiles. Sa couleur,
    /// absente de l'art, rend mesurables son placement, ce qui le cache et son ombre.
    /// </summary>
    public sealed class CaptureWitness
    {
        public string Id { get; set; } = "";

        public float X { get; set; }

        public float Row { get; set; }

        public float Width { get; set; } = 1f;

        public float Height { get; set; } = 1.5f;

        /// <summary>Le sol alentour est plat et dégagé : la forme de l'ombre peut être mesurée.</summary>
        public bool MeasureShadow { get; set; }
    }

    /// <summary>
    /// Couleur attendue à un endroit de la carte. Elle vient de la courbe de lumière et de l'art, jamais d'une capture.
    /// </summary>
    public sealed class CapturePoint
    {
        public string Id { get; set; } = "";

        public string Lighting { get; set; } = "";

        public float X { get; set; }

        public float Row { get; set; }

        /// <summary>sRGB, de 0 à 255 : moyenne en linéaire du carré mesuré.</summary>
        public List<float> Color { get; set; } = new List<float>();

        /// <summary>Écart relatif de lumière admis sur chaque canal, en linéaire.</summary>
        public float Tolerance { get; set; }

        /// <summary>Ce que le point vérifie.</summary>
        public string Reason { get; set; } = "";

        /// <summary>Demi-côté du carré mesuré, en pixels.</summary>
        public int Radius { get; set; } = 3;
    }

    /// <summary>Lumière linéaire, par canal, reçue au soleil ou à la lune, et à l'ombre.</summary>
    public sealed class CaptureSky
    {
        public List<float> Lit { get; set; } = new List<float>();

        public List<float> Shade { get; set; } = new List<float>();

        [JsonIgnore]
        public bool IsValid => Lit.Count == 3 && Shade.Count == 3
            && Enumerable.Range(0, 3).All(i => Shade[i] > 0f && Shade[i] < Lit[i] && Lit[i] <= 1f);
    }

    /// <summary>Écran du jeu en marche, le joueur debout à (<see cref="X"/>, <see cref="Row"/>), en tuiles.</summary>
    public sealed class CaptureScreen
    {
        public string Id { get; set; } = "";

        public string Title { get; set; } = "";

        public float X { get; set; }

        public float Row { get; set; }

        /// <summary>Heure, au format de <see cref="CaptureView.Lightings"/>.</summary>
        public string Lighting { get; set; } = CaptureCatalog.Day;

        /// <summary>« inventory » ou « pause », ouvert par-dessus le jeu ; vide pour le jeu seul.</summary>
        public string Open { get; set; } = "";

        /// <summary>Taille de l'écran du joueur, en pixels.</summary>
        public int Width { get; set; } = 1920;

        public int Height { get; set; } = 1080;
    }

    public sealed class CaptureLamp
    {
        public float X { get; set; }

        public float Row { get; set; }
    }
}
