using RpgEmpire.Runtime.UI.Dialogue.Contracts;

namespace RpgEmpire.Runtime.UI.Dialogue
{
    public sealed class DialogueSettings : IDialogueSettings
    {
        public bool ProgressiveText { get; set; }

        public float CharactersPerSecond { get; set; } = 60f;
    }
}
