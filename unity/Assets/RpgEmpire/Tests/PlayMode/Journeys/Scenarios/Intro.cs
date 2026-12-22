using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// L'intro entière sans toucher à rien (INT-01), puis le menu, qui doit s'ouvrir seul (BUG-17). Le jeu passe au
    /// menu sans erreur quand la vidéo ne démarre pas ou reste noire : seule son image le montre.
    /// </summary>
    public static class Intro
    {
        private const int FrameCount = 152;

        // Une machine chargée allonge un peu la lecture, mais rien ne doit la raccourcir.
        private const float MinSeconds = 4.9f;
        private const float MaxSeconds = 6.5f;
        private const float MinSoundSeconds = 4.7f;

        // Écart moyen par case : la vidéo et les images attendues diffèrent de moins de 1, une image noire de 9.
        private const float MaxDifference = 2f;

        // Écart admis avec le Java : le lecteur vidéo d'Unity (shader Hidden/VideoDecode) assombrit les tons presque
        // noirs, car sa conversion en linéaire est approchée. 4 devient 1, 15 devient 10 ; dès 30, 2 niveaux au plus.
        // Les cases attendues sont celles du Java après cette même conversion, GammaToLinearSpace de UnityCG.cginc :
        // tout autre écart compte donc en entier. Le reste du jeu ne passe pas par ce shader.

        /// <summary>Images Java 16 à 61, toutes pareilles : le titre seul.</summary>
        private static readonly float[] Title =
        {
            1, 1, 1, 1, 1, 1,
            1, 1, 1, 1, 1, 1,
            1, 1, 1, 1, 1, 1,
            14, 21, 27, 32, 25, 17,
            22, 22, 31, 33, 20, 30,
            1, 1, 4, 4, 1, 1
        };

        /// <summary>Images Java 75 à 152, toutes pareilles : le titre sous son emblème.</summary>
        private static readonly float[] TitleAndCrest =
        {
            1, 1, 1, 1, 1, 1,
            1, 1, 38, 43, 1, 1,
            1, 1, 45, 39, 1, 1,
            14, 21, 27, 32, 25, 17,
            22, 22, 31, 33, 20, 30,
            1, 1, 4, 4, 1, 1
        };

        public static IEnumerator Run(Pilot pilot, IIntroWatch intro)
        {
            pilot.Note("intro, sans toucher à rien");
            Pilot.CheckEqual(ScreenKind.Intro, pilot.View.Screen, "premier écran");
            yield return pilot.WaitUntil(
                "la vidéo démarre", () => intro.Frame >= 0 || pilot.View.Screen != ScreenKind.Intro, 10f);
            Pilot.Check(intro.Frame >= 0, "la vidéo démarre avant le menu");

            float start = intro.Now;
            float sound = 0f;
            var frames = new List<int>();
            pilot.FrameEnded += () =>
            {
                sound = Math.Max(sound, intro.SoundSeconds);
                if (intro.Frame >= 0)
                {
                    frames.Add(intro.Frame);
                }
            };
            yield return See(pilot, intro, 25, 55, Title, "intro-titre");
            yield return See(pilot, intro, 90, 145, TitleAndCrest, "intro-embleme");
            yield return pilot.WaitUntil("fin de l'intro", () => pilot.View.Screen != ScreenKind.Intro, 15f);
            float seconds = intro.Now - start;
            pilot.Note($"{seconds:F2} s, {frames.Distinct().Count()} images vues, dernière {frames.Last()}");
            Pilot.Check(
                seconds >= MinSeconds && seconds <= MaxSeconds,
                $"intro de {FrameCount / 30f:F2} s, pas {seconds:F2} s");
            Pilot.Check(
                frames.Zip(frames.Skip(1), (one, next) => next >= one).All(isOrdered => isOrdered), "images en ordre");
            Pilot.Check(frames.Distinct().Count() >= FrameCount / 2, "au moins la moitié des images vues");
            Pilot.Check(
                frames.Last() >= FrameCount - 8, $"vidéo lue jusqu'au bout, pas jusqu'à l'image {frames.Last()}");

            Pilot.CheckEqual(ScreenKind.MainMenu, pilot.View.Screen, "écran après l'intro");
            yield return pilot.Wait(1f);
            Pilot.CheckEqual(ScreenKind.MainMenu, pilot.View.Screen, "écran une seconde après l'intro");
            Pilot.CheckEqual(-1, intro.Frame, "vidéo une fois l'intro finie");
            Pilot.Check(sound >= MinSoundSeconds, $"son de l'intro joué jusqu'au bout, pas {sound:F2} s");
            Pilot.Check(
                Difference(TitleAndCrest, intro.Photograph("intro-menu")) > MaxDifference,
                "le menu remplace la dernière image de l'intro");
            yield return Opening.StartNewGame(pilot);
        }

        /// <summary>Compare l'écran au jeu Java, entre ces deux images de la vidéo.</summary>
        private static IEnumerator See(
            Pilot pilot, IIntroWatch intro, int first, int last, IReadOnlyList<float> expected, string name)
        {
            yield return pilot.WaitUntil(
                $"image {first} de la vidéo", () => intro.Frame >= first || pilot.View.Screen != ScreenKind.Intro, 10f);
            int frame = intro.Frame;
            Pilot.Check(frame >= first && frame <= last, $"photo entre les images {first} et {last}, pas à {frame}");
            IReadOnlyList<float> seen = intro.Photograph(name);
            float difference = Difference(expected, seen);
            Pilot.Check(
                difference <= MaxDifference,
                $"{name} comme dans le Java, à {MaxDifference} près et non {difference:F1} : "
                + string.Join(" ", seen.Select(cell => cell.ToString("F0"))));
        }

        private static float Difference(IReadOnlyList<float> expected, IReadOnlyList<float> seen) =>
            expected.Zip(seen, (one, other) => Math.Abs(one - other)).Average();
    }
}
