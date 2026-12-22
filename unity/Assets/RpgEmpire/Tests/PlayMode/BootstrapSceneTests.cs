using System.Collections;
using NUnit.Framework;
using RpgEmpire.Runtime.UI;
using RpgEmpire.Runtime.World;
using RpgEmpire.Tests.PlayMode.Rendering;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RpgEmpire.Tests.PlayMode
{
    public sealed class BootstrapSceneTests
    {
        [UnityTearDown]
        public IEnumerator CloseGame() => EmptyScene.Open();

        [UnityTest]
        [Timeout(600_000)]
        public IEnumerator Bootstrap_StartsAndShowsWorldImage()
        {
            // Pas LoadSceneAsync : il a mis 274 s sur une machine saturée.
            SceneManager.LoadScene("Bootstrap", LoadSceneMode.Single);
            yield return null;
            yield return null;

            GameScreen screen = Object.FindAnyObjectByType<GameScreen>();
            WorldCamera worldCamera = Object.FindAnyObjectByType<WorldCamera>();
            Assert.That(screen, Is.Not.Null);
            Assert.That(worldCamera, Is.Not.Null);

            VisualElement frame = screen.GetComponent<UIDocument>().rootVisualElement.Q("frame");
            float screenPixel = 1f / frame.scaledPixelsPerPoint;
            Assert.That(frame.resolvedStyle.width, Is.EqualTo(GameScreen.ReferenceWidth).Within(screenPixel));
            Assert.That(frame.resolvedStyle.height, Is.EqualTo(GameScreen.ReferenceHeight).Within(screenPixel));

            // L'image du monde elle-même, ou son agrandissement entier si l'écran n'en est pas un multiple.
            RenderTexture shown = frame.resolvedStyle.backgroundImage.renderTexture;
            Assert.That(shown, Is.Not.Null);
            Assert.That(shown.width % worldCamera.Image.width, Is.Zero);
        }
    }
}
