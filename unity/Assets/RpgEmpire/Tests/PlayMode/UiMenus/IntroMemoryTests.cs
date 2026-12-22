#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.UI.Menus;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace RpgEmpire.Tests.PlayMode.UiMenus
{
    /// <summary>BUG-29 : la vidéo et sa texture sont libérées à la fin de l'intro, même passée avant la première image.</summary>
    public sealed class IntroMemoryTests
    {
        private GameObject _host = null!;
        private IntroPlayback _playback = null!;

        [SetUp]
        public void SetUp()
        {
            var video = AssetDatabase.LoadAssetAtPath<VideoClip>("Assets/RpgEmpire/Content/UI/Menus/intro.mp4");
            Assert.That(video, Is.Not.Null);
            _host = new GameObject("Intro");
            _playback = new IntroPlayback(new VisualElement(), video, _host, null!);
        }

        [TearDown]
        public void TearDown() => Object.Destroy(_host);

        [UnityTest]
        public IEnumerator EndOfTheIntro_FreesTheVideoAndItsTexture([Values(true, false)] bool played)
        {
            int before = IntroTextures();
            _playback.Prepare();
            if (played)
            {
                _playback.PlayVideo();
            }

            Assert.That(_host.GetComponents<VideoPlayer>(), Has.Length.EqualTo(1));
            Assert.That(IntroTextures(), Is.EqualTo(before + 1));

            _playback.StopVideo();
            yield return null;

            Assert.That(_host.GetComponents<VideoPlayer>(), Is.Empty);
            Assert.That(IntroTextures(), Is.EqualTo(before));
        }

        private static int IntroTextures() =>
            Resources.FindObjectsOfTypeAll<RenderTexture>().Count(texture => texture.name == "Intro");
    }
}
#endif
