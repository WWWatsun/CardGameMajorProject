using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.Editor.Animations
{
    /// <summary>
    /// Editor utilities to generate the shared BaseCharacter AnimatorController
    /// and per-character AnimatorOverrideControllers for 2D combat entities.
    /// </summary>
    public static class CharacterAnimatorSetupEditor
    {
        private const string BaseFolder = "Assets/_Game/Animations/BaseCharacter";
        private const string ClipsFolder = BaseFolder + "/Clips";
        private const string BaseControllerPath = BaseFolder + "/BaseCharacter.controller";

        private static readonly string[] ClipNames =
        {
            "Base_Idle",
            "Base_Attack1",
            "Base_Attack2",
            "Base_Attack3",
            "Base_Hurt",
            "Base_Defend",
            "Base_Death"
        };

        [MenuItem("Tools/Animation/Create Base Character Animator Controller", false, 100)]
        public static AnimatorController CreateOrGetBaseController()
        {
            EnsureFolder(BaseFolder);
            EnsureFolder(ClipsFolder);

            var clips = new Dictionary<string, AnimationClip>();
            for (int i = 0; i < ClipNames.Length; i++)
            {
                string clipName = ClipNames[i];
                bool loop = clipName == "Base_Idle";
                clips[clipName] = LoadOrCreatePlaceholderClip(clipName, loop);
            }

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(BaseControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(BaseControllerPath);
            }

            RebuildBaseControllerGraph(controller, clips);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = controller;

            Debug.Log($"[CharacterAnimatorSetup] Base character AnimatorController ready at '{BaseControllerPath}'.");
            return controller;
        }

        [MenuItem("Tools/Animation/Create Character Override Controller", false, 101)]
        public static void CreateOverrideControllerForSelection()
        {
            AnimatorController baseController = CreateOrGetBaseController();
            if (baseController == null) return;

            string targetFolder = ResolveSelectedFolder();
            string defaultName = Path.GetFileName(targetFolder.TrimEnd('/', '\\'));
            if (string.IsNullOrEmpty(defaultName) || defaultName == "Assets")
            {
                defaultName = "NewCharacter";
            }

            string savePath = EditorUtility.SaveFilePanelInProject(
                "Create Character AnimatorOverrideController",
                $"{defaultName}_Override",
                "overrideController",
                "Choose where to save the character's AnimatorOverrideController.",
                targetFolder);

            if (string.IsNullOrEmpty(savePath)) return;

            var overrideController = new AnimatorOverrideController(baseController);
            AutoBindMatchingClipsFromFolder(overrideController, Path.GetDirectoryName(savePath));

            AssetDatabase.CreateAsset(overrideController, savePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = overrideController;

            Debug.Log($"[CharacterAnimatorSetup] Created AnimatorOverrideController at '{savePath}'.");
        }

        private static AnimationClip LoadOrCreatePlaceholderClip(string clipName, bool loop)
        {
            string path = $"{ClipsFolder}/{clipName}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip
                {
                    name = clipName,
                    frameRate = 12f
                };

                // Add a harmless 1-keyframe curve so the placeholder clip has a non-zero duration without touching Transform scale/position
                var curve = AnimationCurve.Constant(0f, 0.25f, 1f);
                clip.SetCurve(string.Empty, typeof(GameObject), "m_IsActive", curve);

                AssetDatabase.CreateAsset(clip, path);
            }

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            if (settings.loopTime != loop)
            {
                settings.loopTime = loop;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                EditorUtility.SetDirty(clip);
            }

            return clip;
        }

        private static void RebuildBaseControllerGraph(AnimatorController controller, Dictionary<string, AnimationClip> clips)
        {
            // Reset parameters
            while (controller.parameters.Length > 0)
            {
                controller.RemoveParameter(0);
            }

            controller.AddParameter("Attack1", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Attack2", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Attack3", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hurt", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Defend", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("IsDefending", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsDead", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsBroken", AnimatorControllerParameterType.Bool);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            // Clear existing states and AnyState transitions
            foreach (var t in sm.anyStateTransitions)
            {
                sm.RemoveAnyStateTransition(t);
            }
            foreach (var childState in sm.states)
            {
                sm.RemoveState(childState.state);
            }

            AnimatorState idle = AddState(sm, "Idle", clips["Base_Idle"], new Vector3(300f, 120f, 0f));
            sm.defaultState = idle;

            AnimatorState attack1 = AddState(sm, "Attack1", clips["Base_Attack1"], new Vector3(580f, -60f, 0f));
            AnimatorState attack2 = AddState(sm, "Attack2", clips["Base_Attack2"], new Vector3(580f, 30f, 0f));
            AnimatorState attack3 = AddState(sm, "Attack3", clips["Base_Attack3"], new Vector3(580f, 120f, 0f));
            AnimatorState defend  = AddState(sm, "Defend",  clips["Base_Defend"],  new Vector3(580f, 210f, 0f));
            AnimatorState hurt    = AddState(sm, "Hurt",    clips["Base_Hurt"],    new Vector3(580f, 300f, 0f));
            AnimatorState death   = AddState(sm, "Death",   clips["Base_Death"],   new Vector3(300f, 300f, 0f));

            // AnyState -> Death (only transitions once when IsDead becomes true)
            var toDeath = sm.AddAnyStateTransition(death);
            toDeath.hasExitTime = false;
            toDeath.hasFixedDuration = false;
            toDeath.duration = 0f;
            toDeath.canTransitionToSelf = false;
            toDeath.AddCondition(AnimatorConditionMode.If, 0f, "IsDead");

            // Death -> Idle (on revive / reset)
            var deathToIdle = death.AddTransition(idle);
            deathToIdle.hasExitTime = false;
            deathToIdle.hasFixedDuration = false;
            deathToIdle.duration = 0f;
            deathToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDead");

            // One-shot action states triggered from AnyState (guarded by !IsDead) and returning via normalized ExitTime = 1
            AddActionStateTransitions(sm, attack1, idle, "Attack1");
            AddActionStateTransitions(sm, attack2, idle, "Attack2");
            AddActionStateTransitions(sm, attack3, idle, "Attack3");
            AddActionStateTransitions(sm, defend,  idle, "Defend");
            AddActionStateTransitions(sm, hurt,    idle, "Hurt");

            EditorUtility.SetDirty(controller);
        }

        private static AnimatorState AddState(AnimatorStateMachine sm, string stateName, AnimationClip clip, Vector3 position)
        {
            AnimatorState state = sm.AddState(stateName, position);
            state.motion = clip;
            state.writeDefaultValues = false;
            return state;
        }

        private static void AddActionStateTransitions(
            AnimatorStateMachine sm,
            AnimatorState actionState,
            AnimatorState idleState,
            string triggerParam)
        {
            var entry = sm.AddAnyStateTransition(actionState);
            entry.hasExitTime = false;
            entry.hasFixedDuration = false;
            entry.duration = 0f;
            entry.canTransitionToSelf = true;
            entry.AddCondition(AnimatorConditionMode.If, 0f, triggerParam);
            entry.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDead");

            // Normalized ExitTime = 1.0 automatically adapts to each character's override clip length
            var exit = actionState.AddTransition(idleState);
            exit.hasExitTime = true;
            exit.exitTime = 1f;
            exit.hasFixedDuration = false;
            exit.duration = 0f;
        }

        private static void AutoBindMatchingClipsFromFolder(AnimatorOverrideController overrideController, string folder)
        {
            if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder.Replace('\\', '/')))
            {
                return;
            }

            string normalizedFolder = folder.Replace('\\', '/');
            string[] guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { normalizedFolder });
            if (guids == null || guids.Length == 0) return;

            var foundClips = new List<AnimationClip>(guids.Length);
            foreach (string guid in guids)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(guid));
                if (clip != null) foundClips.Add(clip);
            }

            var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            overrideController.GetOverrides(overrides);

            for (int i = 0; i < overrides.Count; i++)
            {
                AnimationClip baseClip = overrides[i].Key;
                if (baseClip == null) continue;

                AnimationClip match = FindMatchingClip(baseClip.name, foundClips);
                if (match != null)
                {
                    overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(baseClip, match);
                }
            }

            overrideController.ApplyOverrides(overrides);
        }

        private static AnimationClip FindMatchingClip(string baseClipName, List<AnimationClip> candidates)
        {
            string[] keywords = baseClipName switch
            {
                "Base_Idle" => new[] { "idle" },
                "Base_Attack1" => new[] { "attack1", "attack_1", "attack 1", "atk1" },
                "Base_Attack2" => new[] { "attack2", "attack_2", "attack 2", "atk2" },
                "Base_Attack3" => new[] { "attack3", "attack_3", "attack 3", "atk3" },
                "Base_Hurt" => new[] { "hurt", "hit", "damage" },
                "Base_Defend" => new[] { "defend", "block", "guard", "shield" },
                "Base_Death" => new[] { "death", "die" },
                _ => new string[0]
            };

            for (int k = 0; k < keywords.Length; k++)
            {
                string kw = keywords[k];
                for (int c = 0; c < candidates.Count; c++)
                {
                    if (candidates[c].name.ToLowerInvariant().Contains(kw))
                    {
                        return candidates[c];
                    }
                }
            }

            return null;
        }

        private static string ResolveSelectedFolder()
        {
            Object obj = Selection.activeObject;
            if (obj == null) return "Assets/_Game/Animations";

            string path = AssetDatabase.GetAssetPath(obj);
            if (string.IsNullOrEmpty(path)) return "Assets/_Game/Animations";
            if (AssetDatabase.IsValidFolder(path)) return path;

            string dir = Path.GetDirectoryName(path)?.Replace('\\', '/');
            return !string.IsNullOrEmpty(dir) ? dir : "Assets/_Game/Animations";
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            if (AssetDatabase.IsValidFolder(assetFolderPath)) return;

            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
