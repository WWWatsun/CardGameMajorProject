using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Game.Core.Cards;
using Game.Core.Settings;

namespace Game.Editor.CardGameHub
{
    /// <summary>
    /// Editor tab inside CoreSettingsWindow for viewing and editing each Leader's official starter deck.
    /// </summary>
    public class LeaderStarterDecksTab
    {
        private const string SettingsPath = "Assets/_Game/ScriptableObjects/GameCoreSettings.asset";
        private const string DatabasePath = "Assets/_Game/ScriptableObjects/CardDatabase.asset";
        private const string DecksFolder = "Assets/_Game/ScriptableObjects/Decks";
        private const int MaxCopiesPerCard = 3;

        private enum CardListViewMode
        {
            Grouped,
            SlotList
        }

        private class LeaderDeckEntry
        {
            public LeaderCardSO Leader;
            public PlayerDeckDataSO StarterDeck;
        }

        private readonly List<LeaderDeckEntry> _entries = new List<LeaderDeckEntry>();
        private readonly List<CardDataSO> _filteredDatabaseCards = new List<CardDataSO>();

        private GameCoreSettingsSO _settings;
        private CardDatabaseSO _cardDatabase;

        private int _selectedEntryIndex = 0;
        private SerializedObject _serializedDeck;

        private Vector2 _scrollPos;
        private CardListViewMode _viewMode = CardListViewMode.Grouped;
        private string _cardSearchFilter = string.Empty;
        private bool _onlyLeaderCompatible = true;
        private int _cardTypeFilterIndex = 0; // 0 = All, 1..4 = Attack/Skill/Power/Summon
        private int _selectedCardIndexToAdd = 0;

        private static readonly string[] CardTypeFilterLabels = { "All Types", "Attack", "Skill", "Power", "Summon" };
        private static readonly CardType?[] CardTypeFilterValues = { null, CardType.Attack, CardType.Skill, CardType.Power, CardType.Summon };

        // Lazily initialized IMGUI styles
        private GUIStyle _richBoldLabel;
        private GUIStyle _richMiniLabel;
        private GUIStyle _leaderButtonStyle;
        private GUIStyle _leaderButtonSelectedStyle;

        public void Initialize()
        {
            LoadSettings();
            LoadDatabase();
            RefreshLeaderEntries();
            SelectEntry(Mathf.Clamp(_selectedEntryIndex, 0, Mathf.Max(0, _entries.Count - 1)));
            UpdateFilteredCards();
        }

        private void EnsureStyles()
        {
            if (_richBoldLabel == null)
            {
                _richBoldLabel = new GUIStyle(EditorStyles.boldLabel) { richText = true };
            }

            if (_richMiniLabel == null)
            {
                _richMiniLabel = new GUIStyle(EditorStyles.miniLabel) { richText = true };
            }

            if (_leaderButtonStyle == null)
            {
                _leaderButtonStyle = new GUIStyle(GUI.skin.button)
                {
                    richText = true,
                    alignment = TextAnchor.MiddleCenter,
                    padding = new RectOffset(8, 8, 6, 6),
                    fixedHeight = 46
                };
            }

            if (_leaderButtonSelectedStyle == null)
            {
                _leaderButtonSelectedStyle = new GUIStyle(_leaderButtonStyle)
                {
                    fontStyle = FontStyle.Bold
                };
            }
        }

        private void LoadSettings()
        {
            _settings = AssetDatabase.LoadAssetAtPath<GameCoreSettingsSO>(SettingsPath);
        }

        private void LoadDatabase()
        {
            _cardDatabase = AssetDatabase.LoadAssetAtPath<CardDatabaseSO>(DatabasePath);
            if (_cardDatabase == null)
            {
                string[] guids = AssetDatabase.FindAssets("t:CardDatabaseSO");
                if (guids != null && guids.Length > 0)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                    _cardDatabase = AssetDatabase.LoadAssetAtPath<CardDatabaseSO>(path);
                }
            }

            if (_cardDatabase != null)
            {
                _cardDatabase.Initialize();
            }
        }

        private void RefreshLeaderEntries()
        {
            LeaderCardSO previouslySelectedLeader =
                (_selectedEntryIndex >= 0 && _selectedEntryIndex < _entries.Count)
                    ? _entries[_selectedEntryIndex].Leader
                    : null;

            _entries.Clear();

            var leaders = new List<LeaderCardSO>();
            if (_cardDatabase != null && _cardDatabase.AllLeaders != null)
            {
                for (int i = 0; i < _cardDatabase.AllLeaders.Count; i++)
                {
                    var leader = _cardDatabase.AllLeaders[i];
                    if (leader != null && !leaders.Contains(leader))
                    {
                        leaders.Add(leader);
                    }
                }
            }

            string[] leaderGuids = AssetDatabase.FindAssets("t:LeaderCardSO");
            for (int i = 0; i < leaderGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(leaderGuids[i]);
                var leader = AssetDatabase.LoadAssetAtPath<LeaderCardSO>(path);
                if (leader != null && !leaders.Contains(leader))
                {
                    leaders.Add(leader);
                }
            }

            leaders.Sort((a, b) => string.Compare(GetDisplayName(a), GetDisplayName(b), StringComparison.OrdinalIgnoreCase));

            var allDecks = LoadAllStarterDeckCandidates();

            for (int i = 0; i < leaders.Count; i++)
            {
                var leader = leaders[i];
                _entries.Add(new LeaderDeckEntry
                {
                    Leader = leader,
                    StarterDeck = FindStarterDeckForLeader(leader, allDecks)
                });
            }

            if (previouslySelectedLeader != null)
            {
                int idx = _entries.FindIndex(e => e.Leader == previouslySelectedLeader);
                if (idx >= 0)
                {
                    _selectedEntryIndex = idx;
                }
            }
        }

        private static List<PlayerDeckDataSO> LoadAllStarterDeckCandidates()
        {
            var result = new List<PlayerDeckDataSO>();
            string[] guids = AssetDatabase.FindAssets("t:PlayerDeckDataSO");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (path.EndsWith("/TestPlayerDeck.asset", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var deck = AssetDatabase.LoadAssetAtPath<PlayerDeckDataSO>(path);
                if (deck != null)
                {
                    result.Add(deck);
                }
            }

            // Prefer assets inside Assets/_Game/ScriptableObjects/Decks first
            result.Sort((a, b) =>
            {
                string pathA = AssetDatabase.GetAssetPath(a);
                string pathB = AssetDatabase.GetAssetPath(b);
                bool inDecksA = pathA.StartsWith(DecksFolder, StringComparison.OrdinalIgnoreCase);
                bool inDecksB = pathB.StartsWith(DecksFolder, StringComparison.OrdinalIgnoreCase);
                if (inDecksA != inDecksB) return inDecksA ? -1 : 1;
                return string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase);
            });

            return result;
        }

        private static PlayerDeckDataSO FindStarterDeckForLeader(LeaderCardSO leader, List<PlayerDeckDataSO> candidates)
        {
            if (leader == null || candidates == null) return null;

            // 1. Exact LeaderCard reference match
            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidates[i] != null && candidates[i].LeaderCard == leader)
                {
                    return candidates[i];
                }
            }

            // 2. Fallback: asset name contains leader name or leader ID (e.g. Deck_Ignis)
            string leaderName = leader.LeaderName;
            string leaderId = leader.LeaderId;
            for (int i = 0; i < candidates.Count; i++)
            {
                var deck = candidates[i];
                if (deck == null) continue;

                if (!string.IsNullOrEmpty(leaderName) &&
                    deck.name.IndexOf(leaderName, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return deck;
                }

                if (!string.IsNullOrEmpty(leaderId) &&
                    deck.name.IndexOf(leaderId, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return deck;
                }
            }

            return null;
        }

        private void SelectEntry(int index)
        {
            _selectedEntryIndex = index;
            var deck = GetActiveDeck();
            _serializedDeck = deck != null ? new SerializedObject(deck) : null;
            UpdateFilteredCards();
            _selectedCardIndexToAdd = 0;
        }

        private LeaderDeckEntry GetActiveEntry()
        {
            if (_selectedEntryIndex < 0 || _selectedEntryIndex >= _entries.Count) return null;
            return _entries[_selectedEntryIndex];
        }

        private LeaderCardSO GetActiveLeader() => GetActiveEntry()?.Leader;
        private PlayerDeckDataSO GetActiveDeck() => GetActiveEntry()?.StarterDeck;

        private static string GetDisplayName(LeaderCardSO leader)
        {
            if (leader == null) return "Unknown";
            return !string.IsNullOrEmpty(leader.LeaderName) ? leader.LeaderName : leader.name;
        }

        private void UpdateFilteredCards()
        {
            _filteredDatabaseCards.Clear();
            if (_cardDatabase == null || _cardDatabase.AllCards == null) return;

            var activeLeader = GetActiveLeader();
            string query = _cardSearchFilter.Trim().ToLowerInvariant();

            for (int i = 0; i < _cardDatabase.AllCards.Count; i++)
            {
                var card = _cardDatabase.AllCards[i];
                if (card == null) continue;

                if (_onlyLeaderCompatible && activeLeader != null && !activeLeader.SupportsElement(card.Element))
                {
                    continue;
                }

                if (_cardTypeFilterIndex > 0 && _cardTypeFilterIndex < CardTypeFilterValues.Length)
                {
                    CardType? expectedType = CardTypeFilterValues[_cardTypeFilterIndex];
                    if (expectedType.HasValue && card.Type != expectedType.Value) continue;
                }

                if (!string.IsNullOrEmpty(query))
                {
                    bool matches =
                        (!string.IsNullOrEmpty(card.CardName) && card.CardName.ToLowerInvariant().Contains(query)) ||
                        card.Type.ToString().ToLowerInvariant().Contains(query) ||
                        card.Element.ToString().ToLowerInvariant().Contains(query) ||
                        card.Rarity.ToString().ToLowerInvariant().Contains(query);
                    if (!matches) continue;
                }

                _filteredDatabaseCards.Add(card);
            }

            _filteredDatabaseCards.Sort((a, b) =>
            {
                int typeCmp = a.Type.CompareTo(b.Type);
                if (typeCmp != 0) return typeCmp;
                return string.Compare(a.CardName, b.CardName, StringComparison.OrdinalIgnoreCase);
            });
        }

        public void Draw()
        {
            EnsureStyles();

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);
            EditorGUILayout.Space(10);

            // Header Box
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField("Leader Starter Decks", CardHubStyles.Header);
            EditorGUILayout.LabelField("View and edit the official starter deck for each Leader. Changes save directly to each Leader's PlayerDeckDataSO asset.", EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6);

            if (_entries.Count == 0)
            {
                EditorGUILayout.HelpBox("No LeaderCardSO assets found in the project. Create a LeaderCardSO asset or register leaders in CardDatabaseSO, then click Refresh.", MessageType.Warning);
                EditorGUILayout.EndScrollView();
                return;
            }

            DrawLeaderSelector();

            EditorGUILayout.Space(8);

            var activeEntry = GetActiveEntry();
            if (activeEntry == null || activeEntry.Leader == null)
            {
                EditorGUILayout.EndScrollView();
                return;
            }

            DrawSelectedLeaderSummary(activeEntry.Leader);

            EditorGUILayout.Space(8);

            if (activeEntry.StarterDeck == null)
            {
                DrawMissingDeckSection(activeEntry);
                EditorGUILayout.EndScrollView();
                return;
            }

            if (_serializedDeck == null || _serializedDeck.targetObject != activeEntry.StarterDeck)
            {
                _serializedDeck = new SerializedObject(activeEntry.StarterDeck);
            }

            _serializedDeck.Update();

            DrawDeckIdentitySection(activeEntry);

            EditorGUILayout.Space(8);

            DrawValidationBanner(activeEntry.StarterDeck);

            EditorGUILayout.Space(8);

            DrawQuickActions(activeEntry.Leader, activeEntry.StarterDeck);

            EditorGUILayout.Space(8);

            DrawDeckStatistics(activeEntry.StarterDeck);

            EditorGUILayout.Space(10);

            DrawCardList(activeEntry.Leader, activeEntry.StarterDeck);

            EditorGUILayout.Space(10);

            DrawAddCardSection(activeEntry.Leader, activeEntry.StarterDeck);

            EditorGUILayout.Space(15);

            if (_serializedDeck != null && _serializedDeck.hasModifiedProperties)
            {
                _serializedDeck.ApplyModifiedProperties();
                EditorUtility.SetDirty(activeEntry.StarterDeck);
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawLeaderSelector()
        {
            int expectedSize = _settings != null ? _settings.DeckSize : 20;

            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField($"Select Leader ({_entries.Count})", CardHubStyles.SubHeader);
            EditorGUILayout.Space(4);

            const int maxPerRow = 4;
            for (int rowStart = 0; rowStart < _entries.Count; rowStart += maxPerRow)
            {
                EditorGUILayout.BeginHorizontal();
                int rowEnd = Mathf.Min(rowStart + maxPerRow, _entries.Count);
                for (int i = rowStart; i < rowEnd; i++)
                {
                    var entry = _entries[i];
                    bool isSelected = i == _selectedEntryIndex;
                    string name = GetDisplayName(entry.Leader);

                    string statusText;
                    if (entry.StarterDeck == null)
                    {
                        statusText = "<color=#aaaaaa>No Deck</color>";
                    }
                    else
                    {
                        bool valid = entry.StarterDeck.IsValid(expectedSize, MaxCopiesPerCard, true, out _);
                        string colorHex = valid ? "#55ff66" : "#ffaa44";
                        string symbol = valid ? "✓" : "⚠";
                        statusText = $"<color={colorHex}>{symbol} {entry.StarterDeck.CardCount}/{expectedSize}</color>";
                    }

                    string elementsText = entry.Leader.PrimaryElement == entry.Leader.SecondaryElement
                        ? entry.Leader.PrimaryElement.ToString()
                        : $"{entry.Leader.PrimaryElement}/{entry.Leader.SecondaryElement}";

                    string label = $"<b>{name}</b>\n<size=10>{elementsText}  •  {statusText}</size>";

                    Color prevBg = GUI.backgroundColor;
                    GUI.backgroundColor = isSelected
                        ? new Color(0.35f, 0.65f, 1f, 1f)
                        : new Color(0.85f, 0.85f, 0.85f, 0.85f);

                    if (GUILayout.Button(label, isSelected ? _leaderButtonSelectedStyle : _leaderButtonStyle))
                    {
                        if (!isSelected)
                        {
                            SelectEntry(i);
                        }
                    }

                    GUI.backgroundColor = prevBg;
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawSelectedLeaderSummary(LeaderCardSO leader)
        {
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.BeginHorizontal();

            // Portrait thumbnail
            if (leader.LeaderPortrait != null)
            {
                Texture2D preview = AssetPreview.GetAssetPreview(leader.LeaderPortrait) ?? leader.LeaderPortrait.texture;
                if (preview != null)
                {
                    GUILayout.Label(preview, GUILayout.Width(52), GUILayout.Height(52));
                    EditorGUILayout.Space(6);
                }
            }

            EditorGUILayout.BeginVertical();
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(GetDisplayName(leader), CardHubStyles.SubHeader);

            GUILayout.FlexibleSpace();

            DrawElementBadge(leader.PrimaryElement);
            if (leader.SecondaryElement != leader.PrimaryElement)
            {
                DrawElementBadge(leader.SecondaryElement);
            }

            if (GUILayout.Button("Ping Leader", GUILayout.Width(85)))
            {
                EditorGUIUtility.PingObject(leader);
            }
            EditorGUILayout.EndHorizontal();

            string ultName = leader.UltimateAbilityCard != null ? leader.UltimateAbilityCard.CardName : "None";
            EditorGUILayout.LabelField(
                $"<b>ID:</b> {leader.LeaderId}   |   <b>Bonus HP:</b> +{leader.BaseBonusHp}   |   <b>CD Recovery:</b> {leader.CooldownRecoveryRate:F2}x   |   <b>Ultimate:</b> {ultName}",
                _richMiniLabel);

            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        private void DrawMissingDeckSection(LeaderDeckEntry entry)
        {
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.HelpBox(
                $"No starter deck asset was found for '{GetDisplayName(entry.Leader)}'. You can create a new starter deck asset in '{DecksFolder}' or assign an existing PlayerDeckDataSO.",
                MessageType.Info);

            EditorGUILayout.Space(6);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button($"Create Starter Deck for {GetDisplayName(entry.Leader)}", GUILayout.Height(30)))
            {
                CreateStarterDeckAsset(entry);
            }

            EditorGUILayout.Space(8);

            var assigned = (PlayerDeckDataSO)EditorGUILayout.ObjectField(null, typeof(PlayerDeckDataSO), false, GUILayout.Width(200), GUILayout.Height(24));
            if (assigned != null)
            {
                entry.StarterDeck = assigned;
                _serializedDeck = new SerializedObject(assigned);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        private void CreateStarterDeckAsset(LeaderDeckEntry entry)
        {
            if (entry == null || entry.Leader == null) return;

            if (!AssetDatabase.IsValidFolder(DecksFolder))
            {
                Directory.CreateDirectory(DecksFolder);
                AssetDatabase.Refresh();
            }

            string rawName = GetDisplayName(entry.Leader);
            string safeName = string.Concat(rawName.Where(c => char.IsLetterOrDigit(c) || c == '_'));
            if (string.IsNullOrEmpty(safeName)) safeName = entry.Leader.name;

            string assetPath = AssetDatabase.GenerateUniqueAssetPath($"{DecksFolder}/Deck_{safeName}.asset");

            var newDeck = ScriptableObject.CreateInstance<PlayerDeckDataSO>();
            newDeck.DeckName = $"{rawName} - Starter Deck";
            newDeck.LeaderCard = entry.Leader;

            AssetDatabase.CreateAsset(newDeck, assetPath);
            AssetDatabase.SaveAssets();

            entry.StarterDeck = newDeck;
            _serializedDeck = new SerializedObject(newDeck);
            EditorGUIUtility.PingObject(newDeck);
        }

        private void DrawDeckIdentitySection(LeaderDeckEntry entry)
        {
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField("1. Starter Deck Asset", CardHubStyles.SubHeader);
            EditorGUILayout.Space(4);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel("Starter Deck Asset");
            var newDeck = (PlayerDeckDataSO)EditorGUILayout.ObjectField(entry.StarterDeck, typeof(PlayerDeckDataSO), false);
            if (newDeck != entry.StarterDeck && newDeck != null)
            {
                entry.StarterDeck = newDeck;
                _serializedDeck = new SerializedObject(newDeck);
                _serializedDeck.Update();
            }
            if (GUILayout.Button("Ping", GUILayout.Width(50)))
            {
                EditorGUIUtility.PingObject(entry.StarterDeck);
            }
            EditorGUILayout.EndHorizontal();

            SerializedProperty deckNameProp = _serializedDeck.FindProperty("deckName");
            if (deckNameProp != null)
            {
                EditorGUILayout.PropertyField(deckNameProp, new GUIContent("Deck Name"));
            }

            SerializedProperty leaderProp = _serializedDeck.FindProperty("leaderCard");
            if (leaderProp != null)
            {
                EditorGUILayout.PropertyField(leaderProp, new GUIContent("Leader Card"));
            }

            if (entry.StarterDeck.LeaderCard != entry.Leader)
            {
                EditorGUILayout.Space(4);
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.HelpBox($"This deck's LeaderCard does not match {GetDisplayName(entry.Leader)}.", MessageType.Warning);
                if (GUILayout.Button($"Assign {GetDisplayName(entry.Leader)}", GUILayout.Width(140), GUILayout.Height(38)))
                {
                    if (leaderProp != null)
                    {
                        leaderProp.objectReferenceValue = entry.Leader;
                        _serializedDeck.ApplyModifiedProperties();
                        EditorUtility.SetDirty(entry.StarterDeck);
                    }
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawValidationBanner(PlayerDeckDataSO deck)
        {
            int expectedSize = _settings != null ? _settings.DeckSize : 20;
            bool isValid = deck.IsValid(expectedSize, MaxCopiesPerCard, true, out string statusMessage);

            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = isValid
                ? new Color(0.2f, 0.7f, 0.3f, 0.3f)
                : new Color(0.85f, 0.4f, 0.2f, 0.35f);

            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            GUI.backgroundColor = prevBg;

            string title = isValid
                ? $"<color=#55ff66><b>✓ VALID STARTER DECK</b></color> ({deck.CardCount}/{expectedSize} Cards)"
                : $"<color=#ffaa44><b>⚠ STARTER DECK VALIDATION ISSUE</b></color> ({deck.CardCount}/{expectedSize} Cards)";

            EditorGUILayout.LabelField(title, _richBoldLabel);
            EditorGUILayout.LabelField(statusMessage, EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndVertical();
        }

        private void DrawQuickActions(LeaderCardSO leader, PlayerDeckDataSO deck)
        {
            int expectedSize = _settings != null ? _settings.DeckSize : 20;

            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField("2. Quick Actions", CardHubStyles.SubHeader);
            EditorGUILayout.Space(4);

            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button($"Auto-Fill {expectedSize} Balanced", GUILayout.Height(26)))
            {
                if (deck.CardCount == 0 ||
                    EditorUtility.DisplayDialog(
                        "Auto-Fill Starter Deck",
                        $"Replace all {deck.CardCount} cards in '{deck.DeckName}' with an auto-filled {expectedSize}-card deck for {GetDisplayName(leader)}?",
                        "Replace",
                        "Cancel"))
                {
                    AutoFillBalancedDeck(leader, deck);
                }
            }

            if (GUILayout.Button($"Fill Remaining to {expectedSize}", GUILayout.Height(26)))
            {
                FillRemainingCards(leader, deck);
            }

            if (GUILayout.Button("Sort Deck", GUILayout.Height(26), GUILayout.Width(80)))
            {
                SortDeck(deck);
            }

            if (GUILayout.Button("Clear All", GUILayout.Height(26), GUILayout.Width(75)))
            {
                if (EditorUtility.DisplayDialog(
                    "Clear Starter Deck",
                    $"Remove all cards from '{deck.DeckName}'?",
                    "Yes, Clear",
                    "Cancel"))
                {
                    Undo.RecordObject(deck, "Clear Leader Starter Deck");
                    deck.Clear();
                    EditorUtility.SetDirty(deck);
                    _serializedDeck.Update();
                    AssetDatabase.SaveAssets();
                }
            }

            if (GUILayout.Button("Save Asset", GUILayout.Height(26), GUILayout.Width(85)))
            {
                _serializedDeck.ApplyModifiedProperties();
                EditorUtility.SetDirty(deck);
                AssetDatabase.SaveAssets();
                Debug.Log($"[LeaderStarterDecksTab] Saved {deck.CardCount} cards into {deck.name}.");
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        private void DrawDeckStatistics(PlayerDeckDataSO deck)
        {
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField("Deck Composition Statistics", CardHubStyles.SubHeader);
            EditorGUILayout.Space(2);

            int uniqueCount = CountUniqueCards(deck);

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label($"<b>Attacks:</b> <color=#ff6666>{deck.AttackCount}</color>", _richMiniLabel, GUILayout.Width(85));
            GUILayout.Label($"<b>Skills:</b> <color=#66aaff>{deck.SkillCount}</color>", _richMiniLabel, GUILayout.Width(80));
            GUILayout.Label($"<b>Powers:</b> <color=#dd88ff>{deck.PowerCount}</color>", _richMiniLabel, GUILayout.Width(85));
            GUILayout.Label($"<b>Summons:</b> <color=#ffcc44>{deck.SummonCount}</color>", _richMiniLabel, GUILayout.Width(90));
            GUILayout.Label($"<b>Unique:</b> <color=#cccccc>{uniqueCount}</color>", _richMiniLabel, GUILayout.Width(75));
            GUILayout.FlexibleSpace();
            GUILayout.Label($"<b>Avg ICD:</b> <color=#ffffff>{deck.AverageCooldown:F2}s</color>", _richMiniLabel);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        private void DrawCardList(LeaderCardSO leader, PlayerDeckDataSO deck)
        {
            int expectedSize = _settings != null ? _settings.DeckSize : 20;

            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"3. Cards in Starter Deck ({deck.CardCount} / {expectedSize})", CardHubStyles.SubHeader);
            GUILayout.FlexibleSpace();

            if (GUILayout.Toggle(_viewMode == CardListViewMode.Grouped, "Grouped", EditorStyles.miniButtonLeft, GUILayout.Width(70)))
            {
                _viewMode = CardListViewMode.Grouped;
            }
            if (GUILayout.Toggle(_viewMode == CardListViewMode.SlotList, "Slot List", EditorStyles.miniButtonRight, GUILayout.Width(70)))
            {
                _viewMode = CardListViewMode.SlotList;
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4);

            if (deck.CardCount == 0)
            {
                EditorGUILayout.HelpBox("This starter deck is empty. Use Auto-Fill above or add cards from the database below.", MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            if (_viewMode == CardListViewMode.Grouped)
            {
                DrawGroupedCardList(leader, deck);
            }
            else
            {
                DrawSlotCardList(leader, deck);
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawGroupedCardList(LeaderCardSO leader, PlayerDeckDataSO deck)
        {
            var groups = new List<(CardDataSO card, int count)>();
            var indexByCard = new Dictionary<CardDataSO, int>();
            int nullCount = 0;

            for (int i = 0; i < deck.Cards.Count; i++)
            {
                var card = deck.Cards[i];
                if (card == null)
                {
                    nullCount++;
                    continue;
                }

                if (indexByCard.TryGetValue(card, out int existingIdx))
                {
                    var current = groups[existingIdx];
                    groups[existingIdx] = (current.card, current.count + 1);
                }
                else
                {
                    indexByCard[card] = groups.Count;
                    groups.Add((card, 1));
                }
            }

            CardDataSO cardToAdd = null;
            CardDataSO cardToDecrement = null;
            CardDataSO cardToRemoveAll = null;

            for (int i = 0; i < groups.Count; i++)
            {
                var (card, count) = groups[i];
                bool elementInvalid = leader != null && !leader.SupportsElement(card.Element);
                bool copiesInvalid = count > MaxCopiesPerCard;

                Color prevBg = GUI.backgroundColor;
                if (elementInvalid || copiesInvalid)
                {
                    GUI.backgroundColor = new Color(1f, 0.45f, 0.35f, 0.5f);
                }

                EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
                GUI.backgroundColor = prevBg;

                // Copy count badge
                string countColor = copiesInvalid ? "#ff6666" : "#ffffff";
                GUILayout.Label($"<color={countColor}><b>{count}x</b></color>", _richBoldLabel, GUILayout.Width(28));

                DrawRarityBadge(card.Rarity);
                DrawElementBadge(card.Element);

                GUILayout.Label($"[{card.Type}]", EditorStyles.miniLabel, GUILayout.Width(55));
                GUILayout.Label(card.CardName, EditorStyles.boldLabel, GUILayout.MinWidth(130));

                if (elementInvalid)
                {
                    GUILayout.Label("<color=#ffaa44>[Wrong Color]</color>", _richMiniLabel, GUILayout.Width(82));
                }

                GUILayout.FlexibleSpace();
                GUILayout.Label($"ICD: {card.InitialCooldown:F1}s", EditorStyles.miniLabel, GUILayout.Width(62));

                if (GUILayout.Button("Ping", EditorStyles.miniButton, GUILayout.Width(38)))
                {
                    EditorGUIUtility.PingObject(card);
                }

                // Decrement copy
                if (GUILayout.Button("-", EditorStyles.miniButtonLeft, GUILayout.Width(22)))
                {
                    cardToDecrement = card;
                }

                // Increment copy
                EditorGUI.BeginDisabledGroup(count >= MaxCopiesPerCard);
                if (GUILayout.Button("+", EditorStyles.miniButtonRight, GUILayout.Width(22)))
                {
                    cardToAdd = card;
                }
                EditorGUI.EndDisabledGroup();

                // Remove all copies
                prevBg = GUI.backgroundColor;
                GUI.backgroundColor = new Color(1f, 0.4f, 0.4f);
                if (GUILayout.Button("✕", EditorStyles.miniButton, GUILayout.Width(24)))
                {
                    cardToRemoveAll = card;
                }
                GUI.backgroundColor = prevBg;

                EditorGUILayout.EndHorizontal();
            }

            if (nullCount > 0)
            {
                EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
                GUI.color = Color.red;
                GUILayout.Label($"[{nullCount} Empty / Missing Card Reference(s)]", EditorStyles.boldLabel);
                GUI.color = Color.white;
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Remove Nulls", EditorStyles.miniButton, GUILayout.Width(95)))
                {
                    Undo.RecordObject(deck, "Remove Null Cards");
                    deck.Cards.RemoveAll(c => c == null);
                    EditorUtility.SetDirty(deck);
                    _serializedDeck.Update();
                }
                EditorGUILayout.EndHorizontal();
            }

            if (cardToAdd != null)
            {
                Undo.RecordObject(deck, "Add Card Copy");
                int lastIdx = deck.Cards.LastIndexOf(cardToAdd);
                if (lastIdx >= 0)
                {
                    deck.Cards.Insert(lastIdx + 1, cardToAdd);
                }
                else
                {
                    deck.Cards.Add(cardToAdd);
                }
                EditorUtility.SetDirty(deck);
                _serializedDeck.Update();
            }
            else if (cardToDecrement != null)
            {
                Undo.RecordObject(deck, "Remove Card Copy");
                int lastIdx = deck.Cards.LastIndexOf(cardToDecrement);
                if (lastIdx >= 0)
                {
                    deck.Cards.RemoveAt(lastIdx);
                    EditorUtility.SetDirty(deck);
                    _serializedDeck.Update();
                }
            }
            else if (cardToRemoveAll != null)
            {
                Undo.RecordObject(deck, "Remove All Copies of Card");
                deck.Cards.RemoveAll(c => c == cardToRemoveAll);
                EditorUtility.SetDirty(deck);
                _serializedDeck.Update();
            }
        }

        private void DrawSlotCardList(LeaderCardSO leader, PlayerDeckDataSO deck)
        {
            SerializedProperty cardsProp = _serializedDeck.FindProperty("cards");
            if (cardsProp == null) return;

            int indexToRemove = -1;

            for (int i = 0; i < cardsProp.arraySize; i++)
            {
                SerializedProperty elementProp = cardsProp.GetArrayElementAtIndex(i);
                var card = elementProp.objectReferenceValue as CardDataSO;
                bool elementInvalid = card != null && leader != null && !leader.SupportsElement(card.Element);

                Color prevBg = GUI.backgroundColor;
                if (elementInvalid)
                {
                    GUI.backgroundColor = new Color(1f, 0.45f, 0.35f, 0.5f);
                }

                EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
                GUI.backgroundColor = prevBg;

                GUILayout.Label($"#{i + 1:D2}", EditorStyles.boldLabel, GUILayout.Width(28));

                if (card != null)
                {
                    DrawRarityBadge(card.Rarity);
                    DrawElementBadge(card.Element);
                    GUILayout.Label($"[{card.Type}]", EditorStyles.miniLabel, GUILayout.Width(55));
                    GUILayout.Label(card.CardName, EditorStyles.boldLabel, GUILayout.MinWidth(120));
                    GUILayout.Label($"ICD: {card.InitialCooldown:F1}s", EditorStyles.miniLabel, GUILayout.Width(60));
                }
                else
                {
                    GUI.color = Color.red;
                    GUILayout.Label("[Empty / Missing Card Reference]", EditorStyles.boldLabel);
                    GUI.color = Color.white;
                }

                EditorGUI.BeginChangeCheck();
                var swappedCard = (CardDataSO)EditorGUILayout.ObjectField(card, typeof(CardDataSO), false, GUILayout.Width(130));
                if (EditorGUI.EndChangeCheck())
                {
                    elementProp.objectReferenceValue = swappedCard;
                }

                EditorGUI.BeginDisabledGroup(i == 0);
                if (GUILayout.Button("▲", EditorStyles.miniButtonLeft, GUILayout.Width(22)))
                {
                    cardsProp.MoveArrayElement(i, i - 1);
                }
                EditorGUI.EndDisabledGroup();

                EditorGUI.BeginDisabledGroup(i == cardsProp.arraySize - 1);
                if (GUILayout.Button("▼", EditorStyles.miniButtonRight, GUILayout.Width(22)))
                {
                    cardsProp.MoveArrayElement(i, i + 1);
                }
                EditorGUI.EndDisabledGroup();

                prevBg = GUI.backgroundColor;
                GUI.backgroundColor = new Color(1f, 0.4f, 0.4f);
                if (GUILayout.Button("✕", EditorStyles.miniButton, GUILayout.Width(24)))
                {
                    indexToRemove = i;
                }
                GUI.backgroundColor = prevBg;

                EditorGUILayout.EndHorizontal();
            }

            if (indexToRemove >= 0)
            {
                cardsProp.DeleteArrayElementAtIndex(indexToRemove);
            }
        }

        private void DrawAddCardSection(LeaderCardSO leader, PlayerDeckDataSO deck)
        {
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField("4. Add Card from Database", CardHubStyles.SubHeader);
            EditorGUILayout.Space(4);

            if (_cardDatabase == null)
            {
                LoadDatabase();
            }

            if (_cardDatabase == null || _cardDatabase.AllCards == null || _cardDatabase.AllCards.Count == 0)
            {
                EditorGUILayout.HelpBox("CardDatabaseSO not found or empty. Register cards in CardDatabaseSO first.", MessageType.Warning);
                EditorGUILayout.EndVertical();
                return;
            }

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.BeginHorizontal();
            _cardSearchFilter = EditorGUILayout.TextField("Search Cards", _cardSearchFilter);
            _cardTypeFilterIndex = EditorGUILayout.Popup(_cardTypeFilterIndex, CardTypeFilterLabels, GUILayout.Width(95));
            EditorGUILayout.EndHorizontal();

            _onlyLeaderCompatible = EditorGUILayout.ToggleLeft(
                $"Only show cards compatible with {GetDisplayName(leader)} ({leader.PrimaryElement}/{leader.SecondaryElement} + Neutral)",
                _onlyLeaderCompatible);

            if (EditorGUI.EndChangeCheck())
            {
                UpdateFilteredCards();
                _selectedCardIndexToAdd = 0;
            }

            EditorGUILayout.Space(4);

            if (_filteredDatabaseCards.Count > 0)
            {
                _selectedCardIndexToAdd = Mathf.Clamp(_selectedCardIndexToAdd, 0, _filteredDatabaseCards.Count - 1);

                string[] displayOptions = new string[_filteredDatabaseCards.Count];
                for (int i = 0; i < _filteredDatabaseCards.Count; i++)
                {
                    var c = _filteredDatabaseCards[i];
                    int currentCopies = CountCopies(deck, c);
                    displayOptions[i] = $"{c.CardName} ({c.Type} | {c.Element} | {c.InitialCooldown:F1}s) [{currentCopies}/{MaxCopiesPerCard}]";
                }

                EditorGUILayout.BeginHorizontal();
                _selectedCardIndexToAdd = EditorGUILayout.Popup("Select Card", _selectedCardIndexToAdd, displayOptions);

                var cardToAdd = _filteredDatabaseCards[_selectedCardIndexToAdd];
                int existingCopies = CountCopies(deck, cardToAdd);

                EditorGUI.BeginDisabledGroup(existingCopies >= MaxCopiesPerCard);
                if (GUILayout.Button("Add +1", GUILayout.Width(65)))
                {
                    AddCopiesToDeck(deck, cardToAdd, 1);
                }
                if (GUILayout.Button("Add +3", GUILayout.Width(65)))
                {
                    int toAdd = Mathf.Max(0, MaxCopiesPerCard - existingCopies);
                    AddCopiesToDeck(deck, cardToAdd, toAdd);
                }
                EditorGUI.EndDisabledGroup();
                EditorGUILayout.EndHorizontal();
            }
            else
            {
                EditorGUILayout.LabelField("No cards match the current filters.", EditorStyles.miniLabel);
            }

            EditorGUILayout.EndVertical();
        }

        private void AddCopiesToDeck(PlayerDeckDataSO deck, CardDataSO card, int count)
        {
            if (deck == null || card == null || count <= 0) return;

            Undo.RecordObject(deck, "Add Card to Leader Starter Deck");
            for (int i = 0; i < count; i++)
            {
                deck.Cards.Add(card);
            }
            EditorUtility.SetDirty(deck);
            _serializedDeck.Update();
        }

        private void AutoFillBalancedDeck(LeaderCardSO leader, PlayerDeckDataSO deck)
        {
            if (_cardDatabase == null) LoadDatabase();
            if (_cardDatabase == null || _cardDatabase.AllCards.Count == 0)
            {
                EditorUtility.DisplayDialog("Error", "No cards found in CardDatabaseSO!", "OK");
                return;
            }

            int targetSize = _settings != null ? _settings.DeckSize : 20;
            var eligible = leader != null
                ? _cardDatabase.GetCardsForLeader(leader)
                : new List<CardDataSO>(_cardDatabase.AllCards);

            var attacks = new List<CardDataSO>();
            var skills = new List<CardDataSO>();
            var powers = new List<CardDataSO>();
            var summons = new List<CardDataSO>();

            for (int i = 0; i < eligible.Count; i++)
            {
                var card = eligible[i];
                if (card == null) continue;
                switch (card.Type)
                {
                    case CardType.Attack: attacks.Add(card); break;
                    case CardType.Skill: skills.Add(card); break;
                    case CardType.Power: powers.Add(card); break;
                    case CardType.Summon: summons.Add(card); break;
                }
            }

            var newDeck = new List<CardDataSO>();
            var copyCounts = new Dictionary<string, int>();

            int targetAttacks = Mathf.RoundToInt(targetSize * 0.5f);
            int targetSkills = Mathf.RoundToInt(targetSize * 0.4f);
            int targetUtility = Mathf.Max(0, targetSize - targetAttacks - targetSkills);

            AddFromPoolWithLimit(newDeck, copyCounts, attacks, targetAttacks, targetSize, MaxCopiesPerCard);
            AddFromPoolWithLimit(newDeck, copyCounts, skills, targetSkills, targetSize, MaxCopiesPerCard);

            var utilityList = summons.Count > 0 ? summons : (powers.Count > 0 ? powers : skills);
            AddFromPoolWithLimit(newDeck, copyCounts, utilityList, targetUtility, targetSize, MaxCopiesPerCard);
            AddFromPoolWithLimit(newDeck, copyCounts, eligible, targetSize - newDeck.Count, targetSize, MaxCopiesPerCard);

            Undo.RecordObject(deck, "Auto-Fill Leader Starter Deck");
            deck.LeaderCard = leader;
            deck.SetCards(newDeck);
            EditorUtility.SetDirty(deck);
            _serializedDeck.Update();
            AssetDatabase.SaveAssets();
        }

        private void FillRemainingCards(LeaderCardSO leader, PlayerDeckDataSO deck)
        {
            if (_cardDatabase == null) LoadDatabase();
            if (_cardDatabase == null || _cardDatabase.AllCards.Count == 0) return;

            int targetSize = _settings != null ? _settings.DeckSize : 20;
            var eligible = leader != null
                ? _cardDatabase.GetCardsForLeader(leader)
                : new List<CardDataSO>(_cardDatabase.AllCards);

            var copyCounts = new Dictionary<string, int>();
            for (int i = 0; i < deck.Cards.Count; i++)
            {
                var existing = deck.Cards[i];
                if (existing == null) continue;
                string key = GetCardKey(existing);
                copyCounts[key] = copyCounts.TryGetValue(key, out int c) ? c + 1 : 1;
            }

            Undo.RecordObject(deck, "Fill Remaining Starter Deck Cards");
            AddFromPoolWithLimit(deck.Cards, copyCounts, eligible, targetSize - deck.CardCount, targetSize, MaxCopiesPerCard);
            EditorUtility.SetDirty(deck);
            _serializedDeck.Update();
            AssetDatabase.SaveAssets();
        }

        private void SortDeck(PlayerDeckDataSO deck)
        {
            if (deck == null || deck.Cards == null || deck.Cards.Count <= 1) return;

            Undo.RecordObject(deck, "Sort Leader Starter Deck");
            deck.Cards.Sort((a, b) =>
            {
                if (a == null && b == null) return 0;
                if (a == null) return 1;
                if (b == null) return -1;

                int typeCmp = a.Type.CompareTo(b.Type);
                if (typeCmp != 0) return typeCmp;

                int elCmp = a.Element.CompareTo(b.Element);
                if (elCmp != 0) return elCmp;

                int icdCmp = a.InitialCooldown.CompareTo(b.InitialCooldown);
                if (icdCmp != 0) return icdCmp;

                return string.Compare(a.CardName, b.CardName, StringComparison.OrdinalIgnoreCase);
            });

            EditorUtility.SetDirty(deck);
            _serializedDeck.Update();
        }

        private static void DrawRarityBadge(CardRarity rarity)
        {
            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = CardHubStyles.GetRarityColor(rarity);
            string text = rarity.ToString();
            GUILayout.Label(text.Length >= 3 ? text.Substring(0, 3).ToUpper() : text.ToUpper(), CardHubStyles.Badge, GUILayout.Width(35), GUILayout.Height(18));
            GUI.backgroundColor = prevBg;
        }

        private static void DrawElementBadge(ElementType element)
        {
            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = CardHubStyles.GetElementColor(element);
            string text = element.ToString();
            GUILayout.Label(text.Length >= 3 ? text.Substring(0, 3).ToUpper() : text.ToUpper(), CardHubStyles.Badge, GUILayout.Width(35), GUILayout.Height(18));
            GUI.backgroundColor = prevBg;
        }

        private static string GetCardKey(CardDataSO card)
        {
            return !string.IsNullOrEmpty(card.CardId) ? card.CardId : card.name;
        }

        private static int CountCopies(PlayerDeckDataSO deck, CardDataSO card)
        {
            if (deck == null || card == null || deck.Cards == null) return 0;
            string key = GetCardKey(card);
            int count = 0;
            for (int i = 0; i < deck.Cards.Count; i++)
            {
                var c = deck.Cards[i];
                if (c != null && string.Equals(GetCardKey(c), key, StringComparison.Ordinal))
                {
                    count++;
                }
            }
            return count;
        }

        private static int CountUniqueCards(PlayerDeckDataSO deck)
        {
            if (deck == null || deck.Cards == null) return 0;
            var seen = new HashSet<string>();
            for (int i = 0; i < deck.Cards.Count; i++)
            {
                if (deck.Cards[i] != null)
                {
                    seen.Add(GetCardKey(deck.Cards[i]));
                }
            }
            return seen.Count;
        }

        private static void AddFromPoolWithLimit(
            List<CardDataSO> deck,
            Dictionary<string, int> copyCounts,
            List<CardDataSO> pool,
            int maxToAdd,
            int maxDeckSize,
            int maxCopies)
        {
            if (pool == null || pool.Count == 0 || maxToAdd <= 0) return;

            int added = 0;
            for (int round = 0; round < maxCopies && added < maxToAdd && deck.Count < maxDeckSize; round++)
            {
                for (int i = 0; i < pool.Count && added < maxToAdd && deck.Count < maxDeckSize; i++)
                {
                    var card = pool[i];
                    if (card == null) continue;
                    string key = GetCardKey(card);
                    int cur = copyCounts.TryGetValue(key, out int c) ? c : 0;
                    if (cur >= maxCopies) continue;

                    deck.Add(card);
                    copyCounts[key] = cur + 1;
                    added++;
                }
            }
        }
    }
}
