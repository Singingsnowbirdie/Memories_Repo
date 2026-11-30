using System;

namespace Memories.Gameplay.UI
{
    public interface IPauseView
    {
        event Action ResumeRequested;
        event Action ReturnToStartRequested;
        event Action RestartRequested;
        event Action RestartConfirmed;
        event Action RestartCancelled;
        event Action QuitRequested;
        event Action SettingsRequested;
        event Action CreditsRequested;
        event Action MemoriesRequested;
        event Action BackRequested;
        void Show(bool visible);
        void SetMemoriesAvailable(bool available);
        void ShowRestartConfirmation(bool visible);
        void ShowCredits(bool visible);
    }
}
