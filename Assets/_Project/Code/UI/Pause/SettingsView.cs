using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Memories.Gameplay.UI
{
    public sealed class SettingsView : MonoBehaviour
    {
        public event Action<float> MasterChanged;
        public event Action<float> MusicChanged;
        public event Action<float> SoundsChanged;
        public event Action<bool> InvertXChanged;
        public event Action<bool> InvertYChanged;
        public event Action BackRequested;
        [SerializeField] private GameObject panel;
        [SerializeField] private Slider masterSlider, musicSlider, soundsSlider;
        [SerializeField] private Button invertXButton, invertYButton, settingsBack;
        private bool invertXValue, invertYValue;

        // Подключает обработчики к готовым элементам панели.
        private void Awake()
        {
            settingsBack.onClick.AddListener(() => BackRequested?.Invoke());
            masterSlider.onValueChanged.AddListener(value => { SetSlider(masterSlider, value, "Общая громкость"); MasterChanged?.Invoke(value); });
            musicSlider.onValueChanged.AddListener(value => { SetSlider(musicSlider, value, "Музыка"); MusicChanged?.Invoke(value); });
            soundsSlider.onValueChanged.AddListener(value => { SetSlider(soundsSlider, value, "Другие звуки"); SoundsChanged?.Invoke(value); });
            invertXButton.onClick.AddListener(() => { invertXValue = !invertXValue; SetInversionCaption(invertXButton, "X", invertXValue); InvertXChanged?.Invoke(invertXValue); });
            invertYButton.onClick.AddListener(() => { invertYValue = !invertYValue; SetInversionCaption(invertYButton, "Y", invertYValue); InvertYChanged?.Invoke(invertYValue); });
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

        public void Show(float master, float music, float sounds, bool invertX = false, bool invertY = false)
        {
            panel.SetActive(true);
            invertXValue = invertX;
            invertYValue = invertY;
            SetInversionCaption(invertXButton, "X", invertX);
            SetInversionCaption(invertYButton, "Y", invertY);
            SetSlider(masterSlider, master, "Общая громкость");
            SetSlider(musicSlider, music, "Музыка");
            SetSlider(soundsSlider, sounds, "Другие звуки");
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(masterSlider.gameObject);
        }

        public void Hide() => panel.SetActive(false);
    }
}
