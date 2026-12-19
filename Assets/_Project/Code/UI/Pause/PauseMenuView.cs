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
        private static readonly string[] Hints =
        {
            "Подсказка: удерживайте Shift, чтобы бежать",
            "Подсказка: если не знаете, что делать дальше, нажмите Q во время игры",
            "Подсказка: если вы застряли, нажмите «Вернуться в начало локации»",
            "Подсказка: в настройках можно изменить общую громкость, громкость музыки и других звуков",
            "Подсказка: в настройках можно инвертировать движение камеры по осям X и Y"
        };

        // Подключает действия к заранее настроенным элементам префаба.
        private void Awake()
        {
            panel.SetActive(false);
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
                hint.text = nextHint < Hints.Length ? Hints[nextHint] :
                    Screen.fullScreen
                        ? "Подсказка: в настройках можно переключиться на оконный режим"
                        : "Подсказка: в настройках можно переключиться на полноэкранный режим";
                nextHint = (nextHint + 1) % (Hints.Length + 1);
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
