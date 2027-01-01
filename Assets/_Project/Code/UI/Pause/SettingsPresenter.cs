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
        private readonly Func<Action, bool> openPage;
        private readonly Action closePage;
        private readonly AudioVolumeSettings audio;
        private readonly CursorSettings cursor;
        private readonly DisplaySettings display;
        private readonly BrightnessCalibration calibration;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private readonly Camera camera;
        private readonly FpsCounter fpsCounter;
        private readonly BrightnessSettings brightness;
        private readonly bool shadowsSupported, contactSupported;
        private bool invertX, invertY, fullScreen, vSync, showFps;
        private float sensitivity, initialBrightness;
        private Vector2Int resolution;
        private int frameLimit;
        private GraphicsPreset initialPreset;
        private bool qualityChanged, brightnessChanged;
        private bool calibrating;
        private bool open, disposed;

        public SettingsPresenter(SettingsView view, IPauseView menu, PausePresenter pause,
            AudioVolumeSettings audio, CursorSettings cursor, DisplaySettings display,
            BrightnessCalibration calibration, PlayerMotor player, FpsCounter fpsCounter, BrightnessSettings brightness)
            : this(view, (pause.OpenPage, pause.ClosePage), audio, cursor, display, calibration,
                player.GetComponentInChildren<Camera>(true), fpsCounter, brightness)
        {
            menu.SettingsRequested.Subscribe(_ => Open()).AddTo(subscriptions);
        }

        internal SettingsPresenter(SettingsView view, (Func<Action, bool> Open, Action Close) pages,
            AudioVolumeSettings audio, CursorSettings cursor, DisplaySettings display,
            BrightnessCalibration calibration, Camera camera, FpsCounter fpsCounter, BrightnessSettings brightness)
        {
            this.view = view;
            openPage = pages.Open;
            closePage = pages.Close;
            this.audio = audio;
            this.cursor = cursor;
            this.display = display;
            this.calibration = calibration;
            this.brightness = brightness;
            this.fpsCounter = fpsCounter;
            view.AcceptRequested.Subscribe(_ => Close(true)).AddTo(subscriptions);
            view.CancelRequested.Subscribe(_ => Close(false)).AddTo(subscriptions);
            view.MasterChanged.Subscribe(audio.SetMaster).AddTo(subscriptions);
            view.MusicChanged.Subscribe(audio.SetMusic).AddTo(subscriptions);
            view.SoundsChanged.Subscribe(audio.SetSounds).AddTo(subscriptions);
            view.AmbientChanged.Subscribe(audio.SetAmbient).AddTo(subscriptions);
            view.InvertXChanged.Subscribe(value => invertX = value).AddTo(subscriptions);
            view.InvertYChanged.Subscribe(value => invertY = value).AddTo(subscriptions);
            view.SensitivityChanged.Subscribe(value => sensitivity = value).AddTo(subscriptions);
            view.FullScreenChanged.Subscribe(value => fullScreen = value).AddTo(subscriptions);
            view.ResolutionChanged.Subscribe(value => resolution = value).AddTo(subscriptions);
            view.FrameLimitChanged.Subscribe(value => frameLimit = value).AddTo(subscriptions);
            view.VSyncChanged.Subscribe(value =>
            {
                vSync = value;
                view.SetFrameTiming(frameLimit, vSync);
            }).AddTo(subscriptions);
            view.FpsCounterChanged.Subscribe(value => showFps = value).AddTo(subscriptions);

            this.camera = camera;
            shadowsSupported = display.ApplyGraphics(camera);
            contactSupported = display.ApplyContactShadows(camera);

            void BindQuality<T>(Observable<T> changes, Action<T> apply)
            {
                changes.Subscribe(value =>
                {
                    qualityChanged = true;
                    apply(value);
                    view.SetQuality(display, shadowsSupported, contactSupported);
                }).AddTo(subscriptions);
            }

            BindQuality(view.PresetChanged, preset => display.SetPreset(camera, preset));
            BindQuality(view.GlobalIlluminationChanged, display.SetGlobalIllumination);
            BindQuality(view.SimpleGeometryChanged, display.SetSimpleGeometry);
            BindQuality(view.GrassDensityChanged, display.SetGrassDensity);
            BindQuality(view.WaterQualityChanged, display.SetWaterQuality);
            BindQuality(view.FogQualityChanged, display.SetFogQuality);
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
        internal void Open()
        {
            if (disposed || open || !openPage(() => Close(false))) return;
            open = true;
            display.RefreshResolutions();
            ShowResolution();
            initialPreset = display.Preset;
            initialBrightness = brightness.Value;
            qualityChanged = brightnessChanged = false;
            invertX = cursor.InvertX;
            invertY = cursor.InvertY;
            sensitivity = cursor.Sensitivity;
            resolution = display.SelectedResolution;
            fullScreen = display.FullScreen;
            frameLimit = display.FrameLimit;
            vSync = display.VSync;
            showFps = fpsCounter.enabled;
            view.SetFrameTiming(frameLimit, vSync);
            view.SetFpsCounter(showFps);
            view.SetQuality(display, shadowsSupported, contactSupported);
            view.Show(audio.Master, audio.Music, audio.Sounds, audio.Ambient, invertX, invertY, fullScreen, sensitivity);
        }

        private void DiscardPreview()
        {
            audio.DiscardChanges();
            if (qualityChanged) display.ApplyPreset(camera, initialPreset);
            if (brightnessChanged) brightness.SetBrightness(initialBrightness);
        }

        private void Close(bool accept)
        {
            if (disposed || !open || calibrating) return;
            open = false;
            if (accept)
            {
                if (invertX != cursor.InvertX) cursor.SetInvertX(invertX);
                if (invertY != cursor.InvertY) cursor.SetInvertY(invertY);
                if (sensitivity != cursor.Sensitivity) cursor.SetSensitivity(sensitivity);
                StoryLanguage.Apply(view.SelectedLanguage);
                audio.Save();
                if (brightnessChanged) brightness.ConfirmCalibration();
                if (qualityChanged) display.SaveQuality();
                display.SetFrameTiming(frameLimit, vSync);
                display.SetScreen(fullScreen, resolution);
                if (showFps != fpsCounter.enabled) fpsCounter.Toggle();
            }
            else DiscardPreview();
            view.Hide();
            closePage();
        }

        private async UniTask CalibrateBrightnessAsync()
        {
            if (disposed || !open || calibrating) return;
            calibrating = true;
            view.Hide();
            try
            {
                await calibration.ShowAsync(lifetime.Token, saveOnConfirm: false);
                brightnessChanged = true;
            }
            catch (OperationCanceledException) { }
            finally
            {
                calibrating = false;
                if (!disposed && open)
                {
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
            if (open) DiscardPreview();
        }
    }
}
