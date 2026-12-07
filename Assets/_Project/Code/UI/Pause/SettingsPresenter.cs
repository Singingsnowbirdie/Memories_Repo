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
        private readonly HintFrequencySettings hints;
        private readonly DisplaySettings display;
        private bool open, disposed;

        public SettingsPresenter(SettingsView view, IPauseView menu, PausePresenter pause,
            AudioVolumeSettings audio, CursorSettings cursor, HintFrequencySettings hints, DisplaySettings display)
        {
            this.view = view;
            this.menu = menu;
            this.pause = pause;
            this.audio = audio;
            this.cursor = cursor;
            this.hints = hints;
            this.display = display;
            menu.SettingsRequested.Subscribe(_ => Open()).AddTo(subscriptions);
            view.BackRequested.Subscribe(_ => Close()).AddTo(subscriptions);
            view.MasterChanged.Subscribe(audio.SetMaster).AddTo(subscriptions);
            view.MusicChanged.Subscribe(audio.SetMusic).AddTo(subscriptions);
            view.SoundsChanged.Subscribe(audio.SetSounds).AddTo(subscriptions);
            view.HintIntervalChanged.Subscribe(hints.SetInterval).AddTo(subscriptions);
            view.InvertXChanged.Subscribe(cursor.SetInvertX).AddTo(subscriptions);
            view.InvertYChanged.Subscribe(cursor.SetInvertY).AddTo(subscriptions);
            view.FullScreenChanged.Subscribe(display.SetFullScreen).AddTo(subscriptions);
            view.Hide();
        }

        // Открывает настройки с актуальными значениями.
        private void Open()
        {
            if (disposed || open || !pause.OpenPage(Close)) return;
            open = true;
            view.Show(audio.Master, audio.Music, audio.Sounds, cursor.InvertX, cursor.InvertY, hints.IntervalSeconds, display.FullScreen);
        }

        // Сохраняет изменения и возвращает управление меню паузы.
        private void Close()
        {
            if (disposed || !open) return;
            open = false;
            audio.Save();
            hints.Save();
            view.Hide();
            pause.ClosePage();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            subscriptions.Dispose();
            audio.Save();
            hints.Save();
        }
    }
}
