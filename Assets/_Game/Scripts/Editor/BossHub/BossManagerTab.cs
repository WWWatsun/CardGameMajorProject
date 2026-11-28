using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Game.Core.Bosses;
using Game.Core.Cards;
using Game.Core.Entites;

namespace Game.Editor.BossHub
{
    /// <summary>
    /// Draws the three tabs of the Boss Database window:
    ///   1. Bosses  – browse, create, edit BossesSO assets
    ///   2. Skills  – browse, create, edit BossSkillSO assets inline
    ///   3. Validation – integrity report
    /// </summary>
    public class BossManagerTab
    {
        // ── State ──────────────────────────────────────────────────────────────
        private List<BossesSO>     _allBosses = new List<BossesSO>();
        private BossesSO           _selectedBoss;
        private SerializedObject   _serializedBoss;

        private List<BossSkillSO>  _allSkills = new List<BossSkillSO>();
        private BossSkillSO        _selectedSkill;
        private SerializedObject   _serializedSkill;

        private string _bossSearch  = "";
        private string _skillSearch = "";
        private int    _elementFilterIndex = 0; // 0 = All

        private Vector2 _leftScroll;
        private Vector2 _rightScroll;

        private List<string> _validationErrors   = new List<string>();
        private List<string> _validationWarnings = new List<string>();

        // ── Folders ────────────────────────────────────────────────────────────
        private const string FolderBosses = "Assets/_Game/ScriptableObjects/Bosses";
        private const string FolderSkills = "Assets/_Game/ScriptableObjects/Bosses/Skills";

        // ── Counts (for toolbar badges) ────────────────────────────────────────
        public int BossCount  => _allBosses.Count;
        public int SkillCount => _allSkills.Count;

        // ── Public API ─────────────────────────────────────────────────────────
        public void Initialize()   => RefreshAllData();
        public void DrawBossesTab()    => DrawBossesView();
        public void DrawSkillsTab()    => DrawSkillsView();
        public void DrawValidationTab() => DrawValidationView();

        public void RefreshAllData()
        {
            RefreshBosses();
            RefreshSkills();
            ValidateAll();
        }

        // ── Data Refresh ───────────────────────────────────────────────────────
        private void RefreshBosses()
        {
            _allBosses.Clear();
            string[] guids = AssetDatabase.FindAssets("t:BossesSO");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                BossesSO boss = AssetDatabase.LoadAssetAtPath<BossesSO>(path);
                if (boss != null && !_allBosses.Contains(boss))
                    _allBosses.Add(boss);
            }

            if (_selectedBoss == null && _allBosses.Count > 0)
                SelectBoss(_allBosses[0]);
            else if (_selectedBoss != null)
                SelectBoss(_selectedBoss); // re-bind serialized object
        }

        private void RefreshSkills()
        {
            _allSkills.Clear();
            string[] guids = AssetDatabase.FindAssets("t:BossSkillSO");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                BossSkillSO skill = AssetDatabase.LoadAssetAtPath<BossSkillSO>(path);
                if (skill != null && !_allSkills.Contains(skill))
                    _allSkills.Add(skill);
            }

            if (_selectedSkill == null && _allSkills.Count > 0)
                SelectSkill(_allSkills[0]);
            else if (_selectedSkill != null)
                SelectSkill(_selectedSkill);
        }

        // ══════════════════════════════════════════════════════════════════════
        #region Bosses View
        // ══════════════════════════════════════════════════════════════════════

        private void DrawBossesView()
        {
            EditorGUILayout.BeginHorizontal();

            // ── Left Pane ──────────────────────────────────────────────────────
            EditorGUILayout.BeginVertical(GUILayout.Width(280));
            DrawBossesLeftPane();
            EditorGUILayout.EndVertical();

            // Divider
            GUILayout.Box("", GUILayout.Width(1), GUILayout.ExpandHeight(true));

            // ── Right Pane ─────────────────────────────────────────────────────
            EditorGUILayout.BeginVertical();
            DrawBossesRightPane();
            EditorGUILayout.EndVertical();

            EditorGUILayout.EndHorizontal();
        }

        private void DrawBossesLeftPane()
        {
            EditorGUILayout.LabelField("Boss List", BossHubStyles.SubHeader);

            // Search
            EditorGUILayout.BeginHorizontal();
            _bossSearch = EditorGUILayout.TextField(_bossSearch, EditorStyles.toolbarSearchField);
            if (GUILayout.Button("X", EditorStyles.toolbarButton, GUILayout.Width(20)))
            {
                _bossSearch = "";
                GUI.FocusControl(null);
            }
            EditorGUILayout.EndHorizontal();

            // Element filter
            string[] elements = { "All Elements", "Neutral", "Fire", "Water", "Earth", "Air", "Light", "Dark" };
            _elementFilterIndex = EditorGUILayout.Popup(_elementFilterIndex, elements);

            EditorGUILayout.Space(4);

            _leftScroll = EditorGUILayout.BeginScrollView(_leftScroll);
            foreach (BossesSO boss in _allBosses)
            {
                if (boss == null) continue;

                // Search filter
                if (!string.IsNullOrEmpty(_bossSearch))
                {
                    bool matchName = boss.BossName != null && boss.BossName.IndexOf(_bossSearch, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool matchId   = boss.BossId   != null && boss.BossId.IndexOf(_bossSearch,   StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!matchName && !matchId) continue;
                }

                // Element filter
                if (_elementFilterIndex > 0 && (int)boss.Element != (_elementFilterIndex - 1)) continue;

                bool isSelected = _selectedBoss == boss;
                Color prevBg = GUI.backgroundColor;
                if (isSelected) GUI.backgroundColor = new Color(0.2f, 0.6f, 1.0f);

                EditorGUILayout.BeginHorizontal(isSelected ? BossHubStyles.ItemSelected : BossHubStyles.Item);

                // Element color dot
                Rect dot = GUILayoutUtility.GetRect(8, 8, GUILayout.Width(8), GUILayout.Height(8));
                EditorGUI.DrawRect(dot, BossHubStyles.GetElementColor(boss.Element));

                string label = $"{(string.IsNullOrEmpty(boss.BossName) ? boss.name : boss.BossName)}  [HP:{boss.BossHp}]";
                if (GUILayout.Button(label, GUI.skin.label))
                    SelectBoss(boss);

                EditorGUILayout.EndHorizontal();
                GUI.backgroundColor = prevBg;
            }
            EditorGUILayout.EndScrollView();

            // Bottom Buttons
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ New Boss", GUILayout.Height(28)))
                CreateNewBoss();
            if (_selectedBoss != null && GUILayout.Button("Duplicate", GUILayout.Height(28)))
                DuplicateSelectedBoss();
            EditorGUILayout.EndHorizontal();
        }

        private void DrawBossesRightPane()
        {
            if (_selectedBoss == null || _serializedBoss == null)
            {
                EditorGUILayout.HelpBox("Select or create a boss to begin editing.", MessageType.Info);
                return;
            }

            _serializedBoss.Update();
            _rightScroll = EditorGUILayout.BeginScrollView(_rightScroll);

            // ── Banner Header ──────────────────────────────────────────────────
            EditorGUILayout.BeginVertical(BossHubStyles.Box);
            EditorGUILayout.BeginHorizontal();

            Sprite art = _selectedBoss.BossArtwork;
            Texture2D preview = art != null ? AssetPreview.GetAssetPreview(art) : null;
            if (preview != null)
                GUILayout.Label(preview, GUILayout.Width(64), GUILayout.Height(64));

            EditorGUILayout.BeginVertical();
            EditorGUILayout.LabelField(
                string.IsNullOrEmpty(_selectedBoss.BossName) ? "(Unnamed Boss)" : _selectedBoss.BossName,
                BossHubStyles.Header);
            EditorGUILayout.LabelField(
                $"ID: {_selectedBoss.BossId}  |  HP: {_selectedBoss.BossHp}  |  ATK: {_selectedBoss.BossAtk}  |  Element: {_selectedBoss.Element}",
                EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();

            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Ping File", GUILayout.Width(70), GUILayout.Height(26)))
                EditorGUIUtility.PingObject(_selectedBoss);
            if (GUILayout.Button("Delete", GUILayout.Width(60), GUILayout.Height(26)))
            {
                if (EditorUtility.DisplayDialog("Delete Boss",
                        $"Delete '{_selectedBoss.BossName}'? This cannot be undone.", "Delete", "Cancel"))
                {
                    DeleteSelectedBoss();
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    EditorGUILayout.EndScrollView();
                    return;
                }
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(6);

            // ── Section 1: Identification ──────────────────────────────────────
            EditorGUILayout.BeginVertical(BossHubStyles.Box);
            EditorGUILayout.LabelField("1. Identification", BossHubStyles.SubHeader);
            EditorGUILayout.PropertyField(_serializedBoss.FindProperty("bossId"),      new GUIContent("Boss ID"));
            EditorGUILayout.PropertyField(_serializedBoss.FindProperty("bossName"),    new GUIContent("Boss Name"));
            EditorGUILayout.PropertyField(_serializedBoss.FindProperty("description"), new GUIContent("Description"));
            EditorGUILayout.PropertyField(_serializedBoss.FindProperty("bossArtwork"), new GUIContent("Artwork Sprite"));
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(6);

            // ── Section 2: Stats ───────────────────────────────────────────────
            EditorGUILayout.BeginVertical(BossHubStyles.Box);
            EditorGUILayout.LabelField("2. Boss Stats", BossHubStyles.SubHeader);
            EditorGUILayout.PropertyField(_serializedBoss.FindProperty("bossHp"),               new GUIContent("Max HP"));
            EditorGUILayout.PropertyField(_serializedBoss.FindProperty("bossAtk"),              new GUIContent("Attack Damage"));
            EditorGUILayout.PropertyField(_serializedBoss.FindProperty("bossAttackIntervals"),  new GUIContent("Attack Interval (s)"));
            EditorGUILayout.PropertyField(_serializedBoss.FindProperty("bossBreakGauge"),       new GUIContent("Break Gauge Max"));
            EditorGUILayout.PropertyField(_serializedBoss.FindProperty("bossBreakDuration"),    new GUIContent("Break Duration (s)"));
            EditorGUILayout.PropertyField(_serializedBoss.FindProperty("bossBreakMultiplier"),  new GUIContent("Break Damage Multiplier"));
            EditorGUILayout.PropertyField(_serializedBoss.FindProperty("element"),              new GUIContent("Element"));
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(6);

            // ── Section 3: Skills ──────────────────────────────────────────────
            DrawInlineSkillsSection();
            EditorGUILayout.Space(6);

            // ── Section 4: VFX & SFX ──────────────────────────────────────────
            EditorGUILayout.BeginVertical(BossHubStyles.Box);
            EditorGUILayout.LabelField("4. Visuals & Sound Effects", BossHubStyles.SubHeader);
            EditorGUILayout.PropertyField(_serializedBoss.FindProperty("animatorController"), new GUIContent("Animator Controller"));
            EditorGUILayout.PropertyField(_serializedBoss.FindProperty("castVfxPrefab"),   new GUIContent("Cast VFX Prefab"));
            EditorGUILayout.PropertyField(_serializedBoss.FindProperty("impactVfxPrefab"), new GUIContent("Impact VFX Prefab"));
            EditorGUILayout.PropertyField(_serializedBoss.FindProperty("castSound"),       new GUIContent("Cast Audio Clip"));
            EditorGUILayout.PropertyField(_serializedBoss.FindProperty("impactSound"),     new GUIContent("Impact Audio Clip"));
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(10);

            EditorGUILayout.EndScrollView();

            if (_serializedBoss.hasModifiedProperties)
            {
                _serializedBoss.ApplyModifiedProperties();
                EditorUtility.SetDirty(_selectedBoss);
            }
        }

        /// <summary>Inline Skills manager embedded in the boss right-pane (Section 3).</summary>
        private void DrawInlineSkillsSection()
        {
            EditorGUILayout.BeginVertical(BossHubStyles.Box);
            EditorGUILayout.LabelField("3. Boss Skills", BossHubStyles.SubHeader);
            EditorGUILayout.LabelField(
                "Skills are executed by BossCombatEntity at runtime. Drag existing skill assets or create new ones inline.",
                EditorStyles.miniLabel);

            SerializedProperty skillsProp = _serializedBoss.FindProperty("skills");
            EditorGUILayout.Space(4);

            // Quick-add buttons
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Heavy Strike", EditorStyles.miniButton))
                AddSkillToBoss<BossHeavyStrikeSkillSO>("HeavyStrike");
            if (GUILayout.Button("+ Regeneration", EditorStyles.miniButton))
                AddSkillToBoss<BossRegenerationSkillSO>("Regeneration");
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(6);

            if (skillsProp.arraySize == 0)
            {
                EditorGUILayout.HelpBox(
                    "No skills assigned. Use the buttons above or drag a BossSkillSO asset into the list.",
                    MessageType.Warning);
            }
            else
            {
                for (int i = 0; i < skillsProp.arraySize; i++)
                {
                    SerializedProperty elemProp = skillsProp.GetArrayElementAtIndex(i);
                    BossSkillSO skillObj = elemProp.objectReferenceValue as BossSkillSO;

                    EditorGUILayout.BeginVertical(GUI.skin.box);
                    EditorGUILayout.BeginHorizontal();

                    string title = skillObj != null
                        ? $"{i + 1}. {skillObj.GetType().Name}  —  {skillObj.SkillName}"
                        : $"{i + 1}. [Unassigned Skill]";
                    EditorGUILayout.LabelField(title, EditorStyles.boldLabel);

                    if (GUILayout.Button("▲", GUILayout.Width(24)) && i > 0)
                    { skillsProp.MoveArrayElement(i, i - 1); break; }
                    if (GUILayout.Button("▼", GUILayout.Width(24)) && i < skillsProp.arraySize - 1)
                    { skillsProp.MoveArrayElement(i, i + 1); break; }
                    if (GUILayout.Button("X", GUILayout.Width(24)))
                    { skillsProp.DeleteArrayElementAtIndex(i); break; }

                    EditorGUILayout.EndHorizontal();

                    EditorGUILayout.PropertyField(elemProp, new GUIContent("Skill Asset"));

                    // Inline sub-inspector
                    if (skillObj != null)
                    {
                        EditorGUI.indentLevel++;
                        SerializedObject serSkill = new SerializedObject(skillObj);
                        serSkill.Update();

                        // Common fields
                        EditorGUILayout.PropertyField(serSkill.FindProperty("skillName"),  new GUIContent("Skill Name"));
                        EditorGUILayout.PropertyField(serSkill.FindProperty("cooldown"),   new GUIContent("Cooldown (s)"));
                        EditorGUILayout.PropertyField(serSkill.FindProperty("castTime"),   new GUIContent("Cast Time (s)"));
                        EditorGUILayout.PropertyField(serSkill.FindProperty("targetType"), new GUIContent("Target Type"));

                        // Type-specific fields
                        if (skillObj is BossHeavyStrikeSkillSO)
                        {
                            EditorGUILayout.PropertyField(serSkill.FindProperty("bonusFlatDamage"),  new GUIContent("Bonus Flat Damage"));
                            EditorGUILayout.PropertyField(serSkill.FindProperty("damageMultiplier"), new GUIContent("Damage Multiplier"));
                            EditorGUILayout.PropertyField(serSkill.FindProperty("element"),          new GUIContent("Element"));
                            EditorGUILayout.PropertyField(serSkill.FindProperty("breakGaugeDamage"), new GUIContent("Break Gauge Damage"));
                            EditorGUILayout.PropertyField(serSkill.FindProperty("alwaysCritical"),   new GUIContent("Always Critical"));
                        }
                        else if (skillObj is BossRegenerationSkillSO)
                        {
                            EditorGUILayout.PropertyField(serSkill.FindProperty("isPercentOfMaxHp"), new GUIContent("% of Max HP?"));
                            EditorGUILayout.PropertyField(serSkill.FindProperty("healAmount"),        new GUIContent("Heal Amount"));
                        }

                        if (serSkill.hasModifiedProperties)
                        {
                            serSkill.ApplyModifiedProperties();
                            EditorUtility.SetDirty(skillObj);
                        }
                        EditorGUI.indentLevel--;
                    }

                    EditorGUILayout.EndVertical();
                    EditorGUILayout.Space(2);
                }
            }

            EditorGUILayout.EndVertical();
        }

        private void AddSkillToBoss<T>(string suffix) where T : BossSkillSO
        {
            if (_selectedBoss == null) return;
            EnsureFolder(FolderSkills);

            string safeName = !string.IsNullOrEmpty(_selectedBoss.BossId) ? _selectedBoss.BossId : _selectedBoss.name;
            string assetName = $"BossSkill_{safeName}_{suffix}_{Guid.NewGuid().ToString("N").Substring(0, 4)}";
            string assetPath = $"{FolderSkills}/{assetName}.asset";

            T newSkill = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(newSkill, assetPath);
            AssetDatabase.SaveAssets();

            SerializedProperty skillsProp = _serializedBoss.FindProperty("skills");
            int idx = skillsProp.arraySize;
            skillsProp.InsertArrayElementAtIndex(idx);
            skillsProp.GetArrayElementAtIndex(idx).objectReferenceValue = newSkill;
            _serializedBoss.ApplyModifiedProperties();
            EditorUtility.SetDirty(_selectedBoss);

            RefreshSkills();
        }

        private void SelectBoss(BossesSO boss)
        {
            _selectedBoss = boss;
            _serializedBoss = boss != null ? new SerializedObject(boss) : null;
        }

        private void CreateNewBoss()
        {
            EnsureFolder(FolderBosses);
            string id   = $"boss_{Guid.NewGuid().ToString("N").Substring(0, 6)}";
            string path = $"{FolderBosses}/Boss_{id}.asset";

            BossesSO newBoss = ScriptableObject.CreateInstance<BossesSO>();
            SetPrivateField(newBoss, "bossId",   id);
            SetPrivateField(newBoss, "bossName", "New Boss");

            AssetDatabase.CreateAsset(newBoss, path);
            AssetDatabase.SaveAssets();

            RefreshBosses();
            SelectBoss(newBoss);
        }

        private void DuplicateSelectedBoss()
        {
            if (_selectedBoss == null) return;
            string src     = AssetDatabase.GetAssetPath(_selectedBoss);
            string newPath = AssetDatabase.GenerateUniqueAssetPath(src);
            AssetDatabase.CopyAsset(src, newPath);
            AssetDatabase.SaveAssets();
            RefreshBosses();
            BossesSO copy = AssetDatabase.LoadAssetAtPath<BossesSO>(newPath);
            if (copy != null)
            {
                SetPrivateField(copy, "bossId", copy.BossId + "_copy");
                EditorUtility.SetDirty(copy);
                SelectBoss(copy);
            }
        }

        private void DeleteSelectedBoss()
        {
            if (_selectedBoss == null) return;
            AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(_selectedBoss));
            _selectedBoss   = null;
            _serializedBoss = null;
            RefreshBosses();
        }

        #endregion

        // ══════════════════════════════════════════════════════════════════════
        #region Skills View
        // ══════════════════════════════════════════════════════════════════════

        private void DrawSkillsView()
        {
            EditorGUILayout.BeginHorizontal();

            // ── Left Pane ──────────────────────────────────────────────────────
            EditorGUILayout.BeginVertical(GUILayout.Width(280));
            EditorGUILayout.LabelField($"All Boss Skills ({_allSkills.Count})", BossHubStyles.SubHeader);

            EditorGUILayout.BeginHorizontal();
            _skillSearch = EditorGUILayout.TextField(_skillSearch, EditorStyles.toolbarSearchField);
            if (GUILayout.Button("X", EditorStyles.toolbarButton, GUILayout.Width(20)))
            { _skillSearch = ""; GUI.FocusControl(null); }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4);
            _leftScroll = EditorGUILayout.BeginScrollView(_leftScroll);
            foreach (BossSkillSO skill in _allSkills)
            {
                if (skill == null) continue;

                if (!string.IsNullOrEmpty(_skillSearch))
                {
                    bool match = skill.SkillName != null &&
                                 skill.SkillName.IndexOf(_skillSearch, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!match) continue;
                }

                bool isSelected = _selectedSkill == skill;
                Color prevBg = GUI.backgroundColor;
                if (isSelected) GUI.backgroundColor = new Color(0.2f, 0.6f, 1.0f);

                EditorGUILayout.BeginHorizontal(isSelected ? BossHubStyles.ItemSelected : BossHubStyles.Item);

                // Tag icon by type
                string typeTag = skill is BossHeavyStrikeSkillSO ? "⚔" :
                                 skill is BossRegenerationSkillSO ? "💚" : "✦";
                if (GUILayout.Button(
                    $"{typeTag}  {(string.IsNullOrEmpty(skill.SkillName) ? skill.name : skill.SkillName)}",
                    GUI.skin.label))
                {
                    SelectSkill(skill);
                }

                EditorGUILayout.EndHorizontal();
                GUI.backgroundColor = prevBg;
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Heavy Strike", GUILayout.Height(28)))
                CreateStandaloneSkill<BossHeavyStrikeSkillSO>("HeavyStrike");
            if (GUILayout.Button("+ Regeneration", GUILayout.Height(28)))
                CreateStandaloneSkill<BossRegenerationSkillSO>("Regeneration");
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();

            GUILayout.Box("", GUILayout.Width(1), GUILayout.ExpandHeight(true));

            // ── Right Pane ─────────────────────────────────────────────────────
            EditorGUILayout.BeginVertical();
            DrawSkillRightPane();
            EditorGUILayout.EndVertical();

            EditorGUILayout.EndHorizontal();
        }

        private void DrawSkillRightPane()
        {
            if (_selectedSkill == null || _serializedSkill == null)
            {
                EditorGUILayout.HelpBox("Select or create a skill to begin editing.", MessageType.Info);
                return;
            }

            _serializedSkill.Update();
            _rightScroll = EditorGUILayout.BeginScrollView(_rightScroll);

            // Banner
            EditorGUILayout.BeginVertical(BossHubStyles.Box);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(
                string.IsNullOrEmpty(_selectedSkill.SkillName) ? _selectedSkill.name : _selectedSkill.SkillName,
                BossHubStyles.Header);
            GUILayout.FlexibleSpace();
            EditorGUILayout.LabelField(_selectedSkill.GetType().Name, EditorStyles.miniLabel, GUILayout.Width(200));
            if (GUILayout.Button("Ping File", GUILayout.Width(70), GUILayout.Height(26)))
                EditorGUIUtility.PingObject(_selectedSkill);
            if (GUILayout.Button("Delete", GUILayout.Width(60), GUILayout.Height(26)))
            {
                if (EditorUtility.DisplayDialog("Delete Skill",
                        $"Delete skill '{_selectedSkill.SkillName}'?", "Delete", "Cancel"))
                {
                    DeleteSelectedSkill();
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    EditorGUILayout.EndScrollView();
                    return;
                }
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(6);

            // ── Identity ──────────────────────────────────────────────────────
            EditorGUILayout.BeginVertical(BossHubStyles.Box);
            EditorGUILayout.LabelField("1. Identity", BossHubStyles.SubHeader);
            EditorGUILayout.PropertyField(_serializedSkill.FindProperty("skillId"),     new GUIContent("Skill ID"));
            EditorGUILayout.PropertyField(_serializedSkill.FindProperty("skillName"),   new GUIContent("Skill Name"));
            EditorGUILayout.PropertyField(_serializedSkill.FindProperty("description"), new GUIContent("Description"));
            EditorGUILayout.PropertyField(_serializedSkill.FindProperty("icon"),        new GUIContent("Icon Sprite"));
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(6);

            // ── Timing ────────────────────────────────────────────────────────
            EditorGUILayout.BeginVertical(BossHubStyles.Box);
            EditorGUILayout.LabelField("2. Timing", BossHubStyles.SubHeader);
            EditorGUILayout.PropertyField(_serializedSkill.FindProperty("cooldown"), new GUIContent("Cooldown (s)"));
            EditorGUILayout.PropertyField(_serializedSkill.FindProperty("castTime"), new GUIContent("Cast Time / Windup (s)"));
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(6);

            // ── Targeting ─────────────────────────────────────────────────────
            EditorGUILayout.BeginVertical(BossHubStyles.Box);
            EditorGUILayout.LabelField("3. Targeting", BossHubStyles.SubHeader);
            EditorGUILayout.PropertyField(_serializedSkill.FindProperty("targetType"), new GUIContent("Target Type"));
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(6);

            // ── Skill-type specific params ────────────────────────────────────
            if (_selectedSkill is BossHeavyStrikeSkillSO)
            {
                EditorGUILayout.BeginVertical(BossHubStyles.Box);
                EditorGUILayout.LabelField("4. Heavy Strike Settings", BossHubStyles.SubHeader);
                EditorGUILayout.PropertyField(_serializedSkill.FindProperty("bonusFlatDamage"),  new GUIContent("Bonus Flat Damage"));
                EditorGUILayout.PropertyField(_serializedSkill.FindProperty("damageMultiplier"), new GUIContent("Damage Multiplier"));
                EditorGUILayout.PropertyField(_serializedSkill.FindProperty("element"),          new GUIContent("Element"));
                EditorGUILayout.PropertyField(_serializedSkill.FindProperty("breakGaugeDamage"), new GUIContent("Break Gauge Damage"));
                EditorGUILayout.PropertyField(_serializedSkill.FindProperty("alwaysCritical"),   new GUIContent("Always Critical Hit"));
                EditorGUILayout.EndVertical();
                EditorGUILayout.Space(6);
            }
            else if (_selectedSkill is BossRegenerationSkillSO)
            {
                EditorGUILayout.BeginVertical(BossHubStyles.Box);
                EditorGUILayout.LabelField("4. Regeneration Settings", BossHubStyles.SubHeader);
                EditorGUILayout.PropertyField(_serializedSkill.FindProperty("isPercentOfMaxHp"), new GUIContent("Heal as % of Max HP"));
                EditorGUILayout.PropertyField(_serializedSkill.FindProperty("healAmount"),        new GUIContent("Heal Amount"));
                EditorGUILayout.EndVertical();
                EditorGUILayout.Space(6);
            }

            // ── VFX / SFX ─────────────────────────────────────────────────────
            EditorGUILayout.BeginVertical(BossHubStyles.Box);
            EditorGUILayout.LabelField("5. Visuals & SFX", BossHubStyles.SubHeader);
            EditorGUILayout.PropertyField(_serializedSkill.FindProperty("castVfxPrefab"),   new GUIContent("Cast VFX Prefab"));
            EditorGUILayout.PropertyField(_serializedSkill.FindProperty("impactVfxPrefab"), new GUIContent("Impact VFX Prefab"));
            EditorGUILayout.PropertyField(_serializedSkill.FindProperty("castSound"),       new GUIContent("Cast Audio Clip"));
            EditorGUILayout.PropertyField(_serializedSkill.FindProperty("impactSound"),     new GUIContent("Impact Audio Clip"));
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(10);

            EditorGUILayout.EndScrollView();

            if (_serializedSkill.hasModifiedProperties)
            {
                _serializedSkill.ApplyModifiedProperties();
                EditorUtility.SetDirty(_selectedSkill);
            }
        }

        private void SelectSkill(BossSkillSO skill)
        {
            _selectedSkill   = skill;
            _serializedSkill = skill != null ? new SerializedObject(skill) : null;
        }

        private void CreateStandaloneSkill<T>(string suffix) where T : BossSkillSO
        {
            EnsureFolder(FolderSkills);
            string assetName = $"BossSkill_{suffix}_{Guid.NewGuid().ToString("N").Substring(0, 6)}";
            string path      = $"{FolderSkills}/{assetName}.asset";

            T newSkill = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(newSkill, path);
            AssetDatabase.SaveAssets();

            RefreshSkills();
            SelectSkill(AssetDatabase.LoadAssetAtPath<BossSkillSO>(path));
        }

        private void DeleteSelectedSkill()
        {
            if (_selectedSkill == null) return;
            AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(_selectedSkill));
            _selectedSkill   = null;
            _serializedSkill = null;
            RefreshSkills();
        }

        #endregion

        // ══════════════════════════════════════════════════════════════════════
        #region Validation View
        // ══════════════════════════════════════════════════════════════════════

        private void DrawValidationView()
        {
            _rightScroll = EditorGUILayout.BeginScrollView(_rightScroll);
            EditorGUILayout.Space(10);

            EditorGUILayout.BeginVertical(BossHubStyles.Box);
            EditorGUILayout.LabelField("Boss Data Integrity Validation", BossHubStyles.Header);
            EditorGUILayout.LabelField(
                "Scans all BossesSO and BossSkillSO assets for missing IDs, missing artwork, empty skill lists, and skill configuration errors.",
                EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(10);

            if (_validationErrors.Count == 0 && _validationWarnings.Count == 0)
            {
                EditorGUILayout.HelpBox("All boss data is valid! No issues found.", MessageType.Info);
            }
            else
            {
                if (_validationErrors.Count > 0)
                {
                    EditorGUILayout.BeginVertical(BossHubStyles.Box);
                    EditorGUILayout.LabelField($"Critical Errors ({_validationErrors.Count})", EditorStyles.boldLabel);
                    foreach (string err in _validationErrors)
                        EditorGUILayout.HelpBox(err, MessageType.Error);
                    EditorGUILayout.EndVertical();
                }

                if (_validationWarnings.Count > 0)
                {
                    EditorGUILayout.BeginVertical(BossHubStyles.Box);
                    EditorGUILayout.LabelField($"Warnings ({_validationWarnings.Count})", EditorStyles.boldLabel);
                    foreach (string warn in _validationWarnings)
                        EditorGUILayout.HelpBox(warn, MessageType.Warning);
                    EditorGUILayout.EndVertical();
                }
            }

            EditorGUILayout.Space(15);
            if (GUILayout.Button("Re-Validate", GUILayout.Height(32)))
                ValidateAll();

            EditorGUILayout.Space(10);
            EditorGUILayout.EndScrollView();
        }

        private void ValidateAll()
        {
            _validationErrors.Clear();
            _validationWarnings.Clear();

            // Validate Bosses
            HashSet<string> bossIds = new HashSet<string>();
            foreach (BossesSO boss in _allBosses)
            {
                if (boss == null) continue;

                if (string.IsNullOrEmpty(boss.BossId))
                    _validationErrors.Add($"Boss '{boss.name}' has an empty BossId!");
                else if (bossIds.Contains(boss.BossId))
                    _validationErrors.Add($"Duplicate BossId '{boss.BossId}' on boss '{boss.name}'!");
                else
                    bossIds.Add(boss.BossId);

                if (boss.BossArtwork == null)
                    _validationWarnings.Add($"Boss '{boss.BossName}' ({boss.BossId}) has no Artwork assigned.");

                if (boss.BossHp <= 0)
                    _validationWarnings.Add($"Boss '{boss.BossName}' ({boss.BossId}) has BossHp ≤ 0.");

                if (boss.Skills == null || boss.Skills.Count == 0)
                    _validationWarnings.Add($"Boss '{boss.BossName}' ({boss.BossId}) has no skills assigned.");
                else
                {
                    foreach (BossSkillSO skill in boss.Skills)
                    {
                        if (skill == null)
                            _validationErrors.Add($"Boss '{boss.BossName}' has a null entry in its Skills list!");
                    }
                }
            }

            // Validate Skills
            HashSet<string> skillIds = new HashSet<string>();
            foreach (BossSkillSO skill in _allSkills)
            {
                if (skill == null) continue;

                if (string.IsNullOrEmpty(skill.SkillId))
                    _validationWarnings.Add($"Skill '{skill.name}' has an empty SkillId.");
                else if (skillIds.Contains(skill.SkillId))
                    _validationWarnings.Add($"Duplicate SkillId '{skill.SkillId}' on skill '{skill.name}'.");
                else
                    skillIds.Add(skill.SkillId);

                if (skill.Cooldown < 0f)
                    _validationErrors.Add($"Skill '{skill.SkillName}' has a negative cooldown.");
            }
        }

        #endregion

        // ── Helpers ────────────────────────────────────────────────────────────
        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
            string folder = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folder);
        }

        private static void SetPrivateField(object obj, string fieldName, object value)
        {
            var field = obj.GetType().GetField(fieldName,
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            field?.SetValue(obj, value);
        }
    }
}

