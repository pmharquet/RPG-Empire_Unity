namespace RpgEmpire.Runtime.UI.Menus
{
    public interface IIntroPlayback
    {
        bool IsReady { get; }

        bool HasFailed { get; }

        void Prepare();

        void PlayVideo();

        void PlaySound();

        /// <summary>Arrête la vidéo et libère ses ressources.</summary>
        void StopVideo();

        void StopSound();
    }
}
