using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Game.Core.Cards;
using Game.Core.Settings;

namespace Game.Editor.CardGameHub
{
    /// <summary>
    /// Editor tab inside CoreSettingsWindow for viewing, authoring, and validating the player's test deck before combat.
    /// Strictly validates that the deck complies with MVP specifications (exactly 20 valid cards).
    /// </summary>
    public class TestPlayerDeckTab
    {
        private const string DefaultDeckPath = "Assets/_Game/ScriptableObjects/TestPlayerDeck.asset";
        private const string SettingsPath = "Assets/_Game/ScriptableObjects/GameCoreSettings.asset";
        private const string DatabasePath = "Assets/_Game/ScriptableObjects/CardDatabase.asset";

        private PlayerDeckDataSO _deckData;
        private SerializedObject _serializedDeck;
        private GameCoreSettingsSO _settings;
        private CardDatabaseSO _cardDatabase;

        private Vector2 _scrollPos;
        private string _cardSearchFilter = "";
        private int _selectedCardIndexToAdd = 0;
        private List<CardDataSO> _filteredDatabaseCards = new List<CardDataSO>();

        public void Initialize()
        {
            LoadOrCreateDefaultDeck();
            LoadSettings();
            LoadDatabase();
            UpdateFilteredCards();
        }

        private void LoadSettings()
        {
            _settings = AssetDatabase.LoadAssetAtPath<GameCoreSettingsSO>(SettingsPath);
        }

        private void LoadDatabase()
        {
            _cardDatabase = AssetDatabase.LoadAssetAtPath<CardDatabaseSO>(DatabasePath);
            if (_cardDatabase != null)
            {
                _cardDatabase.Initialize();
            }
        }

        private void LoadOrCreateDefaultDeck()
        {
            _deckData = AssetDatabase.LoadAssetAtPath<PlayerDeckDataSO>(DefaultDeckPath);
            if (_deckData == null)
            {
                _deckData = ScriptableObject.CreateInstance<PlayerDeckDataSO>();
                _deckData.DeckName = "Test Player Deck";

                string folder = Path.GetDirectoryName(DefaultDeckPath).Replace("\\", "/");
                if (!AssetDatabase.IsValidFolder(folder))
                {
                    Directory.CreateDirectory(folder);
                    AssetDatabase.Refresh();
                }

                AssetDatabase.CreateAsset(_deckData, DefaultDeckPath);
                AssetDatabase.SaveAssets();
            }

            if (_deckData != null)
            {
                _serializedDeck = new SerializedObject(_deckData);
            }
        }

        private void UpdateFilteredCards()
        {
            _filteredDatabaseCards.Clear();
            if (_cardDatabase == null) return;

            string query = _cardSearchFilter.Trim().ToLowerInvariant();
            for (int i = 0; i < _cardDatabase.AllCards.Count; i++)
            {
                var card = _cardDatabase.AllCards[i];
                if (card == null) continue;

                if (string.IsNullOrEmpty(query) ||
                    card.CardName.ToLowerInvariant().Contains(query) ||
                    card.Type.ToString().ToLowerInvariant().Contains(query) ||
                    card.Element.ToString().ToLowerInvariant().Contains(query))
                {
                    _filteredDatabaseCards.Add(card);
                }
            }
        }

        public void Draw()
        {
            if (_deckData == null || _serializedDeck == null)
            {
                LoadOrCreateDefaultDeck();
            }

            if (_deckData == null)
            {
                EditorGUILayout.HelpBox("Unable to load Test Player Deck!", MessageType.Error);
                return;
            }

            _serializedDeck.Update();

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);
            EditorGUILayout.Space(10);

            // Header Box
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField("Test Player Deck Configuration", CardHubStyles.Header);
            EditorGUILayout.LabelField("Configure and validate the player's 20-card test deck. Ensure it meets MVP rules before entering combat.", UnityEditor.EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6);

            // Deck Asset & Leader Section
            DrawDeckIdentitySection();

            EditorGUILayout.Space(8);

            // MVP Validation Banner
            DrawMVPValidationBanner();

            EditorGUILayout.Space(8);

            // Quick Actions & Presets
            DrawQuickActions();

            EditorGUILayout.Space(8);

            // Deck Statistics Box
            DrawDeckStatistics();

            EditorGUILayout.Space(10);

            // Card List (20 cards)
            DrawCardList();

            EditorGUILayout.Space(10);

            // Card Browser / Add Card Section
            DrawAddCardSection();

            EditorGUILayout.Space(15);
            EditorGUILayout.EndScrollView();

            if (_serializedDeck.hasModifiedProperties)
            {
                _serializedDeck.ApplyModifiedProperties();
                EditorUtility.SetDirty(_deckData);
            }
        }

        private void DrawDeckIdentitySection()
        {
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField("1. Deck Asset & Leader Setup", CardHubStyles.SubHeader);
            EditorGUILayout.Space(4);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel("Active Deck Asset");
            var newDeckData = (PlayerDeckDataSO)EditorGUILayout.ObjectField(_deckData, typeof(PlayerDeckDataSO), false);
            if (newDeckData != _deckData && newDeckData != null)
            {
                _deckData = newDeckData;
                _serializedDeck = new SerializedObject(_deckData);
            }
            if (GUILayout.Button("Ping", GUILayout.Width(50)))
            {
                EditorGUIUtility.PingObject(_deckData);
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
                EditorGUILayout.PropertyField(leaderProp, new GUIContent("Leader Card", "The commander/leader unit associated with this deck."));
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawMVPValidationBanner()
        {
            int expectedSize = _settings != null ? _settings.DeckSize : 20;
            bool isValid = _deckData.IsValid(expectedSize, 3, true, out string statusMessage);

            if (isValid)
            {
                GUI.backgroundColor = new Color(0.2f, 0.7f, 0.3f, 0.3f);
                EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
                GUI.backgroundColor = Color.white;

                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"<color=#55ff66><b>✓ MVP STANDARD COMPLIANT</b></color> ({_deckData.CardCount}/{expectedSize} Cards)", new GUIStyle(EditorStyles.boldLabel) { richText = true });
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.LabelField(statusMessage, EditorStyles.miniLabel);
                EditorGUILayout.EndVertical();
            }
            else
            {
                GUI.backgroundColor = new Color(0.85f, 0.4f, 0.2f, 0.35f);
                EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
                GUI.backgroundColor = Color.white;

                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"<color=#ffaa44><b>⚠ MVP STANDARD NOT MET</b></color> ({_deckData.CardCount}/{expectedSize} Cards)", new GUIStyle(EditorStyles.boldLabel) { richText = true });
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.LabelField(statusMessage, EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.EndVertical();
            }
        }

        private void DrawQuickActions()
        {
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField("2. Quick Presets & Deck Actions", CardHubStyles.SubHeader);
            EditorGUILayout.Space(4);

            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Auto-Fill 20 Balanced Cards", GUILayout.Height(28)))
            {
                AutoFillBalancedDeck();
            }

            if (GUILayout.Button("Fill Remaining to 20", GUILayout.Height(28)))
            {
                FillRemainingCards();
            }

            if (GUILayout.Button("Clear All", GUILayout.Height(28), GUILayout.Width(80)))
            {
                if (EditorUtility.DisplayDialog("Clear Deck", "Are you sure you want to remove all cards from this deck?", "Yes, Clear", "Cancel"))
                {
                    _deckData.Clear();
                    EditorUtility.SetDirty(_deckData);
                    AssetDatabase.SaveAssets();
                }
            }

            if (GUILayout.Button("Save Deck", GUILayout.Height(28), GUILayout.Width(90)))
            {
                _serializedDeck.ApplyModifiedProperties();
                EditorUtility.SetDirty(_deckData);
                AssetDatabase.SaveAssets();
                Debug.Log($"[TestPlayerDeckTab] Saved {_deckData.CardCount} cards into {_deckData.name}.");
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        private void DrawDeckStatistics()
        {
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField("Deck Composition Statistics", CardHubStyles.SubHeader);
            EditorGUILayout.Space(2);

            int attacks = _deckData.AttackCount;
            int skills = _deckData.SkillCount;
            int powers = _deckData.PowerCount;
            int summons = _deckData.SummonCount;
            float avgIcd = _deckData.AverageCooldown;

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label($"<b>Attacks:</b> <color=#ff6666>{attacks}</color>", new GUIStyle(EditorStyles.miniLabel) { richText = true }, GUILayout.Width(90));
            GUILayout.Label($"<b>Skills:</b> <color=#66aaff>{skills}</color>", new GUIStyle(EditorStyles.miniLabel) { richText = true }, GUILayout.Width(90));
            GUILayout.Label($"<b>Powers:</b> <color=#dd88ff>{powers}</color>", new GUIStyle(EditorStyles.miniLabel) { richText = true }, GUILayout.Width(90));
            GUILayout.Label($"<b>Summons:</b> <color=#ffcc44>{summons}</color>", new GUIStyle(EditorStyles.miniLabel) { richText = true }, GUILayout.Width(90));
            GUILayout.FlexibleSpace();
            GUILayout.Label($"<b>Average Cooldown (ICD):</b> <color=#ffffff>{avgIcd:F2}s</color>", new GUIStyle(EditorStyles.miniLabel) { richText = true });
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        private void DrawCardList()
        {
            int expectedSize = _settings != null ? _settings.DeckSize : 20;

            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"3. Cards in Deck ({_deckData.CardCount} / {expectedSize})", CardHubStyles.SubHeader);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(4);

            SerializedProperty cardsProp = _serializedDeck.FindProperty("cards");
            if (cardsProp == null)
            {
                EditorGUILayout.EndVertical();
                return;
            }

            if (cardsProp.arraySize == 0)
            {
                EditorGUILayout.HelpBox("Deck is currently empty. Use the Auto-Fill button above or add cards below to build your 20-card MVP deck.", MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            int indexToRemove = -1;

            for (int i = 0; i < cardsProp.arraySize; i++)
            {
                SerializedProperty elementProp = cardsProp.GetArrayElementAtIndex(i);
                var card = elementProp.objectReferenceValue as CardDataSO;

                EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);

                // Slot number
                GUILayout.Label($"#{i + 1:D2}", EditorStyles.boldLabel, GUILayout.Width(28));

                if (card != null)
                {
                    // Rarity indicator
                    Color rColor = CardHubStyles.GetRarityColor(card.Rarity);
                    GUI.backgroundColor = rColor;
                    GUILayout.Label(card.Rarity.ToString().Substring(0, 3).ToUpper(), CardHubStyles.Badge, GUILayout.Width(35), GUILayout.Height(18));

                    // Element indicator
                    Color elColor = CardHubStyles.GetElementColor(card.Element);
                    GUI.backgroundColor = elColor;
                    GUILayout.Label(card.Element.ToString().Substring(0, 3).ToUpper(), CardHubStyles.Badge, GUILayout.Width(35), GUILayout.Height(18));
                    GUI.backgroundColor = Color.white;

                    // Card type
                    GUILayout.Label($"[{card.Type}]", EditorStyles.miniLabel, GUILayout.Width(55));

                    // Card Name
                    GUILayout.Label(card.CardName, EditorStyles.boldLabel, GUILayout.MinWidth(140));

                    // ICD
                    GUILayout.Label($"ICD: {card.InitialCooldown:F1}s", EditorStyles.miniLabel, GUILayout.Width(65));
                }
                else
                {
                    GUI.color = Color.red;
                    GUILayout.Label("[Empty / Missing Card Reference]", EditorStyles.boldLabel);
                    GUI.color = Color.white;
                }

                // Inline Card object field (allows swapping via drag & drop)
                EditorGUILayout.ObjectField(card, typeof(CardDataSO), false, GUILayout.Width(130));

                // Move Up
                EditorGUI.BeginDisabledGroup(i == 0);
                if (GUILayout.Button("▲", EditorStyles.miniButtonLeft, GUILayout.Width(22)))
                {
                    cardsProp.MoveArrayElement(i, i - 1);
                }
                EditorGUI.EndDisabledGroup();

                // Move Down
                EditorGUI.BeginDisabledGroup(i == cardsProp.arraySize - 1);
                if (GUILayout.Button("▼", EditorStyles.miniButtonRight, GUILayout.Width(22)))
                {
                    cardsProp.MoveArrayElement(i, i + 1);
                }
                EditorGUI.EndDisabledGroup();

                // Remove Button
                GUI.backgroundColor = new Color(1f, 0.4f, 0.4f);
                if (GUILayout.Button("✕", EditorStyles.miniButton, GUILayout.Width(24)))
                {
                    indexToRemove = i;
                }
                GUI.backgroundColor = Color.white;

                EditorGUILayout.EndHorizontal();
            }

            if (indexToRemove >= 0)
            {
                cardsProp.DeleteArrayElementAtIndex(indexToRemove);
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawAddCardSection()
        {
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField("4. Add Card from Database", CardHubStyles.SubHeader);
            EditorGUILayout.Space(4);

            if (_cardDatabase == null)
            {
                LoadDatabase();
            }

            if (_cardDatabase == null || _cardDatabase.AllCards.Count == 0)
            {
                EditorGUILayout.HelpBox("CardDatabaseSO not found or empty. Please generate cards or register them first.", MessageType.Warning);
                EditorGUILayout.EndVertical();
                return;
            }

            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginChangeCheck();
            _cardSearchFilter = EditorGUILayout.TextField("Search Cards", _cardSearchFilter);
            if (EditorGUI.EndChangeCheck())
            {
                UpdateFilteredCards();
                _selectedCardIndexToAdd = 0;
            }
            EditorGUILayout.EndHorizontal();

            if (_filteredDatabaseCards.Count > 0)
            {
                string[] displayOptions = new string[_filteredDatabaseCards.Count];
                for (int i = 0; i < _filteredDatabaseCards.Count; i++)
                {
                    var c = _filteredDatabaseCards[i];
                    displayOptions[i] = $"{c.CardName} ({c.Type} | {c.Element} | {c.InitialCooldown:F1}s ICD)";
                }

                EditorGUILayout.BeginHorizontal();
                _selectedCardIndexToAdd = EditorGUILayout.Popup("Select Card", _selectedCardIndexToAdd, displayOptions);

                if (GUILayout.Button("Add to Deck", GUILayout.Width(100)))
                {
                    if (_selectedCardIndexToAdd >= 0 && _selectedCardIndexToAdd < _filteredDatabaseCards.Count)
                    {
                        var cardToAdd = _filteredDatabaseCards[_selectedCardIndexToAdd];
                        _deckData.Cards.Add(cardToAdd);
                        EditorUtility.SetDirty(_deckData);
                    }
                }
                EditorGUILayout.EndHorizontal();
            }
            else
            {
                EditorGUILayout.LabelField("No cards match search filter.", EditorStyles.miniLabel);
            }

            EditorGUILayout.EndVertical();
        }

        private void AutoFillBalancedDeck()
        {
            if (_cardDatabase == null) LoadDatabase();
            if (_cardDatabase == null || _cardDatabase.AllCards.Count == 0)
            {
                EditorUtility.DisplayDialog("Error", "No cards found in CardDatabaseSO!", "OK");
                return;
            }

            // Ensure a Leader is assigned before filtering eligible colors
            if (_deckData.LeaderCard == null && _cardDatabase.AllLeaders.Count > 0)
            {
                _deckData.LeaderCard = _cardDatabase.AllLeaders[0];
            }

            int targetSize = _settings != null ? _settings.DeckSize : 20;
            const int maxCopies = 3;

            var eligible = _deckData.LeaderCard != null
                ? _cardDatabase.GetCardsForLeader(_deckData.LeaderCard)
                : new List<CardDataSO>(_cardDatabase.AllCards);

            var attacks = new List<CardDataSO>();
            var skills = new List<CardDataSO>();
            var powers = new List<CardDataSO>();
            var summons = new List<CardDataSO>();

            foreach (var card in eligible)
            {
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

            AddFromPoolWithLimit(newDeck, copyCounts, attacks, targetAttacks, targetSize, maxCopies);
            AddFromPoolWithLimit(newDeck, copyCounts, skills, targetSkills, targetSize, maxCopies);

            var utilityList = summons.Count > 0 ? summons : (powers.Count > 0 ? powers : skills);
            AddFromPoolWithLimit(newDeck, copyCounts, utilityList, targetUtility, targetSize, maxCopies);

            // Fallback fill up to targetSize from eligible leader-compatible cards respecting 3-copy cap
            AddFromPoolWithLimit(newDeck, copyCounts, eligible, targetSize - newDeck.Count, targetSize, maxCopies);

            _deckData.SetCards(newDeck);

            EditorUtility.SetDirty(_deckData);
            AssetDatabase.SaveAssets();

            Debug.Log($"[TestPlayerDeckTab] Auto-filled {newDeck.Count}-card balanced deck! (Attacks: {_deckData.AttackCount}, Skills: {_deckData.SkillCount}, Powers/Summons: {_deckData.PowerCount + _deckData.SummonCount})");
        }

        private void FillRemainingCards()
        {
            if (_cardDatabase == null) LoadDatabase();
            if (_cardDatabase == null || _cardDatabase.AllCards.Count == 0) return;

            if (_deckData.LeaderCard == null && _cardDatabase.AllLeaders.Count > 0)
            {
                _deckData.LeaderCard = _cardDatabase.AllLeaders[0];
            }

            int targetSize = _settings != null ? _settings.DeckSize : 20;
            const int maxCopies = 3;

            var eligible = _deckData.LeaderCard != null
                ? _cardDatabase.GetCardsForLeader(_deckData.LeaderCard)
                : new List<CardDataSO>(_cardDatabase.AllCards);

            var copyCounts = new Dictionary<string, int>();
            foreach (var existing in _deckData.Cards)
            {
                if (existing == null) continue;
                string key = !string.IsNullOrEmpty(existing.CardId) ? existing.CardId : existing.name;
                copyCounts[key] = copyCounts.TryGetValue(key, out int c) ? c + 1 : 1;
            }

            AddFromPoolWithLimit(_deckData.Cards, copyCounts, eligible, targetSize - _deckData.CardCount, targetSize, maxCopies);

            EditorUtility.SetDirty(_deckData);
            AssetDatabase.SaveAssets();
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
                    string key = !string.IsNullOrEmpty(card.CardId) ? card.CardId : card.name;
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
