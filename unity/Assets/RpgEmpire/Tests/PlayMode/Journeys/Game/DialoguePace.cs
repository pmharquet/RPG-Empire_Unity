using System;
using System.Collections;
using UnityEngine;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Le texte d'un dialogue avance à 60 caractères par seconde. L'interface le fait avancer elle-même : si le jeu
    /// l'avançait aussi, la vitesse mesurée serait de 120. À jouer en temps réel. Une mesure trop hachée ne prouve
    /// rien : elle est refaite, puis le parcours échoue en accusant la machine, pas le jeu.
    /// </summary>
    internal static class DialoguePace
    {
        private const string Speaker = "jean";
        private const int MaxAttempts = 3;
        private const float MeasureSeconds = 1f;

        /// <summary>
        /// Le texte lu date d'une image au plus. Sur une seconde, le bon texte se mesure alors entre 48 et 72, et le
        /// texte avancé deux fois entre 96 et 144.
        /// </summary>
        private const float LongestFrame = 0.2f;

        private const float SlowestPace = 45f;
        private const float FastestPace = 90f;

        /// <summary>Réplique finie avant une seconde : en dessous, le texte avancé deux fois paraît juste.</summary>
        private const int FewestCharacters = 75;

        public static IEnumerator Run(Pilot pilot)
        {
            yield return Opening.StartNewGame(pilot);
            yield return CheckShownAtOnce(pilot);
            yield return ToggleProgressiveText(pilot);
            var measure = new Measure();
            for (int attempt = 1; attempt <= MaxAttempts; attempt++)
            {
                yield return pilot.TalkTo(pilot.Npc(Speaker));
                yield return OpenSecondLine(pilot);
                yield return Take(pilot, measure);
                pilot.Note($"essai {attempt} : {measure}");
                if (measure.IsConclusive)
                {
                    Pilot.Check(
                        measure.Pace >= SlowestPace && measure.Pace <= FastestPace,
                        $"texte à 60 caractères par seconde, et non {measure.Pace:F0} ({measure})");
                    yield return pilot.ReadDialogue();
                    yield return pilot.WaitForScreen(ScreenKind.Playing);

                    // Les réglages restent sur le disque pour les parcours suivants.
                    yield return ToggleProgressiveText(pilot);
                    yield break;
                }

                yield return pilot.ReadDialogue();
                yield return pilot.WaitForScreen(ScreenKind.Playing);
            }

            Pilot.Check(
                measure.WorstFrame > LongestFrame,
                $"texte à 60 caractères par seconde, et non affiché avant d'être mesuré ({measure})");
            throw new JourneyFailure(
                $"Non concluant, machine trop lente : pire image {measure.WorstFrame:F2} s sur {MaxAttempts} essais, "
                + $"{LongestFrame:F2} s au plus pour mesurer. Le texte n'est pas en cause.");
        }

        /// <summary>Tant que le joueur n'a pas changé l'option, une réplique s'affiche d'un coup (CHOIX-14).</summary>
        private static IEnumerator CheckShownAtOnce(Pilot pilot)
        {
            yield return pilot.TalkTo(pilot.Npc(Speaker));
            int shown = pilot.View.DialogueText.Length;
            Pilot.Check(
                shown > 0 && pilot.View.IsDialogueTextWhole,
                $"réplique affichée d'un coup par défaut, et non {shown} caractères à l'ouverture");
            yield return pilot.ReadDialogue();
            yield return pilot.WaitForScreen(ScreenKind.Playing);
        }

        private static IEnumerator ToggleProgressiveText(Pilot pilot)
        {
            yield return pilot.Tap(PhysicalKey.Escape);
            yield return pilot.WaitForScreen(ScreenKind.Paused, 2f);
            yield return pilot.ChooseOption("Options");
            yield return pilot.WaitForScreen(ScreenKind.Options, 2f);
            yield return pilot.ChooseOption("Texte progressif");
            yield return pilot.ChooseOption("Retour");
            yield return pilot.WaitForScreen(ScreenKind.Paused, 2f);
            yield return pilot.ChooseOption("Reprendre");
            yield return pilot.WaitForScreen(ScreenKind.Playing, 2f);
        }

        /// <summary>La deuxième réplique de Jean compte 142 caractères : une seconde à double vitesse.</summary>
        private static IEnumerator OpenSecondLine(Pilot pilot)
        {
            // Valider pendant la révélation affiche la réplique entière au lieu de passer à la suivante.
            yield return pilot.WaitUntil("première réplique entière", () => pilot.View.IsDialogueTextWhole, 10f);
            yield return pilot.Tap(pilot.Controls.Confirm);
        }

        private static IEnumerator Take(Pilot pilot, Measure measure)
        {
            // La durée de l'image d'avant compte : son texte arrive pendant la mesure.
            float previous = Time.realtimeSinceStartup;
            yield return null;
            float start = Time.realtimeSinceStartup;
            float now = start;
            float longest = now - previous;
            int before = pilot.View.DialogueText.Length;
            while (now - start < MeasureSeconds && !pilot.View.IsDialogueTextWhole)
            {
                previous = now;
                yield return null;
                now = Time.realtimeSinceStartup;
                longest = Math.Max(longest, now - previous);
            }

            measure.Set(
                pilot.View.DialogueText.Length - before, now - start, longest, pilot.View.IsDialogueTextWhole);
        }

        private sealed class Measure
        {
            private int _revealed;
            private float _elapsed;
            private float _longest;
            private bool _isWhole;

            /// <summary>Image la plus longue de tous les essais.</summary>
            public float WorstFrame { get; private set; }

            public bool IsConclusive =>
                _elapsed > 0f && _longest <= LongestFrame && (!_isWhole || _revealed >= FewestCharacters);

            public float Pace => _revealed / _elapsed;

            public void Set(int revealed, float elapsed, float longest, bool isWhole)
            {
                _revealed = revealed;
                _elapsed = elapsed;
                _longest = longest;
                _isWhole = isWhole;
                WorstFrame = Math.Max(WorstFrame, longest);
            }

            public override string ToString() =>
                $"{_revealed} caractères en {_elapsed:F2} s, image la plus longue {_longest:F2} s";
        }
    }
}
