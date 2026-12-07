using R3;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Memories.Gameplay.UI
{
    public sealed class SettingsView : MonoBehaviour
    {
        private readonly Subject<float> masterChanged = new Subject<float>();
        public Observable<float> MasterChanged => masterChanged;
        private readonly Subject<float> musicChanged = new Subject<float>();
        public Observable<float> MusicChanged => musicChanged;
        private readonly Subject<float> soundsChanged = new Subject<float>();
        public Observable<float> SoundsChanged => soundsChanged;
        private readonly Subject<float> hintIntervalChanged = new Subject<float>();
        public Observable<float> HintIntervalChanged => hintIntervalChanged;
        private readonly Subject<bool> invertXChanged = new Subject<bool>();
        public Observable<bool> InvertXChanged => invertXChanged;
        private readonly Subject<bool> invertYChanged = new Subject<bool>();
        public Observable<bool> InvertYChanged => invertYChanged;
        private readonly Subject<bool> fullScreenChanged = new Subject<bool>();
        public Observable<bool> FullScreenChanged => fullScreenChanged;
        public Observable<Unit> BackRequested => settingsBack.OnClickAsObservable();
        [SerializeField] private GameObject panel;
        [SerializeField] private Slider masterSlider, musicSlider, soundsSlider;
        [SerializeField] private Slider hintIntervalSlider;
        [SerializeField] private Button invertXButton, invertYButton, settingsBack;
        [SerializeField] private Button fullScreenButton;
        private bool invertXValue, invertYValue;
        private bool fullScreenValue;

        // Подключает обработчики к готовым элементам панели.
        private void Awake()
        {
            masterChanged.AddTo(this);
            musicChanged.AddTo(this);
            soundsChanged.AddTo(this);
            hintIntervalChanged.AddTo(this);
            invertXChanged.AddTo(this);
            invertYChanged.AddTo(this);
            fullScreenChanged.AddTo(this);
            masterSlider.onValueChanged.AsObservable().Subscribe(value => { SetSlider(masterSlider, value, "Общая громкость"); masterChanged.OnNext(value); }).AddTo(this);
            musicSlider.onValueChanged.AsObservable().Subscribe(value => { SetSlider(musicSlider, value, "Музыка"); musicChanged.OnNext(value); }).AddTo(this);
            soundsSlider.onValueChanged.AsObservable().Subscribe(value => { SetSlider(soundsSlider, value, "Другие звуки"); soundsChanged.OnNext(value); }).AddTo(this);
            hintIntervalSlider.onValueChanged.AsObservable().Subscribe(value => { SetHintInterval(value); hintIntervalChanged.OnNext(value); }).AddTo(this);
            invertXButton.OnClickAsObservable().Subscribe(_ => { invertXValue = !invertXValue; SetInversionCaption(invertXButton, "X", invertXValue); invertXChanged.OnNext(invertXValue); }).AddTo(this);
            invertYButton.OnClickAsObservable().Subscribe(_ => { invertYValue = !invertYValue; SetInversionCaption(invertYButton, "Y", invertYValue); invertYChanged.OnNext(invertYValue); }).AddTo(this);
            fullScreenButton.OnClickAsObservable().Subscribe(_ =>
            {
                fullScreenValue = !fullScreenValue;
                SetFullScreenCaption();
                fullScreenChanged.OnNext(fullScreenValue);
            }).AddTo(this);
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

        private void SetFullScreenCaption() => fullScreenButton.GetComponentInChildren<TextMeshProUGUI>().text =
            "Режим экрана: " + (fullScreenValue ? "Полный экран" : "В окне");

        private void SetHintInterval(float seconds)
        {
            hintIntervalSlider.SetValueWithoutNotify(seconds);
            hintIntervalSlider.transform.parent.GetChild(hintIntervalSlider.transform.GetSiblingIndex() - 1)
                .GetComponent<TextMeshProUGUI>().text = "Подсказки: каждые " + Mathf.RoundToInt(seconds) + " сек.";
        }

        public void Show(float master, float music, float sounds, bool invertX = false, bool invertY = false,
            int hintInterval = HintFrequencySettings.DefaultSeconds, bool fullScreen = false)
        {
            panel.SetActive(true);
            invertXValue = invertX;
            invertYValue = invertY;
            fullScreenValue = fullScreen;
            SetFullScreenCaption();
            SetInversionCaption(invertXButton, "X", invertX);
            SetInversionCaption(invertYButton, "Y", invertY);
            SetSlider(masterSlider, master, "Общая громкость");
            SetSlider(musicSlider, music, "Музыка");
            SetSlider(soundsSlider, sounds, "Другие звуки");
            SetHintInterval(hintInterval);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(masterSlider.gameObject);
        }

        public void Hide() => panel.SetActive(false);
    }
}
