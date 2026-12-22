using System;
using System.IO;
using NUnit.Framework;
using RpgEmpire.Runtime.Save;
using UnityEditor;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Build
{
    /// <summary>Réglages du projet que le jeu publié garde tels quels.</summary>
    public sealed class PublishedSettingsTests
    {
        /// <summary>Deux jeux ouverts écraseraient la même sauvegarde.</summary>
        [Test]
        public void Game_OpensOnlyOnce()
        {
            Assert.That(PlayerSettings.forceSingleInstance, Is.True);
        }

        [Test]
        public void Game_OpensOnItsIntro_NotOnTheUnityScreen()
        {
            Assert.That(PlayerSettings.SplashScreen.show, Is.False);
        }

        /// <summary>Le chemin est seulement calculé : rien n'est lu ni écrit chez le joueur.</summary>
        [Test]
        public void Saves_GoToTheFolderOfTheUser()
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string expected = Path.Combine(home, "AppData", "LocalLow", "RPG Empire", "RPG Empire");

            string folder = SaveDirectory.Resolve(new[] { "RPG Empire.exe" }, Application.persistentDataPath);

            Assert.That(Path.GetFullPath(folder), Is.EqualTo(expected).IgnoreCase);
        }
    }
}
