using System;
using UnityEngine;
using DG.Tweening;

namespace Game.Presentation.UI.ViewSystem
{
    /// <summary>
    /// Configures a single animation action (like a PowerPoint animation effect).
    /// Multiple actions can be combined in one transition (e.g. FlyIn + FadeIn + Pop).
    /// </summary>
    [Serializable]
    public class UIAnimationAction
    {
        [Tooltip("The type of animation effect to perform.")]
        public UIAnimationType animationType = UIAnimationType.Fade;

        [Tooltip("Delayed startup time before this specific animation begins (seconds).")]
        public float delay = 0f;

        [Tooltip("Duration of this animation in seconds.")]
        public float duration = 0.35f;

        [Tooltip("Easing curve for the animation.")]
        public Ease ease = Ease.OutQuad;

        [Header("Vector Parameters (Move / Scale / Rotate)")]
        [Tooltip("For Move: relative offset (e.g. (0, -200)). For Scale: start scale (e.g. (0,0,0)). For Rotate: start euler angles.")]
        public Vector3 fromVector = Vector3.zero;

        [Tooltip("For Move: target offset (usually (0,0)). For Scale: target scale (usually (1,1,1)). For Rotate: target euler angles.")]
        public Vector3 toVector = Vector3.one;

        [Header("Float Parameters (Fade Alpha)")]
        [Range(0f, 1f)] public float fromFloat = 0f;
        [Range(0f, 1f)] public float toFloat = 1f;

        [Header("Punch / Shake Parameters")]
        public int vibrato = 10;
        public float elasticity = 1f;

        [Header("Animation Clip")]
        [Tooltip("Unity AnimationClip. If assigned, this clip will be sampled over the specified duration.")]
        public AnimationClip animationClip;

        /// <summary>
        /// Prepares the target element to its starting state before the transition begins.
        /// </summary>
        public void ApplyInitialState(
            RectTransform target,
            CanvasGroup canvasGroup,
            Vector2 basePosition,
            Vector3 baseScale,
            Vector3 baseRotation)
        {
            if (target == null) return;

            switch (animationType)
            {
                case UIAnimationType.MoveOffset:
                    target.anchoredPosition = basePosition + (Vector2)fromVector;
                    break;

                case UIAnimationType.Fade:
                    if (canvasGroup != null)
                    {
                        canvasGroup.alpha = fromFloat;
                    }
                    break;

                case UIAnimationType.Scale:
                    target.localScale = Vector3.Scale(baseScale, fromVector);
                    break;

                case UIAnimationType.Rotate:
                    target.localEulerAngles = baseRotation + fromVector;
                    break;

                case UIAnimationType.AnimationClip:
                    if (animationClip != null)
                    {
                        animationClip.SampleAnimation(target.gameObject, 0f);
                    }
                    break;
            }
        }

        /// <summary>
        /// Creates a DOTween instance for this action.
        /// </summary>
        public Tween CreateTween(
            RectTransform target,
            CanvasGroup canvasGroup,
            Vector2 basePosition,
            Vector3 baseScale,
            Vector3 baseRotation)
        {
            if (target == null) return null;

            Tween tween = null;

            switch (animationType)
            {
                case UIAnimationType.MoveOffset:
                {
                    Vector2 targetPos = basePosition + (Vector2)toVector;
                    tween = target.DOAnchorPos(targetPos, duration).SetEase(ease);
                    break;
                }

                case UIAnimationType.Fade:
                {
                    if (canvasGroup != null)
                    {
                        tween = canvasGroup.DOFade(toFloat, duration).SetEase(ease);
                    }
                    break;
                }

                case UIAnimationType.Scale:
                {
                    Vector3 targetScale = Vector3.Scale(baseScale, toVector);
                    tween = target.DOScale(targetScale, duration).SetEase(ease);
                    break;
                }

                case UIAnimationType.Rotate:
                {
                    Vector3 targetRot = baseRotation + toVector;
                    tween = target.DOLocalRotate(targetRot, duration, RotateMode.FastBeyond360).SetEase(ease);
                    break;
                }

                case UIAnimationType.PunchScale:
                {
                    tween = target.DOPunchScale(fromVector, duration, vibrato, elasticity).SetEase(ease);
                    break;
                }

                case UIAnimationType.PunchPosition:
                {
                    tween = target.DOPunchAnchorPos((Vector2)fromVector, duration, vibrato, elasticity).SetEase(ease);
                    break;
                }

                case UIAnimationType.ShakePosition:
                {
                    tween = target.DOShakeAnchorPos(duration, (Vector2)fromVector, vibrato, 90f).SetEase(ease);
                    break;
                }

                case UIAnimationType.AnimationClip:
                {
                    if (animationClip != null)
                    {
                        float clipLength = animationClip.length;
                        tween = DOVirtual.Float(0f, 1f, duration > 0 ? duration : clipLength, t =>
                        {
                            if (target != null && animationClip != null)
                            {
                                animationClip.SampleAnimation(target.gameObject, t * clipLength);
                            }
                        }).SetEase(ease);
                    }
                    break;
                }
            }

            if (tween != null && delay > 0f)
            {
                tween.SetDelay(delay);
            }

            return tween;
        }
    }
}
