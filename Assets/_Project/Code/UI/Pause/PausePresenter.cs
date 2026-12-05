using R3;
using Memories.Contracts;
using System;

namespace Memories.Gameplay.UI
{
    public sealed class PausePresenter : IDisposable
    {
        private readonly CompositeDisposable subscriptions = new CompositeDisposable();
        private readonly IPauseInput input;
        private readonly IPauseView view;
        private readonly GameplayModeState state;
        private bool disposed;
        private bool creditsOpen;
        private bool restartConfirmationOpen;
        private Action closePage;
        private readonly Func<bool> returnToStart;
        private readonly Func<bool> restart;
        public bool IsPaused => state.Mode == GameplayMode.Paused;

        public PausePresenter(IPauseInput input, IPauseView view, GameplayModeState state,
            Func<bool> returnToStart = null, Func<bool> restart = null)
        {
            this.input = input;
            this.view = view;
            this.state = state;
            this.returnToStart = returnToStart;
            this.restart = restart;
            view.RestartRequested.Subscribe(_ => Restart()).AddTo(subscriptions);
            view.RestartConfirmed.Subscribe(_ => ConfirmRestart()).AddTo(subscriptions);
            view.RestartCancelled.Subscribe(_ => CancelRestart()).AddTo(subscriptions);
            view.ReturnToStartRequested.Subscribe(_ => ReturnToStart()).AddTo(subscriptions);
            view.CreditsRequested.Subscribe(_ => OpenCredits()).AddTo(subscriptions);
            view.BackRequested.Subscribe(_ => Back()).AddTo(subscriptions);
            Observable.FromEvent(h => input.PauseRequested += h, h => input.PauseRequested -= h)
                .Subscribe(_ => Toggle()).AddTo(subscriptions);
            view.ResumeRequested.Subscribe(_ => Resume()).AddTo(subscriptions);
            view.QuitRequested.Subscribe(_ => Quit()).AddTo(subscriptions);
            view.Show(false);
        }

        public void Toggle()
        {
            if (disposed) return;
            if (closePage != null) { closePage(); return; }
            if (IsPaused) { if (restartConfirmationOpen) CancelRestart(); else if (creditsOpen) Back(); else Resume(); return; }
            if (!state.TryEnter(GameplayMode.Paused)) return;
            view.Show(true);
        }

        public void Resume()
        {
            if (disposed || !IsPaused) return;
            creditsOpen = false;
            restartConfirmationOpen = false;
            state.Exit(GameplayMode.Paused);
            view.Show(false);
        }

        private void ReturnToStart()
        {
            if (disposed || !IsPaused) return;
            if (returnToStart?.Invoke() == true) Resume();
        }

        private void Restart()
        {
            if (disposed || !IsPaused) return;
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

        private void OpenCredits()
        {
            if (disposed || !IsPaused || restartConfirmationOpen) return;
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
        }

        // Передаёт управление отдельной вкладке, сохраняя режим паузы.
        public bool OpenPage(Action onBack)
        {
            if (disposed || !IsPaused || closePage != null || creditsOpen || restartConfirmationOpen) return false;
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
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            UnityEngine.Application.Quit();
#endif
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            subscriptions.Dispose();
            // За освобождение курсора отвечает игрок; при выгрузке не захватываем его повторно.
            state.Exit(GameplayMode.Paused, false);
        }
    }
}
