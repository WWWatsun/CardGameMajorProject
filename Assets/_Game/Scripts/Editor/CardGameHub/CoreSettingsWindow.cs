using UnityEditor;
using UnityEngine;

namespace Game.Editor.CardGameHub
{
    public class CoreSettingsWindow : EditorWindow
    {
        private CoreSettingsTab _coreSettingsTab;

        [MenuItem("Window/Core Settings", false, 2001)]
        public static void OpenWindow()
        {
            var window = GetWindow<CoreSettingsWindow>("Core Settings");
            window.minSize = new Vector2(550, 480);
            window.Show();
        }

        private void OnEnable()
        {
            var icon = EditorGUIUtility.IconContent("SettingsIcon")?.image;
            titleContent = icon != null ? new GUIContent("Core Settings", icon) : new GUIContent("Core Settings");

            if (_coreSettingsTab == null)
            {
                _coreSettingsTab = new CoreSettingsTab();
            }
            _coreSettingsTab.Initialize();
        }

        private void OnGUI()
        {
            if (_coreSettingsTab != null)
            {
                _coreSettingsTab.Draw();
            }
        }
    }
}
