using System;
using RpgEmpire.Runtime.Audio;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Video;
using Object = UnityEngine.Object;

namespace RpgEmpire.Runtime.UI.Menus
{
    /// <summary>
    /// Lit la vidéo dans une texture affichée par l'interface. Le lecteur et la texture n'existent
    /// que pendant l'intro. Le son passe par le service audio, donc par les volumes réglés.
    /// </summary>
    public sealed class IntroPlayback : IIntroPlayback, IDisposable
    {
        private const int VideoSize = 1080;

        private readonly VisualElement _surface;
        private readonly VideoClip _video;
        private readonly GameObject _host;
        private readonly IAudioService _audio;
        private VideoPlayer? _player;
        private RenderTexture? _texture;

        /// <param name="host">Objet qui porte le lecteur vidéo.</param>
        public IntroPlayback(VisualElement surface, VideoClip video, GameObject host, IAudioService audio)
        {
            _surface = surface;
            _video = video;
            _host = host;
            _audio = audio;
        }

        public bool IsReady => _player != null && _player.isPrepared;

        public bool HasFailed { get; private set; }

        public void Prepare()
        {
            if (_video == null)
            {
                Debug.LogError("Vidéo d'intro non assignée : intro ignorée.");
                HasFailed = true;
                return;
            }

            _texture = new RenderTexture(VideoSize, VideoSize, 0) { name = "Intro" };
            _player = _host.AddComponent<VideoPlayer>();
            _player.playOnAwake = false;
            _player.isLooping = false;
            _player.skipOnDrop = true;

            // Bornée comme celle de l'intro : au retour d'un Alt+Tab, l'image ne saute pas l'absence.
            _player.timeUpdateMode = VideoTimeUpdateMode.GameTime;
            _player.audioOutputMode = VideoAudioOutputMode.None;
            _player.renderMode = VideoRenderMode.RenderTexture;
            _player.targetTexture = _texture;
            _player.clip = _video;
            _player.errorReceived += OnError;
            _player.Prepare();
        }

        public void PlayVideo()
        {
            if (_player == null || _texture == null)
            {
                return;
            }

            ClearTexture(_texture);
            _surface.style.backgroundImage = Background.FromRenderTexture(_texture);
            _player.Play();
        }

        public void PlaySound() => _audio.Play(AudioEvents.Intro);

        public void StopVideo()
        {
            _surface.style.backgroundImage = StyleKeyword.None;

            if (_player != null)
            {
                _player.errorReceived -= OnError;
                _player.Stop();
                _player.targetTexture = null;
                Object.Destroy(_player);
                _player = null;
            }

            if (_texture != null)
            {
                _texture.Release();
                Object.Destroy(_texture);
                _texture = null;
            }
        }

        public void Dispose() => StopVideo();

        public void StopSound() => _audio.Stop(AudioEvents.Intro);

        private void OnError(VideoPlayer source, string message)
        {
            Debug.LogWarning($"Intro illisible, passage au menu : {message}");
            HasFailed = true;
        }

        private static void ClearTexture(RenderTexture texture)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = texture;
            GL.Clear(false, true, Color.black);
            RenderTexture.active = previous;
        }
    }
}
