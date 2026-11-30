using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

namespace Memories.Gameplay.UI
{
    public sealed class PauseMenuView : MonoBehaviour, IPauseView
    {
        public event Action ResumeRequested;
        public event Action ReturnToStartRequested;
        public event Action RestartRequested;
        public event Action RestartConfirmed;
        public event Action RestartCancelled;
        public event Action QuitRequested;
        public event Action SettingsRequested;
        public event Action CreditsRequested;
        public event Action MemoriesRequested;
        public event Action BackRequested;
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
            "Подсказка: если вы застряли, нажмите «Вернуться в начало локации» в меню паузы"
        };

        // Подключает действия к заранее настроенным элементам префаба.
        private void Awake()
        {
            resume.onClick.AddListener(() => ResumeRequested?.Invoke());
            memoriesButton.onClick.AddListener(() => MemoriesRequested?.Invoke());
            settingsButton.onClick.AddListener(() => SettingsRequested?.Invoke());
            returnToStart.onClick.AddListener(() => ReturnToStartRequested?.Invoke());
            restart.onClick.AddListener(() => RestartRequested?.Invoke());
            creditsButton.onClick.AddListener(() => CreditsRequested?.Invoke());
            quit.onClick.AddListener(() => QuitRequested?.Invoke());
            confirmRestart.onClick.AddListener(() => RestartConfirmed?.Invoke());
            cancelRestart.onClick.AddListener(() => RestartCancelled?.Invoke());
            creditsBack.onClick.AddListener(() => BackRequested?.Invoke());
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
                hint.text = Hints[nextHint];
                nextHint = (nextHint + 1) % Hints.Length;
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
