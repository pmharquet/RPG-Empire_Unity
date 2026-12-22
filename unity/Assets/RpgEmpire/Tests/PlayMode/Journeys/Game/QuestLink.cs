using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Runtime.UI;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Lit les étiquettes telles qu'elles sont affichées, pas l'état des quêtes : place, opacité et taille du texte
    /// comprises.
    /// </summary>
    internal sealed class QuestLink : IQuestWatch
    {
        private const string HiddenClass = "rpg-hidden";
        private const float MinOpacity = 0.5f;

        // Les places sont arrondies au pixel d'écran, qui vaut jusqu'à deux unités dans une petite fenêtre.
        private const float Rounding = 2f;

        private readonly VisualElement _frame;

        private QuestLink(VisualElement frame)
        {
            _frame = frame;
        }

        public IReadOnlyList<string> Notices => _frame.Q("notifications")
            .Query(className: "rpg-toast--quest")
            .Where(notice => IsShown(notice) && IsInCorner(notice))
            .ToList()
            .Select(notice => string.Join(" : ", TextsOf(notice, notice)))
            .ToArray();

        public IReadOnlyList<string> Rows
        {
            get
            {
                VisualElement list = Window.Q("list");
                return TextsOf(list, list, "rpg-list__label");
            }
        }

        public IReadOnlyList<string> Details => TextsOf(Window.Q("details"), Window);

        public string Action => TextsOf(Window.Q("action").parent, Window).SingleOrDefault() ?? string.Empty;

        /// <summary>Tableau ou journal ouvert.</summary>
        private VisualElement Window => _frame.Query(className: "rpg-window")
            .Where(window => IsShown(window) && window.Q("details") != null && window.Q("list") != null)
            .ToList()
            .SingleOrDefault() ?? throw new JourneyFailure("ni tableau, ni journal à l'écran");

        /// <summary>À appeler quand le jeu est prêt.</summary>
        public static QuestLink Find() => new QuestLink(Object.FindAnyObjectByType<GameScreen>().Frame);

        /// <summary>Textes lisibles sous cet élément, de haut en bas.</summary>
        /// <param name="bounds">Cadre dont un texte ne doit pas dépasser.</param>
        private IReadOnlyList<string> TextsOf(VisualElement parent, VisualElement bounds, string? className = null)
        {
            var texts = new List<string>();
            Rect previous = Rect.zero;
            foreach (Label label in parent.Query<Label>(className: className).ToList())
            {
                if (label.text.Length == 0
                    || !IsShown(label)
                    || label.resolvedStyle.color.a < MinOpacity
                    || !IsInside(bounds.worldBound, label.worldBound)
                    || Overlaps(previous, label.worldBound)
                    || !Fits(label))
                {
                    continue;
                }

                previous = label.worldBound;
                texts.Add(label.text.Replace('\n', ' ').Trim());
            }

            return texts;
        }

        private bool IsShown(VisualElement element)
        {
            float opacity = 1f;
            for (VisualElement? parent = element; parent != null; parent = parent.hierarchy.parent)
            {
                // La classe change aussitôt, le style qu'elle donne à l'image suivante.
                IResolvedStyle style = parent.resolvedStyle;
                if (parent.ClassListContains(HiddenClass)
                    || style.display == DisplayStyle.None
                    || style.visibility == Visibility.Hidden)
                {
                    return false;
                }

                opacity *= style.opacity;
            }

            Rect area = element.worldBound;
            return opacity >= MinOpacity && area.width > 0f && area.height > 0f && IsInside(_frame.worldBound, area);
        }

        private bool IsInCorner(VisualElement notice)
        {
            Vector2 center = _frame.worldBound.center;
            return notice.worldBound.xMin > center.x && notice.worldBound.yMin > center.y;
        }

        private static bool IsInside(Rect outer, Rect inner) =>
            inner.xMin >= outer.xMin - Rounding
            && inner.yMin >= outer.yMin - Rounding
            && inner.xMax <= outer.xMax + Rounding
            && inner.yMax <= outer.yMax + Rounding;

        private static bool Overlaps(Rect first, Rect second) =>
            Math.Min(first.xMax, second.xMax) - Math.Max(first.xMin, second.xMin) > Rounding
            && Math.Min(first.yMax, second.yMax) - Math.Max(first.yMin, second.yMin) > Rounding;

        /// <summary>Vrai si le texte ne déborde pas de son étiquette, qu'il aille à la ligne ou non.</summary>
        private static bool Fits(Label label)
        {
            Rect content = label.contentRect;
            bool wraps = label.resolvedStyle.whiteSpace == WhiteSpace.Normal;
            Vector2 text = label.MeasureTextSize(
                label.text,
                content.width,
                wraps ? VisualElement.MeasureMode.AtMost : VisualElement.MeasureMode.Undefined,
                0f,
                VisualElement.MeasureMode.Undefined);
            return text.x <= content.width + Rounding && text.y <= content.height + Rounding;
        }
    }
}
