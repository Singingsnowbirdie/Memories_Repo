using R3;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;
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
        private readonly Subject<float> sensitivityChanged = new Subject<float>();
        public Observable<float> SensitivityChanged => sensitivityChanged;
        private readonly Subject<bool> invertXChanged = new Subject<bool>();
        public Observable<bool> InvertXChanged => invertXChanged;
        private readonly Subject<bool> invertYChanged = new Subject<bool>();
        public Observable<bool> InvertYChanged => invertYChanged;
        public Observable<Unit> AcceptRequested => settingsAccept.OnClickAsObservable();
        public Observable<Unit> CancelRequested => settingsCancel.OnClickAsObservable();
        public Observable<Unit> BrightnessRequested => brightnessButton.OnClickAsObservable();
        private static readonly int[] Distances = { 15, 30, 50 };
        private static readonly int[] FrameLimits = { -1, 30, 60, 90, 120 };
        private static readonly ContactShadowQuality[] ContactModes =
            { ContactShadowQuality.Off, ContactShadowQuality.Medium, ContactShadowQuality.High };
        private static readonly AntialiasingMode[] AntiAliasingModes =
            { AntialiasingMode.None, AntialiasingMode.FastApproximateAntialiasing, AntialiasingMode.SubpixelMorphologicalAntiAliasing };
        private readonly List<Vector2Int> sizes = new List<Vector2Int>();

        public Observable<bool> FullScreenChanged => fullScreenDropdown.onValueChanged.AsObservable().Select(i => i == 1);
        public Observable<Vector2Int> ResolutionChanged => resolutionDropdown.onValueChanged.AsObservable().Select(i => sizes[i]);
        public Observable<GraphicsPreset> PresetChanged => presetDropdown.onValueChanged.AsObservable().Select(i => (GraphicsPreset)i);
        public Observable<RealtimeShadowQuality> RealtimeShadowsChanged => realtimeShadowsDropdown.onValueChanged.AsObservable().Select(i => (RealtimeShadowQuality)i);
        public Observable<int> ShadowDistanceChanged => shadowDistanceDropdown.onValueChanged.AsObservable().Select(i => Distances[i]);
        public Observable<ContactShadowQuality> ContactShadowsChanged => contactShadowsDropdown.onValueChanged.AsObservable().Select(i => ContactModes[i]);
        public Observable<bool> SimpleGeometryChanged => geometryDropdown.onValueChanged.AsObservable().Select(i => i == 1);
        public Observable<bool> GlobalIlluminationChanged => globalIlluminationDropdown.onValueChanged.AsObservable().Select(i => i == 1);
        public Observable<int> GrassDensityChanged => grassDensityDropdown.onValueChanged.AsObservable().Select(i => (i + 1) * 25);
        public Observable<WaterQuality> WaterQualityChanged => waterQualityDropdown.onValueChanged.AsObservable().Select(i => (WaterQuality)i);
        public Observable<FogQuality> FogQualityChanged => fogQualityDropdown.onValueChanged.AsObservable().Select(i => (FogQuality)i);
        public Observable<AntialiasingMode> AntiAliasingChanged => antiAliasingDropdown.onValueChanged.AsObservable().Select(i => AntiAliasingModes[i]);
        public Observable<int> RenderScaleChanged => renderScaleDropdown.onValueChanged.AsObservable().Select(i => 50 + i * DisplaySettings.RenderScaleStep);
        public Observable<int> FrameLimitChanged => frameLimitDropdown.onValueChanged.AsObservable().Select(i => FrameLimits[i]);
        public Observable<bool> VSyncChanged => vSyncDropdown.onValueChanged.AsObservable().Select(i => i == 1);
        public Observable<bool> FpsCounterChanged => fpsCounterDropdown.onValueChanged.AsObservable().Select(i => i == 1);

        [SerializeField] private GameObject panel;
        [SerializeField] private Slider masterSlider, musicSlider, soundsSlider, ambientSlider;
        [SerializeField] private TMP_Dropdown languageDropdown;
        [SerializeField] private Slider sensitivitySlider;
        [SerializeField] private Button invertXButton, invertYButton, settingsAccept, settingsCancel;
        [SerializeField] private TMP_Dropdown geometryDropdown;
        [SerializeField] private TMP_Dropdown globalIlluminationDropdown;
        [SerializeField] private Button brightnessButton;
        [SerializeField] private TMP_Dropdown presetDropdown, fullScreenDropdown, resolutionDropdown;
        [SerializeField] private TMP_Dropdown realtimeShadowsDropdown, shadowDistanceDropdown, contactShadowsDropdown;
        [SerializeField] private TMP_Dropdown grassDensityDropdown, antiAliasingDropdown, renderScaleDropdown;
        [SerializeField] private TMP_Dropdown waterQualityDropdown;
        [SerializeField] private TMP_Dropdown fogQualityDropdown;
        [SerializeField] private TMP_Dropdown frameLimitDropdown, vSyncDropdown, fpsCounterDropdown;
        [SerializeField] private Button soundTabButton, controlsTabButton, gameTabButton, graphicsTabButton;
        [SerializeField] private GameObject soundPanel, controlsPanel, gamePanel, graphicsPanel;
        internal int SelectedLanguage => languageDropdown.value;

        private bool invertXValue, invertYValue;

        private enum SettingsTab { Sound, Controls, Game, Graphics }

        // Подключает обработчики к готовым элементам панели.
        private void Awake()
        {
            languageDropdown.ClearOptions();
            languageDropdown.AddOptions(new List<string>(StoryLanguage.Names));

            masterChanged.AddTo(this);
            musicChanged.AddTo(this);
            soundsChanged.AddTo(this);
            ambientChanged.AddTo(this);
            sensitivityChanged.AddTo(this);
            invertXChanged.AddTo(this);
            invertYChanged.AddTo(this);
            soundTabButton.OnClickAsObservable().Subscribe(_ => ShowTab(SettingsTab.Sound)).AddTo(this);
            controlsTabButton.OnClickAsObservable().Subscribe(_ => ShowTab(SettingsTab.Controls)).AddTo(this);
            gameTabButton.OnClickAsObservable().Subscribe(_ => ShowTab(SettingsTab.Game)).AddTo(this);
            graphicsTabButton.OnClickAsObservable().Subscribe(_ => ShowTab(SettingsTab.Graphics)).AddTo(this);
            masterSlider.onValueChanged.AsObservable().Subscribe(value => { SetSlider(masterSlider, value, StoryLanguage.ResolveUI("UI.Audio.Master", "Общая громкость")); masterChanged.OnNext(value); }).AddTo(this);
            musicSlider.onValueChanged.AsObservable().Subscribe(value => { SetSlider(musicSlider, value, StoryLanguage.ResolveUI("UI.Audio.Music", "Музыка")); musicChanged.OnNext(value); }).AddTo(this);
            soundsSlider.onValueChanged.AsObservable().Subscribe(value => { SetSlider(soundsSlider, value, StoryLanguage.ResolveUI("UI.Audio.Sounds", "Другие звуки")); soundsChanged.OnNext(value); }).AddTo(this);
            ambientSlider.onValueChanged.AsObservable().Subscribe(value => { SetSlider(ambientSlider, value, StoryLanguage.ResolveUI("UI.Audio.Ambient", "Окружение")); ambientChanged.OnNext(value); }).AddTo(this);
            sensitivitySlider.onValueChanged.AsObservable().Subscribe(value =>
            {
                SetSlider(sensitivitySlider, value, StoryLanguage.ResolveUI("UI.Controls.Sensitivity", "Чувствительность мыши"));
                sensitivityChanged.OnNext(value);
            }).AddTo(this);
            invertXButton.OnClickAsObservable().Subscribe(_ => { invertXValue = !invertXValue; SetInversionCaption(invertXButton, "X", invertXValue); invertXChanged.OnNext(invertXValue); }).AddTo(this);
            invertYButton.OnClickAsObservable().Subscribe(_ => { invertYValue = !invertYValue; SetInversionCaption(invertYButton, "Y", invertYValue); invertYChanged.OnNext(invertYValue); }).AddTo(this);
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
            string format = enabled
                ? StoryLanguage.ResolveUI("UI.Controls.InvertOn", "Инверсия {0}: вкл.")
                : StoryLanguage.ResolveUI("UI.Controls.InvertOff", "Инверсия {0}: выкл.");
            button.GetComponentInChildren<TextMeshProUGUI>(true).text = format.Replace("{0}", axis);
        }

        public void SetFpsCounter(bool visible) => fpsCounterDropdown.SetValueWithoutNotify(visible ? 1 : 0);

        public void SetResolutions(IReadOnlyList<Vector2Int> supported, Vector2Int selected, bool canChange)
        {
            sizes.Clear();
            sizes.AddRange(supported);
            if (!sizes.Contains(selected)) sizes.Insert(0, selected);
            resolutionDropdown.ClearOptions();
            resolutionDropdown.AddOptions(sizes.ConvertAll(size => $"{size.x} × {size.y}"));
            resolutionDropdown.SetValueWithoutNotify(sizes.IndexOf(selected));
            resolutionDropdown.interactable = canChange;
        }

        public void SetFrameTiming(int limit, bool vSync)
        {
            vSyncDropdown.SetValueWithoutNotify(vSync ? 1 : 0);
            frameLimitDropdown.interactable = !vSync;
            if (vSync)
            {
                frameLimitDropdown.ClearOptions();
                frameLimitDropdown.AddOptions(new List<string> { StoryLanguage.ResolveUI("UI.Option.RefreshRate", "По частоте монитора") });
                return;
            }
            if (frameLimitDropdown.options.Count != FrameLimits.Length)
            {
                frameLimitDropdown.ClearOptions();
                frameLimitDropdown.AddOptions(new List<string>(Array.ConvertAll(FrameLimits,
                    value => value < 0 ? string.Empty : value.ToString())));
            }
            frameLimitDropdown.options[Array.IndexOf(FrameLimits, -1)].text =
                StoryLanguage.ResolveUI("UI.Option.Unlimited", "Без ограничений");
            frameLimitDropdown.SetValueWithoutNotify(Array.IndexOf(FrameLimits, limit));
            frameLimitDropdown.RefreshShownValue();
        }

        public void SetQuality(DisplaySettings display, bool shadowsSupported, bool contactSupported)
        {
            graphicsTabButton.gameObject.SetActive(shadowsSupported);
            presetDropdown.interactable = shadowsSupported && contactSupported;
            presetDropdown.SetValueWithoutNotify((int)display.Preset);
            realtimeShadowsDropdown.SetValueWithoutNotify((int)display.RealtimeShadows);
            shadowDistanceDropdown.interactable = display.RealtimeShadows != RealtimeShadowQuality.Off;
            shadowDistanceDropdown.SetValueWithoutNotify(Array.IndexOf(Distances, display.ShadowDistance));
            contactShadowsDropdown.interactable = contactSupported;
            contactShadowsDropdown.SetValueWithoutNotify(Array.IndexOf(ContactModes, display.ContactShadows));
            geometryDropdown.SetValueWithoutNotify(display.SimpleGeometry ? 1 : 0);
            globalIlluminationDropdown.SetValueWithoutNotify(display.GlobalIllumination ? 1 : 0);
            grassDensityDropdown.SetValueWithoutNotify(display.GrassDensity.Percent / 25 - 1);
            waterQualityDropdown.SetValueWithoutNotify((int)display.Water);
            fogQualityDropdown.SetValueWithoutNotify((int)display.Fog);
            antiAliasingDropdown.SetValueWithoutNotify(Array.IndexOf(AntiAliasingModes, display.AntiAliasing));
            renderScaleDropdown.SetValueWithoutNotify((display.RenderScalePercent - 50) / DisplaySettings.RenderScaleStep);
        }

        public void Show(float master, float music, float sounds, float ambient, bool invertX = false, bool invertY = false,
            bool fullScreen = false,
            float sensitivity = CursorSettings.DefaultSensitivity)
        {
            panel.SetActive(true);
            languageDropdown.SetValueWithoutNotify(StoryLanguage.SelectedIndex);
            invertXValue = invertX;
            invertYValue = invertY;
            fullScreenDropdown.SetValueWithoutNotify(fullScreen ? 1 : 0);
            SetInversionCaption(invertXButton, "X", invertX);
            SetInversionCaption(invertYButton, "Y", invertY);
            SetSlider(masterSlider, master, StoryLanguage.ResolveUI("UI.Audio.Master", "Общая громкость"));
            SetSlider(musicSlider, music, StoryLanguage.ResolveUI("UI.Audio.Music", "Музыка"));
            SetSlider(soundsSlider, sounds, StoryLanguage.ResolveUI("UI.Audio.Sounds", "Другие звуки"));
            SetSlider(ambientSlider, ambient, StoryLanguage.ResolveUI("UI.Audio.Ambient", "Окружение"));
            SetSlider(sensitivitySlider, sensitivity, StoryLanguage.ResolveUI("UI.Controls.Sensitivity", "Чувствительность мыши"));
            ShowTab(SettingsTab.Sound);
        }

        private void ShowTab(SettingsTab tab)
        {
            soundPanel.SetActive(tab == SettingsTab.Sound);
            controlsPanel.SetActive(tab == SettingsTab.Controls);
            gamePanel.SetActive(tab == SettingsTab.Game);
            graphicsPanel.SetActive(tab == SettingsTab.Graphics);
            soundTabButton.interactable = tab != SettingsTab.Sound;
            controlsTabButton.interactable = tab != SettingsTab.Controls;
            gameTabButton.interactable = tab != SettingsTab.Game;
            graphicsTabButton.interactable = tab != SettingsTab.Graphics;
            if (EventSystem.current != null)
            {
                GameObject firstControl = tab == SettingsTab.Sound ? masterSlider.gameObject :
                    tab == SettingsTab.Controls ? invertXButton.gameObject :
                    tab == SettingsTab.Graphics ? (presetDropdown.interactable ? presetDropdown.gameObject :
                        fpsCounterDropdown.gameObject) : languageDropdown.gameObject;
                EventSystem.current.SetSelectedGameObject(firstControl);
            }
        }

        public void Hide() => panel.SetActive(false);
        public void ShowGameTab()
        {
            panel.SetActive(true);
            ShowTab(SettingsTab.Game);
        }
    }
}
