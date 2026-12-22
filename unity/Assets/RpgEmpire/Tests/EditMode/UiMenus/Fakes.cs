using System;
using System.Collections.Generic;
using RpgEmpire.Runtime.Audio;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Menus;

namespace RpgEmpire.Tests.EditMode.UiMenus
{
    internal sealed class FakeAudio : IAudioService
    {
        public List<string> Calls { get; } = new List<string>();

        public float MasterVolume { get; set; }

        public float EffectsVolume { get; set; }

        public float AmbienceVolume { get; set; }

        public bool AmbienceActive { get; set; }

        public bool EffectsPaused { get; set; }

        public void SetListener(float x, float l)
        {
        }

        public bool Play(string eventId)
        {
            Calls.Add($"Play {eventId}");
            return true;
        }

        public bool PlayAt(string eventId, float x, float l) => false;

        public void Stop(string eventId) => Calls.Add($"Stop {eventId}");

        public void StopEffects()
        {
        }
    }

    internal sealed class FakePlayback : IIntroPlayback
    {
        public bool IsReady { get; set; }

        public bool HasFailed { get; set; }

        public int PrepareCount { get; private set; }

        public int VideoPlayCount { get; private set; }

        public int SoundPlayCount { get; private set; }

        public int VideoStopCount { get; private set; }

        public int SoundStopCount { get; private set; }

        public void Prepare() => PrepareCount++;

        public void PlayVideo() => VideoPlayCount++;

        public void PlaySound() => SoundPlayCount++;

        public void StopVideo() => VideoStopCount++;

        public void StopSound() => SoundStopCount++;
    }

    internal sealed class FakeGame : IGameStarter, IGameSaver, IUnsavedProgress, IApplicationQuitter
    {
        /// <summary><see cref="LoadFailure.None"/> : le chargement réussit.</summary>
        public LoadFailure Failure { get; set; }

        public LoadFailure BackupFailure { get; set; }

        public bool HasBackup { get; set; }

        public bool SaveSucceeds { get; set; } = true;

        public bool HasUnsavedProgress { get; set; }

        public string? StartedName { get; private set; }

        public int LoadCount { get; private set; }

        public int BackupLoadCount { get; private set; }

        public int SaveCount { get; private set; }

        public int QuitCount { get; private set; }

        public void StartNewGame(string playerName) => StartedName = playerName;

        public bool TryLoadGame(out LoadFailure failure)
        {
            LoadCount++;
            failure = Failure;
            return failure == LoadFailure.None;
        }

        public bool TryLoadBackup(out LoadFailure failure)
        {
            BackupLoadCount++;
            failure = BackupFailure;
            return failure == LoadFailure.None;
        }

        public bool TrySave()
        {
            SaveCount++;
            return SaveSucceeds;
        }

        public void Quit() => QuitCount++;

        public LoadSource LoadedFrom { get; set; }
    }

    internal sealed class FakeOverlays : IMenuOverlays
    {
        public bool CanOpenOptions { get; set; }

        public int OptionsCount { get; private set; }

        /// <summary>Faux : la question attend dans <see cref="Pending"/>.</summary>
        public bool ConfirmsAtOnce { get; set; } = true;

        public Action? Pending { get; private set; }

        public LoadFailure Explained { get; private set; }

        public void OpenOptions() => OptionsCount++;

        public void ExplainLoadFailure(LoadFailure failure) => Explained = failure;

        public int BackupNoticeCount { get; private set; }

        public void AnnounceBackup() => BackupNoticeCount++;

        public void Confirm(string question, Action onConfirmed)
        {
            if (ConfirmsAtOnce)
            {
                onConfirmed();
            }
            else
            {
                Pending = onConfirmed;
            }
        }
    }

    internal static class Flows
    {
        public static GameFlow AtIntro() => new GameFlow(new UiScreenStack());

        public static GameFlow InMenu()
        {
            GameFlow flow = AtIntro();
            flow.FinishIntro();
            return flow;
        }

        public static GameFlow Playing()
        {
            GameFlow flow = InMenu();
            flow.StartPlaying();
            flow.Screens.EndFrame();
            return flow;
        }

        public static GameFlow Paused()
        {
            GameFlow flow = Playing();
            flow.Pause();
            return flow;
        }
    }
}
