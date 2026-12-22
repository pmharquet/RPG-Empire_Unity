using System;
using System.Collections.Generic;

namespace RpgEmpire.Runtime.UI.Hud
{
    public enum QuestNotice
    {
        Accepted,
        ReadyToTurnIn,
        TurnedIn
    }

    /// <summary>File des notifications de butin et de quête.</summary>
    public sealed class NotificationPresenter
    {
        public const int MaxVisible = 4;
        public const float Duration = 3.5f;
        public const float FadeIn = 0.15f;
        public const float FadeOut = 0.4f;

        private readonly INotificationView _view;
        private readonly List<Entry> _entries = new List<Entry>();
        private readonly List<NotificationData> _visible = new List<NotificationData>();

        public NotificationPresenter(INotificationView view)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
        }

        /// <summary>Un même objet ramassé de nouveau augmente la quantité de sa notification.</summary>
        public void NotifyLoot(string itemName, int quantity)
        {
            if (quantity <= 0)
            {
                return;
            }

            Entry existing = _entries.Find(e => e.Kind == NotificationKind.Loot && e.Name == itemName);
            if (existing != null)
            {
                existing.AddQuantity(quantity);
                existing.Elapsed = Math.Min(existing.Elapsed, FadeIn);
            }
            else
            {
                _entries.Add(new Entry(NotificationKind.Loot, string.Empty, itemName, quantity));
            }

            Render();
        }

        public void NotifyQuest(QuestNotice notice, string questTitle)
        {
            _entries.Add(new Entry(NotificationKind.Quest, Heading(notice), questTitle, 0));
            Render();
        }

        /// <summary>Nouvelle partie : oublie les annonces de l'ancienne.</summary>
        public void Clear()
        {
            _entries.Clear();
            Render();
        }

        public void Tick(float deltaSeconds)
        {
            if (_entries.Count == 0)
            {
                return;
            }

            // Une notification en attente ne vieillit pas.
            int visibleCount = Math.Min(_entries.Count, MaxVisible);
            for (int i = 0; i < visibleCount; i++)
            {
                _entries[i].Elapsed += deltaSeconds;
            }

            _entries.RemoveAll(entry => entry.Elapsed >= Duration);
            Render();
        }

        private static string Heading(QuestNotice notice)
        {
            switch (notice)
            {
                case QuestNotice.Accepted:
                    return "Quête acceptée";
                case QuestNotice.ReadyToTurnIn:
                    return "Quête prête à rendre";
                case QuestNotice.TurnedIn:
                    return "Quête rendue";
                default:
                    throw new ArgumentOutOfRangeException(nameof(notice), notice, null);
            }
        }

        private void Render()
        {
            _visible.Clear();
            for (int i = 0; i < _entries.Count && i < MaxVisible; i++)
            {
                Entry entry = _entries[i];
                float opacity = Fade.Opacity(entry.Elapsed, Duration, FadeIn, FadeOut);
                _visible.Add(new NotificationData(entry.Kind, entry.Heading, entry.Text, opacity));
            }

            _view.RenderNotifications(_visible);
        }

        private sealed class Entry
        {
            private int _quantity;

            public Entry(NotificationKind kind, string heading, string name, int quantity)
            {
                Kind = kind;
                Heading = heading;
                Name = name;
                Text = name;
                if (kind == NotificationKind.Loot)
                {
                    AddQuantity(quantity);
                }
            }

            public NotificationKind Kind { get; }

            public string Heading { get; }

            public string Name { get; }

            /// <summary>Refait seulement quand la quantité change : il est affiché à chaque frame.</summary>
            public string Text { get; private set; }

            public float Elapsed { get; set; }

            public void AddQuantity(int quantity)
            {
                _quantity += quantity;
                Text = $"+{_quantity} {Name}";
            }
        }
    }
}
