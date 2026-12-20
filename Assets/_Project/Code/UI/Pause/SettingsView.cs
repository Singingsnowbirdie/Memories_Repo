using R3;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Memories.Gameplay.Player;

namespace Memories.Gameplay.UI
{
    public sealed class SettingsView : MonoBehaviour
    {
        private readonly Subject<float> masterChanged = new Subject<float>();
        public Observable<float> MasterChanged => masterChanged;
        private readonly Subject<float> musicChanged = new Subject<float>();
        public Observable<float> MusicChanged => musicChanged;
        private readonly Subject<float> ambientChanged = new Subject<float>();
        public Observable<float> AmbientChanged => ambientChanged;
        private readonly Subject<float> soundsChanged = new Subject<float>();
        public Observable<float> SoundsChanged => soundsChanged;
        private readonly Subject<float> hintIntervalChanged = new Subject<float>();
        public Observable<float> HintIntervalChanged => hintIntervalChanged;
        private readonly Subject<float> sensitivityChanged = new Subject<float>();
        public Observable<float> SensitivityChanged => sensitivityChanged;
        private readonly Subject<bool> invertXChanged = new Subject<bool>();
        public Observable<bool> InvertXChanged => invertXChanged;
        private readonly Subject<bool> invertYChanged = new Subject<bool>();
        public Observable<bool> InvertYChanged => invertYChanged;
        private readonly Subject<bool> fullScreenChanged = new Subject<bool>();
        public Observable<bool> FullScreenChanged => fullScreenChanged;
        public Observable<Unit> BackRequested => settingsBack.OnClickAsObservable();
        public Observable<Unit> BrightnessRequested => brightnessButton.OnClickAsObservable();
        public Observable<Unit> ContactShadowsRequested => contactShadowsButton.OnClickAsObservable();
        [SerializeField] private GameObject panel;
        [SerializeField] private Slider masterSlider, musicSlider, soundsSlider, ambientSlider;
        [SerializeField] private Slider hintIntervalSlider;
        [SerializeField] private Slider sensitivitySlider;
        [SerializeField] private Button invertXButton, invertYButton, settingsBack;
        [SerializeField] private Button fullScreenButton;
        [SerializeField] private Button brightnessButton;
        [SerializeField] private Button contactShadowsButton;
        [SerializeField] private Button parkPlatformsButton;
        public Observable<Unit> ParkPlatformsRequested => parkPlatformsButton.OnClickAsObservable();

        public void SetParkPlatforms(bool simple) =>
            parkPlatformsButton.GetComponentInChildren<TextMeshProUGUI>(true).text =
                "Площадки в парке: " + (simple ? "упрощённые" : "обычные");

        [SerializeField] private Button soundTabButton, controlsTabButton, gameTabButton;
        [SerializeField] private GameObject soundPanel, controlsPanel, gamePanel;
        private bool invertXValue, invertYValue;
        private bool fullScreenValue;

        private enum SettingsTab { Sound, Controls, Game }

        // Подключает обработчики к готовым элементам панели.
        private void Awake()
        {
            masterChanged.AddTo(this);
            musicChanged.AddTo(this);
            soundsChanged.AddTo(this);
            ambientChanged.AddTo(this);
            hintIntervalChanged.AddTo(this);
            sensitivityChanged.AddTo(this);
            invertXChanged.AddTo(this);
            invertYChanged.AddTo(this);
            fullScreenChanged.AddTo(this);
            soundTabButton.OnClickAsObservable().Subscribe(_ => ShowTab(SettingsTab.Sound)).AddTo(this);
            controlsTabButton.OnClickAsObservable().Subscribe(_ => ShowTab(SettingsTab.Controls)).AddTo(this);
            gameTabButton.OnClickAsObservable().Subscribe(_ => ShowTab(SettingsTab.Game)).AddTo(this);
            masterSlider.onValueChanged.AsObservable().Subscribe(value => { SetSlider(masterSlider, value, "Общая громкость"); masterChanged.OnNext(value); }).AddTo(this);
            musicSlider.onValueChanged.AsObservable().Subscribe(value => { SetSlider(musicSlider, value, "Музыка"); musicChanged.OnNext(value); }).AddTo(this);
            soundsSlider.onValueChanged.AsObservable().Subscribe(value => { SetSlider(soundsSlider, value, "Другие звуки"); soundsChanged.OnNext(value); }).AddTo(this);
            ambientSlider.onValueChanged.AsObservable().Subscribe(value => { SetSlider(ambientSlider, value, "Окружение"); ambientChanged.OnNext(value); }).AddTo(this);
            hintIntervalSlider.onValueChanged.AsObservable().Subscribe(value => { SetHintInterval(value); hintIntervalChanged.OnNext(value); }).AddTo(this);
            sensitivitySlider.onValueChanged.AsObservable().Subscribe(value =>
            {
                SetSlider(sensitivitySlider, value, "Чувствительность мыши");
                sensitivityChanged.OnNext(value);
            }).AddTo(this);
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
            button.GetComponentInChildren<TextMeshProUGUI>(true).text = "Инверсия " + axis + ": " + (enabled ? "вкл." : "выкл.");
        }

        private void SetFullScreenCaption() => fullScreenButton.GetComponentInChildren<TextMeshProUGUI>(true).text =
            "Режим экрана: " + (fullScreenValue ? "полный экран" : "в окне");

        public void SetContactShadows(ContactShadowQuality quality, bool supported)
        {
            contactShadowsButton.gameObject.SetActive(supported);
            string caption = quality switch
            {
                ContactShadowQuality.High => "высокое",
                ContactShadowQuality.Off => "выключено",
                _ => "среднее"
            };
            contactShadowsButton.GetComponentInChildren<TextMeshProUGUI>(true).text =
                "Качество контактных теней: " + caption;
        }

        private void SetHintInterval(float seconds)
        {
            hintIntervalSlider.SetValueWithoutNotify(seconds);
            hintIntervalSlider.transform.parent.GetChild(hintIntervalSlider.transform.GetSiblingIndex() - 1)
                .GetComponent<TextMeshProUGUI>().text = "Подсказки: каждые " + Mathf.RoundToInt(seconds) + " с";
        }

        public void Show(float master, float music, float sounds, float ambient, bool invertX = false, bool invertY = false,
            int hintInterval = HintFrequencySettings.DefaultSeconds, bool fullScreen = false,
            float sensitivity = CursorSettings.DefaultSensitivity)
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
            SetSlider(ambientSlider, ambient, "Окружение");
            SetHintInterval(hintInterval);
            SetSlider(sensitivitySlider, sensitivity, "Чувствительность мыши");
            ShowTab(SettingsTab.Sound);
        }

        private void ShowTab(SettingsTab tab)
        {
            soundPanel.SetActive(tab == SettingsTab.Sound);
            controlsPanel.SetActive(tab == SettingsTab.Controls);
            gamePanel.SetActive(tab == SettingsTab.Game);
            soundTabButton.interactable = tab != SettingsTab.Sound;
            controlsTabButton.interactable = tab != SettingsTab.Controls;
            gameTabButton.interactable = tab != SettingsTab.Game;
            if (EventSystem.current != null)
            {
                GameObject firstControl = tab == SettingsTab.Sound ? masterSlider.gameObject :
                    tab == SettingsTab.Controls ? invertXButton.gameObject : hintIntervalSlider.gameObject;
                EventSystem.current.SetSelectedGameObject(firstControl);
            }
        }

        public void Hide() => panel.SetActive(false);
        public void ShowGameTab() => ShowTab(SettingsTab.Game);
    }
}
