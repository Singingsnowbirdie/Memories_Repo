using R3;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

namespace Memories.Gameplay.UI
{
    public sealed class PauseMenuView : MonoBehaviour, IPauseView
    {
        public Observable<Unit> ResumeRequested => resume.OnClickAsObservable();
        public Observable<Unit> ReturnToStartRequested => returnToStart.OnClickAsObservable();
        public Observable<Unit> RestartRequested => restart.OnClickAsObservable();
        public Observable<Unit> RestartConfirmed => confirmRestart.OnClickAsObservable();
        public Observable<Unit> RestartCancelled => cancelRestart.OnClickAsObservable();
        public Observable<Unit> QuitRequested => quit.OnClickAsObservable();
        public Observable<Unit> SettingsRequested => settingsButton.OnClickAsObservable();
        public Observable<Unit> CreditsRequested => creditsButton.OnClickAsObservable();
        public Observable<Unit> MemoriesRequested => memoriesButton.OnClickAsObservable();
        public Observable<Unit> BackRequested => creditsBack.OnClickAsObservable();
        [SerializeField] private GameObject panel;
        [SerializeField] private GameObject menuContent;
        [SerializeField] private GameObject creditsContent;
        [SerializeField] private Button creditsButton;
        [SerializeField] private Button creditsBack;
        [SerializeField] private GameObject restartConfirmation;
        [SerializeField] private Button cancelRestart;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button confirmRestart, returnToStart, restart, quit;
        [SerializeField] private Button resume;
        [SerializeField] private TextMeshProUGUI hint;
        private int nextHint;
        [SerializeField] private Button memoriesButton;
        [SerializeField] private UiLocalization localization = new UiLocalization();
        private int currentHint = -1;
        private static readonly (string Key, string Text)[] Hints =
        {
            ("UI.Hint.Run", "Подсказка: удерживайте Shift, чтобы бежать"),
            ("UI.Hint.Help", "Подсказка: если не знаете, что делать дальше, нажмите Q во время игры"),
            ("UI.Hint.Stuck", "Подсказка: если вы застряли, нажмите «Вернуться в начало локации»"),
            ("UI.Hint.Volume", "Подсказка: в настройках можно изменить общую громкость, громкость музыки и других звуков"),
            ("UI.Hint.Invert", "Подсказка: в настройках можно инвертировать движение камеры по осям X и Y"),
            ("UI.Hint.Windowed", "Подсказка: в настройках можно переключиться на оконный режим"),
            ("UI.Hint.Fullscreen", "Подсказка: в настройках можно переключиться на полноэкранный режим")
        };

        // Подключает действия к заранее настроенным элементам префаба.
        private void Awake()
        {
            panel.SetActive(false);
            RefreshLanguage();
            StoryLanguage.Changed += RefreshLanguage;
        }

        private void OnDestroy() => StoryLanguage.Changed -= RefreshLanguage;

        private void RefreshLanguage()
        {
            localization.Refresh();
            if (currentHint >= 0) RefreshHint();
        }

        internal void ShowMainMenuDialog(bool credits)
        {
            panel.SetActive(true);
            hint.gameObject.SetActive(false);
            if (credits) ShowCredits(true);
            else ShowRestartConfirmation(true);
        }

        private void RefreshHint()
        {
            (string key, string text) = Hints[currentHint];
            hint.text = StoryLanguage.ResolveUI(key, text);
        }

        public void ShowCredits(bool visible)
        {
            menuContent.SetActive(!visible);
            restartConfirmation.SetActive(false);
            creditsContent.SetActive(visible);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(visible ? creditsBack.gameObject : creditsButton.gameObject);
        }

        public void ShowRestartConfirmation(bool visible)
        {
            menuContent.SetActive(!visible);
            restartConfirmation.SetActive(visible);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(visible ? cancelRestart.gameObject : resume.gameObject);
        }

        public void SetMemoriesAvailable(bool available)
        {
            memoriesButton.gameObject.SetActive(available);
        }

        public void Show(bool visible)
        {
            if (visible && !panel.activeSelf)
            {
                // Последние две подсказки занимают один слот и зависят от режима экрана.
                currentHint = nextHint == Hints.Length - 2 && !Screen.fullScreen ? nextHint + 1 : nextHint;
                RefreshHint();
                nextHint = (nextHint + 1) % (Hints.Length - 1);
            }
            menuContent.SetActive(true);
            restartConfirmation.SetActive(false);
            creditsContent.SetActive(false);
            panel.SetActive(visible);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(visible ? resume.gameObject : null);
        }

    }
}
