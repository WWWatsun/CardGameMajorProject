using System;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

namespace Game.Presentation.UI.ViewSystem
{
    /// <summary>
    /// Represents a complete transition sequence (In, Out, Idle/Loop) for a UI element.
    /// Combines preset actions and custom actions with delayed startup time.
    /// </summary>
    [Serializable]
    public class UITransition
    {
        [Tooltip("Whether this transition is enabled.")]
        public bool enabled = true;

        [Tooltip("Overall delayed startup time before this transition begins (seconds). Like PowerPoint delay.")]
        public float startDelay = 0f;

        [Tooltip("Play mode for actions (Parallel = all start together; Sequential = one after another).")]
        public UIPlayMode playMode = UIPlayMode.Parallel;

        [Tooltip("Optional reusable ScriptableObject preset.")]
        public UIAnimationPresetSO preset;

        [Tooltip("Custom animation actions unique to this transition.")]
        public List<UIAnimationAction> customActions = new();

        [Header("Looping (Useful for Idle Transitions)")]
        [Tooltip("Number of loops (-1 for infinite).")]
        public int loops = 0;
        public LoopType loopType = LoopType.Restart;

        /// <summary>
        /// Retrieves the combined list of actions (preset actions + custom actions).
        /// </summary>
        public List<UIAnimationAction> GetAllActions()
        {
            var combined = new List<UIAnimationAction>();
            if (preset != null && preset.actions != null)
            {
                combined.AddRange(preset.actions);
            }
            if (customActions != null)
            {
                combined.AddRange(customActions);
            }
            return combined;
        }

        /// <summary>
        /// Applies the initial state to the target for all actions in this transition.
        /// </summary>
        public void ApplyInitialState(
            RectTransform target,
            CanvasGroup canvasGroup,
            Vector2 basePosition,
            Vector3 baseScale,
            Vector3 baseRotation)
        {
            if (!enabled || target == null) return;

            var actions = GetAllActions();
            foreach (var action in actions)
            {
                action.ApplyInitialState(target, canvasGroup, basePosition, baseScale, baseRotation);
            }
        }

        /// <summary>
        /// Builds and returns a DOTween Sequence containing all actions in this transition.
        /// </summary>
        public Sequence BuildSequence(
            RectTransform target,
            CanvasGroup canvasGroup,
            Vector2 basePosition,
            Vector3 baseScale,
            Vector3 baseRotation,
            float extraDelay = 0f)
        {
            if (!enabled || target == null) return null;

            var actions = GetAllActions();
            if (actions.Count == 0) return null;

            Sequence sequence = DOTween.Sequence();

            float totalDelay = startDelay + extraDelay;
            if (preset != null)
            {
                totalDelay += preset.defaultDelay;
            }

            if (totalDelay > 0f)
            {
                sequence.AppendInterval(totalDelay);
            }

            UIPlayMode activeMode = (preset != null && customActions.Count == 0)
                ? preset.playMode
                : playMode;

            for (int i = 0; i < actions.Count; i++)
            {
                var action = actions[i];
                Tween tween = action.CreateTween(target, canvasGroup, basePosition, baseScale, baseRotation);
                if (tween == null) continue;

                if (activeMode == UIPlayMode.Parallel)
                {
                    sequence.Join(tween);
                }
                else
                {
                    sequence.Append(tween);
                }
            }

            if (loops != 0)
            {
                sequence.SetLoops(loops, loopType);
            }

            return sequence;
        }
    }
}
