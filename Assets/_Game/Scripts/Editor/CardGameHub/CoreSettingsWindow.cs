using UnityEditor;
using UnityEngine;

namespace Game.Editor.CardGameHub
{
    public class CoreSettingsWindow : EditorWindow
    {
        private enum CoreTab
        {
            GameCoreSettings,
            TestPlayerDeck,
            LeaderStarterDecks
        }

        private CoreTab _currentTab = CoreTab.GameCoreSettings;
        private CoreSettingsTab _coreSettingsTab;
        private TestPlayerDeckTab _testPlayerDeckTab;
        private LeaderStarterDecksTab _leaderStarterDecksTab;

        [MenuItem("Window/Core Settings", false, 2001)]
        public static void OpenWindow()
        {
            var window = GetWindow<CoreSettingsWindow>("Core Settings");
            window.minSize = new Vector2(650, 520);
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

            if (_testPlayerDeckTab == null)
            {
                _testPlayerDeckTab = new TestPlayerDeckTab();
            }
            _testPlayerDeckTab.Initialize();

            if (_leaderStarterDecksTab == null)
            {
                _leaderStarterDecksTab = new LeaderStarterDecksTab();
            }
            _leaderStarterDecksTab.Initialize();
        }

        private void OnGUI()
        {
            DrawToolbar();
            EditorGUILayout.Space(2);

            switch (_currentTab)
            {
                case CoreTab.GameCoreSettings:
                    if (_coreSettingsTab != null)
                    {
                        _coreSettingsTab.Draw();
                    }
                    break;
                case CoreTab.TestPlayerDeck:
                    if (_testPlayerDeckTab != null)
                    {
                        _testPlayerDeckTab.Draw();
                    }
                    break;
                case CoreTab.LeaderStarterDecks:
                    if (_leaderStarterDecksTab != null)
                    {
                        _leaderStarterDecksTab.Draw();
                    }
                    break;
            }
        }

        private void DrawToolbar()
        {
            EditorGUILayout.BeginHorizontal(UnityEditor.EditorStyles.toolbar);

            if (GUILayout.Toggle(_currentTab == CoreTab.GameCoreSettings, "General Core Settings", UnityEditor.EditorStyles.toolbarButton, GUILayout.Width(160)))
            {
                _currentTab = CoreTab.GameCoreSettings;
            }

            if (GUILayout.Toggle(_currentTab == CoreTab.TestPlayerDeck, "Test Player Deck", UnityEditor.EditorStyles.toolbarButton, GUILayout.Width(160)))
            {
                _currentTab = CoreTab.TestPlayerDeck;
            }

            if (GUILayout.Toggle(_currentTab == CoreTab.LeaderStarterDecks, "Leader Starter Decks", UnityEditor.EditorStyles.toolbarButton, GUILayout.Width(160)))
            {
                _currentTab = CoreTab.LeaderStarterDecks;
            }

            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Refresh", UnityEditor.EditorStyles.toolbarButton, GUILayout.Width(70)))
            {
                _coreSettingsTab?.Initialize();
                _testPlayerDeckTab?.Initialize();
                _leaderStarterDecksTab?.Initialize();
            }

            EditorGUILayout.EndHorizontal();
        }
    }
}
