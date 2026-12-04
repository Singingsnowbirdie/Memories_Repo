using Memories.Gameplay.Reactions;
using VContainer;
using Memories.Contracts;
using VContainer.Unity;
using Memories.Gameplay.Player;
using Memories.Gameplay.Interaction;
using Memories.Gameplay.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using Memories.Gameplay.Memories;
using Memories.Gameplay.Triggers;

namespace Memories.Bootstrap
{
    public sealed class LocationLifetimeScope : LifetimeScope
    {
        // Игровые сервисы на время сессии находятся в Bootstrap независимо от подгружаемого окружения.
        public Scene InitialScene { get; set; }
        public Transform SpawnPoint { get; set; }
        protected override void Configure(IContainerBuilder builder)
        {
            builder.Register<LocationContext>(Lifetime.Singleton);
            builder.Register<GameplayModeState>(Lifetime.Singleton);
            builder.Register<ReactionManager>(container => new ReactionManager(
                container.Resolve<StoryTextPresenter>(), container.Resolve<MemoryPresenter>(), container.Resolve<GameSession>(),
                container.Resolve<QuestInventory>(), container.Resolve<CustomVariableStore>(),
                container.Resolve<PlayerLookAction>(), container.Resolve<GameplayModeState>(),
                container.Resolve<HintFrequencySettings>()), Lifetime.Singleton)
                .AsSelf().AsImplementedInterfaces();
            builder.RegisterBuildCallback(container => container.Resolve<LocationContext>());
            builder.Register<PlayerMotor>(container => PlayerFactory.Create(this, container.Resolve<PlayerMovementSettings>()), Lifetime.Singleton)
                .AsSelf().As<IPlayerView>();
            builder.Register<PlayerMovementModel>(Lifetime.Singleton);
            builder.Register<PlayerLookAction>(Lifetime.Singleton);
            builder.Register<PlayerPresenter>(Lifetime.Singleton);
            builder.RegisterEntryPoint<PlayerEntryPoint>();
            builder.Register<InteractionProbe>(container => new InteractionProbe(
                container.Resolve<PlayerMotor>().GetComponentInChildren<Camera>()), Lifetime.Singleton);
            builder.Register<IInteractionView>(container =>
            {
                InteractionHud prefab = Resources.Load<InteractionHud>("InteractionHud");
                if (prefab == null) throw new System.InvalidOperationException("InteractionHud prefab is missing.");
                InteractionHud hud = Instantiate(prefab, transform, false);
                hud.GetComponent<InventoryHud>().Initialize(container.Resolve<QuestInventory>(),
                    container.Resolve<GameplayModeState>());
                return hud;
            }, Lifetime.Singleton);
            builder.Register<InteractionPresenter>(Lifetime.Singleton);
            builder.RegisterEntryPoint<InteractionEntryPoint>();
            builder.Register<IStoryTextView>(container =>
            {
                StoryTextView prefab = Resources.Load<StoryTextView>("StoryTextView");
                if (prefab == null) throw new System.InvalidOperationException("StoryTextView prefab is missing.");
                return Instantiate(prefab, transform, false);
            }, Lifetime.Singleton);
            builder.Register<StoryTextPresenter>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<IPauseView>(container =>
            {
                PauseMenuView prefab = Resources.Load<PauseMenuView>("PauseMenuView");
                if (prefab == null) throw new System.InvalidOperationException("PauseMenuView prefab is missing.");
                return Instantiate(prefab, transform, false);
            }, Lifetime.Singleton);
            builder.Register<MemoryLibraryView>(container =>
                ((PauseMenuView)container.Resolve<IPauseView>()).GetComponent<MemoryLibraryView>(), Lifetime.Singleton);
            builder.Register<MemoryLibraryPresenter>(Lifetime.Singleton);
            builder.Register<SettingsView>(container =>
                ((PauseMenuView)container.Resolve<IPauseView>()).GetComponent<SettingsView>(), Lifetime.Singleton);
            builder.Register<SettingsPresenter>(Lifetime.Singleton);
            builder.Register<PausePresenter>(container => new PausePresenter(
                container.Resolve<IPauseInput>(), container.Resolve<IPauseView>(),
                container.Resolve<GameplayModeState>(),
                container.Resolve<GameSession>().ReturnToLocationStart,
                container.Resolve<GameSession>().RestartGame), Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.RegisterBuildCallback(container => container.Resolve<PausePresenter>());
            builder.Register<IMemoryView>(container =>
            {
                MemoryView prefab = Resources.Load<MemoryView>("MemoryView");
                if (prefab == null) throw new System.InvalidOperationException("MemoryView prefab is missing.");
                return Instantiate(prefab, transform, false);
            }, Lifetime.Singleton);
            builder.Register<MemoryPresenter>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<IMemorySound>(container =>
            {
                GameObject audio = new GameObject("Memory sounds");
                audio.transform.SetParent(transform, false);
                MemorySoundPlayer player = audio.AddComponent<MemorySoundPlayer>();
                player.Initialize(container.Resolve<AudioVolumeSettings>());
                return player;
            }, Lifetime.Singleton);
            builder.Register<IMemoryMusic>(container =>
            {
                GameObject audio = new GameObject("Memory music");
                audio.transform.SetParent(transform, false);
                MemoryMusicPlayer player = audio.AddComponent<MemoryMusicPlayer>();
                player.Initialize(container.Resolve<AudioVolumeSettings>());
                return player;
            }, Lifetime.Singleton);
            builder.RegisterBuildCallback(container =>
            {
                // Регистрируем обработку Escape после паузы: режим чтения перехватывает клавишу, закрывая своё окно.
                container.Resolve<PausePresenter>();
                MemoryPresenter presenter = container.Resolve<MemoryPresenter>();
                container.Resolve<MemoryLibraryPresenter>();
                container.Resolve<SettingsPresenter>();
            });
        }
    }
}
