using System;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.UI.Common
{
    public static class VisualElementExtensions
    {
        private const string HiddenClass = "rpg-hidden";

        public static void SetHidden(this VisualElement element, bool isHidden) =>
            element.EnableInClassList(HiddenClass, isHidden);

        /// <summary>Comme <c>Q</c>, mais signale tout de suite un nom absent de l'UXML.</summary>
        public static T Require<T>(this VisualElement parent, string name) where T : VisualElement =>
            parent.Q<T>(name)
            ?? throw new InvalidOperationException($"Élément « {name} » ({typeof(T).Name}) absent de l'UXML.");
    }
}
