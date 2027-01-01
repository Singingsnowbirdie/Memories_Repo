using System;
using Cysharp.Threading.Tasks;
using Memories.Gameplay.Player;
using R3;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Button = UnityEngine.UI.Button;

namespace Memories.Gameplay.UI
{
    public sealed class MainMenuView : MonoBehaviour
    {
        private const string Bootstrap = "Assets/_Project/Scenes/Bootstrap.unity";
        [SerializeField] private GameObject home;
        [SerializeField] private Button resume, newGame, settings, credits, quit;
        [SerializeField] private UiLocalization localization = new UiLocalization();
        private PauseMenuView dialogs;
        private SettingsPresenter options;
        private Action back;
        private bool loading;
        private readonly CompositeDisposable lifetime = new CompositeDisposable();

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            GameSaveService save = new GameSaveService(GameSaveService.DefaultDirectory);
            bool hasSave = !string.IsNullOrEmpty(save.Location);
            resume.gameObject.SetActive(hasSave && Application.CanStreamedLevelBeLoaded(save.Location));
#if UNITY_WEBGL && !UNITY_EDITOR
            quit.gameObject.SetActive(false);
#endif
            dialogs = Instantiate(Resources.Load<PauseMenuView>("PauseMenuView"));
            AudioVolumeSettings audio = new AudioVolumeSettings();
            audio.AddTo(lifetime);
            audio.FadeInAsync(destroyCancellationToken).SuppressCancellationThrow().Forget();
            DisplaySettings display = new DisplaySettings();
            display.AddTo(lifetime);
            BrightnessSettings brightness = new BrightnessSettings();
            brightness.AddTo(lifetime);
            BrightnessCalibration calibration = new BrightnessCalibration(brightness,
                Instantiate(Resources.Load<BrightnessCalibrationView>("BrightnessCalibrationView")));
            calibration.AddTo(lifetime);
            Camera menuCamera = Camera.main;
            options = new SettingsPresenter(dialogs.GetComponent<SettingsView>(),
                (OpenPage, () => ReturnHome(settings)), audio, new CursorSettings(), display, calibration,
                menuCamera, menuCamera.gameObject.AddComponent<FpsCounter>(), brightness);
            dialogs.BackRequested.Subscribe(_ => ReturnHome(credits)).AddTo(lifetime);
            dialogs.RestartCancelled.Subscribe(_ => ReturnHome(newGame)).AddTo(lifetime);
            dialogs.RestartConfirmed.Subscribe(_ => StartGame(true)).AddTo(lifetime);
            resume.onClick.AddListener(() => StartGame(false));
            newGame.onClick.AddListener(() =>
            {
                if (hasSave) OpenDialog(false);
                else StartGame(false);
            });
            settings.onClick.AddListener(options.Open);
            credits.onClick.AddListener(() => OpenDialog(true));
            quit.onClick.AddListener(Quit);
            StoryLanguage.Changed += localization.Refresh;
            localization.Refresh();
            ReturnHome(resume.gameObject.activeSelf ? resume : newGame);
        }

        private bool OpenPage(Action onBack)
        {
            if (loading || back != null) return false;
            back = onBack;
            home.SetActive(false);
            return true;
        }

        private void OpenDialog(bool showCredits)
        {
            if (OpenPage(() => ReturnHome(showCredits ? credits : newGame)))
                dialogs.ShowMainMenuDialog(showCredits);
        }

        private void ReturnHome(Button focus)
        {
            back = null;
            dialogs.Show(false);
            home.SetActive(true);
            EventSystem.current.SetSelectedGameObject(focus.gameObject);
        }

        private void Update()
        {
            if (back == null || loading || Keyboard.current?.escapeKey.wasPressedThisFrame != true) return;
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            if (selected != null && selected.GetComponentInParent<TMPro.TMP_Dropdown>() is { IsExpanded: true }) return;
            back();
        }

        private void StartGame(bool reset)
        {
            if (loading) return;
            if (!Application.CanStreamedLevelBeLoaded(Bootstrap))
            {
                Debug.LogError("Missing game scene: " + Bootstrap);
                return;
            }
            if (reset) GameSaveService.Clear(GameSaveService.DefaultDirectory);
            loading = true;
            home.SetActive(false);
            dialogs.Show(false);
            SceneManager.LoadSceneAsync(Bootstrap, LoadSceneMode.Single);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnDestroy()
        {
            StoryLanguage.Changed -= localization.Refresh;
            options?.Dispose();
            lifetime.Dispose();
        }
    }
}
