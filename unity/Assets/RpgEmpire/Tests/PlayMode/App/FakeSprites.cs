using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using RpgEmpire.Runtime.Animation;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.App
{
    /// <summary>
    /// Sprites sans image, construits depuis animations.json : mêmes identifiants, clips, durées et pieds que dans le
    /// jeu. Un clip ajouté au jeu y arrive donc tout seul.
    /// </summary>
    internal static class FakeSprites
    {
        /// <param name="material">Matériau de tous les sprites ; il reste à l'appelant.</param>
        public static CharacterSpriteLibrary CreateLibrary(Material material)
        {
            CharacterSpriteLibrary library = ScriptableObject.CreateInstance<CharacterSpriteLibrary>();
            library.SetData(JObject.Parse(ProjectData.Read("animations"))["characters"]!
                .Select(character => Create(character, material))
                .ToArray());
            return library;
        }

        public static void Destroy(CharacterSpriteLibrary library)
        {
            foreach (CharacterSpriteAsset sprite in library.Characters)
            {
                Object.Destroy(sprite);
            }

            Object.Destroy(library);
        }

        private static CharacterSpriteAsset Create(JToken character, Material material)
        {
            float[] feet = character["feetOffset"]!.ToObject<float[]>()!;
            CharacterSpriteAsset sprite = ScriptableObject.CreateInstance<CharacterSpriteAsset>();
            sprite.SetData(
                character.Value<string>("id")!, material, new Vector2Int(32, 32), Vector2.one, 1f / 48f,
                new Vector2(16f, 0f), new Vector2(feet[0], feet[1]), 1f, character.Value<bool>("restartOnTurn"), false,
                true, character["clips"]!.Select(CreateClip).ToArray());
            return sprite;
        }

        private static CharacterSpriteAsset.ClipData CreateClip(JToken clip) => new CharacterSpriteAsset.ClipData
        {
            id = clip.Value<string>("id")!,
            loop = clip.Value<bool>("loop"),
            durations = clip["durations"]!.ToObject<float[]>()!,
            layerRows = new[] { 0 },
            down = CreateCells(clip, "down"),
            up = CreateCells(clip, "up"),
            left = CreateCells(clip, "left"),
            right = CreateCells(clip, "right"),
        };

        /// <summary>Toujours la même case : seul compte le nombre d'images de cette orientation.</summary>
        private static Vector2Int[] CreateCells(JToken clip, string direction) =>
            clip["frames"]![direction]?.Select(_ => Vector2Int.zero).ToArray() ?? Array.Empty<Vector2Int>();
    }
}
