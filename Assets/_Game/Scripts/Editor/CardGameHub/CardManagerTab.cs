using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Game.Core.Cards;
using Game.Core.Cards.Effects;

namespace Game.Editor.CardGameHub
{
    public class CardManagerTab
    {
        private enum SubTab
        {
            PlayCards,
            LeaderCards,
            StatusEffects,
            DatabaseValidation
        }

        private SubTab _currentSubTab = SubTab.PlayCards;
        private Vector2 _leftScroll;
        private Vector2 _rightScroll;

        // Play Cards State
        private List<CardDataSO> _allCards = new List<CardDataSO>();
        private CardDataSO _selectedCard;
        private SerializedObject _serializedCard;
        private string _cardSearch = "";
        private int _rarityFilterIndex = 0; // 0 = All
        private int _elementFilterIndex = 0; // 0 = All
        private int _typeFilterIndex = 0; // 0 = All

        // Leader Cards State
        private List<LeaderCardSO> _allLeaders = new List<LeaderCardSO>();
        private LeaderCardSO _selectedLeader;
        private SerializedObject _serializedLeader;
        private string _leaderSearch = "";

        // Status Effects State
        private List<StatusEffectSO> _allStatuses = new List<StatusEffectSO>();
        private StatusEffectSO _selectedStatus;
        private SerializedObject _serializedStatus;
        private string _statusSearch = "";

        // Validation State
        private List<string> _validationErrors = new List<string>();
        private List<string> _validationWarnings = new List<string>();

        private const string FolderCards = "Assets/_Game/ScriptableObjects/Cards";
        private const string FolderLeaders = "Assets/_Game/ScriptableObjects/Leaders";
        private const string FolderEffects = "Assets/_Game/ScriptableObjects/Cards/Effects";
        private const string FolderStatuses = "Assets/_Game/ScriptableObjects/Cards/Statuses";
        private const string DatabasePath = "Assets/_Game/ScriptableObjects/CardDatabase.asset";

        public int PlayCardCount => _allCards.Count;
        public int LeaderCardCount => _allLeaders.Count;
        public int StatusEffectCount => _allStatuses.Count;

        public void DrawPlayCardsTab() => DrawPlayCardsView();
        public void DrawLeaderCardsTab() => DrawLeaderCardsView();
        public void DrawStatusEffectsTab() => DrawStatusEffectsView();
        public void DrawValidationTab() => DrawValidationView();

        public void Initialize()
        {
            RefreshAllData();
        }

        public void RefreshAllData()
        {
            RefreshPlayCards();
            RefreshLeaders();
            RefreshStatuses();
            ValidateDatabase();
        }

        private void RefreshPlayCards()
        {
            _allCards.Clear();
            string[] guids = AssetDatabase.FindAssets("t:CardDataSO");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                CardDataSO card = AssetDatabase.LoadAssetAtPath<CardDataSO>(path);
                if (card != null && !_allCards.Contains(card))
                {
                    _allCards.Add(card);
                }
            }

            if (_selectedCard == null && _allCards.Count > 0)
            {
                SelectCard(_allCards[0]);
            }
            else if (_selectedCard != null)
            {
                SelectCard(_selectedCard);
            }
        }

        private void RefreshLeaders()
        {
            _allLeaders.Clear();
            string[] guids = AssetDatabase.FindAssets("t:LeaderCardSO");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                LeaderCardSO leader = AssetDatabase.LoadAssetAtPath<LeaderCardSO>(path);
                if (leader != null && !_allLeaders.Contains(leader))
                {
                    _allLeaders.Add(leader);
                }
            }

            if (_selectedLeader == null && _allLeaders.Count > 0)
            {
                SelectLeader(_allLeaders[0]);
            }
            else if (_selectedLeader != null)
            {
                SelectLeader(_selectedLeader);
            }
        }

        private void RefreshStatuses()
        {
            _allStatuses.Clear();
            string[] guids = AssetDatabase.FindAssets("t:StatusEffectSO");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                StatusEffectSO status = AssetDatabase.LoadAssetAtPath<StatusEffectSO>(path);
                if (status != null && !_allStatuses.Contains(status))
                {
                    _allStatuses.Add(status);
                }
            }

            if (_selectedStatus == null && _allStatuses.Count > 0)
            {
                SelectStatus(_allStatuses[0]);
            }
            else if (_selectedStatus != null)
            {
                SelectStatus(_selectedStatus);
            }
        }

        public void Draw()
        {
            // Sub-navigation toolbar
            EditorGUILayout.BeginHorizontal(UnityEditor.EditorStyles.toolbar);
            if (GUILayout.Toggle(_currentSubTab == SubTab.PlayCards, $"Play Cards ({_allCards.Count})", UnityEditor.EditorStyles.toolbarButton))
            {
                _currentSubTab = SubTab.PlayCards;
            }
            if (GUILayout.Toggle(_currentSubTab == SubTab.LeaderCards, $"Leader Cards ({_allLeaders.Count})", UnityEditor.EditorStyles.toolbarButton))
            {
                _currentSubTab = SubTab.LeaderCards;
            }
            if (GUILayout.Toggle(_currentSubTab == SubTab.StatusEffects, $"Status Effects ({_allStatuses.Count})", UnityEditor.EditorStyles.toolbarButton))
            {
                _currentSubTab = SubTab.StatusEffects;
            }
            if (GUILayout.Toggle(_currentSubTab == SubTab.DatabaseValidation, "Database & Validation", UnityEditor.EditorStyles.toolbarButton))
            {
                _currentSubTab = SubTab.DatabaseValidation;
                ValidateDatabase();
            }

            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Refresh Data", UnityEditor.EditorStyles.toolbarButton))
            {
                RefreshAllData();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4);

            switch (_currentSubTab)
            {
                case SubTab.PlayCards:
                    DrawPlayCardsView();
                    break;
                case SubTab.LeaderCards:
                    DrawLeaderCardsView();
                    break;
                case SubTab.StatusEffects:
                    DrawStatusEffectsView();
                    break;
                case SubTab.DatabaseValidation:
                    DrawValidationView();
                    break;
            }
        }

        #region Play Cards View
        private void DrawPlayCardsView()
        {
            EditorGUILayout.BeginHorizontal();

            // Left Pane: Filters & Card List
            EditorGUILayout.BeginVertical(GUILayout.Width(300));
            DrawPlayCardsLeftPane();
            EditorGUILayout.EndVertical();

            // Divider
            GUILayout.Box("", GUILayout.Width(1), GUILayout.ExpandHeight(true));

            // Right Pane: Detail Inspector
            EditorGUILayout.BeginVertical();
            DrawPlayCardsRightPane();
            EditorGUILayout.EndVertical();

            EditorGUILayout.EndHorizontal();
        }

        private void DrawPlayCardsLeftPane()
        {
            EditorGUILayout.LabelField("Card List", CardHubStyles.SubHeader);

            // Search Bar
            EditorGUILayout.BeginHorizontal();
            _cardSearch = EditorGUILayout.TextField(_cardSearch, UnityEditor.EditorStyles.toolbarSearchField);
            if (GUILayout.Button("X", UnityEditor.EditorStyles.toolbarButton, GUILayout.Width(20)))
            {
                _cardSearch = "";
                GUI.FocusControl(null);
            }
            EditorGUILayout.EndHorizontal();

            // Filters
            string[] rarities = { "All Rarities", "Common", "Uncommon", "Rare", "Epic", "Legendary" };
            _rarityFilterIndex = EditorGUILayout.Popup(_rarityFilterIndex, rarities);

            string[] elements = { "All Elements", "Neutral", "Fire", "Water", "Earth", "Air", "Light", "Dark" };
            _elementFilterIndex = EditorGUILayout.Popup(_elementFilterIndex, elements);

            string[] types = { "All Types", "Attack", "Skill", "Power", "Status", "Summon" };
            _typeFilterIndex = EditorGUILayout.Popup(_typeFilterIndex, types);

            EditorGUILayout.Space(4);

            // Card Scroll List
            _leftScroll = EditorGUILayout.BeginScrollView(_leftScroll);
            for (int i = 0; i < _allCards.Count; i++)
            {
                var card = _allCards[i];
                if (card == null) continue;

                // Filtering
                if (!string.IsNullOrEmpty(_cardSearch))
                {
                    bool matchName = card.CardName != null && card.CardName.IndexOf(_cardSearch, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool matchId = card.CardId != null && card.CardId.IndexOf(_cardSearch, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!matchName && !matchId) continue;
                }

                if (_rarityFilterIndex > 0 && (int)card.Rarity != (_rarityFilterIndex - 1)) continue;
                if (_elementFilterIndex > 0 && (int)card.Element != (_elementFilterIndex - 1)) continue;
                if (_typeFilterIndex > 0 && (int)card.Type != (_typeFilterIndex - 1)) continue;

                bool isSelected = _selectedCard == card;
                Color prevBg = GUI.backgroundColor;
                if (isSelected) GUI.backgroundColor = new Color(0.2f, 0.6f, 1.0f);

                EditorGUILayout.BeginHorizontal(isSelected ? CardHubStyles.CardItemSelected : CardHubStyles.CardItem);

                // Element color dot
                Rect dotRect = GUILayoutUtility.GetRect(8, 8, GUILayout.Width(8), GUILayout.Height(8));
                EditorGUI.DrawRect(dotRect, CardHubStyles.GetElementColor(card.Element));

                string label = $"{card.CardName}  [{card.InitialCooldown:0.#}s ⏳]";
                if (GUILayout.Button(label, GUI.skin.label))
                {
                    SelectCard(card);
                }

                EditorGUILayout.EndHorizontal();
                GUI.backgroundColor = prevBg;
            }
            EditorGUILayout.EndScrollView();

            // Bottom Buttons
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Create New Card", GUILayout.Height(28)))
            {
                CreateNewCard();
            }
            if (_selectedCard != null && GUILayout.Button("Duplicate", GUILayout.Height(28)))
            {
                DuplicateSelectedCard();
            }
            EditorGUILayout.EndHorizontal();
        }

        private void DrawPlayCardsRightPane()
        {
            if (_selectedCard == null || _serializedCard == null)
            {
                EditorGUILayout.HelpBox("Select or create a card to begin editing.", MessageType.Info);
                return;
            }

            _serializedCard.Update();

            _rightScroll = EditorGUILayout.BeginScrollView(_rightScroll);

            // Card Header Banner
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.BeginHorizontal();

            // Thumbnail
            Sprite art = _selectedCard.CardArtwork;
            Texture2D previewTex = art != null ? AssetPreview.GetAssetPreview(art) : null;
            if (previewTex != null)
            {
                GUILayout.Label(previewTex, GUILayout.Width(64), GUILayout.Height(64));
            }

            EditorGUILayout.BeginVertical();
            EditorGUILayout.LabelField($"{_selectedCard.CardName}", CardHubStyles.Header);
            EditorGUILayout.LabelField($"ID: {_selectedCard.CardId} | Element: {_selectedCard.Element} | Rarity: {_selectedCard.Rarity} | Cooldown: {_selectedCard.InitialCooldown:0.#}s", UnityEditor.EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();

            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Ping File", GUILayout.Width(70), GUILayout.Height(26)))
            {
                EditorGUIUtility.PingObject(_selectedCard);
            }
            if (GUILayout.Button("Delete Card", GUILayout.Width(80), GUILayout.Height(26)))
            {
                if (EditorUtility.DisplayDialog("Delete Card", $"Are you sure you want to delete card '{_selectedCard.CardName}'?", "Delete", "Cancel"))
                {
                    DeleteSelectedCard();
                    return;
                }
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6);

            // Section 1: Identification
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField("1. Identification & Visuals", CardHubStyles.SubHeader);
            EditorGUILayout.PropertyField(_serializedCard.FindProperty("cardId"), new GUIContent("Card ID"));
            EditorGUILayout.PropertyField(_serializedCard.FindProperty("cardName"), new GUIContent("Card Name"));
            EditorGUILayout.PropertyField(_serializedCard.FindProperty("description"), new GUIContent("Description"));
            EditorGUILayout.PropertyField(_serializedCard.FindProperty("cardArtwork"), new GUIContent("Artwork Sprite"));
            EditorGUILayout.PropertyField(_serializedCard.FindProperty("rarity"), new GUIContent("Rarity"));
            EditorGUILayout.PropertyField(_serializedCard.FindProperty("element"), new GUIContent("Element"));
            EditorGUILayout.PropertyField(_serializedCard.FindProperty("cardType"), new GUIContent("Card Type"));
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6);

            // Section 2: Initial Cooldown & Timers
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField("2. Initial Cooldown & Timers", CardHubStyles.SubHeader);
            EditorGUILayout.PropertyField(_serializedCard.FindProperty("initialCooldown"), new GUIContent("Initial Cooldown", "Lockout duration immediately after drawn into hand before it can be played (the only cost to play this card)"));
            EditorGUILayout.PropertyField(_serializedCard.FindProperty("castTime"), new GUIContent("Cast Time (Windup)", "0 = instant execution"));
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6);

            // Section 3: Targeting
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField("3. Range & Targeting", CardHubStyles.SubHeader);
            EditorGUILayout.PropertyField(_serializedCard.FindProperty("targetType"), new GUIContent("Target Type"));
            EditorGUILayout.PropertyField(_serializedCard.FindProperty("castRange"), new GUIContent("Cast Range"));
            var targetTypeProp = _serializedCard.FindProperty("targetType");
            if (targetTypeProp != null)
            {
                TargetType targetType = (TargetType)targetTypeProp.enumValueIndex;
                if (targetType == TargetType.GroundArea || targetType == TargetType.AllEnemies || targetType == TargetType.AllAllies)
                {
                    EditorGUILayout.PropertyField(_serializedCard.FindProperty("effectRadius"), new GUIContent("AoE Radius"));
                }
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6);

            // Section 4: Inline Effects Manager
            DrawInlineEffectsSection();

            EditorGUILayout.Space(6);

            // Section 5: Audio & VFX
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField("5. Audio & Visual Effects", CardHubStyles.SubHeader);
            EditorGUILayout.PropertyField(_serializedCard.FindProperty("castVfxPrefab"), new GUIContent("Cast VFX Prefab"));
            EditorGUILayout.PropertyField(_serializedCard.FindProperty("impactVfxPrefab"), new GUIContent("Impact VFX Prefab"));
            EditorGUILayout.PropertyField(_serializedCard.FindProperty("castSound"), new GUIContent("Cast Audio Clip"));
            EditorGUILayout.PropertyField(_serializedCard.FindProperty("impactSound"), new GUIContent("Impact Audio Clip"));
            EditorGUILayout.PropertyField(_serializedCard.FindProperty("animationTriggerName"), new GUIContent("Animation Trigger Name"));
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6);

            // Section 6: AI Evaluation
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField("6. AI Co-op Evaluation Heuristics", CardHubStyles.SubHeader);
            EditorGUILayout.PropertyField(_serializedCard.FindProperty("primaryAIIntent"), new GUIContent("Primary AI Intent"));
            EditorGUILayout.PropertyField(_serializedCard.FindProperty("baseUtilityWeight"), new GUIContent("Base Utility Weight (0 - 100)"));
            EditorGUILayout.PropertyField(_serializedCard.FindProperty("emergencyThreshold"), new GUIContent("Emergency Threshold (0 - 1)"));
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(10);
            EditorGUILayout.EndScrollView();

            if (_serializedCard.hasModifiedProperties)
            {
                _serializedCard.ApplyModifiedProperties();
                EditorUtility.SetDirty(_selectedCard);
            }
        }

        private void DrawInlineEffectsSection()
        {
            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField("4. Inline Effects Manager (No Stat Scaling)", CardHubStyles.SubHeader);
            EditorGUILayout.LabelField("Add or configure modular effects executed sequentially when this card is cast.", UnityEditor.EditorStyles.miniLabel);

            SerializedProperty effectsProp = _serializedCard.FindProperty("effects");

            // Buttons to add new effects inline
            EditorGUILayout.Space(4);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Damage", UnityEditor.EditorStyles.miniButton)) AddEffectToCard<DamageEffectSO>("Damage");
            if (GUILayout.Button("+ Heal", UnityEditor.EditorStyles.miniButton)) AddEffectToCard<HealEffectSO>("Heal");
            if (GUILayout.Button("+ Shield", UnityEditor.EditorStyles.miniButton)) AddEffectToCard<ShieldEffectSO>("Shield");
            if (GUILayout.Button("+ Status", UnityEditor.EditorStyles.miniButton)) AddEffectToCard<ApplyStatusEffectSO>("Status");
            if (GUILayout.Button("+ Break Gauge", UnityEditor.EditorStyles.miniButton)) AddEffectToCard<BreakGaugeEffectSO>("Break");
            if (GUILayout.Button("+ Cleanse", UnityEditor.EditorStyles.miniButton)) AddEffectToCard<CleanseEffectSO>("Cleanse");
            if (GUILayout.Button("+ Cooldown", UnityEditor.EditorStyles.miniButton)) AddEffectToCard<CooldownModifierEffectSO>("Cooldown");
            if (GUILayout.Button("+ Summon", UnityEditor.EditorStyles.miniButton)) AddEffectToCard<SummonEffectSO>("Summon");
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(6);

            // List effects
            if (effectsProp.arraySize == 0)
            {
                EditorGUILayout.HelpBox("This card currently has no effects. Use the buttons above to add one!", MessageType.Warning);
            }
            else
            {
                for (int i = 0; i < effectsProp.arraySize; i++)
                {
                    SerializedProperty elemProp = effectsProp.GetArrayElementAtIndex(i);
                    CardEffectSO effectObj = elemProp.objectReferenceValue as CardEffectSO;

                    EditorGUILayout.BeginVertical(GUI.skin.box);
                    EditorGUILayout.BeginHorizontal();

                    string effectTitle = effectObj != null ? $"{i + 1}. {effectObj.GetType().Name} ({effectObj.name})" : $"{i + 1}. [Unassigned Effect]";
                    EditorGUILayout.LabelField(effectTitle, UnityEditor.EditorStyles.boldLabel);

                    if (GUILayout.Button("▲", GUILayout.Width(24)) && i > 0)
                    {
                        effectsProp.MoveArrayElement(i, i - 1);
                        break;
                    }
                    if (GUILayout.Button("▼", GUILayout.Width(24)) && i < effectsProp.arraySize - 1)
                    {
                        effectsProp.MoveArrayElement(i, i + 1);
                        break;
                    }
                    if (GUILayout.Button("X", GUILayout.Width(24)))
                    {
                        effectsProp.DeleteArrayElementAtIndex(i);
                        break;
                    }
                    EditorGUILayout.EndHorizontal();

                    EditorGUILayout.PropertyField(elemProp, new GUIContent("Asset Reference"));

                    // Inline Inspector for the effect!
                    if (effectObj != null)
                    {
                        EditorGUI.indentLevel++;
                        SerializedObject serEffect = new SerializedObject(effectObj);
                        serEffect.Update();

                        SerializedProperty baseValProp = serEffect.FindProperty("baseValue");
                        if (baseValProp != null)
                        {
                            EditorGUILayout.PropertyField(baseValProp, new GUIContent("Flat Base Value"));
                        }

                        if (effectObj is DamageEffectSO)
                        {
                            EditorGUILayout.PropertyField(serEffect.FindProperty("element"), new GUIContent("Damage Element"));
                            EditorGUILayout.PropertyField(serEffect.FindProperty("breakGaugeDamage"), new GUIContent("Break Gauge Points"));
                        }
                        else if (effectObj is HealEffectSO)
                        {
                            EditorGUILayout.PropertyField(serEffect.FindProperty("isPercentOfMaxHp"), new GUIContent("Heal % Of Max HP?"));
                        }
                        else if (effectObj is ShieldEffectSO)
                        {
                            EditorGUILayout.PropertyField(serEffect.FindProperty("shieldStatus"), new GUIContent("Shield Status Ref"));
                            EditorGUILayout.PropertyField(serEffect.FindProperty("duration"), new GUIContent("Duration (Seconds)"));
                        }
                        else if (effectObj is ApplyStatusEffectSO)
                        {
                            EditorGUILayout.PropertyField(serEffect.FindProperty("statusEffect"), new GUIContent("Applied Status Effect"));
                            EditorGUILayout.PropertyField(serEffect.FindProperty("duration"), new GUIContent("Duration (Seconds)"));
                        }
                        else if (effectObj is SummonEffectSO)
                        {
                            EditorGUILayout.PropertyField(serEffect.FindProperty("summonPrefab"), new GUIContent("Summon Prefab"));
                            EditorGUILayout.PropertyField(serEffect.FindProperty("duration"), new GUIContent("Lifetime Duration (Seconds)"));
                        }
                        else if (effectObj is CleanseEffectSO)
                        {
                            EditorGUILayout.PropertyField(serEffect.FindProperty("specificStatusToCleanse"), new GUIContent("Target Status To Cleanse"));
                        }
                        else if (effectObj is CooldownModifierEffectSO)
                        {
                            EditorGUILayout.PropertyField(serEffect.FindProperty("instantlyComplete"), new GUIContent("Instantly Complete ICD?"));
                        }

                        if (serEffect.hasModifiedProperties)
                        {
                            serEffect.ApplyModifiedProperties();
                            EditorUtility.SetDirty(effectObj);
                        }
                        EditorGUI.indentLevel--;
                    }

                    EditorGUILayout.EndVertical();
                    EditorGUILayout.Space(2);
                }
            }

            EditorGUILayout.EndVertical();
        }

        private void AddEffectToCard<T>(string suffix) where T : CardEffectSO
        {
            if (_selectedCard == null) return;

            EnsureFolder(FolderEffects);
            string safeCardId = !string.IsNullOrEmpty(_selectedCard.CardId) ? _selectedCard.CardId : _selectedCard.name;
            string assetName = $"Effect_{safeCardId}_{suffix}_{Guid.NewGuid().ToString("N").Substring(0, 4)}";
            string assetPath = $"{FolderEffects}/{assetName}.asset";

            T newEffect = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(newEffect, assetPath);
            AssetDatabase.SaveAssets();

            SerializedProperty effectsProp = _serializedCard.FindProperty("effects");
            int newIdx = effectsProp.arraySize;
            effectsProp.InsertArrayElementAtIndex(newIdx);
            effectsProp.GetArrayElementAtIndex(newIdx).objectReferenceValue = newEffect;
            _serializedCard.ApplyModifiedProperties();
            EditorUtility.SetDirty(_selectedCard);
        }

        private void SelectCard(CardDataSO card)
        {
            _selectedCard = card;
            _serializedCard = card != null ? new SerializedObject(card) : null;
        }

        private void CreateNewCard()
        {
            EnsureFolder(FolderCards);
            string newId = $"card_new_{Guid.NewGuid().ToString("N").Substring(0, 4)}";
            string path = $"{FolderCards}/Card_{newId}.asset";

            CardDataSO newCard = ScriptableObject.CreateInstance<CardDataSO>();
            var idField = typeof(CardDataSO).GetField("cardId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (idField != null) idField.SetValue(newCard, newId);
            var nameField = typeof(CardDataSO).GetField("cardName", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (nameField != null) nameField.SetValue(newCard, "New Card");

            AssetDatabase.CreateAsset(newCard, path);
            AssetDatabase.SaveAssets();

            RefreshPlayCards();
            SelectCard(newCard);
        }

        private void DuplicateSelectedCard()
        {
            if (_selectedCard == null) return;
            string sourcePath = AssetDatabase.GetAssetPath(_selectedCard);
            string newPath = AssetDatabase.GenerateUniqueAssetPath(sourcePath);

            AssetDatabase.CopyAsset(sourcePath, newPath);
            AssetDatabase.SaveAssets();

            RefreshPlayCards();
            CardDataSO copied = AssetDatabase.LoadAssetAtPath<CardDataSO>(newPath);
            if (copied != null)
            {
                var idField = typeof(CardDataSO).GetField("cardId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (idField != null) idField.SetValue(copied, copied.CardId + "_copy");
                EditorUtility.SetDirty(copied);
                SelectCard(copied);
            }
        }

        private void DeleteSelectedCard()
        {
            if (_selectedCard == null) return;
            string path = AssetDatabase.GetAssetPath(_selectedCard);
            AssetDatabase.DeleteAsset(path);
            _selectedCard = null;
            _serializedCard = null;
            RefreshPlayCards();
        }
        #endregion

        #region Leader Cards View
        private void DrawLeaderCardsView()
        {
            EditorGUILayout.BeginHorizontal();

            // Left Pane
            EditorGUILayout.BeginVertical(GUILayout.Width(280));
            EditorGUILayout.LabelField($"Leader List ({_allLeaders.Count})", CardHubStyles.SubHeader);
            _leaderSearch = EditorGUILayout.TextField(_leaderSearch, UnityEditor.EditorStyles.toolbarSearchField);

            _leftScroll = EditorGUILayout.BeginScrollView(_leftScroll);
            for (int i = 0; i < _allLeaders.Count; i++)
            {
                var leader = _allLeaders[i];
                if (leader == null) continue;

                if (!string.IsNullOrEmpty(_leaderSearch))
                {
                    bool match = leader.LeaderName != null && leader.LeaderName.IndexOf(_leaderSearch, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!match) continue;
                }

                bool isSelected = _selectedLeader == leader;
                Color prevBg = GUI.backgroundColor;
                if (isSelected) GUI.backgroundColor = new Color(0.2f, 0.6f, 1.0f);

                EditorGUILayout.BeginHorizontal(isSelected ? CardHubStyles.CardItemSelected : CardHubStyles.CardItem);
                Rect dotRect = GUILayoutUtility.GetRect(8, 8, GUILayout.Width(8), GUILayout.Height(8));
                EditorGUI.DrawRect(dotRect, CardHubStyles.GetElementColor(leader.PrimaryElement));

                if (GUILayout.Button(leader.LeaderName, GUI.skin.label))
                {
                    SelectLeader(leader);
                }
                EditorGUILayout.EndHorizontal();
                GUI.backgroundColor = prevBg;
            }
            EditorGUILayout.EndScrollView();

            if (GUILayout.Button("+ Create New Leader", GUILayout.Height(28)))
            {
                CreateNewLeader();
            }
            EditorGUILayout.EndVertical();

            GUILayout.Box("", GUILayout.Width(1), GUILayout.ExpandHeight(true));

            // Right Pane: Detail
            EditorGUILayout.BeginVertical();
            if (_selectedLeader == null || _serializedLeader == null)
            {
                EditorGUILayout.HelpBox("Select or create a leader to begin editing.", MessageType.Info);
            }
            else
            {
                _serializedLeader.Update();
                _rightScroll = EditorGUILayout.BeginScrollView(_rightScroll);

                EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
                EditorGUILayout.LabelField($"{_selectedLeader.LeaderName} - Leader", CardHubStyles.Header);
                EditorGUILayout.PropertyField(_serializedLeader.FindProperty("leaderId"), new GUIContent("Leader ID"));
                EditorGUILayout.PropertyField(_serializedLeader.FindProperty("leaderName"), new GUIContent("Leader Name"));
                EditorGUILayout.PropertyField(_serializedLeader.FindProperty("characterLore"), new GUIContent("Character Lore"));
                EditorGUILayout.PropertyField(_serializedLeader.FindProperty("leaderPortrait"), new GUIContent("Portrait Sprite"));
                EditorGUILayout.PropertyField(_serializedLeader.FindProperty("animatorController"), new GUIContent("Animator Controller", "Assign an AnimatorOverrideController (inheriting from BaseCharacter) for this leader's combat animations."));
                EditorGUILayout.PropertyField(_serializedLeader.FindProperty("primaryElement"), new GUIContent("Primary Element"));
                EditorGUILayout.PropertyField(_serializedLeader.FindProperty("secondaryElement"), new GUIContent("Secondary Element"));
                EditorGUILayout.EndVertical();

                EditorGUILayout.Space(6);

                EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
                EditorGUILayout.LabelField("Base Stats Bonus", CardHubStyles.SubHeader);
                EditorGUILayout.PropertyField(_serializedLeader.FindProperty("baseBonusHp"), new GUIContent("Bonus Health (+HP)"));
                EditorGUILayout.PropertyField(_serializedLeader.FindProperty("cooldownRecoveryRate"), new GUIContent("Cooldown Recovery Rate Multiplier", "Multiplier for how fast initial card cooldowns tick down (1.0 = normal speed)"));
                EditorGUILayout.EndVertical();

                EditorGUILayout.Space(6);

                EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
                EditorGUILayout.LabelField("Leader Skills", CardHubStyles.SubHeader);
                EditorGUILayout.PropertyField(_serializedLeader.FindProperty("passiveSkill"), new GUIContent("Passive Skill"));
                EditorGUILayout.PropertyField(_serializedLeader.FindProperty("ultimateAbilityCard"), new GUIContent("Ultimate Ability Card"));
                EditorGUILayout.PropertyField(_serializedLeader.FindProperty("ultimateChargeRequired"), new GUIContent("Ultimate Charge Required"));
                EditorGUILayout.EndVertical();

                EditorGUILayout.EndScrollView();

                if (_serializedLeader.hasModifiedProperties)
                {
                    _serializedLeader.ApplyModifiedProperties();
                    EditorUtility.SetDirty(_selectedLeader);
                }
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.EndHorizontal();
        }

        private void SelectLeader(LeaderCardSO leader)
        {
            _selectedLeader = leader;
            _serializedLeader = leader != null ? new SerializedObject(leader) : null;
        }

        private void CreateNewLeader()
        {
            EnsureFolder(FolderLeaders);
            string id = $"leader_new_{Guid.NewGuid().ToString("N").Substring(0, 4)}";
            string path = $"{FolderLeaders}/Leader_{id}.asset";

            LeaderCardSO leader = ScriptableObject.CreateInstance<LeaderCardSO>();
            var idField = typeof(LeaderCardSO).GetField("leaderId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (idField != null) idField.SetValue(leader, id);
            var nameField = typeof(LeaderCardSO).GetField("leaderName", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (nameField != null) nameField.SetValue(leader, "New Leader");

            AssetDatabase.CreateAsset(leader, path);
            AssetDatabase.SaveAssets();

            RefreshLeaders();
            SelectLeader(leader);
        }
        #endregion

        #region Status Effects View
        private void DrawStatusEffectsView()
        {
            EditorGUILayout.BeginHorizontal();

            // Left Pane
            EditorGUILayout.BeginVertical(GUILayout.Width(280));
            EditorGUILayout.LabelField("Status Effects List", CardHubStyles.SubHeader);
            _statusSearch = EditorGUILayout.TextField(_statusSearch, UnityEditor.EditorStyles.toolbarSearchField);

            _leftScroll = EditorGUILayout.BeginScrollView(_leftScroll);
            for (int i = 0; i < _allStatuses.Count; i++)
            {
                var status = _allStatuses[i];
                if (status == null) continue;

                if (!string.IsNullOrEmpty(_statusSearch))
                {
                    bool match = status.StatusName != null && status.StatusName.IndexOf(_statusSearch, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!match) continue;
                }

                bool isSelected = _selectedStatus == status;
                Color prevBg = GUI.backgroundColor;
                if (isSelected) GUI.backgroundColor = new Color(0.2f, 0.6f, 1.0f);

                EditorGUILayout.BeginHorizontal(isSelected ? CardHubStyles.CardItemSelected : CardHubStyles.CardItem);
                string harmTag = status.IsHarmful ? "🔴" : "🟢";
                if (GUILayout.Button($"{harmTag} {status.StatusName} ({status.StatusType})", GUI.skin.label))
                {
                    SelectStatus(status);
                }
                EditorGUILayout.EndHorizontal();
                GUI.backgroundColor = prevBg;
            }
            EditorGUILayout.EndScrollView();

            if (GUILayout.Button("+ Create New Status", GUILayout.Height(28)))
            {
                CreateNewStatus();
            }
            EditorGUILayout.EndVertical();

            GUILayout.Box("", GUILayout.Width(1), GUILayout.ExpandHeight(true));

            // Right Pane: Detail
            EditorGUILayout.BeginVertical();
            if (_selectedStatus == null || _serializedStatus == null)
            {
                EditorGUILayout.HelpBox("Select or create a status effect to begin editing.", MessageType.Info);
            }
            else
            {
                _serializedStatus.Update();
                _rightScroll = EditorGUILayout.BeginScrollView(_rightScroll);

                EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
                EditorGUILayout.LabelField($"{_selectedStatus.StatusName}", CardHubStyles.Header);
                EditorGUILayout.PropertyField(_serializedStatus.FindProperty("statusId"), new GUIContent("Status ID"));
                EditorGUILayout.PropertyField(_serializedStatus.FindProperty("statusName"), new GUIContent("Status Name"));
                EditorGUILayout.PropertyField(_serializedStatus.FindProperty("description"), new GUIContent("Description"));
                EditorGUILayout.PropertyField(_serializedStatus.FindProperty("icon"), new GUIContent("Display Icon"));
                EditorGUILayout.PropertyField(_serializedStatus.FindProperty("statusType"), new GUIContent("Status Type"));
                EditorGUILayout.PropertyField(_serializedStatus.FindProperty("isHarmful"), new GUIContent("Harmful (Debuff)?"));
                EditorGUILayout.PropertyField(_serializedStatus.FindProperty("stackType"), new GUIContent("Stack Rule"));
                EditorGUILayout.PropertyField(_serializedStatus.FindProperty("maxStacks"), new GUIContent("Max Stacks"));
                EditorGUILayout.PropertyField(_serializedStatus.FindProperty("tickInterval"), new GUIContent("Tick Interval (Seconds for DOT/HOT)"));
                EditorGUILayout.PropertyField(_serializedStatus.FindProperty("statusVfxPrefab"), new GUIContent("VFX Attached Prefab"));
                EditorGUILayout.EndVertical();

                EditorGUILayout.EndScrollView();

                if (_serializedStatus.hasModifiedProperties)
                {
                    _serializedStatus.ApplyModifiedProperties();
                    EditorUtility.SetDirty(_selectedStatus);
                }
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.EndHorizontal();
        }

        private void SelectStatus(StatusEffectSO status)
        {
            _selectedStatus = status;
            _serializedStatus = status != null ? new SerializedObject(status) : null;
        }

        private void CreateNewStatus()
        {
            EnsureFolder(FolderStatuses);
            string id = $"status_new_{Guid.NewGuid().ToString("N").Substring(0, 4)}";
            string path = $"{FolderStatuses}/Status_{id}.asset";

            StatusEffectSO status = ScriptableObject.CreateInstance<StatusEffectSO>();
            var idField = typeof(StatusEffectSO).GetField("statusId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (idField != null) idField.SetValue(status, id);
            var nameField = typeof(StatusEffectSO).GetField("statusName", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (nameField != null) nameField.SetValue(status, "New Status Effect");

            AssetDatabase.CreateAsset(status, path);
            AssetDatabase.SaveAssets();

            RefreshStatuses();
            SelectStatus(status);
        }
        #endregion

        #region Validation View
        private void DrawValidationView()
        {
            _rightScroll = EditorGUILayout.BeginScrollView(_rightScroll);
            EditorGUILayout.Space(10);

            EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
            EditorGUILayout.LabelField("Database Integrity Validation & Sync", CardHubStyles.Header);
            EditorGUILayout.LabelField("Scans all project cards and leaders for missing or duplicate IDs, missing sprites, and automatically syncs CardDatabaseSO.", UnityEditor.EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(10);

            // Report Box
            if (_validationErrors.Count == 0 && _validationWarnings.Count == 0)
            {
                EditorGUILayout.HelpBox("All cards and leaders are valid! No configuration errors found.", MessageType.Info);
            }
            else
            {
                if (_validationErrors.Count > 0)
                {
                    EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
                    EditorGUILayout.LabelField($"Critical Errors ({_validationErrors.Count})", UnityEditor.EditorStyles.boldLabel);
                    foreach (string err in _validationErrors)
                    {
                        EditorGUILayout.HelpBox(err, MessageType.Error);
                    }
                    EditorGUILayout.EndVertical();
                }

                if (_validationWarnings.Count > 0)
                {
                    EditorGUILayout.BeginVertical(CardHubStyles.CardBox);
                    EditorGUILayout.LabelField($"Warnings & Incomplete Data ({_validationWarnings.Count})", UnityEditor.EditorStyles.boldLabel);
                    foreach (string warn in _validationWarnings)
                    {
                        EditorGUILayout.HelpBox(warn, MessageType.Warning);
                    }
                    EditorGUILayout.EndVertical();
                }
            }

            EditorGUILayout.Space(15);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Re-Validate Database", GUILayout.Height(32)))
            {
                ValidateDatabase();
            }
            if (GUILayout.Button("Sync CardDatabaseSO", GUILayout.Height(32)))
            {
                SyncCardDatabase();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndScrollView();
        }

        private void ValidateDatabase()
        {
            _validationErrors.Clear();
            _validationWarnings.Clear();

            HashSet<string> cardIds = new HashSet<string>();
            for (int i = 0; i < _allCards.Count; i++)
            {
                var card = _allCards[i];
                if (card == null) continue;

                if (string.IsNullOrEmpty(card.CardId))
                {
                    _validationErrors.Add($"Card '{card.name}' has an empty CardId!");
                }
                else if (cardIds.Contains(card.CardId))
                {
                    _validationErrors.Add($"Duplicate CardId '{card.CardId}' on card '{card.name}'!");
                }
                else
                {
                    cardIds.Add(card.CardId);
                }

                if (card.CardArtwork == null)
                {
                    _validationWarnings.Add($"Card '{card.CardName}' ({card.CardId}) has no CardArtwork Sprite assigned.");
                }

                if (card.Effects == null || card.Effects.Count == 0)
                {
                    _validationWarnings.Add($"Card '{card.CardName}' ({card.CardId}) has zero effects in its Effects list.");
                }
            }

            HashSet<string> leaderIds = new HashSet<string>();
            for (int i = 0; i < _allLeaders.Count; i++)
            {
                var leader = _allLeaders[i];
                if (leader == null) continue;

                if (string.IsNullOrEmpty(leader.LeaderId))
                {
                    _validationErrors.Add($"Leader '{leader.name}' has an empty LeaderId!");
                }
                else if (leaderIds.Contains(leader.LeaderId))
                {
                    _validationErrors.Add($"Duplicate LeaderId '{leader.LeaderId}' on leader '{leader.name}'!");
                }
                else
                {
                    leaderIds.Add(leader.LeaderId);
                }

                if (leader.UltimateAbilityCard == null)
                {
                    _validationWarnings.Add($"Leader '{leader.LeaderName}' has no UltimateAbilityCard assigned.");
                }
            }
        }

        private void SyncCardDatabase()
        {
            CardDatabaseSO db = AssetDatabase.LoadAssetAtPath<CardDatabaseSO>(DatabasePath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<CardDatabaseSO>();
                AssetDatabase.CreateAsset(db, DatabasePath);
            }

            var cardListField = typeof(CardDatabaseSO).GetField("allCards", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (cardListField != null)
            {
                cardListField.SetValue(db, new List<CardDataSO>(_allCards));
            }

            var leaderListField = typeof(CardDatabaseSO).GetField("allLeaders", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (leaderListField != null)
            {
                leaderListField.SetValue(db, new List<LeaderCardSO>(_allLeaders));
            }

            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            Debug.Log($"<color=green><b>[CardDatabase]</b> Successfully synced {_allCards.Count} cards and {_allLeaders.Count} leaders to CardDatabaseSO!</color>");
        }
        #endregion

        private static void EnsureFolder(string path)
        {
            if (!AssetDatabase.IsValidFolder(path))
            {
                string parent = Path.GetDirectoryName(path).Replace("\\", "/");
                string folder = Path.GetFileName(path);
                if (!AssetDatabase.IsValidFolder(parent))
                {
                    EnsureFolder(parent);
                }
                AssetDatabase.CreateFolder(parent, folder);
            }
        }
    }
}
