#if UNITY_EDITOR
using System.IO;
using UnityEngine;
using UnityEditor;
using DG.Tweening;
using Game.Presentation.UI.ViewSystem;

namespace Game.Editor.UI
{
    /// <summary>
    /// Editor tool to generate standard PowerPoint-style animation presets as ScriptableObjects.
    /// </summary>
    public static class UIViewPresetsGenerator
    {
        private const string PresetFolderPath = "Assets/_Game/ScriptableObjects/UIPresets";

        [MenuItem("Tools/UI System/Generate Default PowerPoint Animation Presets")]
        public static void GenerateDefaultPresets()
        {
            if (!Directory.Exists(PresetFolderPath))
            {
                Directory.CreateDirectory(PresetFolderPath);
            }

            // 1. Fly In Bottom Bounce (Move + Fade)
            CreateOrUpdatePreset("Preset_FlyIn_Bottom_Bounce", "Fly in from bottom with overshoot bounce and fade in.",
                new UIAnimationAction
                {
                    animationType = UIAnimationType.MoveOffset,
                    fromVector = new Vector3(0f, -400f, 0f),
                    toVector = Vector3.zero,
                    duration = 0.45f,
                    ease = Ease.OutBack,
                    delay = 0f
                },
                new UIAnimationAction
                {
                    animationType = UIAnimationType.Fade,
                    fromFloat = 0f,
                    toFloat = 1f,
                    duration = 0.3f,
                    ease = Ease.OutQuad,
                    delay = 0f
                }
            );

            // 2. Fly In Top (Move + Fade)
            CreateOrUpdatePreset("Preset_FlyIn_Top", "Fly in from top smoothly with fade in.",
                new UIAnimationAction
                {
                    animationType = UIAnimationType.MoveOffset,
                    fromVector = new Vector3(0f, 400f, 0f),
                    toVector = Vector3.zero,
                    duration = 0.38f,
                    ease = Ease.OutCubic,
                    delay = 0f
                },
                new UIAnimationAction
                {
                    animationType = UIAnimationType.Fade,
                    fromFloat = 0f,
                    toFloat = 1f,
                    duration = 0.28f,
                    ease = Ease.OutQuad,
                    delay = 0f
                }
            );

            // 3. Fly In Left (Move + Fade)
            CreateOrUpdatePreset("Preset_FlyIn_Left", "Fly in from left side.",
                new UIAnimationAction
                {
                    animationType = UIAnimationType.MoveOffset,
                    fromVector = new Vector3(-600f, 0f, 0f),
                    toVector = Vector3.zero,
                    duration = 0.35f,
                    ease = Ease.OutQuad,
                    delay = 0f
                },
                new UIAnimationAction
                {
                    animationType = UIAnimationType.Fade,
                    fromFloat = 0f,
                    toFloat = 1f,
                    duration = 0.25f,
                    ease = Ease.OutQuad,
                    delay = 0f
                }
            );

            // 4. Fly In Right (Move + Fade)
            CreateOrUpdatePreset("Preset_FlyIn_Right", "Fly in from right side.",
                new UIAnimationAction
                {
                    animationType = UIAnimationType.MoveOffset,
                    fromVector = new Vector3(600f, 0f, 0f),
                    toVector = Vector3.zero,
                    duration = 0.35f,
                    ease = Ease.OutQuad,
                    delay = 0f
                },
                new UIAnimationAction
                {
                    animationType = UIAnimationType.Fade,
                    fromFloat = 0f,
                    toFloat = 1f,
                    duration = 0.25f,
                    ease = Ease.OutQuad,
                    delay = 0f
                }
            );

            // 5. Fade In Smooth
            CreateOrUpdatePreset("Preset_FadeIn_Smooth", "Clean alpha fade in.",
                new UIAnimationAction
                {
                    animationType = UIAnimationType.Fade,
                    fromFloat = 0f,
                    toFloat = 1f,
                    duration = 0.3f,
                    ease = Ease.OutQuad,
                    delay = 0f
                }
            );

            // 6. Zoom In Bounce
            CreateOrUpdatePreset("Preset_ZoomIn_Bounce", "Scale up from zero with back ease bounce.",
                new UIAnimationAction
                {
                    animationType = UIAnimationType.Scale,
                    fromVector = Vector3.zero,
                    toVector = Vector3.one,
                    duration = 0.4f,
                    ease = Ease.OutBack,
                    delay = 0f
                },
                new UIAnimationAction
                {
                    animationType = UIAnimationType.Fade,
                    fromFloat = 0f,
                    toFloat = 1f,
                    duration = 0.2f,
                    ease = Ease.OutQuad,
                    delay = 0f
                }
            );

            // 7. Stamp Pop In
            CreateOrUpdatePreset("Preset_StampPop_In", "Slam in from larger scale down to normal (stamp effect).",
                new UIAnimationAction
                {
                    animationType = UIAnimationType.Scale,
                    fromVector = new Vector3(2f, 2f, 1f),
                    toVector = Vector3.one,
                    duration = 0.32f,
                    ease = Ease.OutQuad,
                    delay = 0f
                },
                new UIAnimationAction
                {
                    animationType = UIAnimationType.Fade,
                    fromFloat = 0f,
                    toFloat = 1f,
                    duration = 0.18f,
                    ease = Ease.OutQuad,
                    delay = 0f
                }
            );

            // 8. Fly Out Bottom
            CreateOrUpdatePreset("Preset_FlyOut_Bottom", "Slide down off screen and fade out.",
                new UIAnimationAction
                {
                    animationType = UIAnimationType.MoveOffset,
                    fromVector = Vector3.zero,
                    toVector = new Vector3(0f, -400f, 0f),
                    duration = 0.28f,
                    ease = Ease.InQuad,
                    delay = 0f
                },
                new UIAnimationAction
                {
                    animationType = UIAnimationType.Fade,
                    fromFloat = 1f,
                    toFloat = 0f,
                    duration = 0.22f,
                    ease = Ease.InQuad,
                    delay = 0f
                }
            );

            // 9. Fly Out Top
            CreateOrUpdatePreset("Preset_FlyOut_Top", "Slide up off screen and fade out.",
                new UIAnimationAction
                {
                    animationType = UIAnimationType.MoveOffset,
                    fromVector = Vector3.zero,
                    toVector = new Vector3(0f, 400f, 0f),
                    duration = 0.28f,
                    ease = Ease.InQuad,
                    delay = 0f
                },
                new UIAnimationAction
                {
                    animationType = UIAnimationType.Fade,
                    fromFloat = 1f,
                    toFloat = 0f,
                    duration = 0.22f,
                    ease = Ease.InQuad,
                    delay = 0f
                }
            );

            // 10. Fade Out Fast
            CreateOrUpdatePreset("Preset_FadeOut_Fast", "Quick alpha fade out.",
                new UIAnimationAction
                {
                    animationType = UIAnimationType.Fade,
                    fromFloat = 1f,
                    toFloat = 0f,
                    duration = 0.2f,
                    ease = Ease.InQuad,
                    delay = 0f
                }
            );

            // 11. Zoom Out
            CreateOrUpdatePreset("Preset_ZoomOut", "Scale down to zero and fade out.",
                new UIAnimationAction
                {
                    animationType = UIAnimationType.Scale,
                    fromVector = Vector3.one,
                    toVector = Vector3.zero,
                    duration = 0.24f,
                    ease = Ease.InBack,
                    delay = 0f
                },
                new UIAnimationAction
                {
                    animationType = UIAnimationType.Fade,
                    fromFloat = 1f,
                    toFloat = 0f,
                    duration = 0.2f,
                    ease = Ease.InQuad,
                    delay = 0f
                }
            );

            // 12. Pulse Emphasis Idle
            CreateOrUpdatePreset("Preset_Pulse_Emphasis_Idle", "Gentle breathing/pulse emphasis animation.",
                new UIAnimationAction
                {
                    animationType = UIAnimationType.Scale,
                    fromVector = Vector3.one,
                    toVector = new Vector3(1.08f, 1.08f, 1f),
                    duration = 0.7f,
                    ease = Ease.InOutSine,
                    delay = 0f
                }
            );

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[UIViewPresetsGenerator] Successfully generated default UI presets in '{PresetFolderPath}'.");
        }

        private static void CreateOrUpdatePreset(string assetName, string description, params UIAnimationAction[] actions)
        {
            string assetPath = $"{PresetFolderPath}/{assetName}.asset";
            UIAnimationPresetSO preset = AssetDatabase.LoadAssetAtPath<UIAnimationPresetSO>(assetPath);

            if (preset == null)
            {
                preset = ScriptableObject.CreateInstance<UIAnimationPresetSO>();
                preset.description = description;
                preset.actions.AddRange(actions);
                AssetDatabase.CreateAsset(preset, assetPath);
            }
            else
            {
                preset.description = description;
                preset.actions.Clear();
                preset.actions.AddRange(actions);
                EditorUtility.SetDirty(preset);
            }
        }
    }
}
#endif
