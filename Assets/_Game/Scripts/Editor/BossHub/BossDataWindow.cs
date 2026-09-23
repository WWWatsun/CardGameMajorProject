using UnityEditor;
using UnityEngine;

namespace Game.Editor.BossHub
{
    /// <summary>
    /// Top-level Editor Window for managing all Boss data assets.
    /// Open via: Window > Boss Database
    /// </summary>
    public class BossDataWindow : EditorWindow
    {
        public enum BossTab
        {
            Bosses,
            Skills,
            Validation
        }

        private BossTab _currentTab = BossTab.Bosses;
        private BossManagerTab _bossManagerTab;

        [MenuItem("Window/Boss Database", false, 2001)]
        public static void OpenWindow()
        {
            var window = GetWindow<BossDataWindow>("Boss Database");
            window.minSize = new Vector2(900, 580);
            window.Show();
        }

        private void OnEnable()
        {
            var icon = EditorGUIUtility.IconContent("d_ScriptableObject Icon")?.image;
            titleContent = icon != null
                ? new GUIContent("Boss Database", icon)
                : new GUIContent("Boss Database");

            if (_bossManagerTab == null)
                _bossManagerTab = new BossManagerTab();

            _bossManagerTab.Initialize();
        }

        private void OnGUI()
        {
            DrawTopToolbar();
            EditorGUILayout.Space(4);

            switch (_currentTab)
            {
                case BossTab.Bosses:
                    _bossManagerTab.DrawBossesTab();
                    break;
                case BossTab.Skills:
                    _bossManagerTab.DrawSkillsTab();
                    break;
                case BossTab.Validation:
                    _bossManagerTab.DrawValidationTab();
                    break;
            }
        }

        private void DrawTopToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

            int bossCount  = _bossManagerTab.BossCount;
            int skillCount = _bossManagerTab.SkillCount;

            if (GUILayout.Toggle(_currentTab == BossTab.Bosses, $"Bosses ({bossCount})",
                    EditorStyles.toolbarButton, GUILayout.Width(130)))
                _currentTab = BossTab.Bosses;

            if (GUILayout.Toggle(_currentTab == BossTab.Skills, $"Skills ({skillCount})",
                    EditorStyles.toolbarButton, GUILayout.Width(130)))
                _currentTab = BossTab.Skills;

            if (GUILayout.Toggle(_currentTab == BossTab.Validation, "Validation",
                    EditorStyles.toolbarButton, GUILayout.Width(130)))
                _currentTab = BossTab.Validation;

            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(70)))
                _bossManagerTab.RefreshAllData();

            EditorGUILayout.EndHorizontal();
        }
    }
}

