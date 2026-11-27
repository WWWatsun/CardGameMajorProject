using UnityEngine;

namespace Game.Core.Settings
{
    /// <summary>
    /// Centralizes PlayerPrefs persistence and runtime application of system settings
    /// (warrior name, master volume, display mode, and frame rate cap).
    /// </summary>
    public static class GameSettingsManager
    {
        public const string PlayerNamePrefsKey = "Lobby_PlayerName";
        public const string ClonePlayerNamePrefsKey = "Lobby_PlayerName_Clone";
        public const string VolumePrefsKey = "Lobby_MasterVolume";
        public const string FullscreenPrefsKey = "Lobby_Fullscreen";
        public const string FpsPrefsKey = "Lobby_TargetFps";

        public const string DefaultPlayerName = "Overlord_VN";
        public const float DefaultMasterVolume = 0.85f;
        public const int DefaultTargetFps = 60;

        public static bool DetectParrelSyncClone()
        {
#if UNITY_EDITOR
            try
            {
                var type = System.Type.GetType("ParrelSync.ClonesManager, ParrelSync");
                if (type != null)
                {
                    var method = type.GetMethod("IsClone", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (method != null && (bool)method.Invoke(null, null))
                    {
                        return true;
                    }
                }
            }
            catch (System.Exception) { }
#endif
            string cmdLine = System.Environment.CommandLine;
            return !string.IsNullOrEmpty(cmdLine) && cmdLine.IndexOf("_clone", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static string GetPlayerNameKey(bool isClone)
        {
            return isClone ? ClonePlayerNamePrefsKey : PlayerNamePrefsKey;
        }

        public static string GetPlayerName()
        {
            return GetPlayerName(DetectParrelSyncClone());
        }

        public static string GetPlayerName(bool isClone)
        {
            string fallback = isClone ? "Overlord_Clone" : DefaultPlayerName;
            string saved = PlayerPrefs.GetString(GetPlayerNameKey(isClone), fallback);
            if (string.IsNullOrWhiteSpace(saved))
            {
                return fallback;
            }
            return saved.Trim();
        }

        public static float GetMasterVolume()
        {
            return Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePrefsKey, DefaultMasterVolume));
        }

        public static bool GetFullscreen()
        {
            return PlayerPrefs.GetInt(FullscreenPrefsKey, Screen.fullScreen ? 1 : 0) == 1;
        }

        public static int GetTargetFps()
        {
            int saved = PlayerPrefs.GetInt(FpsPrefsKey, DefaultTargetFps);
            if (saved <= 0) return -1;
            if (saved == 60 || saved == 120) return saved;
            return DefaultTargetFps;
        }

        public static void ApplyVolume(float volume)
        {
            AudioListener.volume = Mathf.Clamp01(volume);
        }

        public static void ApplyTargetFps(int fps)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = fps <= 0 ? -1 : fps;
        }

        public static void ApplyDisplayMode(bool fullscreen)
        {
            int sysW = Display.main != null ? Display.main.systemWidth : 0;
            int sysH = Display.main != null ? Display.main.systemHeight : 0;
            if (sysW <= 0 || sysH <= 0)
            {
                sysW = Screen.currentResolution.width;
                sysH = Screen.currentResolution.height;
            }

            if (fullscreen)
            {
                if (sysW > 0 && sysH > 0)
                {
                    Screen.SetResolution(sysW, sysH, FullScreenMode.FullScreenWindow);
                }
                else
                {
                    Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
                }
                Screen.fullScreen = true;
            }
            else
            {
                int winW = 1280;
                int winH = 720;
                if (sysW > 160 && sysH > 160)
                {
                    winW = Mathf.Min(1280, sysW - 80);
                    winH = Mathf.Min(720, sysH - 80);
                }

                Screen.fullScreenMode = FullScreenMode.Windowed;
                Screen.fullScreen = false;
                Screen.SetResolution(winW, winH, FullScreenMode.Windowed);
            }
        }

        public static void SaveAndApply(string playerName, float masterVolume, bool isFullscreen, int targetFps, bool isClone = false)
        {
            string fallback = isClone ? "Overlord_Clone" : DefaultPlayerName;
            string sanitizedName = string.IsNullOrWhiteSpace(playerName) ? fallback : playerName.Trim();
            float clampedVolume = Mathf.Clamp01(masterVolume);
            int normalizedFps = targetFps <= 0 ? -1 : (targetFps == 120 ? 120 : 60);

            PlayerPrefs.SetString(GetPlayerNameKey(isClone), sanitizedName);
            PlayerPrefs.SetFloat(VolumePrefsKey, clampedVolume);
            PlayerPrefs.SetInt(FullscreenPrefsKey, isFullscreen ? 1 : 0);
            PlayerPrefs.SetInt(FpsPrefsKey, normalizedFps);
            PlayerPrefs.Save();

            ApplyVolume(clampedVolume);
            ApplyTargetFps(normalizedFps);
            ApplyDisplayMode(isFullscreen);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplySavedSettingsOnStartup()
        {
            ApplyVolume(GetMasterVolume());
            ApplyTargetFps(GetTargetFps());

#if !UNITY_EDITOR
            if (PlayerPrefs.HasKey(FullscreenPrefsKey))
            {
                ApplyDisplayMode(GetFullscreen());
            }
#endif
        }
    }
}
