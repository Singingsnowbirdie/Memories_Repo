using R3;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Memories.Gameplay.UI
{
    public sealed class BrightnessCalibrationView : MonoBehaviour
    {
        [SerializeField] private UiLocalization localization = new UiLocalization();
        [SerializeField] private Slider slider;
        [SerializeField] private TextMeshProUGUI valueLabel;
        [SerializeField] private Button confirmButton, resetButton;
        [SerializeField] private GameObject eventSystemRoot;
        [SerializeField] private Camera calibrationCamera;
        [SerializeField] private Canvas calibrationCanvas;
        [SerializeField] private BrightnessCalibrationGraphic house;

        public Observable<float> ValueChanged => slider.onValueChanged.AsObservable();
        public Observable<Unit> Confirmed => confirmButton.OnClickAsObservable();
        public Observable<Unit> ResetRequested => resetButton.OnClickAsObservable();

        public void Show(float value, bool previewLocation)
        {
            localization.Refresh();
            calibrationCamera.enabled = !previewLocation;
            calibrationCanvas.renderMode = previewLocation ? RenderMode.ScreenSpaceOverlay : RenderMode.ScreenSpaceCamera;
            calibrationCanvas.worldCamera = previewLocation ? null : calibrationCamera;
            house.gameObject.SetActive(!previewLocation);
            eventSystemRoot.SetActive(EventSystem.current == null);
            gameObject.SetActive(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SetValue(value);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(slider.gameObject);
        }

        public void SetValue(float value)
        {
            slider.SetValueWithoutNotify(value);
            valueLabel.text = StoryLanguage.ResolveUI("UI.Brightness.Value", "Уровень освещённости: {0}%").Replace("{0}", Mathf.RoundToInt(value * 100).ToString());
            if (house.gameObject.activeSelf) house.SetLevel(value);
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
