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
        public event Action<float> MasterChanged;
        public event Action<float> MusicChanged;
        public event Action<float> SoundsChanged;
        public event Action<bool> InvertXChanged;
        public event Action<bool> InvertYChanged;
        [SerializeField] private GameObject panel;
        [SerializeField] private GameObject menuContent;
        [SerializeField] private GameObject settingsContent;
        [SerializeField] private GameObject creditsContent;
        [SerializeField] private Button creditsButton;
        [SerializeField] private Button creditsBack;
        [SerializeField] private GameObject restartConfirmation;
        [SerializeField] private Button cancelRestart;
        [SerializeField] private Slider masterSlider, musicSlider, soundsSlider;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button invertXButton, invertYButton;
        [SerializeField] private Button confirmRestart, returnToStart, restart, quit, settingsBack;
        private bool invertXValue, invertYValue;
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
            settingsBack.onClick.AddListener(() => BackRequested?.Invoke());
            masterSlider.onValueChanged.AddListener(value => { SetSlider(masterSlider, value, "Общая громкость"); MasterChanged?.Invoke(value); });
            musicSlider.onValueChanged.AddListener(value => { SetSlider(musicSlider, value, "Музыка"); MusicChanged?.Invoke(value); });
            soundsSlider.onValueChanged.AddListener(value => { SetSlider(soundsSlider, value, "Другие звуки"); SoundsChanged?.Invoke(value); });
            invertXButton.onClick.AddListener(() => { invertXValue = !invertXValue; SetInversionCaption(invertXButton, "X", invertXValue); InvertXChanged?.Invoke(invertXValue); });
            invertYButton.onClick.AddListener(() => { invertYValue = !invertYValue; SetInversionCaption(invertYButton, "Y", invertYValue); InvertYChanged?.Invoke(invertYValue); });
            panel.SetActive(false);
        }

        private static void SetSlider(Slider slider, float value, string caption)
        {
            slider.SetValueWithoutNotify(value);
            // В иерархии настроек каждый ползунок расположен сразу после своей подписи.
            slider.transform.parent.GetChild(slider.transform.GetSiblingIndex() - 1)
                .GetComponent<TextMeshProUGUI>().text = caption + "  " + Mathf.RoundToInt(value * 100) + "%";
        }

        private static void SetInversionCaption(Button button, string axis, bool enabled)
        {
            button.GetComponentInChildren<TextMeshProUGUI>().text = "Инверсия " + axis + ": " + (enabled ? "вкл." : "выкл.");
        }

        public void ShowSettings(bool visible, float master, float music, float sounds, bool invertX = false, bool invertY = false)
        {
            menuContent.SetActive(!visible);
            settingsContent.SetActive(visible);
            if (visible)
            {
                invertXValue = invertX;
                invertYValue = invertY;
                SetInversionCaption(invertXButton, "X", invertX);
                SetInversionCaption(invertYButton, "Y", invertY);
                SetSlider(masterSlider, master, "Общая громкость");
                SetSlider(musicSlider, music, "Музыка");
                SetSlider(soundsSlider, sounds, "Другие звуки");
            }
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(visible ? masterSlider.gameObject : settingsButton.gameObject);
        }

        public void ShowCredits(bool visible)
        {
            menuContent.SetActive(!visible);
            settingsContent.SetActive(false);
            restartConfirmation.SetActive(false);
            creditsContent.SetActive(visible);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(visible ? creditsBack.gameObject : creditsButton.gameObject);
        }

        public void ShowRestartConfirmation(bool visible)
        {
            menuContent.SetActive(!visible);
            settingsContent.SetActive(false);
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
            settingsContent.SetActive(false);
            restartConfirmation.SetActive(false);
            creditsContent.SetActive(false);
            panel.SetActive(visible);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(visible ? resume.gameObject : null);
        }

    }
}
