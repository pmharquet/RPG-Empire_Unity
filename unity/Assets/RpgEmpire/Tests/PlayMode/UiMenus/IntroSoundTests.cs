using System.Collections;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.Audio;
using RpgEmpire.Runtime.UI.Menus;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace RpgEmpire.Tests.PlayMode.UiMenus
{
    /// <summary>Le son de l'intro suit les volumes réglés, avec le vrai service audio.</summary>
    public sealed class IntroSoundTests
    {
        private const int SampleRate = 48000;
        private const int ClipSeconds = 5;
        private const int MaxMilliseconds = 60000;

        private GameObject _host = null!;
        private AudioService _audio = null!;
        private IntroPlayback _playback = null!;

        private AudioSource Voice => _host.GetComponents<AudioSource>().Single(source => source.clip != null);

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("Intro");
            _audio = _host.AddComponent<AudioService>();
            var table = new AudioTable();
            table.Events.Add(new AudioEventDefinition { Id = AudioEvents.Intro, Clips = { "clip" } });
            _audio.Initialize(
                table,
                new SeededRandom(1),
                name => AudioClip.Create(name, SampleRate * ClipSeconds, 1, SampleRate, false));
            _playback = new IntroPlayback(new VisualElement(), null!, _host, _audio);
        }

        [TearDown]
        public void TearDown() => Object.Destroy(_host);

#if UNITY_EDITOR
        /// <summary>Une autre horloge avancerait pendant que la fenêtre est quittée, et le son non (CHOIX-60).</summary>
        [Test]
        public void TheVideo_FollowsTheGameClock()
        {
            var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<VideoClip>(
                "Assets/RpgEmpire/Content/UI/Menus/intro.mp4");
            var playback = new IntroPlayback(new VisualElement(), clip, _host, _audio);

            playback.Prepare();

            Assert.That(_host.GetComponent<VideoPlayer>().timeUpdateMode, Is.EqualTo(VideoTimeUpdateMode.GameTime));
            playback.Dispose();
        }
#endif

        [TestCase(0f, 1f)]
        [TestCase(1f, 0f)]
        [Timeout(MaxMilliseconds)]
        public void AtZeroVolume_TheIntroIsSilent(float master, float effects)
        {
            _audio.MasterVolume = master;
            _audio.EffectsVolume = effects;

            _playback.PlaySound();

            Assert.That(Voice.volume, Is.Zero);
        }

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator MutingDuringTheIntro_ActsAtOnce()
        {
            _playback.PlaySound();
            yield return null;
            Assert.That(Voice.volume, Is.GreaterThan(0f));

            _audio.MasterVolume = 0f;

            Assert.That(Voice.volume, Is.Zero);
        }

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator SkippingTheIntro_StopsTheSound()
        {
            _playback.PlaySound();
            yield return null;
            Assert.That(Voice.isPlaying, Is.True);

            _playback.StopSound();
            yield return new WaitForSecondsRealtime(4f * AudioService.StopFadeSeconds);
            yield return null;

            Assert.That(Voice.isPlaying, Is.False);
        }
    }
}
