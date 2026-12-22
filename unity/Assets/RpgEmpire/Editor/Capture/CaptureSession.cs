using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Lighting;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace RpgEmpire.Editor.Capture
{
    /// <summary>
    /// Ouvre la scène et rend les vues à 48 pixels par tuile, sans entrer en mode Play. Rien n'est enregistré :
    /// l'éclairage et les matériaux ne sont modifiés qu'en mémoire.
    /// </summary>
    public sealed class CaptureSession : IDisposable
    {
        /// <summary>Déplacement de l'image « shake », en pixels. La fraction doit disparaître au calage.</summary>
        public static readonly Vector2 ShakeOffset = new Vector2(7.3f, 3.3f);

        /// <summary>
        /// Secondes entre une image et son image « later » : 7 images d'une animation à 100 ms, 1 ou 2 à 400 ms. Aucune
        /// animation de la carte ne revient à la même image après 7 pas, contrairement à 6 ou 8. Hors du mode Play,
        /// URP fait avancer les shaders avec le temps réel.
        /// </summary>
        private const double AnimationGapSeconds = 0.7;

        /// <summary>Couleur vue là où il manque de la géométrie, absente de l'art.</summary>
        private static readonly Color HoleColor = Color.magenta;

        private static readonly Color WitnessColor = Color.green;

        private const string LinearIntensityMessage =
            "m_LightsUseLinearIntensity vaut 0 dans ProjectSettings/GraphicsSettings.asset : les images seraient trop "
            + "sombres au soleil. Le passer à 1.";

        private static readonly int ShimmerStrength = Shader.PropertyToID("_ShimmerStrength");
        private static readonly int FogParams = Shader.PropertyToID("_RpgFogParams");
        private static readonly int NightFactor = Shader.PropertyToID("_RpgNightFactor");
        // L'éclairage que le jeu applique à chaque heure.
        private static readonly DayNightCurve Curve = new DayNightCurve(WorldLighting.Ambient);

        private readonly bool _asyncCompilation = ShaderUtil.allowAsyncCompilation;
        private readonly Dictionary<Material, float> _shimmers = new Dictionary<Material, float>();
        private readonly List<Object> _created = new List<Object>();
        private readonly List<Light> _switchedOff = new List<Light>();
        private readonly Light _sun;
        private readonly Camera _camera;

        /// <exception cref="InvalidOperationException">Réglage du projet qui fausserait la lumière.</exception>
        public CaptureSession(CaptureCatalog catalog)
        {
            string settings = Path.Combine(Application.dataPath, "../ProjectSettings/GraphicsSettings.asset");
            if (!UsesLinearIntensity(File.ReadAllText(settings)))
            {
                throw new InvalidOperationException(LinearIntensityMessage);
            }

            EditorSceneManager.OpenScene(catalog.Scene, OpenSceneMode.Single);
            foreach (string path in catalog.Content)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    throw new InvalidOperationException($"Prefab introuvable : {path}.");
                }

                Object.Instantiate(prefab).name = prefab.name;
            }

            // Une variante de shader pas encore compilée s'afficherait en cyan.
            ShaderUtil.allowAsyncCompilation = false;

            _sun = Create("Capture Sun").AddComponent<Light>();
            _camera = CreateCamera();
        }

        /// <summary>Vrai si GraphicsSettings.asset, tel qu'enregistré dans le projet, active l'intensité linéaire.</summary>
        public static bool UsesLinearIntensity(string graphicsSettings) =>
            Regex.IsMatch(graphicsSettings, @"^\s*m_LightsUseLinearIntensity: 1\s*$", RegexOptions.Multiline);

        /// <summary>
        /// Appelé avant chaque éclairage de chaque vue, pour ce qui n'existe qu'en mode Play : charger la carte,
        /// allumer les lampes à l'heure de <see cref="CaptureCatalog.TryGetHour"/>, renseigner <see cref="Ground"/>. Les
        /// personnages ne sont attendus que si <see cref="CaptureView.Characters"/> est vrai. Soleil, ambiante et brouillard sont réglés ensuite, à cette même
        /// heure, qui n'avance pas. S'abonner depuis un [InitializeOnLoadMethod].
        /// </summary>
        public static event Action<CaptureView, string>? Preparing;

        /// <summary>Relief de la carte, à renseigner dans <see cref="Preparing"/> : les témoins s'y posent.</summary>
        public static IGroundHeight? Ground { get; set; }

        /// <summary>Temps de jeu de chaque image, en secondes : celui que lisent les tuiles animées.</summary>
        public Dictionary<string, double> Times { get; } = new Dictionary<string, double>();

        /// <summary>Rend toutes les images d'une vue et renvoie les fichiers écrits.</summary>
        public IReadOnlyList<string> Capture(CaptureView view, string folder)
        {
            var files = new List<string>();
            foreach (string lighting in view.Lightings)
            {
                PrepareScene(view, lighting);
                ApplyLighting(lighting);
                string name = $"{view.Id}_{lighting.Replace(':', 'h')}";

                // La capture neutre est comparée à la carte 2D : les témoins vont dans une image à part.
                if (lighting == CaptureCatalog.Neutral)
                {
                    RenderShots(view, folder, name, files, view.Shake);
                    if (view.Animated)
                    {
                        double elapsed = Time.realtimeSinceStartupAsDouble - Times[files[0]];
                        Thread.Sleep(TimeSpan.FromSeconds(Math.Max(0, AnimationGapSeconds - elapsed)));
                        files.Add(Render(view, view.Center, folder, $"{name}_later"));
                    }

                    name = $"{view.Id}_witness";
                    if (view.Witnesses.Count == 0)
                    {
                        continue;
                    }
                }

                GameObject[] witnesses = view.Witnesses.Select(CreateWitness).ToArray();
                try
                {
                    RenderShots(view, folder, name, files, view.Shake && lighting != CaptureCatalog.Neutral);
                }
                finally
                {
                    foreach (GameObject witness in witnesses)
                    {
                        Object.DestroyImmediate(witness);
                    }
                }
            }

            return files;
        }

        public void Dispose()
        {
            foreach (KeyValuePair<Material, float> shimmer in _shimmers)
            {
                shimmer.Key.SetFloat(ShimmerStrength, shimmer.Value);
            }

            ShaderUtil.allowAsyncCompilation = _asyncCompilation;
            foreach (Object created in _created)
            {
                Object.DestroyImmediate(created);
            }
        }

        /// <summary>Le contenu peut arriver ou changer à chaque appel : la scène est relue à chaque fois.</summary>
        private void PrepareScene(CaptureView view, string lighting)
        {
            foreach (Light light in _switchedOff.Where(l => l != null))
            {
                light.enabled = true;
            }

            _switchedOff.Clear();
            Preparing?.Invoke(view, lighting);

            Renderer[] renderers =
                Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled).ToArray();
            if (renderers.Length == 0)
            {
                throw new InvalidOperationException(
                    "Rien à capturer : charger la carte dans CaptureSession.Preparing ou « content ».");
            }

            foreach (Material material in renderers.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct())
            {
                // Une image importée en cubemap s'affiche unie, sans erreur dans le journal.
                Texture? cubemap = material.GetTexturePropertyNameIDs().Select(material.GetTexture)
                    .FirstOrDefault(t => t != null && t.dimension == TextureDimension.Cube);
                if (cubemap != null)
                {
                    throw new InvalidOperationException(
                        $"{cubemap.name}, texture de {material.name}, est importée en cubemap.");
                }

                // Le scintillement de l'eau est aléatoire : aucune comparaison possible.
                if (material.HasProperty(ShimmerStrength))
                {
                    _shimmers.TryAdd(material, material.GetFloat(ShimmerStrength));
                    material.SetFloat(ShimmerStrength, 0f);
                }
            }

            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                bool unwanted = light.type == LightType.Directional || lighting == CaptureCatalog.Neutral;
                if (light != _sun && light.enabled && unwanted)
                {
                    light.enabled = false;
                    _switchedOff.Add(light);
                }
            }
        }

        private void ApplyLighting(string lighting)
        {
            // URP règle aussi cette valeur en mémoire : on vérifie ce qui sert vraiment au rendu.
            if (!GraphicsSettings.lightsUseLinearIntensity)
            {
                throw new InvalidOperationException(LinearIntensityMessage);
            }

            RenderSettings.fog = false;
            Shader.SetGlobalVector(FogParams, Vector4.zero);
            WorldLighting.Apply(_sun);
            _sun.enabled = CaptureCatalog.TryGetHour(lighting, out float hour);
            if (!_sun.enabled)
            {
                Shader.SetGlobalFloat(NightFactor, 0f);
                RenderSettings.ambientLight = Color.white;
                return;
            }

            SkyLighting sky = Curve.Evaluate(hour / 24f);
            Shader.SetGlobalFloat(NightFactor, sky.NightFactor);
            _sun.color = FromLinear(sky.SunColor);
            _sun.intensity = sky.SunIntensity;
            RenderSettings.ambientLight = FromLinear(sky.Ambient);
        }

        // Unity attend des couleurs sRGB.
        private static Color FromLinear(LightColor color) => new Color(color.R, color.G, color.B).gamma;

        /// <summary>
        /// Rectangle debout, origine au sol, aux pieds, avec le shader des personnages : même tri, même ombre.
        /// </summary>
        private GameObject CreateWitness(CaptureWitness witness)
        {
            IGroundHeight ground = Ground ?? throw new InvalidOperationException(
                "Hauteur du sol inconnue : renseigner CaptureSession.Ground dans Preparing.");
            Shader shader = Shader.Find("RpgEmpire/Character");
            if (shader == null)
            {
                throw new InvalidOperationException("Shader RpgEmpire/Character absent du projet.");
            }

            float side = witness.Width / 2f;
            Mesh mesh = Track(new Mesh());
            mesh.vertices = new[]
            {
                new Vector3(-side, 0f), new Vector3(-side, witness.Height), new Vector3(side, witness.Height),
                new Vector3(side, 0f),
            };
            mesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };

            Material material = Track(new Material(shader));
            material.SetColor("_BaseColor", WitnessColor);

            var created = new GameObject($"Witness {witness.Id}");
            var feet = new MapPosition(witness.X, witness.Row);
            created.transform.position = WorldProjection.ToWorld(feet, ground.HeightAt(feet));
            created.AddComponent<MeshFilter>().sharedMesh = mesh;
            created.AddComponent<MeshRenderer>().sharedMaterial = material;
            return created;
        }

        private void RenderShots(CaptureView view, string folder, string name, List<string> files, bool shake)
        {
            files.Add(Render(view, view.Center, folder, name));
            if (shake)
            {
                var moved = new MapPosition(
                    view.X + (ShakeOffset.x / MapPosition.PixelsPerTile),
                    view.Row + (ShakeOffset.y / MapPosition.PixelsPerTile));
                files.Add(Render(view, moved, folder, $"{name}_shake"));
            }
        }

        private string Render(CaptureView view, MapPosition center, string folder, string name)
        {
            RenderTexture image = RenderTexture.GetTemporary(
                view.PixelWidth, view.PixelHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var copy = new Texture2D(image.width, image.height, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                WorldProjection.Configure(_camera, image.width, image.height);
                _camera.transform.position = WorldProjection.CameraPosition(center.SnappedToPixel());
                _camera.targetTexture = image;
                double time = Time.realtimeSinceStartupAsDouble;
                _camera.Render();

                RenderTexture.active = image;
                copy.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
                copy.Apply();
                string file = $"{name}.png";
                File.WriteAllBytes(Path.Combine(folder, file), copy.EncodeToPNG());
                Times[file] = Math.Round(time, 3);
                return file;
            }
            finally
            {
                RenderTexture.active = previous;
                _camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(image);
                Object.DestroyImmediate(copy);
            }
        }

        private Camera CreateCamera()
        {
            var camera = Create("Capture Camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = HoleColor;
            camera.allowMSAA = false;
            camera.allowHDR = false;
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            return camera;
        }

        private GameObject Create(string name) => Track(new GameObject(name));

        private T Track<T>(T created)
            where T : Object
        {
            _created.Add(created);
            return created;
        }
    }
}
