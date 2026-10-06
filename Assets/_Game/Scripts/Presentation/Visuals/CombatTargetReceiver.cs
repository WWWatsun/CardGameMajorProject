using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;
using Game.Gameplay.Combat.Entities;

namespace Game.Presentation.Visuals
{
    public enum TargetHighlightState
    {
        None,
        ValidHover,
        InvalidHover
    }

    /// <summary>
    /// Attached to World Space combat entities (Player, Boss).
    /// Detects pointer hover and drop from CardHandSplineVisual raycasts,
    /// and renders green/red highlight feedback.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class CombatTargetReceiver : MonoBehaviour
    {
        private static readonly List<CombatTargetReceiver> _activeReceivers = new List<CombatTargetReceiver>();
        public static IReadOnlyList<CombatTargetReceiver> ActiveReceivers => _activeReceivers;

        [Header("Entity Binding")]
        [SerializeField] private CombatEntityBase combatEntity;

        [Header("Highlight Visuals")]
        [Tooltip("Optional child SpriteRenderer used as a border/glow highlight.")]
        [SerializeField] private SpriteRenderer highlightRenderer;

        [SerializeField] private Color validColor = new Color(0.2f, 1f, 0.4f, 0.85f);
        [SerializeField] private Color invalidColor = new Color(1f, 0.25f, 0.25f, 0.85f);

        private TargetHighlightState _currentState = TargetHighlightState.None;
        private Tween _pulseTween;

        public CombatEntityBase CombatEntity => combatEntity;
        public TargetHighlightState CurrentState => _currentState;

        public void BindCombatEntity(CombatEntityBase entity)
        {
            combatEntity = entity;
            if (highlightRenderer != null)
            {
                var mainRenderer = GetComponent<SpriteRenderer>() ?? GetComponentInChildren<SpriteRenderer>();
                if (mainRenderer != null)
                {
                    highlightRenderer.sprite = mainRenderer.sprite;
                }
            }
        }

        private void Awake()
        {
            if (combatEntity == null)
            {
                combatEntity = GetComponent<CombatEntityBase>();
            }

            // Create procedural highlight outline if unassigned
            if (highlightRenderer == null)
            {
                CreateProceduralHighlight();
            }

            SetHighlight(TargetHighlightState.None);
        }

        private void OnEnable()
        {
            if (!_activeReceivers.Contains(this))
            {
                _activeReceivers.Add(this);
            }
        }

        private void OnDisable()
        {
            _activeReceivers.Remove(this);
            SetHighlight(TargetHighlightState.None);
        }

        private void CreateProceduralHighlight()
        {
            var mainRenderer = GetComponent<SpriteRenderer>();
            if (mainRenderer == null) return;

            GameObject outlineObj = new GameObject("TargetHighlight_Outline");
            outlineObj.transform.SetParent(transform, false);
            outlineObj.transform.localPosition = Vector3.zero;
            outlineObj.transform.localScale = Vector3.one * 1.15f; // Slightly larger for border effect

            highlightRenderer = outlineObj.AddComponent<SpriteRenderer>();
            highlightRenderer.sprite = mainRenderer.sprite;
            highlightRenderer.sortingOrder = mainRenderer.sortingOrder - 1;
            highlightRenderer.enabled = false;
        }

        public void SetHighlight(TargetHighlightState state)
        {
            if (_currentState == state) return;
            _currentState = state;

            if (highlightRenderer == null) return;

            _pulseTween?.Kill();

            switch (state)
            {
                case TargetHighlightState.None:
                    highlightRenderer.enabled = false;
                    break;

                case TargetHighlightState.ValidHover:
                    highlightRenderer.enabled = true;
                    highlightRenderer.color = validColor;
                    _pulseTween = highlightRenderer.DOFade(0.4f, 0.4f)
                        .SetLoops(-1, LoopType.Yoyo)
                        .SetEase(Ease.InOutSine);
                    break;

                case TargetHighlightState.InvalidHover:
                    highlightRenderer.enabled = true;
                    highlightRenderer.color = invalidColor;
                    _pulseTween = highlightRenderer.DOFade(0.4f, 0.25f)
                        .SetLoops(-1, LoopType.Yoyo)
                        .SetEase(Ease.InOutSine);
                    break;
            }
        }
    }
}
