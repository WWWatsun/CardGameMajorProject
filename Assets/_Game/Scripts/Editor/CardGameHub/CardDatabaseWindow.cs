using UnityEditor;
using UnityEngine;

namespace Game.Editor.CardGameHub
{
    public class CardDatabaseWindow : EditorWindow
    {
        public enum DatabaseTab
        {
            PlayCards,
            LeaderCards,
            StatusEffects,
            ValidationAndSync
        }

        private DatabaseTab _currentTab = DatabaseTab.PlayCards;
        private CardManagerTab _cardManagerTab;

        [MenuItem("Window/Card Database", false, 2000)]
        public static void OpenWindow()
        {
            var window = GetWindow<CardDatabaseWindow>("Card Database");
            window.minSize = new Vector2(850, 560);
            window.Show();
        }

        private void OnEnable()
        {
            var icon = EditorGUIUtility.IconContent("ScriptableObject Icon")?.image;
            titleContent = icon != null ? new GUIContent("Card Database", icon) : new GUIContent("Card Database");

            if (_cardManagerTab == null)
            {
                _cardManagerTab = new CardManagerTab();
            }
            _cardManagerTab.Initialize();
        }

        private void OnGUI()
        {
            DrawTopToolbar();
            EditorGUILayout.Space(4);

            switch (_currentTab)
            {
                case DatabaseTab.PlayCards:
                    _cardManagerTab.DrawPlayCardsTab();
                    break;
                case DatabaseTab.LeaderCards:
                    _cardManagerTab.DrawLeaderCardsTab();
                    break;
                case DatabaseTab.StatusEffects:
                    _cardManagerTab.DrawStatusEffectsTab();
                    break;
                case DatabaseTab.ValidationAndSync:
                    _cardManagerTab.DrawValidationTab();
                    break;
            }
        }

        private void DrawTopToolbar()
        {
            EditorGUILayout.BeginHorizontal(UnityEditor.EditorStyles.toolbar);

            int playCardCount = _cardManagerTab.PlayCardCount;
            int leaderCount = _cardManagerTab.LeaderCardCount;
            int statusCount = _cardManagerTab.StatusEffectCount;

            if (GUILayout.Toggle(_currentTab == DatabaseTab.PlayCards, $"Play Cards ({playCardCount})", UnityEditor.EditorStyles.toolbarButton, GUILayout.Width(130)))
            {
                _currentTab = DatabaseTab.PlayCards;
            }

            if (GUILayout.Toggle(_currentTab == DatabaseTab.LeaderCards, $"Leader Cards ({leaderCount})", UnityEditor.EditorStyles.toolbarButton, GUILayout.Width(130)))
            {
                _currentTab = DatabaseTab.LeaderCards;
            }

            if (GUILayout.Toggle(_currentTab == DatabaseTab.StatusEffects, $"Status Effects ({statusCount})", UnityEditor.EditorStyles.toolbarButton, GUILayout.Width(130)))
            {
                _currentTab = DatabaseTab.StatusEffects;
            }

            if (GUILayout.Toggle(_currentTab == DatabaseTab.ValidationAndSync, "Validation & Sync", UnityEditor.EditorStyles.toolbarButton, GUILayout.Width(130)))
            {
                _currentTab = DatabaseTab.ValidationAndSync;
            }

            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Refresh", UnityEditor.EditorStyles.toolbarButton, GUILayout.Width(70)))
            {
                _cardManagerTab.RefreshAllData();
            }

            EditorGUILayout.EndHorizontal();
        }
    }
}
