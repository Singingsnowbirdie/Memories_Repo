using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using R3;

namespace Memories.Gameplay.UI
{
    public sealed class BrightnessCalibration : IDisposable
    {
        private readonly BrightnessSettings settings;
        private readonly BrightnessCalibrationView view;
        private readonly CompositeDisposable subscriptions = new CompositeDisposable();
        private UniTaskCompletionSource completion;
        private bool disposed;

        public BrightnessCalibration(BrightnessSettings settings, BrightnessCalibrationView view)
        {
            this.settings = settings;
            this.view = view;
            view.ValueChanged.Subscribe(value => { settings.SetBrightness(value); view.SetValue(settings.Value); }).AddTo(subscriptions);
            view.ResetRequested.Subscribe(_ => { settings.SetBrightness(BrightnessSettings.Default); view.SetValue(settings.Value); }).AddTo(subscriptions);
            view.Confirmed.Subscribe(_ =>
            {
                if (completion == null) return;
                settings.ConfirmCalibration();
                completion.TrySetResult();
            }).AddTo(subscriptions);
        }

        public async UniTask ShowAsync(CancellationToken cancellationToken)
        {
            if (disposed) throw new ObjectDisposedException(nameof(BrightnessCalibration));
            if (completion != null) throw new InvalidOperationException("Калибровка яркости уже открыта.");
            float previous = settings.Value;
            bool confirmed = false;
            completion = new UniTaskCompletionSource();
            try
            {
                view.Show(settings.Value);
                await completion.Task.AttachExternalCancellation(cancellationToken);
                confirmed = true;
            }
            finally
            {
                completion = null;
                if (!confirmed) settings.SetBrightness(previous);
                if (view != null) view.Hide();
            }
        }

        public void Dispose()
        {
            disposed = true;
            completion?.TrySetCanceled();
            subscriptions.Dispose();
        }
    }
}
