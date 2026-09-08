using UnityEditor;
using UnityEngine;
using Game.Core.Settings;
using System.IO;

namespace Game.Editor.CardGameHub
{
    public class CoreSettingsTab
    {
        private const string SettingsPath = "Assets/_Game/ScriptableObjects/GameCoreSettings.asset";
        private GameCoreSettingsSO _settings;
        private SerializedObject _serializedSettings;
        private Vector2 _scrollPos;

        public void Initialize()
        {
            LoadOrCreateSettings();
        }

        private void LoadOrCreateSettings()
        {
            _settings = AssetDatabase.LoadAssetAtPath<GameCoreSettingsSO>(SettingsPath);
            if (_settings == null)
            {
                _settings = ScriptableObject.CreateInstance<GameCoreSettingsSO>();
                string folder = Path.GetDirectoryName(SettingsPath).Replace("\\", "/");
                if (!AssetDatabase.IsValidFolder(folder))
                {
                    Directory.CreateDirectory(folder);
                    AssetDatabase.Refresh();
                }
                AssetDatabase.CreateAsset(_settings, SettingsPath);
                AssetDatabase.SaveAssets();
            }

            if (_settings != null)
            {
                _serializedSettings = new SerializedObject(_settings);
            }
        }

        public void Draw()
        {
            if (_settings == null || _serializedSettings == null)
            {
                LoadOrCreateSettings();
            }

            if (_serializedSettings == null)
            {
                EditorGUILayout.HelpBox("Unable to load GameCoreSettings!", MessageType.Error);
                return;
            }

            _serializedSettings.Update();

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);
            EditorGUILayout.Space(10);

            // Header Box
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField("Project Core Gameplay Settings", CardHubStyles.Header);
            EditorGUILayout.LabelField("Manage fundamental game rules: 20-card deck, 5-card hand, 2-4 players co-op balancing, and real-time timers.", UnityEditor.EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(10);

            // Section 1: Deck & Hand Rules
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField("1. Deck & Hand Rules", CardHubStyles.SubHeader);
            EditorGUILayout.Space(4);

            SerializedProperty deckSizeProp = _serializedSettings.FindProperty("deckSize");
            SerializedProperty handSizeProp = _serializedSettings.FindProperty("handSize");
            SerializedProperty drawCooldownProp = _serializedSettings.FindProperty("defaultInitialCooldown");

            if (deckSizeProp != null) EditorGUILayout.PropertyField(deckSizeProp, new GUIContent("Deck Size", "Number of standard cards in player deck (Standard: 20)"));
            if (handSizeProp != null) EditorGUILayout.PropertyField(handSizeProp, new GUIContent("Hand Size", "Maximum number of cards held in hand (Standard: 5)"));
            if (drawCooldownProp != null) EditorGUILayout.PropertyField(drawCooldownProp, new GUIContent("Default Initial Cooldown", "Initial cooldown lockout when a card is drawn into hand before it can be played (Seconds)"));

            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(10);

            // Section 2: Co-op & Multiplayer Rules
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField("2. Co-op & Multiplayer Rules (2-4 Players)", CardHubStyles.SubHeader);
            EditorGUILayout.Space(4);

            SerializedProperty minPlayersProp = _serializedSettings.FindProperty("minPlayers");
            SerializedProperty maxPlayersProp = _serializedSettings.FindProperty("maxPlayers");
            SerializedProperty boostRareProp = _serializedSettings.FindProperty("boostRareRatesIfUnderstaffed");
            SerializedProperty understaffedRateProp = _serializedSettings.FindProperty("understaffedBonusRate");

            if (minPlayersProp != null) EditorGUILayout.PropertyField(minPlayersProp, new GUIContent("Min Players"));
            if (maxPlayersProp != null) EditorGUILayout.PropertyField(maxPlayersProp, new GUIContent("Max Players (Party cap: 4)"));
            if (boostRareProp != null) EditorGUILayout.PropertyField(boostRareProp, new GUIContent("Understaffed Rare Boost", "If fewer than 4 players, increase drop rate for stronger cards"));
            if (boostRareProp != null && boostRareProp.boolValue && understaffedRateProp != null)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(understaffedRateProp, new GUIContent("Bonus Rate (%)"));
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(10);

            // Section 3: Real-Time Combat Timers & Networking
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField("3. Real-Time Combat & Networking", CardHubStyles.SubHeader);
            EditorGUILayout.Space(4);

            SerializedProperty gcdProp = _serializedSettings.FindProperty("globalCooldown");
            SerializedProperty tickRateProp = _serializedSettings.FindProperty("serverTickRate");

            if (gcdProp != null) EditorGUILayout.PropertyField(gcdProp, new GUIContent("Global Cooldown (GCD)", "Minimum cooldown between card casts"));
            if (tickRateProp != null) EditorGUILayout.PropertyField(tickRateProp, new GUIContent("Server Tick Rate (Hz)", "Authoritative server simulation tick rate"));

            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(15);

            // Action Buttons
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Ping Settings Asset In Project", GUILayout.Height(28)))
            {
                EditorGUIUtility.PingObject(_settings);
            }
            if (GUILayout.Button("Save Settings", GUILayout.Height(28)))
            {
                _serializedSettings.ApplyModifiedProperties();
                EditorUtility.SetDirty(_settings);
                AssetDatabase.SaveAssets();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndScrollView();

            if (_serializedSettings.hasModifiedProperties)
            {
                _serializedSettings.ApplyModifiedProperties();
            }
        }
    }
}
