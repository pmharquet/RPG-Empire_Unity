using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using RpgEmpire.Editor.Map;
using RpgEmpire.Editor.Sprites;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Audio;
using RpgEmpire.Runtime.Data;
using RpgEmpire.Runtime.Diagnostics;
using RpgEmpire.Runtime.Lighting;
using RpgEmpire.Runtime.UI;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Hud;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Runtime.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RpgEmpire.Editor.Scenes
{
    /// <summary>
    /// Remplit Bootstrap.unity : ajoute les composants absents et relie chaque champ à son fichier ou à son composant.
    /// Relançable sans doublon. En ligne de commande : unity/tools/remplir-scene.ps1.
    /// </summary>
    public static class BootstrapScene
    {
        public const string ScenePath = "Assets/Scenes/Bootstrap.unity";

        private const string Root = "Assets/RpgEmpire/";
        private const string Ui = Root + "Content/UI/";
        private const string World = Root + "Content/World/";
        private const string Data = Root + "Data/";

        /// <summary>Composants attendus et objet de la scène qui les porte.</summary>
        private static readonly (Type Component, string Owner)[] Components =
        {
            (typeof(SunController), "Sun"),
            (typeof(UiHost), "Game Screen"),
            (typeof(HudController), "Game Screen"),
            (typeof(WindowsRoot), "Game Screen"),
            (typeof(MenusRoot), "Game Screen"),
            (typeof(PointLightPool), "Bootstrap"),
            (typeof(AudioRoot), "Bootstrap"),
            (typeof(SaveRoot), "Bootstrap"),
            (typeof(DebugRoot), "Bootstrap")
        };

        /// <summary>Fichiers seuls de leur type : ils vont à tout champ de ce type, quel que soit son nom.</summary>
        private static readonly Dictionary<Type, string> FilesByType = new Dictionary<Type, string>
        {
            [typeof(WorldMapAsset)] = WorldMapImporter.AssetPath,
            [typeof(CharacterSpriteLibrary)] = CharacterSpriteImporter.LibraryPath,
            [typeof(AudioClipCatalog)] = Root + "Content/Audio/AudioClips.asset"
        };

        private static readonly Dictionary<(Type Owner, string Field), string> FilesByField =
            new Dictionary<(Type Owner, string Field), string>
            {
                [(typeof(GameBootstrap), "_audioTable")] = Data + "audio.json",
                [(typeof(GameBootstrap), "_inputActions")] = Root + "Runtime/Input/RpgEmpire.inputactions",
                [(typeof(GameDataAssets), "_items")] = Data + "items.json",
                [(typeof(GameDataAssets), "_shop")] = Data + "shop.json",
                [(typeof(GameDataAssets), "_quests")] = Data + "quests.json",
                [(typeof(GameDataAssets), "_newGame")] = Data + "new-game.json",
                [(typeof(GameDataAssets), "_npcs")] = Data + "npcs.json",
                [(typeof(GameDataAssets), "_monsters")] = Data + "monsters.json",
                [(typeof(GameDataAssets), "_herbs")] = Data + "herbs.json",
                [(typeof(GameDataAssets), "_dialogues")] = Data + "dialogues.json",
                [(typeof(GameDataAssets), "_weapons")] = Data + "weapons.json",
                [(typeof(WorldScene), "_shadow")] = World + "ground-shadow.mat",
                [(typeof(WorldScene), "_healthFrame")] = World + "monster-health-frame.mat",
                [(typeof(WorldScene), "_healthGauge")] = World + "monster-health-gauge.mat",
                [(typeof(WorldScene), "_promptFont")] = Ui + "Common/Fonts/RpgEmpireSans-Regular.ttf",
                [(typeof(HudController), "_hudTemplate")] = Ui + "Hud/Hud.uxml",
                [(typeof(WindowsRoot), "_inventory")] = Ui + "Inventory/InventoryScreen.uxml",
                [(typeof(WindowsRoot), "_shop")] = Ui + "Shop/ShopScreen.uxml",
                [(typeof(WindowsRoot), "_questBoard")] = Ui + "Quests/QuestBoard.uxml",
                [(typeof(WindowsRoot), "_questJournal")] = Ui + "Quests/QuestJournal.uxml",
                [(typeof(WindowsRoot), "_dialogue")] = Ui + "Dialogue/Dialogue.uxml",
                [(typeof(MenusRoot), "_template")] = Ui + "Menus/Menus.uxml",
                [(typeof(MenusRoot), "_optionsTemplate")] = Ui + "Options/Options.uxml",
                [(typeof(MenusRoot), "_leaveConfirmationTemplate")] = Ui + "Menus/LeaveConfirmation.uxml",
                [(typeof(MenusRoot), "_introVideo")] = Ui + "Menus/intro.mp4",
                [(typeof(PointLightPool), "lightsJson")] = Data + "lights.json",
                [(typeof(DebugRoot), "_lineShader")] = Root + "Runtime/Diagnostics/DebugLines.shader"
            };

        /// <summary>Objets à choisir quand la scène a plusieurs composants du type voulu.</summary>
        private static readonly Dictionary<(Type Owner, string Field), string> ObjectsByField =
            new Dictionary<(Type Owner, string Field), string>
            {
                [(typeof(PointLightPool), "viewCamera")] = "World Camera"
            };

        /// <summary>Remplit la scène et l'enregistre, ou lève une exception et laisse le fichier intact.</summary>
        [MenuItem("RPG Empire/Remplir la scène")]
        public static void FillAndSave()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            IReadOnlyList<string> problems = Fill(scene);
            if (problems.Count > 0)
            {
                foreach (string problem in problems)
                {
                    Debug.LogError("[scene] " + problem);
                }

                throw new InvalidOperationException($"{ScenePath} : {problems.Count} problème(s), rien n'est enregistré.");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
            {
                throw new IOException($"Écriture de {ScenePath} impossible.");
            }

            Debug.Log($"[scene] {ScenePath} remplie et enregistrée.");
        }

        /// <summary>Remplit une scène ouverte, sans l'enregistrer.</summary>
        /// <returns>Objets, fichiers et champs obligatoires manquants ; vide si la scène est complète.</returns>
        public static IReadOnlyList<string> Fill(Scene scene)
        {
            var problems = new List<string>();
            foreach ((Type component, string owner) in Components)
            {
                AddIfMissing(scene, component, owner, problems);
            }

            foreach (MonoBehaviour component in Find(scene, typeof(MonoBehaviour)))
            {
                if (component != null && SerializedFields.IsFromProject(component.GetType()))
                {
                    var target = new SerializedObject(component);
                    FillFields(scene, target, component.GetType(), "", problems);
                    target.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            problems.AddRange(SceneReferences.FindDefects(scene).Select(defect => defect + " : vide ou manquant"));
            return problems;
        }

        private static void AddIfMissing(Scene scene, Type component, string owner, List<string> problems)
        {
            if (Find(scene, component).Length > 0)
            {
                return;
            }

            GameObject? target = scene.GetRootGameObjects().FirstOrDefault(root => root.name == owner);
            if (target == null)
            {
                problems.Add($"objet « {owner} » absent de la scène, {component.Name} ne peut pas être ajouté");
                return;
            }

            target.AddComponent(component);
        }

        private static void FillFields(
            Scene scene, SerializedObject target, Type type, string prefix, List<string> problems)
        {
            foreach (FieldInfo field in SerializedFields.Of(type))
            {
                string path = prefix + field.Name;
                if (SerializedFields.IsData(field.FieldType))
                {
                    FillFields(scene, target, field.FieldType, path + ".", problems);
                }
                else if (SerializedFields.IsReference(field.FieldType))
                {
                    Object? value = Resolve(scene, field, problems);
                    if (value != null)
                    {
                        target.FindProperty(path).objectReferenceValue = value;
                    }
                }
            }
        }

        /// <summary>Valeur prévue pour ce champ, ou null s'il n'a pas de règle : il garde alors la sienne.</summary>
        private static Object? Resolve(Scene scene, FieldInfo field, List<string> problems)
        {
            var key = (field.DeclaringType!, field.Name);
            if (FilesByField.TryGetValue(key, out string? file) || FilesByType.TryGetValue(field.FieldType, out file))
            {
                Object asset = AssetDatabase.LoadAssetAtPath(file, field.FieldType);
                if (asset == null)
                {
                    problems.Add($"{key.Item1.Name}.{field.Name} : pas de {field.FieldType.Name} dans {file}");
                }

                return asset;
            }

            if (!typeof(Component).IsAssignableFrom(field.FieldType))
            {
                return null;
            }

            IEnumerable<Component> found = Find(scene, field.FieldType);
            if (ObjectsByField.TryGetValue(key, out string? owner))
            {
                found = found.Where(component => component.name == owner);
            }

            Component[] candidates = found.ToArray();
            return candidates.Length == 1 ? candidates[0] : null;
        }

        private static Component[] Find(Scene scene, Type type) =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren(type, true)).ToArray();
    }
}
