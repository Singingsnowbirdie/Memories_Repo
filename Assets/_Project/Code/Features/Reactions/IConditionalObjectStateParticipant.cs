namespace Memories.Gameplay.Reactions
{
    // Компоненты с необязательным состоянием могут указать, нужно ли сохранять эту конфигурацию.
    public interface IConditionalObjectStateParticipant : IObjectStateParticipant
    {
        bool RequiresPersistence { get; }
    }
}
