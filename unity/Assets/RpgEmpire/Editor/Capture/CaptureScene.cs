using System;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Lighting;
using RpgEmpire.Editor.Map;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Lighting;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RpgEmpire.Editor.Capture
{
    /// <summary>
    /// Donne à <see cref="CaptureSession"/> ce que le jeu ne crée qu'en mode Play : le décor, le relief, les lampes et,
    /// pour les vues qui en demandent, les personnages.
    /// </summary>
    public static class CaptureScene
    {
        // Détruits avec la scène : la session de capture suivante recrée les siens.
        private static GameObject? _decor;
        private static GameObject? _characters;
        private static IWorldMap? _map;

        /// <exception cref="InvalidOperationException">La carte, le soleil ou les lampes manquent.</exception>
        public static void Prepare(CaptureView view, string lighting)
        {
            if (_decor == null)
            {
                CreateDecor();
            }

            if (view.Characters && _characters == null)
            {
                _characters = CaptureCharacters.Create(_map!);
            }

            if (_characters != null)
            {
                _characters.SetActive(view.Characters);
            }

            // En neutre, la session éteint elle-même les lampes.
            if (CaptureCatalog.TryGetHour(lighting, out float hour))
            {
                IGroundHeight ground = CaptureSession.Ground!;
                Find<SunController>().Bind(new GameClock(startHour: hour));
                PointLightPool lamps = Find<PointLightPool>();
                lamps.Bind((x, row) => ground.HeightAt(new MapPosition(x, row)));
                lamps.Show(view.X, view.Row);
            }
        }

        [InitializeOnLoadMethod]
        private static void Register() => CaptureSession.Preparing += Prepare;

        private static void CreateDecor()
        {
            // Une Library copiée d'un autre dossier peut garder l'import d'une carte plus ancienne.
            AssetDatabase.ImportAsset(WorldMapImporter.AssetPath, ImportAssetOptions.ForceUpdate);
            WorldMapAsset asset = AssetDatabase.LoadAssetAtPath<WorldMapAsset>(WorldMapImporter.AssetPath);
            if (asset == null)
            {
                throw new InvalidOperationException($"Carte absente ou non importée : {WorldMapImporter.AssetPath}.");
            }

            var map = new ImportedWorldMap(asset.Objects.text, asset.Ground.bytes, asset.Meshes);
            _map = map;
            CaptureSession.Ground = map.Ground;
            _decor = new GameObject("Capture Decor");
            map.CreateDecor(_decor.transform, null);
            Debug.Log($"[capture] Carte importée : {asset.Meshes.Count} maillages.");
        }

        private static T Find<T>()
            where T : Component
        {
            T found = Object.FindAnyObjectByType<T>();
            return found != null
                ? found
                : throw new InvalidOperationException(
                    $"{typeof(T).Name} absent de la scène : la remplir avec tools/remplir-scene.ps1.");
        }
    }
}
