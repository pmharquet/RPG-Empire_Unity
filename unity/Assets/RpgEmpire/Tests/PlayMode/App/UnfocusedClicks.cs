using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UIElements;

namespace RpgEmpire.Tests.PlayMode.App
{
    /// <summary>
    /// Donne à l'interface les clics qu'Unity retient tant que sa fenêtre n'a pas le focus : celle des essais est
    /// cachée. Passe avant tous les scripts, donc au même moment de l'image qu'en jeu. Sans effet si Unity a le focus.
    /// </summary>
    [DefaultExecutionOrder(-32000)]
    internal sealed class UnfocusedClicks : MonoBehaviour
    {
        private Action? _dispatch;

        private void Awake() => _dispatch = FindDispatch();

        private void Update() => _dispatch?.Invoke();

        // Interne à Unity : si une version le renomme, les clics n'arrivent plus et les essais ne concluent rien.
        private static Action? FindDispatch()
        {
            const BindingFlags Members =
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
            object? events = typeof(VisualElement).Assembly
                .GetType("UnityEngine.UIElements.UIElementsRuntimeUtility")
                ?.GetProperty("defaultEventSystem", Members)
                ?.GetValue(null);
            MethodInfo? update = events?.GetType().GetMethod("Update", Members);
            Type? mode = update?.GetParameters()[0].ParameterType;
            if (mode == null)
            {
                return null;
            }

            object[] always = { Enum.Parse(mode, "Always") };
            return () => update!.Invoke(events, always);
        }
    }
}
