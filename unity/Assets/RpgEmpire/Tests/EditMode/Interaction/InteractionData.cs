#nullable enable

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Editor.Sprites;
using RpgEmpire.Runtime.Interaction;

namespace RpgEmpire.Tests.EditMode.Interaction
{
    /// <summary>Vraies données des interactions, lues sans l'éditeur.</summary>
    internal static class InteractionData
    {
        public static List<NpcDefinition> LoadNpcs() =>
            JsonConvert.DeserializeObject<NpcFile>(Read("npcs.json"))!.Npcs;

        public static List<DialogueDefinition> LoadDialogues() =>
            JsonConvert.DeserializeObject<DialogueFile>(Read("dialogues.json"))!.Dialogues;

        public static HerbPatches LoadHerbs() => new HerbPatches(JObject.Parse(Read("herbs.json"))["herbs"]!.Select(
            herb => new HerbSpot(herb.Value<string>("id")!, new MapPosition(herb.Value<float>("x"), herb.Value<float>("l")))));

        public static CharacterEntry LoadSprite(string id) =>
            SpriteCatalog.Parse(Read("animations.json")).Characters.Single(sprite => sprite.Id == id);

        private static string Read(string file) =>
            File.ReadAllText(Path.Combine(SourceFolder(), "../../../Data", file));

        private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
    }
}
