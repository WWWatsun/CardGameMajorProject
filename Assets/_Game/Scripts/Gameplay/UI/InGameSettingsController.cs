using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using Game.Core.Settings;
using Game.Networking.Connection;

namespace Game.Gameplay.UI
{
    /// <summary>
    /// Controls the in-game Settings overlay in WaveCombat_Viet (opened via top-left button or Esc).
    /// Intentionally provides no Exit/Quit button and does not allow renaming the warrior mid-run.
    /// </summary>
    public class InGameSettingsController : MonoBehaviour
    {
        [Header("Root & Trigger")]
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private Button openSettingsButton;

        [Header("Settings Controls")]
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private TextMeshProUGUI volumeLabel;
        [SerializeField] private Toggle fullscreenToggle;
        [SerializeField] private Button fps60Button;
        [SerializeField] private Image fps60Bg;
        [SerializeField] private Button fps120Button;
        [SerializeField] private Image fps120Bg;
        [SerializeField] private Button fpsUnlimitedButton;
        [SerializeField] private Image fpsUnlimitedBg;

        [Header("Actions")]
        [SerializeField] private Button cancelButton;
        [SerializeField] private Button resumeAndSaveButton;

        private bool _isOpen;
        private float _masterVolume = GameSettingsManager.DefaultMasterVolume;
        private bool _isFullscreen;
        private int _targetFps = GameSettingsManager.DefaultTargetFps;

        private void Awake()
        {
            if (settingsPanel != null)
            {
                settingsPanel.SetActive(false);
            }

            if (openSettingsButton != null) openSettingsButton.onClick.AddListener(ToggleSettings);
            if (volumeSlider != null) volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
            if (fullscreenToggle != null) fullscreenToggle.onValueChanged.AddListener(OnFullscreenChanged);
            if (fps60Button != null) fps60Button.onClick.AddListener(() => SetFps(60));
            if (fps120Button != null) fps120Button.onClick.AddListener(() => SetFps(120));
            if (fpsUnlimitedButton != null) fpsUnlimitedButton.onClick.AddListener(() => SetFps(-1));
            if (cancelButton != null) cancelButton.onClick.AddListener(CancelAndResume);
            if (resumeAndSaveButton != null) resumeAndSaveButton.onClick.AddListener(SaveAndResume);
        }

        private void Update()
        {
            if (!WasEscapePressedThisFrame())
            {
                return;
            }

            if (_isOpen)
            {
                CancelAndResume();
                return;
            }

            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected != null && selected.GetComponent<TMP_InputField>() != null)
            {
                return;
            }

            OpenSettings();
        }

        public void ToggleSettings()
        {
            if (_isOpen)
            {
                CancelAndResume();
            }
            else
            {
                OpenSettings();
            }
        }

        public void OpenSettings()
        {
            LoadSettingsToUI();

            if (settingsPanel != null)
            {
                settingsPanel.SetActive(true);
            }
            _isOpen = true;
        }

        public void CancelAndResume()
        {
            LoadSettingsToUI();
            CloseSettings();
        }

        public void SaveAndResume()
        {
            bool isClone = NetworkConnectionManager.IsParrelSyncClone();
            string existingName = GameSettingsManager.GetPlayerName(isClone);

            GameSettingsManager.SaveAndApply(existingName, _masterVolume, _isFullscreen, _targetFps, isClone);
            CloseSettings();
        }

        private void CloseSettings()
        {
            if (settingsPanel != null)
            {
                settingsPanel.SetActive(false);
            }
            _isOpen = false;
        }

        private void LoadSettingsToUI()
        {
            _masterVolume = GameSettingsManager.GetMasterVolume();
            _isFullscreen = GameSettingsManager.GetFullscreen();
            _targetFps = GameSettingsManager.GetTargetFps();

            GameSettingsManager.ApplyVolume(_masterVolume);
            GameSettingsManager.ApplyTargetFps(_targetFps);
            if (PlayerPrefs.HasKey(GameSettingsManager.FullscreenPrefsKey) && Screen.fullScreen != _isFullscreen)
            {
                GameSettingsManager.ApplyDisplayMode(_isFullscreen);
            }

            if (volumeSlider != null) volumeSlider.SetValueWithoutNotify(_masterVolume);
            UpdateVolumeLabel();
            if (fullscreenToggle != null) fullscreenToggle.SetIsOnWithoutNotify(_isFullscreen);
            RefreshFpsHighlights();
        }

        private void OnVolumeChanged(float val)
        {
            _masterVolume = Mathf.Clamp01(val);
            GameSettingsManager.ApplyVolume(_masterVolume);
            UpdateVolumeLabel();
        }

        private void OnFullscreenChanged(bool val)
        {
            _isFullscreen = val;
            GameSettingsManager.ApplyDisplayMode(_isFullscreen);
        }

        private void SetFps(int fps)
        {
            _targetFps = fps <= 0 ? -1 : fps;
            GameSettingsManager.ApplyTargetFps(_targetFps);
            RefreshFpsHighlights();
        }

        private void UpdateVolumeLabel()
        {
            if (volumeLabel != null)
            {
                volumeLabel.text = $"<b>Âm lượng tổng ({Mathf.RoundToInt(_masterVolume * 100)}%):</b>";
            }
        }

        private void RefreshFpsHighlights()
        {
            ApplyFpsButtonStyle(fps60Bg, _targetFps == 60);
            ApplyFpsButtonStyle(fps120Bg, _targetFps == 120);
            ApplyFpsButtonStyle(fpsUnlimitedBg, _targetFps <= 0);
        }

        private static void ApplyFpsButtonStyle(Image bg, bool active)
        {
            if (bg == null) return;
            bg.color = active ? new Color(0.12f, 0.36f, 0.22f, 1f) : new Color(0.14f, 0.17f, 0.24f, 1f);
            if (bg.TryGetComponent<Outline>(out var outline))
            {
                outline.effectColor = active ? new Color(0.83f, 0.69f, 0.22f, 0.90f) : new Color(0.27f, 0.31f, 0.42f, 0.65f);
            }
        }

        private static bool WasEscapePressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return UnityEngine.InputSystem.Keyboard.current != null &&
                   UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Escape);
#else
            return false;
#endif
        }
    }
}
