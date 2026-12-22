namespace RpgEmpire.Runtime.UI.Hud
{
    public enum NotificationKind
    {
        Loot,
        Quest
    }

    public readonly struct NotificationData
    {
        public NotificationData(NotificationKind kind, string heading, string text, float opacity)
        {
            Kind = kind;
            Heading = heading;
            Text = text;
            Opacity = opacity;
        }

        public NotificationKind Kind { get; }

        /// <summary>Vide pour un butin.</summary>
        public string Heading { get; }

        public string Text { get; }

        public float Opacity { get; }
    }
}
