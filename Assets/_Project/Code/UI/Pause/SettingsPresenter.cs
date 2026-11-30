using R3;
using System;
using Memories.Gameplay.Player;

namespace Memories.Gameplay.UI
{
    public sealed class SettingsPresenter : IDisposable
    {
        private readonly CompositeDisposable subscriptions = new CompositeDisposable();
        private readonly SettingsView view;
        private readonly IPauseView menu;
        private readonly PausePresenter pause;
        private readonly AudioVolumeSettings audio;
        private readonly CursorSettings cursor;
        private bool open, disposed;

        public SettingsPresenter(SettingsView view, IPauseView menu, PausePresenter pause,
            AudioVolumeSettings audio, CursorSettings cursor)
        {
            this.view = view;
            this.menu = menu;
            this.pause = pause;
            this.audio = audio;
            this.cursor = cursor;
            menu.SettingsRequested.Subscribe(_ => Open()).AddTo(subscriptions);
            view.BackRequested.Subscribe(_ => Close()).AddTo(subscriptions);
            view.MasterChanged.Subscribe(audio.SetMaster).AddTo(subscriptions);
            view.MusicChanged.Subscribe(audio.SetMusic).AddTo(subscriptions);
            view.SoundsChanged.Subscribe(audio.SetSounds).AddTo(subscriptions);
            view.InvertXChanged.Subscribe(cursor.SetInvertX).AddTo(subscriptions);
            view.InvertYChanged.Subscribe(cursor.SetInvertY).AddTo(subscriptions);
            view.Hide();
        }

        // Открывает настройки с актуальными значениями.
        private void Open()
        {
            if (disposed || open || !pause.OpenPage(Close)) return;
            open = true;
            view.Show(audio.Master, audio.Music, audio.Sounds, cursor.InvertX, cursor.InvertY);
        }

        // Сохраняет изменения и возвращает управление меню паузы.
        private void Close()
        {
            if (disposed || !open) return;
            open = false;
            audio.Save();
            view.Hide();
            pause.ClosePage();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            subscriptions.Dispose();
            audio.Save();
        }
    }
}
