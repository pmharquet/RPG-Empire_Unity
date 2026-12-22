using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RpgEmpire.Editor.Scenes
{
    /// <summary>Trouve les scripts manquants et les champs obligatoires vides d'une scène ouverte.</summary>
    public static class SceneReferences
    {
        /// <returns>Un défaut par ligne, au format « Objet/Composant.champ ».</returns>
        public static IReadOnlyList<string> FindDefects(Scene scene) =>
            scene.GetRootGameObjects().SelectMany(root => FindDefects(root)).ToArray();

        /// <summary>Défauts de l'objet et de ses enfants.</summary>
        public static IEnumerable<string> FindDefects(GameObject root)
        {
            foreach (Transform item in root.GetComponentsInChildren<Transform>(true))
            {
                int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject);
                if (missing > 0)
                {
                    yield return $"{item.name} : {missing} script(s) manquant(s)";
                }

                // Un script manquant rend un composant null, déjà compté.
                foreach (MonoBehaviour component in item.GetComponents<MonoBehaviour>().Where(c => c != null))
                {
                    Type type = component.GetType();
                    foreach (string field in FindEmptyFields(component, type))
                    {
                        yield return $"{item.name}/{type.Name}.{field}";
                    }
                }
            }
        }

        /// <summary>Champs obligatoires vides de cet objet, blocs [Serializable] et listes compris.</summary>
        public static IEnumerable<string> FindEmptyFields(object owner, Type type, string prefix = "")
        {
            foreach (FieldInfo field in SerializedFields.Of(type))
            {
                string name = prefix + field.Name;
                object? value = field.GetValue(owner);
                if (SerializedFields.IsReference(field.FieldType))
                {
                    if (SerializedFields.IsRequired(field) && IsEmpty(value))
                    {
                        yield return name;
                    }
                }
                else if (SerializedFields.GetElementType(field.FieldType) is Type element)
                {
                    foreach (string defect in FindEmptyElements(field, element, value as IList, name))
                    {
                        yield return defect;
                    }
                }
                else if (value != null && SerializedFields.IsData(field.FieldType))
                {
                    foreach (string defect in FindEmptyFields(value, field.FieldType, name + "."))
                    {
                        yield return defect;
                    }
                }
            }
        }

        private static IEnumerable<string> FindEmptyElements(FieldInfo field, Type element, IList? list, string name)
        {
            bool isReference = SerializedFields.IsReference(element);
            if (isReference && SerializedFields.IsRequired(field) && (list == null || list.Count == 0))
            {
                yield return $"{name} (liste vide)";
            }

            for (int i = 0; i < (list?.Count ?? 0); i++)
            {
                object? item = list![i];
                if (isReference && IsEmpty(item) && SerializedFields.AreElementsRequired(field))
                {
                    yield return $"{name}[{i}]";
                }
                else if (item != null && SerializedFields.IsData(element))
                {
                    foreach (string defect in FindEmptyFields(item, element, $"{name}[{i}]."))
                    {
                        yield return defect;
                    }
                }
            }
        }

        // Une référence perdue n'est pas null en C# : seul l'opérateur d'Unity la reconnaît.
        private static bool IsEmpty(object? value) => value as Object == null;
    }
}
