using System;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Relève pendant tout le parcours chaque annonce de quête : son texte, son début et sa durée.</summary>
    public sealed class QuestNoticeLog
    {
        /// <summary>De quoi lire une annonce de 3,5 s jusqu'à sa disparition.</summary>
        public const float ReadingSeconds = 4f;

        // Lisible 3,2 s sur 3,5 : le début et la fin sont des fondus.
        private const float MinSeconds = 3f;
        private const float MaxSeconds = 3.5f;

        // Dans les deux sens : l'annonce paraît quelques images avant que la touche qui ferme l'écran soit relâchée.
        private const float MaxDelay = 0.3f;

        // Quand une annonce s'efface, les suivantes changent d'étiquette : leur texte suit une image avant leur style.
        private const int Blink = 3;

        private readonly Pilot _pilot;
        private readonly IQuestWatch _quests;
        private readonly List<Notice> _notices = new List<Notice>();

        public QuestNoticeLog(Pilot pilot, IQuestWatch quests)
        {
            _pilot = pilot;
            _quests = quests;
            pilot.FrameEnded += Read;
        }

        /// <summary>
        /// Vérifie que les annonces relevées depuis le contrôle précédent sont exactement celles-ci, dans cet ordre,
        /// parues aussitôt et déjà effacées.
        /// </summary>
        /// <param name="since">Image du jeu où elles devaient paraître.</param>
        public void Check(int since, params string[] expected)
        {
            Notice[] seen = _notices.Where(notice => notice.Frames > Blink).ToArray();
            Pilot.CheckEqual(
                string.Join(" | ", expected),
                string.Join(" | ", seen.Select(notice => notice.Text)),
                "annonces de quête");
            foreach (Notice notice in seen)
            {
                float delay = (notice.First - since) / (float)Pilot.FramesPerSecond;
                float duration = notice.Frames / (float)Pilot.FramesPerSecond;
                Pilot.Check(
                    Math.Abs(delay) <= MaxDelay, $"« {notice.Text} » paraît aussitôt, pas à {delay:+0.00;-0.00} s");
                Pilot.Check(
                    duration >= MinSeconds && duration <= MaxSeconds,
                    $"« {notice.Text} » lisible {MinSeconds} à {MaxSeconds} s, pas {duration:F2} s");
            }

            _notices.Clear();
        }

        private void Read()
        {
            List<string> shown = _quests.Notices.ToList();
            foreach (Notice notice in _notices.Where(notice => _pilot.Frame - notice.Last <= Blink))
            {
                if (shown.Remove(notice.Text))
                {
                    notice.Last = _pilot.Frame;
                }
            }

            _notices.AddRange(shown.Select(text => new Notice(text, _pilot.Frame)));
        }

        private sealed class Notice
        {
            public Notice(string text, int frame)
            {
                Text = text;
                First = frame;
                Last = frame;
            }

            public string Text { get; }

            public int First { get; }

            public int Last { get; set; }

            public int Frames => Last - First + 1;
        }
    }
}
