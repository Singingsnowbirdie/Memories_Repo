using R3;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Memories.Gameplay.UI
{
    public sealed class BrightnessCalibrationView : MonoBehaviour
    {
        [SerializeField] private Slider slider;
        [SerializeField] private TextMeshProUGUI valueLabel;
        [SerializeField] private Button confirmButton, resetButton;
        [SerializeField] private GameObject eventSystemRoot;

        public Observable<float> ValueChanged => slider.onValueChanged.AsObservable();
        public Observable<Unit> Confirmed => confirmButton.OnClickAsObservable();
        public Observable<Unit> ResetRequested => resetButton.OnClickAsObservable();

        public void Show(float value)
        {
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
            valueLabel.text = "Яркость: " + Mathf.RoundToInt(value * 100) + "%";
        }

        public void Hide() => gameObject.SetActive(false);
    }
}
