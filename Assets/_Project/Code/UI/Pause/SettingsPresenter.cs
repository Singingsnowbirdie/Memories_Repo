using R3;
using System;
using Memories.Gameplay.Player;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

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
        private readonly BrightnessCalibration calibration;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private bool calibrating;
        private bool open, disposed;

        public SettingsPresenter(SettingsView view, IPauseView menu, PausePresenter pause,
            AudioVolumeSettings audio, CursorSettings cursor, HintFrequencySettings hints, DisplaySettings display,
            BrightnessCalibration calibration, PlayerMotor player)
        {
            this.view = view;
            this.menu = menu;
            this.pause = pause;
            this.audio = audio;
            this.cursor = cursor;
            this.hints = hints;
            this.display = display;
            this.calibration = calibration;
            menu.SettingsRequested.Subscribe(_ => Open()).AddTo(subscriptions);
            view.BackRequested.Subscribe(_ => Close()).AddTo(subscriptions);
            view.MasterChanged.Subscribe(audio.SetMaster).AddTo(subscriptions);
            view.MusicChanged.Subscribe(audio.SetMusic).AddTo(subscriptions);
            view.SoundsChanged.Subscribe(audio.SetSounds).AddTo(subscriptions);
            view.AmbientChanged.Subscribe(audio.SetAmbient).AddTo(subscriptions);
            view.HintIntervalChanged.Subscribe(hints.SetInterval).AddTo(subscriptions);
            view.InvertXChanged.Subscribe(cursor.SetInvertX).AddTo(subscriptions);
            view.InvertYChanged.Subscribe(cursor.SetInvertY).AddTo(subscriptions);
            view.SensitivityChanged.Subscribe(cursor.SetSensitivity).AddTo(subscriptions);
            view.FullScreenChanged.Subscribe(display.SetFullScreen).AddTo(subscriptions);
            view.SetParkPlatforms(DisplaySettings.SimpleParkPlatforms);
            QualitySettings.activeQualityLevelChanged += OnQualityLevelChanged;
            view.ParkPlatformsRequested.Subscribe(_ =>
            {
                display.SetSimpleParkPlatforms(!DisplaySettings.SimpleParkPlatforms);
                view.SetParkPlatforms(DisplaySettings.SimpleParkPlatforms);
            }).AddTo(subscriptions);
            Camera camera = player.GetComponentInChildren<Camera>(true);
            bool supported = display.ApplyContactShadows(camera);
            view.SetContactShadows(display.ContactShadows, supported);
            view.ContactShadowsRequested.Subscribe(_ =>
            {
                display.CycleContactShadows(camera);
                view.SetContactShadows(display.ContactShadows, supported);
            }).AddTo(subscriptions);
            view.BrightnessRequested.Subscribe(_ => CalibrateBrightnessAsync().Forget(Debug.LogException)).AddTo(subscriptions);
            view.Hide();
        }

        private void OnQualityLevelChanged(int previous, int current)
        {
            bool simple = DisplaySettings.SimpleParkPlatforms;
            display.ApplyParkPlatforms(simple);
            view.SetParkPlatforms(simple);
        }

        // Открывает настройки с актуальными значениями.
        private void Open()
        {
            if (disposed || open || !pause.OpenPage(Close)) return;
            open = true;
            view.Show(audio.Master, audio.Music, audio.Sounds, audio.Ambient, cursor.InvertX, cursor.InvertY, hints.IntervalSeconds, display.FullScreen, cursor.Sensitivity);
        }

        // Сохраняет изменения и возвращает управление меню паузы.
        private void Close()
        {
            if (disposed || !open || calibrating) return;
            open = false;
            audio.Save();
            hints.Save();
            view.Hide();
            pause.ClosePage();
        }

        private async UniTask CalibrateBrightnessAsync()
        {
            if (disposed || !open || calibrating) return;
            calibrating = true;
            view.Hide();
            try { await calibration.ShowAsync(lifetime.Token); }
            catch (OperationCanceledException) { }
            finally
            {
                calibrating = false;
                if (!disposed && open)
                {
                    view.Show(audio.Master, audio.Music, audio.Sounds, audio.Ambient, cursor.InvertX, cursor.InvertY, hints.IntervalSeconds, display.FullScreen, cursor.Sensitivity);
                    view.ShowGameTab();
                }
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            QualitySettings.activeQualityLevelChanged -= OnQualityLevelChanged;
            lifetime.Cancel();
            lifetime.Dispose();
            subscriptions.Dispose();
            audio.Save();
            hints.Save();
        }
    }
}
