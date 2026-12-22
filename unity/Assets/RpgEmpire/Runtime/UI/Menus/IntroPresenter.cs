using System;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.UI.Common;

namespace RpgEmpire.Runtime.UI.Menus
{
    /// <summary>
    /// Déroule l'intro sur sa propre horloge : elle se termine même si la vidéo saute sa dernière image,
    /// échoue ou n'est jamais prête.
    /// </summary>
    public sealed class IntroPresenter : UiScreen
    {
        public const float DurationSeconds = 152f / 30f;
        public const float SoundDelaySeconds = 0.1f;
        public const float PreparationTimeoutSeconds = 3f;

        private readonly GameFlow _flow;
        private readonly IIntroPlayback _playback;
        private float _elapsed;
        private bool _playing;
        private bool _soundPlayed;

        public IntroPresenter(GameFlow flow, IIntroPlayback playback)
            : base(flow.Screens)
        {
            _flow = flow;
            _playback = playback ?? throw new ArgumentNullException(nameof(playback));
        }

        public void Tick(float deltaSeconds)
        {
            if (!IsOpen)
            {
                return;
            }

            if (_playback.HasFailed)
            {
                Skip();
                return;
            }

            if (!_playing)
            {
                WaitForVideo(deltaSeconds);
                return;
            }

            _elapsed += deltaSeconds;
            if (!_soundPlayed && _elapsed >= SoundDelaySeconds)
            {
                _soundPlayed = true;
                _playback.PlaySound();
            }

            if (_elapsed >= DurationSeconds)
            {
                // Le son dépasse la vidéo d'un dixième de seconde : on le laisse finir.
                Close();
            }
        }

        public void Skip()
        {
            if (IsOpen)
            {
                _playback.StopSound();
                Close();
            }
        }

        protected override bool HandleAction(UiAction action)
        {
            if (action == UiAction.Submit || action == UiAction.Use || action == UiAction.Cancel)
            {
                Skip();
                return true;
            }

            return false;
        }

        protected override void OnOpened() => _playback.Prepare();

        protected override void OnClosed()
        {
            _playback.StopVideo();
            _flow.FinishIntro();
        }

        private void WaitForVideo(float deltaSeconds)
        {
            if (_playback.IsReady)
            {
                _playing = true;
                _elapsed = 0f;
                _playback.PlayVideo();
                return;
            }

            _elapsed += deltaSeconds;
            if (_elapsed >= PreparationTimeoutSeconds)
            {
                Skip();
            }
        }
    }
}
