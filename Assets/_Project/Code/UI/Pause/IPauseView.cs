using R3;

namespace Memories.Gameplay.UI
{
    public interface IPauseView
    {
        Observable<Unit> ResumeRequested { get; }
        Observable<Unit> ReturnToStartRequested { get; }
        Observable<Unit> RestartRequested { get; }
        Observable<Unit> RestartConfirmed { get; }
        Observable<Unit> RestartCancelled { get; }
        Observable<Unit> QuitRequested { get; }
        Observable<Unit> SettingsRequested { get; }
        Observable<Unit> CreditsRequested { get; }
        Observable<Unit> MemoriesRequested { get; }
        Observable<Unit> BackRequested { get; }
        void Show(bool visible);
        void SetMemoriesAvailable(bool available);
        void ShowRestartConfirmation(bool visible);
        void ShowCredits(bool visible);
    }
}
