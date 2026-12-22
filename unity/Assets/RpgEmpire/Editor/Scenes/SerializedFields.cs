using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RpgEmpire.Editor.Scenes
{
    /// <summary>
    /// Champs qu'Unity enregistre dans les classes du projet. Un champ est obligatoire sauf s'il est annulable
    /// (« Light? _lamp »), comme dans unity/tools/references.py.
    /// </summary>
    public static class SerializedFields
    {
        private const string ProjectAssemblies = "RpgEmpire.";
        private const byte NullableFlag = 2;

        /// <summary>Champs du type et de ses classes de base du projet.</summary>
        public static IEnumerable<FieldInfo> Of(Type type)
        {
            const BindingFlags flags =
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (Type? current = type; current != null && IsFromProject(current); current = current.BaseType)
            {
                foreach (FieldInfo field in current.GetFields(flags).Where(IsSerialized))
                {
                    yield return field;
                }
            }
        }

        public static bool IsRequired(FieldInfo field) => ReadNullability(field, 0) != NullableFlag;

        /// <summary>Pour un tableau ou une liste : ses éléments doivent-ils être remplis ?</summary>
        public static bool AreElementsRequired(FieldInfo field) => ReadNullability(field, 1) != NullableFlag;

        public static bool IsFromProject(Type type) =>
            type.Assembly.GetName().Name!.StartsWith(ProjectAssemblies, StringComparison.Ordinal);

        /// <summary>Référence à un fichier, un objet ou un composant.</summary>
        public static bool IsReference(Type type) => typeof(Object).IsAssignableFrom(type);

        /// <summary>Bloc [Serializable] du projet, enregistré avec l'objet qui le contient.</summary>
        public static bool IsData(Type type) =>
            IsFromProject(type) && !type.IsEnum && type.IsDefined(typeof(SerializableAttribute));

        public static Type? GetElementType(Type type) => type.IsArray
            ? type.GetElementType()
            : type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)
                ? type.GetGenericArguments()[0]
                : null;

        private static bool IsSerialized(FieldInfo field) =>
            !field.IsInitOnly && !field.IsDefined(typeof(NonSerializedAttribute))
            && (field.IsPublic || field.IsDefined(typeof(SerializeField)) || field.IsDefined(typeof(SerializeReference)));

        /// <summary>
        /// Annotation du compilateur : 1 non annulable, 2 annulable, 0 sans contrôle. Elle est sur le champ, une
        /// valeur par niveau de type, ou à défaut sur un type qui le contient.
        /// </summary>
        private static byte ReadNullability(FieldInfo field, int level)
        {
            CustomAttributeTypedArgument? own = FindArgument(field, "NullableAttribute");
            if (own?.Value is byte single)
            {
                return single;
            }

            if (own?.Value is IReadOnlyList<CustomAttributeTypedArgument> levels)
            {
                return (byte)levels[Math.Min(level, levels.Count - 1)].Value!;
            }

            for (Type? type = field.DeclaringType; type != null; type = type.DeclaringType)
            {
                if (FindArgument(type, "NullableContextAttribute")?.Value is byte context)
                {
                    return context;
                }
            }

            return 0;
        }

        private static CustomAttributeTypedArgument? FindArgument(MemberInfo member, string attribute) => member
            .GetCustomAttributesData()
            .Where(data => data.AttributeType.FullName == "System.Runtime.CompilerServices." + attribute)
            .Select(data => (CustomAttributeTypedArgument?)data.ConstructorArguments[0])
            .FirstOrDefault();
    }
}
