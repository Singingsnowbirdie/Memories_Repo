using Cysharp.Threading.Tasks;
using UnityEngine;
using VContainer.Unity;
using Memories.Gameplay.UI;

namespace Memories.Bootstrap
{
    public sealed class BootstrapEntryPoint : IStartable
    {
        private readonly GameSession session;
        private readonly ApplicationContext application;
        private readonly string locationPath;
        private readonly BrightnessSettings brightness;
        private readonly BrightnessCalibration calibration;

        public BootstrapEntryPoint(GameSession session, ApplicationContext application, string locationPath,
            BrightnessSettings brightness, BrightnessCalibration calibration)
        {
            this.session = session;
            this.application = application;
            this.locationPath = locationPath;
            this.brightness = brightness;
            this.calibration = calibration;
        }

        public void Start() => StartAsync().Forget(Debug.LogException);

        private async UniTask StartAsync()
        {
            if (!brightness.IsCalibrated) await calibration.ShowAsync(application.Token);
            await session.StartSavedGameAsync(locationPath, application.Token);
        }
    }
}
