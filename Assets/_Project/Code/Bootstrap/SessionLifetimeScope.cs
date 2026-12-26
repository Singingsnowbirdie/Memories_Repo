using Memories.Gameplay;
using Memories.Gameplay.Reactions;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using VContainer;
using VContainer.Unity;
using Memories.Gameplay.Memories;
using Memories.Gameplay.Interaction;

namespace Memories.Bootstrap
{
    public sealed class SessionLifetimeScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            builder.Register<SessionContext>(Lifetime.Singleton);
            builder.Register<MemoryCollection>(container => new MemoryCollection(MemoryCatalog.LoadEntries(), container.Resolve<GameSaveService>()), Lifetime.Singleton);
            builder.Register<QuestInventory>(Lifetime.Singleton);
            builder.Register<AchievementManager>(_ => new AchievementManager(
                Resources.LoadAll<AchievementConfig>("Achievements"), AchievementManager.DefaultPath), Lifetime.Singleton);
            builder.Register<CustomVariableStore>(container => new CustomVariableStore(
                container.Resolve<GameSaveService>(), container.Resolve<AchievementManager>()), Lifetime.Singleton);
            builder.Register<ObjectStateStore>(container => new ObjectStateStore(container.Resolve<GameSaveService>()), Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<QuestInventorySave>(container => new QuestInventorySave(
                container.Resolve<QuestInventory>(), QuestItemCatalog.LoadItems(), container.Resolve<GameSaveService>()), Lifetime.Singleton)
                .AsSelf().AsImplementedInterfaces();
            builder.RegisterBuildCallback(container =>
            {
                container.Resolve<SessionContext>();
                container.Resolve<QuestInventorySave>();
                gameObject.AddComponent<ObjectStateSaveDriver>().Store = container.Resolve<ObjectStateStore>();
                // Обработка ввода интерфейса должна сохраняться при одновременной загрузке и выгрузке локаций.
                if (EventSystem.current == null)
                {
                    GameObject events = new GameObject("UI EventSystem");
                    events.transform.SetParent(transform, false);
                    events.AddComponent<EventSystem>();
                    events.AddComponent<InputSystemUIInputModule>();
                }
            });
        }
    }
}
