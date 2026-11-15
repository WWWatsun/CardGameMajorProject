using System;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;
using NaughtyAttributes;

namespace Game.Presentation.UI.ViewSystem
{
    /// <summary>
    /// Animates a collection of child UI elements with staggered delays (cascading effect).
    /// Perfect for card hands, reward lists, deck grids, and PowerPoint-style bullet lists.
    /// </summary>
    [DisallowMultipleComponent]
    public class UIStaggerGroup : MonoBehaviour
    {
        [Tooltip("Delay interval between each consecutive child element (seconds).")]
        [SerializeField] private float staggerInterval = 0.08f;

        [Tooltip("Initial delay before the first child starts animating.")]
        [SerializeField] private float groupStartDelay = 0f;

        [Tooltip("If true, automatically searches for all child UIElementAnimators at runtime.")]
        [SerializeField] private bool autoCollectChildren = true;

        [SerializeField] private List<UIElementAnimator> elements = new();

        public List<UIElementAnimator> Elements => elements;

        private Sequence _staggerSequence;

        private void Awake()
        {
            if (autoCollectChildren && (elements == null || elements.Count == 0))
            {
                CollectChildren();
            }
        }

        [Button("Collect Child Animators")]
        public void CollectChildren()
        {
            elements.Clear();
            var animators = GetComponentsInChildren<UIElementAnimator>(true);
            foreach (var anim in animators)
            {
                // Don't include self if self has UIElementAnimator
                if (anim.gameObject != gameObject)
                {
                    elements.Add(anim);
                }
            }
        }

        /// <summary>
        /// Plays In transitions on all elements staggered by staggerInterval.
        /// </summary>
        [Button("Test Stagger In")]
        public Sequence PlayIn(Action onComplete = null)
        {
            KillSequence();

            if (autoCollectChildren) CollectChildren();

            _staggerSequence = DOTween.Sequence();

            for (int i = 0; i < elements.Count; i++)
            {
                var el = elements[i];
                if (el == null) continue;

                float delay = groupStartDelay + (i * staggerInterval);
                var elementSeq = el.PlayIn(delay);
                if (elementSeq != null)
                {
                    _staggerSequence.Join(elementSeq);
                }
            }

            _staggerSequence.OnComplete(() => onComplete?.Invoke());
            return _staggerSequence;
        }

        /// <summary>
        /// Plays Out transitions on all elements staggered in reverse or standard order.
        /// </summary>
        [Button("Test Stagger Out")]
        public Sequence PlayOut(bool reverseOrder = false, Action onComplete = null)
        {
            KillSequence();

            if (autoCollectChildren) CollectChildren();

            _staggerSequence = DOTween.Sequence();

            for (int i = 0; i < elements.Count; i++)
            {
                int index = reverseOrder ? (elements.Count - 1 - i) : i;
                var el = elements[index];
                if (el == null) continue;

                float delay = groupStartDelay + (i * staggerInterval);
                var elementSeq = el.PlayOut(delay);
                if (elementSeq != null)
                {
                    _staggerSequence.Join(elementSeq);
                }
            }

            _staggerSequence.OnComplete(() => onComplete?.Invoke());
            return _staggerSequence;
        }

        public void KillSequence()
        {
            if (_staggerSequence != null && _staggerSequence.IsActive())
            {
                _staggerSequence.Kill();
                _staggerSequence = null;
            }
        }
    }
}
