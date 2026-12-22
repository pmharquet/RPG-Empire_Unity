using System;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.Lighting;
using RpgEmpire.Runtime.World;
using UnityEngine;

namespace RpgEmpire.Runtime.App
{
    /// <summary>Ce que la scène fournit au monde : il s'en sert mais ne le détruit pas.</summary>
    [Serializable]
    public sealed class WorldScene
    {
        [SerializeField] private WorldCamera _camera = null!;
        [SerializeField] private SunController _sun = null!;
        [SerializeField] private CharacterSpriteLibrary _sprites = null!;

        [Tooltip("Matériau RpgEmpire/GroundShadow.")]
        [SerializeField] private Material _shadow = null!;

        [Tooltip("Non éclairé, avec découpe alpha : health-bar.png.")]
        [SerializeField] private Material _healthFrame = null!;

        [Tooltip("Non éclairé : health-bar-fill.png.")]
        [SerializeField] private Material _healthGauge = null!;

        [Tooltip("Nom de la touche dans l'invite au-dessus des PNJ.")]
        [SerializeField] private Font _promptFont = null!;

        public WorldScene(
            WorldCamera camera,
            SunController sun,
            CharacterSpriteLibrary sprites,
            Material shadow,
            Material healthFrame,
            Material healthGauge,
            Font promptFont)
        {
            _camera = camera;
            _sun = sun;
            _sprites = sprites;
            _shadow = shadow;
            _healthFrame = healthFrame;
            _healthGauge = healthGauge;
            _promptFont = promptFont;
        }

        public WorldCamera Camera => _camera;

        public SunController Sun => _sun;

        public CharacterSpriteLibrary Sprites => _sprites;

        public Material Shadow => _shadow;

        public Material HealthFrame => _healthFrame;

        public Material HealthGauge => _healthGauge;

        public Font PromptFont => _promptFont;
    }
}
