using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using RpgEmpire.Domain.Lighting;
using UnityEngine;

namespace RpgEmpire.Runtime.Lighting
{
    /// <summary>
    /// Réserve fixe de lumières ponctuelles, affectées aux sources de la carte dont le halo touche ou approche l'image.
    /// Demande le rendu Forward+ (au-delà de 8 lumières par objet) et les ombres des lumières additionnelles.
    /// </summary>
    public sealed class PointLightPool : MonoBehaviour
    {
        // Des constantes, et non des champs : une scène enregistrée garderait l'ancienne valeur pour toujours.

        /// <summary>38 halos au plus touchent l'image ; le reste s'allume d'avance, hors de l'image.</summary>
        public const int MaxLights = 64;

        /// <summary>6 faces redessinées par ombre. À 3, URP passe chaque face de 512 à 256 pixels, d'un coup.</summary>
        public const int MaxShadows = 2;

        public const float FadeSeconds = 0.6f;

        /// <summary>
        /// Distance, en unités, en dessous de laquelle un objet ne projette pas l'ombre de la lampe. La lumière est à
        /// moins d'une case de sa source : sans cela, le poteau et la lanterne se dessinent en grand sur le sol.
        /// </summary>
        public const float ShadowNearPlane = 1f;

        private const float ShadowStrength = 0.8f;

        /// <summary>Au-delà de ce saut de caméra, en tuiles, la réserve est replacée sans fondu.</summary>
        private const float TeleportDistance = 12f;

        /// <summary>
        /// Au-delà de ce saut du facteur de nuit, 15 fois ce qu'une image peut lui ajouter, l'heure a changé d'un coup :
        /// partie chargée ou jour permanent quitté. La réserve est replacée sans fondu, comme le ciel.
        /// </summary>
        private const float NightJump = 0.05f;

        [SerializeField, Tooltip("Data/lights.json")]
        private TextAsset lightsJson;

        [SerializeField]
        private SunController sun;

        [SerializeField]
        private Camera viewCamera;

        private Func<float, float, float> _groundHeightAt = (x, row) => 0f;
        private IReadOnlyList<PointLightDefinition> _definitions;
        private Color[] _colors;
        private LightBudget _budget;
        private Light[] _lights;
        private int[] _boundIndices;
        private Vector2 _lastCenter;
        private float _lastNight;
        private double _time;

        /// <summary>Sources de la carte. Vide tant que la réserve n'est pas prête.</summary>
        public IReadOnlyList<PointLightDefinition> Lights => _definitions ?? Array.Empty<PointLightDefinition>();

        /// <summary>Lampe allumée par un emplacement de la réserve, pour l'affichage de debug.</summary>
        /// <param name="index">De 0 à <see cref="MaxLights"/> exclu.</param>
        /// <returns>Faux si l'emplacement est libre ou si la réserve n'est pas prête.</returns>
        public bool TryGetLamp(
            int index,
            [NotNullWhen(true)] out PointLightDefinition? definition,
            out LightSlot slot,
            [NotNullWhen(true)] out Light? lamp)
        {
            slot = _budget?.GetSlot(index) ?? LightSlot.Empty;
            definition = slot.IsEmpty ? null : _definitions[slot.LightIndex];
            lamp = slot.IsEmpty ? null : _lights[index];
            return !slot.IsEmpty;
        }

        /// <summary>Donne la hauteur du sol à une position (x, ligne) de la carte. Sans elle, le sol est à 0 partout.</summary>
        public void Bind(Func<float, float, float> groundHeightAt)
        {
            _groundHeightAt = groundHeightAt ?? throw new ArgumentNullException(nameof(groundHeightAt));
            if (_budget != null)
            {
                Array.Fill(_boundIndices, -1);
                Apply(sun.NightFactor);
            }
        }

        /// <summary>
        /// Place la réserve autour d'un point (x, ligne) de la carte, sans fondu ni scintillement. Marche hors mode
        /// Play, pour les captures : l'heure est celle de l'horloge donnée au SunController.
        /// </summary>
        public void Show(float x, float row)
        {
            if (_budget == null && !Prepare())
            {
                return;
            }

            _lastCenter = new Vector2(x, row);
            var night = sun.NightFactor;
            _lastNight = night;
            _budget.Snap(x, row, night);
            Apply(night, steady: true);
        }

        private void Awake()
        {
            if (_budget == null)
            {
                enabled = Prepare();
            }
        }

        private bool Prepare()
        {
            if (lightsJson == null || sun == null || viewCamera == null)
            {
                Debug.LogError("PointLightPool : lightsJson, sun et viewCamera doivent être renseignés.", this);
                return false;
            }

            _definitions = LightCatalogParser.Parse(lightsJson.text);
            _colors = new Color[_definitions.Count];
            for (var i = 0; i < _colors.Length; i++)
            {
                if (!ColorUtility.TryParseHtmlString(_definitions[i].Kind.Color, out _colors[i]))
                {
                    Debug.LogError($"Couleur illisible pour {_definitions[i].Id}.", this);
                    _colors[i] = Color.white;
                }
            }

            _budget = new LightBudget(_definitions, MaxLights, MaxShadows, FadeSeconds);
            _lights = new Light[MaxLights];
            _boundIndices = new int[MaxLights];
            for (var i = 0; i < MaxLights; i++)
            {
                _lights[i] = CreateLight(i);
                _boundIndices[i] = -1;
            }

            return true;
        }

        private void Start() => Snap();

        // Après le déplacement de la caméra.
        private void LateUpdate()
        {
            _time += Time.deltaTime;
            var center = ScreenCenter();
            var night = sun.NightFactor;
            if ((center - _lastCenter).sqrMagnitude > TeleportDistance * TeleportDistance
                || Math.Abs(night - _lastNight) > NightJump)
            {
                Snap();
                return;
            }

            _lastCenter = center;
            _lastNight = night;
            _budget.Tick(center.x, center.y, night, Time.deltaTime);
            Apply(night);
        }

        /// <summary>Replace la réserve sans fondu, après un chargement, une téléportation ou un saut de l'heure.</summary>
        public void Snap()
        {
            if (_budget != null)
            {
                var center = ScreenCenter();
                Show(center.x, center.y);
            }
        }

        private void Apply(float night, bool steady = false)
        {
            for (var i = 0; i < _lights.Length; i++)
            {
                var slot = _budget.GetSlot(i);
                var target = _lights[i];
                if (slot.IsEmpty)
                {
                    SetEnabled(target, false);
                    continue;
                }

                var definition = _definitions[slot.LightIndex];
                var kind = definition.Kind;
                if (_boundIndices[i] != slot.LightIndex)
                {
                    _boundIndices[i] = slot.LightIndex;
                    var (x, height, depth) = definition.PositionAbove(
                        _groundHeightAt(definition.X, definition.GroundRow));
                    target.transform.position = new Vector3(x, height, depth);
                    target.color = _colors[slot.LightIndex];
                    target.range = kind.Range;
                }

                var flicker = steady
                    ? 1f
                    : Flicker.Evaluate(_time, definition.Seed, kind.FlickerAmplitude, kind.FlickerSpeed);
                var intensity = definition.Intensity * kind.Weight(night) * slot.Fade * flicker;
                target.intensity = intensity;
                SetEnabled(target, intensity > 0.001f);

                var shadows = slot.Shadow > 0f ? LightShadows.Hard : LightShadows.None;
                if (target.shadows != shadows)
                {
                    target.shadows = shadows;
                }

                if (shadows != LightShadows.None)
                {
                    target.shadowStrength = slot.Shadow * ShadowStrength;
                }
            }
        }

        private Light CreateLight(int index)
        {
            var child = new GameObject("PointLight " + index);
            if (!Application.isPlaying)
            {
                child.hideFlags = HideFlags.DontSave;
            }

            child.transform.SetParent(transform, false);
            var created = child.AddComponent<Light>();
            created.type = LightType.Point;
            created.shadows = LightShadows.None;
            created.shadowNearPlane = ShadowNearPlane;
            created.enabled = false;
            return created;
        }

        private static void SetEnabled(Light target, bool value)
        {
            if (target.enabled != value)
            {
                target.enabled = value;
            }
        }

        // Point du sol visé par la caméra : à hauteur 0, y_écran = z.
        private Vector2 ScreenCenter()
        {
            var view = viewCamera.transform;
            var position = view.position;
            var forward = view.forward;
            var distance = forward.y < -0.001f ? position.y / -forward.y : 0f;
            return new Vector2(position.x + forward.x * distance, position.z + forward.z * distance);
        }
    }
}
