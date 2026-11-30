using R3;
using System;
using Memories.Gameplay.Memories;

namespace Memories.Gameplay.UI
{
    // Управляет коллекцией и повторным просмотром независимо от меню паузы.
    public sealed class MemoryLibraryPresenter : IDisposable
    {
        private readonly CompositeDisposable subscriptions = new CompositeDisposable();
        private readonly MemoryLibraryView view;
        private readonly IPauseView menu;
        private readonly PausePresenter pause;
        private readonly MemoryCollection collection;
        private readonly MemoryPresenter playback;
        private bool open, replaying, disposed;

        public MemoryLibraryPresenter(MemoryLibraryView view, IPauseView menu, PausePresenter pause,
            MemoryCollection collection, MemoryPresenter playback)
        {
            this.view = view;
            this.menu = menu;
            this.pause = pause;
            this.collection = collection;
            this.playback = playback;
            menu.MemoriesRequested.Subscribe(_ => Open()).AddTo(subscriptions);
            view.BackRequested.Subscribe(_ => Close()).AddTo(subscriptions);
            view.MemoryRequested.Subscribe(Replay).AddTo(subscriptions);
            Observable.FromEvent(h => playback.Closed += h, h => playback.Closed -= h)
                .Subscribe(_ => OnPlaybackClosed()).AddTo(subscriptions);
            Observable.FromEvent<string>(h => collection.Collected += h, h => collection.Collected -= h)
                .Subscribe(OnCollected).AddTo(subscriptions);
            view.Hide();
            UpdateAvailability();
        }

        private void UpdateAvailability() => menu.SetMemoriesAvailable(collection.Memories.Count > 0);
        private void OnCollected(string id) => UpdateAvailability();

        private void Open()
        {
            if (disposed || open || !pause.OpenPage(Close)) return;
            open = true;
            view.Show(collection.Memories);
        }

        private void Close()
        {
            if (disposed || !open || replaying) return;
            open = false;
            view.Hide();
            pause.ClosePage();
        }

        private void Replay(string id)
        {
            if (disposed || !open || replaying) return;
            replaying = true;
            view.Hide();
            if (!playback.ReplayFromCollection(id)) OnPlaybackClosed();
        }

        private void OnPlaybackClosed()
        {
            if (disposed || !replaying) return;
            replaying = false;
            view.Show(collection.Memories);
        }

        public void Dispose()
        {
            disposed = true;
            subscriptions.Dispose();
        }
    }
}
