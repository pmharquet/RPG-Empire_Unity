using System;
using System.Collections;
using System.Collections.Generic;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Déroule un parcours image par image, sous-étapes comprises. Toute erreur, même au fond d'une sous-étape,
    /// ressort avec le journal du pilote, une fois les touches relâchées et le constat pris.
    /// </summary>
    public static class JourneyRunner
    {
        /// <param name="pilot">Pilote utilisé par le parcours.</param>
        /// <param name="journey">Étapes : null pour attendre une image, un IEnumerator pour une sous-étape.</param>
        /// <param name="gameError">Première erreur du journal du jeu, ou null.</param>
        /// <param name="onFailure">
        /// Constat à prendre avant de rendre la main, par exemple une capture d'écran. S'il échoue lui-même, l'échec du
        /// parcours reste celui qui est signalé.
        /// </param>
        public static IEnumerator Run(
            Pilot pilot, IEnumerator journey, Func<string?> gameError, Func<JourneyFailure, IEnumerator> onFailure)
        {
            JourneyFailure? failure = null;
            var stack = new Stack<IEnumerator>();
            stack.Push(journey);
            while (stack.Count > 0 && failure == null)
            {
                bool waitsForFrame = false;
                try
                {
                    IEnumerator step = stack.Peek();
                    if (!step.MoveNext())
                    {
                        stack.Pop();
                    }
                    else if (step.Current is IEnumerator child)
                    {
                        stack.Push(child);
                    }
                    else
                    {
                        waitsForFrame = true;
                    }
                }
                catch (Exception exception)
                {
                    failure = pilot.Describe(exception);
                }

                if (!waitsForFrame)
                {
                    continue;
                }

                yield return null;
                try
                {
                    pilot.EndFrame();
                    if (gameError() is string error)
                    {
                        throw new JourneyFailure($"Erreur au journal du jeu : {error}");
                    }
                }
                catch (Exception exception)
                {
                    failure = pilot.Describe(exception);
                }
            }

            pilot.ReleaseAll();
            if (failure == null)
            {
                yield break;
            }

            IEnumerator report = onFailure(failure);
            while (true)
            {
                try
                {
                    if (!report.MoveNext())
                    {
                        break;
                    }
                }
                catch (Exception exception)
                {
                    failure = new JourneyFailure($"{failure.Message}\nConstat incomplet : {exception.Message}", failure);
                    break;
                }

                yield return null;
            }

            throw failure;
        }
    }
}
