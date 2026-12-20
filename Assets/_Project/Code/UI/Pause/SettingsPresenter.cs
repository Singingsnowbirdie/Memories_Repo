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
            BrightnessCalibration calibration, PlayerMotor player, FpsCounter fpsCounter)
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
            view.ResolutionChanged.Subscribe(display.SetResolution).AddTo(subscriptions);
            view.SetFrameTiming(display.FrameLimit, display.VSync);
            view.FrameLimitChanged.Subscribe(limit =>
            {
                display.SetFrameLimit(limit);
                view.SetFrameTiming(display.FrameLimit, display.VSync);
            }).AddTo(subscriptions);
            view.VSyncChanged.Subscribe(enabled =>
            {
                display.SetVSync(enabled);
                view.SetFrameTiming(display.FrameLimit, display.VSync);
            }).AddTo(subscriptions);
            view.SetFpsCounter(fpsCounter.enabled);
            view.FpsCounterChanged.Subscribe(visible =>
            {
                if (visible != fpsCounter.enabled) fpsCounter.Toggle();
            }).AddTo(subscriptions);

            Camera camera = player.GetComponentInChildren<Camera>(true);
            bool shadowsSupported = display.ApplyGraphics(camera);
            bool contactSupported = display.ApplyContactShadows(camera);
            view.SetQuality(display, shadowsSupported, contactSupported);

            void BindQuality<T>(Observable<T> changes, Action<T> apply)
            {
                changes.Subscribe(value =>
                {
                    apply(value);
                    view.SetQuality(display, shadowsSupported, contactSupported);
                }).AddTo(subscriptions);
            }

            BindQuality(view.PresetChanged, preset => display.SetPreset(camera, preset));
            BindQuality(view.SimpleGeometryChanged, display.SetSimpleGeometry);
            BindQuality(view.GrassDensityChanged, display.SetGrassDensity);
            BindQuality(view.AntiAliasingChanged, mode => display.SetAntiAliasing(camera, mode));
            BindQuality(view.RenderScaleChanged, percent => display.SetRenderScale(camera, percent));
            BindQuality(view.ShadowDistanceChanged, meters => display.SetShadowDistance(camera, meters));
            BindQuality(view.RealtimeShadowsChanged, quality => display.SetRealtimeShadows(camera, quality));
            BindQuality(view.ContactShadowsChanged, quality => display.SetContactShadows(camera, quality));
            view.BrightnessRequested.Subscribe(_ => CalibrateBrightnessAsync().Forget(Debug.LogException)).AddTo(subscriptions);
            view.Hide();
        }

        private void ShowResolution() =>
            view.SetResolutions(display.Resolutions, display.SelectedResolution, display.CanChangeResolution);

        // Открывает настройки с актуальными значениями.
        private void Open()
        {
            if (disposed || open || !pause.OpenPage(Close)) return;
            open = true;
            display.RefreshResolutions();
            ShowResolution();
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
            lifetime.Cancel();
            lifetime.Dispose();
            subscriptions.Dispose();
            audio.Save();
            hints.Save();
        }
    }
}
