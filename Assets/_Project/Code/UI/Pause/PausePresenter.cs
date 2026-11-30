using Memories.Contracts;
using System;

namespace Memories.Gameplay.UI
{
    public sealed class PausePresenter : IDisposable
    {
        private readonly IPauseInput input;
        private readonly IPauseView view;
        private readonly GameplayModeState state;
        private bool disposed;
        private bool settingsOpen;
        private bool creditsOpen;
        private bool restartConfirmationOpen;
        private Action closePage;
        private readonly AudioVolumeSettings audio;
        private readonly Player.CursorSettings cursor;
        private readonly Func<bool> returnToStart;
        private readonly Func<bool> restart;
        public bool IsPaused => state.Mode == GameplayMode.Paused;

        public PausePresenter(IPauseInput input, IPauseView view, GameplayModeState state, AudioVolumeSettings audio,
            Func<bool> returnToStart = null, Func<bool> restart = null, Player.CursorSettings cursor = null)
        {
            this.input = input;
            this.view = view;
            this.state = state;
            this.audio = audio;
            this.cursor = cursor ?? new Player.CursorSettings();
            this.returnToStart = returnToStart;
            this.restart = restart;
            view.RestartRequested += Restart;
            view.RestartConfirmed += ConfirmRestart;
            view.RestartCancelled += CancelRestart;
            view.ReturnToStartRequested += ReturnToStart;
            view.SettingsRequested += OpenSettings;
            view.CreditsRequested += OpenCredits;
            view.BackRequested += Back;
            view.MasterChanged += audio.SetMaster;
            view.MusicChanged += audio.SetMusic;
            view.SoundsChanged += audio.SetSounds;
            view.InvertXChanged += this.cursor.SetInvertX;
            view.InvertYChanged += this.cursor.SetInvertY;
            input.PauseRequested += Toggle;
            view.ResumeRequested += Resume;
            view.QuitRequested += Quit;
            view.Show(false);
        }

        public void Toggle()
        {
            if (disposed) return;
            if (closePage != null) { closePage(); return; }
            if (IsPaused) { if (restartConfirmationOpen) CancelRestart(); else if (settingsOpen || creditsOpen) Back(); else Resume(); return; }
            if (!state.TryEnter(GameplayMode.Paused)) return;
            view.Show(true);
        }

        public void Resume()
        {
            if (disposed || !IsPaused) return;
            settingsOpen = false;
            creditsOpen = false;
            restartConfirmationOpen = false;
            audio.Save();
            state.Exit(GameplayMode.Paused);
            view.Show(false);
        }

        private void ReturnToStart()
        {
            if (disposed || !IsPaused || settingsOpen) return;
            if (returnToStart?.Invoke() == true) Resume();
        }

        private void Restart()
        {
            if (disposed || !IsPaused || settingsOpen) return;
            restartConfirmationOpen = true;
            view.ShowRestartConfirmation(true);
        }

        private void ConfirmRestart()
        {
            if (disposed || !IsPaused || !restartConfirmationOpen) return;
            if (restart?.Invoke() == true) Resume();
        }

        private void CancelRestart()
        {
            if (disposed || !restartConfirmationOpen) return;
            restartConfirmationOpen = false;
            view.ShowRestartConfirmation(false);
        }

        private void OpenSettings()
        {
            if (disposed || !IsPaused) return;
            settingsOpen = true;
            view.ShowSettings(true, audio.Master, audio.Music, audio.Sounds, cursor.InvertX, cursor.InvertY);
        }

        private void OpenCredits()
        {
            if (disposed || !IsPaused || settingsOpen || restartConfirmationOpen) return;
            creditsOpen = true;
            view.ShowCredits(true);
        }

        private void Back()
        {
            if (disposed) return;
            if (creditsOpen)
            {
                creditsOpen = false;
                view.ShowCredits(false);
                return;
            }
            if (disposed || !settingsOpen) return;
            settingsOpen = false;
            audio.Save();
            view.ShowSettings(false, audio.Master, audio.Music, audio.Sounds, cursor.InvertX, cursor.InvertY);
        }

        // Передаёт управление отдельной вкладке, сохраняя режим паузы.
        public bool OpenPage(Action onBack)
        {
            if (disposed || !IsPaused || closePage != null || settingsOpen || creditsOpen || restartConfirmationOpen) return false;
            closePage = onBack;
            view.Show(false);
            return true;
        }

        public void ClosePage()
        {
            if (disposed) return;
            closePage = null;
            view.Show(true);
        }

        private void Quit()
        {
            if (disposed) return;
            audio.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            input.PauseRequested -= Toggle;
            view.ResumeRequested -= Resume;
            view.ReturnToStartRequested -= ReturnToStart;
            view.RestartRequested -= Restart;
            view.RestartConfirmed -= ConfirmRestart;
            view.RestartCancelled -= CancelRestart;
            view.QuitRequested -= Quit;
            view.SettingsRequested -= OpenSettings;
            view.CreditsRequested -= OpenCredits;
            view.BackRequested -= Back;
            view.MasterChanged -= audio.SetMaster;
            view.MusicChanged -= audio.SetMusic;
            view.SoundsChanged -= audio.SetSounds;
            view.InvertXChanged -= cursor.SetInvertX;
            view.InvertYChanged -= cursor.SetInvertY;
            audio.Save();
            // За освобождение курсора отвечает игрок; при выгрузке не захватываем его повторно.
            state.Exit(GameplayMode.Paused, false);
        }
    }
}
