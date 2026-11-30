namespace Memories.Gameplay.Reactions
{
    // Реализуется компонентами с дополнительным сохраняемым состоянием.
    public interface IObjectStateParticipant
    {
        string StateKey { get; }
        string CaptureState();
        void RestoreState(string state);
    }
}
