using RpgEmpire.Runtime.Animation;
using UnityEngine;

namespace RpgEmpire.Tests.PlayMode.Player
{
    internal static class TestSprites
    {
        /// <summary>Sprite d'une seule case de 32 px, origine au milieu, avec le seul clip de repos.</summary>
        public static CharacterSpriteAsset Create(Material material, bool flat)
        {
            var cell = new[] { Vector2Int.zero };
            var idle = new CharacterSpriteAsset.ClipData
            {
                id = ClipIds.Idle,
                loop = true,
                durations = new[] { 1f },
                layerRows = new[] { 0 },
                down = cell,
                up = cell,
                left = cell,
                right = cell,
            };
            CharacterSpriteAsset asset = ScriptableObject.CreateInstance<CharacterSpriteAsset>();
            asset.SetData(
                "test", material, new Vector2Int(32, 32), Vector2.one, 1f / 48f, new Vector2(16f, 16f), Vector2.zero, 0f,
                false, flat, true, new[] { idle });
            return asset;
        }
    }
}
