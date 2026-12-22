using System;
using RpgEmpire.Editor.Map;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Build
{
    /// <summary>Dépend des fichiers Tiled comme la carte, en bien plus court. Son texte change à chaque import.</summary>
    [ScriptedImporter(1, Extension)]
    public sealed class TiledProbeImporter : ScriptedImporter
    {
        public const string Extension = "tiledprobe";

        public override void OnImportAsset(AssetImportContext context)
        {
            var text = new TextAsset(Guid.NewGuid().ToString());
            context.AddObjectToAsset("text", text);
            context.SetMainObject(text);
            context.DependsOnCustomDependency(TiledSources.Dependency);
        }
    }
}
