using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Game.Core.Cards;
using Game.Gameplay.Combat.Entities;
using Game.Presentation.Visuals;

namespace Game.Editor.Animations
{
    /// <summary>
    /// Headless Editor tests for the shared BaseCharacter AnimatorController,
    /// AnimatorOverrideController support, Attack 1->2->3 combo cycling,
    /// Defend card routing, and CombatEntityBase state synchronization.
    /// </summary>
    public static class EntityVisualAnimatorTests
    {
        [MenuItem("Tools/Animation/Run Character Animation Tests")]
        public static void RunAllTests()
        {
            int passed = 0;
            int failed = 0;

            Debug.Log("<color=#33ccff><b>===== STARTING CHARACTER ANIMATION TESTS =====</b></color>");

            RunTest("1. BaseCharacter Controller & Parameters Setup", Test_BaseControllerSetup, ref passed, ref failed);
            RunTest("2. Defend vs Attack Card Classification", Test_CardClassification, ref passed, ref failed);
            RunTest("3. Attack Card 1->2->3 Combo Cycling & Defend Preservation", Test_AttackComboCyclingAndDefend, ref passed, ref failed);
            RunTest("4. Partial Attack Override Cycling (1 or 2 Attacks)", Test_PartialAttackComboCycling, ref passed, ref failed);
            RunTest("5. Override Controller Variable Clip Durations", Test_OverrideControllerVariableDurations, ref passed, ref failed);
            RunTest("6. Entity State Sync (IsDefending, IsDead, Revive)", Test_EntityStateSync, ref passed, ref failed);

            if (failed == 0)
            {
                Debug.Log($"<color=green><b>[EntityVisualAnimatorTests] ALL {passed} TESTS PASSED!</b></color>");
            }
            else
            {
                Debug.LogError($"<color=red><b>[EntityVisualAnimatorTests] TEST FAILED: {failed} failed, {passed} passed.</b></color>");
            }
        }

        private static void RunTest(string name, Action action, ref int passed, ref int failed)
        {
            try
            {
                action.Invoke();
                passed++;
                Debug.Log($"<color=#55ff66><b>[PASS]</b></color> {name}");
            }
            catch (Exception ex)
            {
                failed++;
                Debug.LogError($"<color=#ff5555><b>[FAIL]</b></color> {name}: {ex.Message}\n{ex.StackTrace}");
            }
        }

        private static void Test_BaseControllerSetup()
        {
            AnimatorController controller = CharacterAnimatorSetupEditor.CreateOrGetBaseController();
            Assert(controller != null, "BaseCharacter.controller should be created.");

            var paramNames = new HashSet<string>();
            foreach (var p in controller.parameters)
            {
                paramNames.Add(p.name);
            }

            string[] requiredParams = { "Attack1", "Attack2", "Attack3", "Hurt", "Defend", "IsDefending", "IsDead", "IsBroken" };
            foreach (string req in requiredParams)
            {
                Assert(paramNames.Contains(req), $"Missing Animator parameter '{req}'.");
            }

            var sm = controller.layers[0].stateMachine;
            Assert(sm.defaultState != null && sm.defaultState.name == "Idle", "Default state must be Idle.");

            var stateMap = new Dictionary<string, AnimatorState>();
            foreach (var s in sm.states)
            {
                stateMap[s.state.name] = s.state;
            }

            string[] requiredStates = { "Idle", "Attack1", "Attack2", "Attack3", "Hurt", "Defend", "Death" };
            foreach (string st in requiredStates)
            {
                Assert(stateMap.ContainsKey(st), $"Missing Animator state '{st}'.");
            }

            string[] autoReturnStates = { "Attack1", "Attack2", "Attack3", "Hurt", "Defend" };
            foreach (string st in autoReturnStates)
            {
                var transitions = stateMap[st].transitions;
                Assert(transitions.Length == 1, $"State '{st}' should have 1 exit transition back to Idle.");
                Assert(transitions[0].destinationState == stateMap["Idle"], $"State '{st}' must return to Idle.");
                Assert(transitions[0].hasExitTime && Mathf.Approximately(transitions[0].exitTime, 1f), $"State '{st}' must use normalized exitTime = 1.0.");
                Assert(!transitions[0].hasFixedDuration, $"State '{st}' must use normalized (non-fixed) duration.");
            }
        }

        private static void Test_CardClassification()
        {
            AssertCardClassification("Assets/_Game/ScriptableObjects/Cards/Card_IronWall.asset", expectedDefend: true, expectedAttack: false);
            AssertCardClassification("Assets/_Game/ScriptableObjects/Cards/Card_GuardianStance.asset", expectedDefend: true, expectedAttack: false);
            AssertCardClassification("Assets/_Game/ScriptableObjects/Cards/Card_BastionProtocol.asset", expectedDefend: true, expectedAttack: false);
            AssertCardClassification("Assets/_Game/ScriptableObjects/Cards/Card_QuickSlash.asset", expectedDefend: false, expectedAttack: true);
            AssertCardClassification("Assets/_Game/ScriptableObjects/Cards/Card_ShieldBash.asset", expectedDefend: false, expectedAttack: true);
        }

        private static void AssertCardClassification(string path, bool expectedDefend, bool expectedAttack)
        {
            var card = AssetDatabase.LoadAssetAtPath<CardDataSO>(path);
            if (card == null) return; // Skip cleanly if asset isn't present

            Assert(EntityVisualAnimator.IsDefendCard(card) == expectedDefend,
                $"IsDefendCard({card.name}) expected {expectedDefend}.");
            Assert(EntityVisualAnimator.IsAttackCard(card) == expectedAttack,
                $"IsAttackCard({card.name}) expected {expectedAttack}.");
        }

        private static void Test_AttackComboCyclingAndDefend()
        {
            var go = new GameObject("Test_AnimatorEntity");
            try
            {
                var animator = go.AddComponent<Animator>();
                var visualAnim = go.AddComponent<EntityVisualAnimator>();
                AnimatorController baseCtrl = CharacterAnimatorSetupEditor.CreateOrGetBaseController();
                visualAnim.SetAnimatorController(baseCtrl);

                var atkCard = AssetDatabase.LoadAssetAtPath<CardDataSO>("Assets/_Game/ScriptableObjects/Cards/Card_QuickSlash.asset");
                var defCard = AssetDatabase.LoadAssetAtPath<CardDataSO>("Assets/_Game/ScriptableObjects/Cards/Card_IronWall.asset");
                Assert(atkCard != null && defCard != null, "Sample cards Card_QuickSlash and Card_IronWall must exist.");

                Assert(visualAnim.CurrentAttackComboStep == 1, "Initial combo step should be 1.");

                visualAnim.PlayCardCastAnimation(atkCard, null);
                Assert(visualAnim.CurrentAttackComboStep == 2, "After Attack1, next combo step should be 2.");

                // Playing a Defend card should trigger Defend without breaking the Attack 1->2->3 combo sequence
                visualAnim.PlayCardCastAnimation(defCard, null);
                Assert(visualAnim.CurrentAttackComboStep == 2, "Defend card must not advance attack combo counter.");

                visualAnim.PlayCardCastAnimation(atkCard, null);
                Assert(visualAnim.CurrentAttackComboStep == 3, "After Attack2, next combo step should be 3.");

                visualAnim.PlayCardCastAnimation(atkCard, null);
                Assert(visualAnim.CurrentAttackComboStep == 1, "After Attack3, combo should wrap back to 1.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void Test_PartialAttackComboCycling()
        {
            var go = new GameObject("Test_PartialAttackCombo");
            AnimatorController baseCtrl = CharacterAnimatorSetupEditor.CreateOrGetBaseController();
            var atk1Clip = new AnimationClip { name = "Partial_Atk1", frameRate = 12f };
            var atk2Clip = new AnimationClip { name = "Partial_Atk2", frameRate = 12f };
            var overrideCtrl = new AnimatorOverrideController(baseCtrl);

            try
            {
                var animator = go.AddComponent<Animator>();
                var visualAnim = go.AddComponent<EntityVisualAnimator>();
                var atkCard = AssetDatabase.LoadAssetAtPath<CardDataSO>("Assets/_Game/ScriptableObjects/Cards/Card_QuickSlash.asset");
                Assert(atkCard != null, "Sample card Card_QuickSlash must exist.");

                // 1) Only Attack1 overridden -> cycles 1 -> 1 -> 1
                var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
                overrideCtrl.GetOverrides(overrides);
                for (int i = 0; i < overrides.Count; i++)
                {
                    if (overrides[i].Key.name == "Base_Attack1")
                        overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(overrides[i].Key, atk1Clip);
                }
                overrideCtrl.ApplyOverrides(overrides);

                visualAnim.SetAnimatorController(overrideCtrl);
                Assert(visualAnim.CurrentAttackComboStep == 1, "Single-attack override should start at step 1.");
                visualAnim.PlayCardCastAnimation(atkCard, null);
                Assert(visualAnim.CurrentAttackComboStep == 1, "Single-attack override should stay at step 1.");

                // 2) Attack1 and Attack2 overridden -> cycles 1 -> 2 -> 1
                overrideCtrl.GetOverrides(overrides);
                for (int i = 0; i < overrides.Count; i++)
                {
                    if (overrides[i].Key.name == "Base_Attack2")
                        overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(overrides[i].Key, atk2Clip);
                }
                overrideCtrl.ApplyOverrides(overrides);

                visualAnim.SetAnimatorController(overrideCtrl);
                visualAnim.ResetAttackCombo();
                Assert(visualAnim.CurrentAttackComboStep == 1, "Two-attack override should start at step 1.");
                visualAnim.PlayCardCastAnimation(atkCard, null);
                Assert(visualAnim.CurrentAttackComboStep == 2, "Two-attack override should advance to step 2.");
                visualAnim.PlayCardCastAnimation(atkCard, null);
                Assert(visualAnim.CurrentAttackComboStep == 1, "Two-attack override should wrap back to step 1.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                UnityEngine.Object.DestroyImmediate(overrideCtrl);
                UnityEngine.Object.DestroyImmediate(atk1Clip);
                UnityEngine.Object.DestroyImmediate(atk2Clip);
            }
        }

        private static void Test_OverrideControllerVariableDurations()
        {
            AnimatorController baseCtrl = CharacterAnimatorSetupEditor.CreateOrGetBaseController();
            var overrideCtrl = new AnimatorOverrideController(baseCtrl);

            var customAtk1 = new AnimationClip { name = "Custom_Atk1", frameRate = 12f };
            customAtk1.SetCurve(string.Empty, typeof(Transform), "m_LocalScale.z", AnimationCurve.Constant(0f, 1.35f, 1f));

            var customDefend = new AnimationClip { name = "Custom_Defend", frameRate = 12f };
            customDefend.SetCurve(string.Empty, typeof(Transform), "m_LocalScale.z", AnimationCurve.Constant(0f, 0.45f, 1f));

            var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            overrideCtrl.GetOverrides(overrides);
            for (int i = 0; i < overrides.Count; i++)
            {
                if (overrides[i].Key.name == "Base_Attack1")
                    overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(overrides[i].Key, customAtk1);
                else if (overrides[i].Key.name == "Base_Defend")
                    overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(overrides[i].Key, customDefend);
            }
            overrideCtrl.ApplyOverrides(overrides);

            Assert(Mathf.Approximately(overrideCtrl["Base_Attack1"].length, 1.35f), "Override Attack1 clip length should be 1.35s.");
            Assert(Mathf.Approximately(overrideCtrl["Base_Defend"].length, 0.45f), "Override Defend clip length should be 0.45s.");

            UnityEngine.Object.DestroyImmediate(customAtk1);
            UnityEngine.Object.DestroyImmediate(customDefend);
            UnityEngine.Object.DestroyImmediate(overrideCtrl);
        }

        private static void Test_EntityStateSync()
        {
            var go = new GameObject("Test_PlayerStateSync");
            try
            {
                var entity = go.AddComponent<PlayerCombatEntity>();
                var animator = go.AddComponent<Animator>();
                var visualAnim = go.AddComponent<EntityVisualAnimator>();
                AnimatorController baseCtrl = CharacterAnimatorSetupEditor.CreateOrGetBaseController();

                visualAnim.BindCombatEntity(entity);
                visualAnim.SetAnimatorController(baseCtrl);

                Assert(!animator.GetBool(EntityVisualAnimator.IsDeadBoolHash), "IsDead should start false.");
                Assert(!animator.GetBool(EntityVisualAnimator.IsDefendingBoolHash), "IsDefending should start false.");

                entity.SetShieldDirectly(25);
                Assert(animator.GetBool(EntityVisualAnimator.IsDefendingBoolHash), "IsDefending should become true when shield > 0.");

                entity.SetShieldDirectly(0);
                Assert(!animator.GetBool(EntityVisualAnimator.IsDefendingBoolHash), "IsDefending should become false when shield returns to 0.");

                entity.SetHealthDirectly(0);
                Assert(animator.GetBool(EntityVisualAnimator.IsDeadBoolHash), "IsDead should become true when HP reaches 0.");

                entity.Revive(50);
                Assert(!animator.GetBool(EntityVisualAnimator.IsDeadBoolHash), "IsDead should reset to false on Revive.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception(message);
            }
        }
    }
}
