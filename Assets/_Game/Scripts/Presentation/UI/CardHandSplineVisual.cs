using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Splines;
using Unity.Mathematics;
using DG.Tweening;
using Game.Core.Cards;
using Game.Core.Interfaces;
using Game.Gameplay.Combat;
using Game.Gameplay.Combat.Entities;
using Game.Presentation.Visuals;
using Game.Shared;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Manages the visual hand of cards arranged along a Unity Spline curve.
    /// Handles card drawing, fan layout positioning, tangent rotation, hover lift,
    /// drag-to-play mechanics, and seamless integration with PlayerDeckController.
    /// </summary>
    [RequireComponent(typeof(SplineContainer))]
    [RequireComponent(typeof(RectTransform))]
    public class CardHandSplineVisual : MonoBehaviour
    {
        [Header("Controller & Prefab Bindings")]
        [Tooltip("The combat deck controller managing the logic hand, draw, and discard piles.")]
        [SerializeField] private PlayerDeckController deckController;

        [Tooltip("Prefab for card views instantiated in hand.")]
        [SerializeField] private CardVisualUI cardPrefab;

        [Tooltip("Parent transform for spawned cards. Defaults to this transform if unassigned.")]
        [SerializeField] private RectTransform cardContainer;

        [Tooltip("Optional anchor representing the Draw Pile (cards fly from here when drawn).")]
        [SerializeField] private RectTransform drawPileAnchor;

        [Header("Spline Spread Settings")]
        [Tooltip("Maximum portion of the spline curve [0..1] occupied when the hand is full.")]
        [Range(0.2f, 1f)]
        [SerializeField] private float maxSplineSpan = 0.85f;

        [Tooltip("Normalized spacing per card along the spline.")]
        [Range(0.04f, 0.35f)]
        [SerializeField] private float cardSpacingT = 0.16f;

        [Tooltip("Center point along the spline curve where cards radiate outward.")]
        [Range(0f, 1f)]
        [SerializeField] private float splineCenterOffset = 0.5f;

        [Tooltip("Multiplier for the tangent tilt angle evaluated from the spline.")]
        [SerializeField] private float rotationMultiplier = 1.15f;

        [Header("Hover Interaction Settings")]
        [Tooltip("Vertical height in pixels a hovered card lifts above its spline position.")]
        [SerializeField] private float hoverLiftY = 90f;

        [Tooltip("Scale multiplier for a hovered card.")]
        [SerializeField] private float hoverScale = 1.18f;

        [Tooltip("Whether the hovered card straightens upright (0 degrees) for easy reading.")]
        [SerializeField] private bool straightenOnHover = true;

        [Tooltip("How much adjacent cards along the spline separate away from the hovered card.")]
        [Range(0f, 0.1f)]
        [SerializeField] private float hoverNeighborSeparationT = 0.035f;

        public enum DragTargetingOption
        {
            DirectDropOnTargetOnly, // Must drag card directly onto an entity (Player or Boss)
            SmartDropOrAutoTarget   // Dropping on entity targets it; dropping in play area auto-targets
        }

        [Header("Drag Targeting Settings")]
        [Tooltip("DirectDropOnTargetOnly requires dropping on a target. SmartDropOrAutoTarget auto-targets if dropped in play area.")]
        [SerializeField] private DragTargetingOption targetingOption = DragTargetingOption.DirectDropOnTargetOnly;

        [Tooltip("Local Y threshold above rest position required to trigger card play.")]
        [SerializeField] private float playThresholdY = 160f;

        [Header("Animation Timings")]
        [SerializeField] private float drawAnimationDuration = 0.45f;
        [SerializeField] private float reorderDuration = 0.25f;
        [SerializeField] private float playAnimationDuration = 0.35f;
        [SerializeField] private Ease fanEase = Ease.OutCubic;
        [SerializeField] private Ease drawEase = Ease.OutBack;

        [Header("Drag Sway Settings")]
        [SerializeField] private CardDragSway dragSway = new CardDragSway();

        // Runtime State
        private SplineContainer _splineContainer;
        private RectTransform _rectTransform;
        private readonly List<CardVisualUI> _spawnedCards = new List<CardVisualUI>();
        private readonly HashSet<CardVisualUI> _newlySpawnedCards = new HashSet<CardVisualUI>();

        private CardVisualUI _hoveredCard = null;
        private CardVisualUI _draggedCard = null;
        private CombatTargetReceiver _hoveredTargetReceiver = null;
        private Vector2 _dragStartLocalPos;

        public IReadOnlyList<CardVisualUI> SpawnedCards => _spawnedCards;
        public CardVisualUI HoveredCard => _hoveredCard;
        public CardVisualUI DraggedCard => _draggedCard;

        private void Awake()
        {
            _splineContainer = GetComponent<SplineContainer>();
            _rectTransform = GetComponent<RectTransform>();

            if (cardContainer == null)
            {
                cardContainer = _rectTransform;
            }

            EnsureDefaultSplineKnots();
        }

        private void Start()
        {
            if (deckController == null)
            {
                deckController = FindFirstObjectByType<PlayerDeckController>();
            }

            if (deckController != null)
            {
                HookDeckEvents();
                HookPlayerEvents();
                SyncWithCurrentHand();
            }
            else
            {
                Debug.LogWarning("[CardHandSplineVisual] No PlayerDeckController assigned or found in scene.");
            }
        }

        private CanvasGroup _handCanvasGroup;

        private void Update()
        {
            if (deckController == null)
            {
                deckController = FindFirstObjectByType<PlayerDeckController>();
                if (deckController != null)
                {
                    HookDeckEvents();
                    HookPlayerEvents();
                    SyncWithCurrentHand();
                }
            }

            if (deckController != null && deckController.Hand != null && deckController.Hand.Count > 0 && _spawnedCards.Count == 0)
            {
                HandleHandUpdated();
            }

            // Auto-hide combat hand when full-screen Views or Map are active
            bool hasActiveScreenView = false;
            var uiMgr = Game.Presentation.UI.ViewSystem.UIViewManager.Instance;
            if (uiMgr != null && uiMgr.HasActiveScreen)
            {
                hasActiveScreenView = true;
            }
            if (Game.Core.Map.MapSelectionUI.Instance != null && Game.Core.Map.MapSelectionUI.Instance.IsMapOpen)
            {
                hasActiveScreenView = true;
            }

            if (_handCanvasGroup == null)
            {
                _handCanvasGroup = GetComponent<CanvasGroup>();
                if (_handCanvasGroup == null) _handCanvasGroup = gameObject.AddComponent<CanvasGroup>();
            }

            float targetAlpha = hasActiveScreenView ? 0f : 1f;
            if (Mathf.Abs(_handCanvasGroup.alpha - targetAlpha) > 0.01f)
            {
                _handCanvasGroup.alpha = targetAlpha;
                _handCanvasGroup.blocksRaycasts = !hasActiveScreenView;
                _handCanvasGroup.interactable = !hasActiveScreenView;
            }
        }

        private void LateUpdate()
        {
            if (_draggedCard != null)
            {
                float angle = dragSway.Step(_draggedCard.RectTransform.localPosition, Time.deltaTime);
                _draggedCard.RectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        private void OnDestroy()
        {
            UnhookDeckEvents();
            UnhookPlayerEvents();
        }

        #region Event Hooking

        private void HookDeckEvents()
        {
            if (deckController == null) return;

            deckController.OnCardDrawn += HandleCardDrawn;
            deckController.OnCardPlayed += HandleCardPlayed;
            deckController.OnCardDiscarded += HandleCardDiscarded;
            deckController.OnHandUpdated += HandleHandUpdated;
        }

        private void UnhookDeckEvents()
        {
            if (deckController == null) return;

            deckController.OnCardDrawn -= HandleCardDrawn;
            deckController.OnCardPlayed -= HandleCardPlayed;
            deckController.OnCardDiscarded -= HandleCardDiscarded;
            deckController.OnHandUpdated -= HandleHandUpdated;
        }

        private void HookPlayerEvents()
        {
            var playerEntity = (deckController != null ? deckController.CombatEntity : null) as CombatEntityBase
                               ?? FindFirstObjectByType<PlayerCombatEntity>();
            if (playerEntity != null)
            {
                playerEntity.OnDeath += HandlePlayerDefeated;
                playerEntity.OnHealthChanged += HandlePlayerHealthChanged;
            }

            if (Game.Gameplay.Combat.EnemyWaveManager.Instance != null)
            {
                Game.Gameplay.Combat.EnemyWaveManager.Instance.OnAllEnemiesDefeated += HandleAllEnemiesDefeated;
            }

            var boss = FindFirstObjectByType<Game.Gameplay.Combat.Entities.BossCombatEntity>();
            if (boss != null)
            {
                boss.OnDeath += HandleAllEnemiesDefeated;
            }
        }

        private void UnhookPlayerEvents()
        {
            var playerEntity = (deckController != null ? deckController.CombatEntity : null) as CombatEntityBase
                               ?? FindFirstObjectByType<PlayerCombatEntity>();
            if (playerEntity != null)
            {
                playerEntity.OnDeath -= HandlePlayerDefeated;
                playerEntity.OnHealthChanged -= HandlePlayerHealthChanged;
            }

            if (Game.Gameplay.Combat.EnemyWaveManager.Instance != null)
            {
                Game.Gameplay.Combat.EnemyWaveManager.Instance.OnAllEnemiesDefeated -= HandleAllEnemiesDefeated;
            }

            var boss = FindFirstObjectByType<Game.Gameplay.Combat.Entities.BossCombatEntity>();
            if (boss != null)
            {
                boss.OnDeath -= HandleAllEnemiesDefeated;
            }
        }

        private void HandleAllEnemiesDefeated()
        {
            UpdateAllCardsVisualState(forceUpdate: true);
        }

        private void HandlePlayerDefeated()
        {
            UpdateAllCardsVisualState(forceUpdate: true);
        }

        private void HandlePlayerHealthChanged(int currentHp, int maxHp)
        {
            if (currentHp <= 0)
            {
                UpdateAllCardsVisualState(forceUpdate: true);
            }
        }

        public void UpdateAllCardsVisualState(bool forceUpdate = false)
        {
            for (int i = 0; i < _spawnedCards.Count; i++)
            {
                if (_spawnedCards[i] != null)
                {
                    _spawnedCards[i].UpdateVisualState(forceUpdate);
                }
            }
        }

        #endregion

        #region Spline Configuration

        /// <summary>
        /// Guarantees that the SplineContainer has at least one valid curve with 3 knots
        /// forming a smooth ergonomic arc at the bottom of the screen.
        /// </summary>
        [ContextMenu("Reset to Default Arc Spline")]
        public void EnsureDefaultSplineKnots()
        {
            if (_splineContainer == null)
            {
                _splineContainer = GetComponent<SplineContainer>();
            }

            if (_splineContainer == null) return;

            // Ensure container has at least one spline
            if (_splineContainer.Splines == null || _splineContainer.Splines.Count == 0)
            {
                var newSplines = new Spline[] { new Spline() };
                _splineContainer.Splines = newSplines;
            }

            var spline = _splineContainer.Splines[0];
            if (spline.Count < 2)
            {
                spline.Clear();

                // 3 knots defining a natural card fan curve across 900px width:
                // Knot 0: Left end dipping slightly down
                var knot0 = new BezierKnot(
                    position: new float3(-450f, -40f, 0f),
                    tangentIn: new float3(-120f, -25f, 0f),
                    tangentOut: new float3(150f, 35f, 0f)
                );

                // Knot 1: Center apex crowning slightly up
                var knot1 = new BezierKnot(
                    position: new float3(0f, 30f, 0f),
                    tangentIn: new float3(-160f, 0f, 0f),
                    tangentOut: new float3(160f, 0f, 0f)
                );

                // Knot 2: Right end dipping slightly down
                var knot2 = new BezierKnot(
                    position: new float3(450f, -40f, 0f),
                    tangentIn: new float3(-150f, 35f, 0f),
                    tangentOut: new float3(120f, -25f, 0f)
                );

                spline.Add(knot0);
                spline.Add(knot1);
                spline.Add(knot2);

                Debug.Log("[CardHandSplineVisual] Initialized default 3-knot ergonomic arc on SplineContainer.");
            }
        }

        #endregion

        #region Deck Event Handlers

        private void SyncWithCurrentHand()
        {
            ClearAllSpawnedCards();

            if (deckController != null && deckController.Hand != null)
            {
                for (int i = 0; i < deckController.Hand.Count; i++)
                {
                    SpawnCardVisual(deckController.Hand[i], immediate: true);
                }
                UpdateCardLayout(immediate: true);
            }
        }

        private void HandleCardDrawn(RuntimeCard card)
        {
            if (card == null) return;
            SpawnCardVisual(card, immediate: false);
            UpdateCardLayout(immediate: false);
        }

        private void HandleCardPlayed(RuntimeCard card, EffectContext ctx)
        {
            if (card == null) return;

            var cardView = FindCardView(card);
            if (cardView != null)
            {
                _spawnedCards.Remove(cardView);
                if (_hoveredCard == cardView) _hoveredCard = null;
                if (_draggedCard == cardView) _draggedCard = null;

                Vector3 targetFlyPos = cardView.transform.localPosition + new Vector3(0f, 400f, 0f);
                cardView.AnimatePlay(targetFlyPos, playAnimationDuration, () =>
                {
                    if (cardView != null && cardView.gameObject != null)
                    {
                        Destroy(cardView.gameObject);
                    }
                });

                UpdateCardLayout(immediate: false);
            }
        }

        private void HandleCardDiscarded(RuntimeCard card)
        {
            if (card == null) return;

            var cardView = FindCardView(card);
            if (cardView != null)
            {
                _spawnedCards.Remove(cardView);
                if (_hoveredCard == cardView) _hoveredCard = null;
                if (_draggedCard == cardView) _draggedCard = null;

                Vector3 targetDiscardPos = cardView.transform.localPosition + new Vector3(0f, -150f, 0f);

                cardView.AnimateDiscard(targetDiscardPos, playAnimationDuration, () =>
                {
                    if (cardView != null && cardView.gameObject != null)
                    {
                        Destroy(cardView.gameObject);
                    }
                });

                UpdateCardLayout(immediate: false);
            }
        }

        private void HandleHandUpdated()
        {
            bool handChanged = false;
            if (deckController != null && deckController.Hand != null)
            {
                // 1. Dọn dẹp các CardVisualUI không còn nằm trong Hand (ví dụ sau khi Reconcile với Server)
                for (int i = _spawnedCards.Count - 1; i >= 0; i--)
                {
                    var view = _spawnedCards[i];
                    if (view == null)
                    {
                        _spawnedCards.RemoveAt(i);
                        handChanged = true;
                        continue;
                    }

                    bool stillInHand = false;
                    for (int h = 0; h < deckController.Hand.Count; h++)
                    {
                        if (deckController.Hand[h] == view.RuntimeCard)
                        {
                            stillInHand = true;
                            break;
                        }
                    }

                    if (!stillInHand)
                    {
                        if (_hoveredCard == view) _hoveredCard = null;
                        if (_draggedCard == view) _draggedCard = null;
                        _newlySpawnedCards.Remove(view);
                        _spawnedCards.RemoveAt(i);
                        if (view.gameObject != null)
                        {
                            Destroy(view.gameObject);
                        }
                        handChanged = true;
                    }
                }

                // 2. Spawn các lá bài mới chưa có CardVisualUI trên màn hình
                for (int i = 0; i < deckController.Hand.Count; i++)
                {
                    var handCard = deckController.Hand[i];
                    if (handCard != null && FindCardView(handCard) == null)
                    {
                        SpawnCardVisual(handCard, immediate: false);
                        handChanged = true;
                    }
                }
            }

            if (handChanged)
            {
                UpdateCardLayout(immediate: false);
            }

            // Update cooldown and ready status on all active cards
            for (int i = 0; i < _spawnedCards.Count; i++)
            {
                if (_spawnedCards[i] != null)
                {
                    _spawnedCards[i].UpdateVisualState();
                }
            }
        }

        #endregion

        #region Spawning & Layout Along Spline

        private CardVisualUI SpawnCardVisual(RuntimeCard card, bool immediate)
        {
            if (cardPrefab == null)
            {
                Debug.LogError("[CardHandSplineVisual] Cannot spawn card: cardPrefab is not assigned!");
                return null;
            }

            var cardView = Instantiate(cardPrefab, cardContainer);
            cardView.Initialize(card, this);

            if (immediate)
            {
                _spawnedCards.Add(cardView);
            }
            else
            {
                // Start from draw pile anchor or off-screen bottom right
                Vector3 startPos = drawPileAnchor != null
                    ? cardContainer.InverseTransformPoint(drawPileAnchor.position)
                    : new Vector3(650f, -250f, 0f);

                cardView.transform.localPosition = startPos;
                cardView.transform.localRotation = Quaternion.Euler(0f, 0f, -25f);
                cardView.transform.localScale = Vector3.one * 0.5f;

                _spawnedCards.Add(cardView);
                _newlySpawnedCards.Add(cardView);
            }

            return cardView;
        }

        /// <summary>
        /// Recalculates and animates all cards along the SplineContainer.
        /// </summary>
        public void UpdateCardLayout(bool immediate = false)
        {
            if (_splineContainer == null || _splineContainer.Splines == null || _splineContainer.Splines.Count == 0)
            {
                return;
            }

            var spline = _splineContainer.Splines[0];
            int count = _spawnedCards.Count;
            if (count == 0) return;

            // Calculate total spline span based on card count
            float span = Mathf.Min(maxSplineSpan, (count - 1) * cardSpacingT);
            float step = (count > 1) ? (span / (count - 1)) : 0f;
            float startT = splineCenterOffset - (span * 0.5f);

            int hoveredIndex = _hoveredCard != null ? _spawnedCards.IndexOf(_hoveredCard) : -1;

            for (int i = 0; i < count; i++)
            {
                var cardView = _spawnedCards[i];
                if (cardView == null) continue;

                // Skip layout animation for the card currently being dragged by pointer
                if (cardView == _draggedCard) continue;

                // Base normalized ratio along spline
                float t = (count <= 1) ? splineCenterOffset : (startT + i * step);

                // Apply neighbor separation if another card is hovered
                if (hoveredIndex >= 0 && cardView != _hoveredCard && _draggedCard == null)
                {
                    float dir = (i < hoveredIndex) ? -1f : 1f;
                    int dist = Mathf.Abs(i - hoveredIndex);
                    float push = (dist == 1) ? hoverNeighborSeparationT : (hoverNeighborSeparationT * 0.35f);
                    t += dir * push;
                }

                t = Mathf.Clamp01(t);

                // Evaluate position and tangent along the Unity Spline
                SplineUtility.Evaluate(spline, t, out float3 localPoint, out float3 tangent, out float3 _);

                Vector3 targetPos = new Vector3(localPoint.x, localPoint.y, 0f);

                // Calculate tilt angle from tangent in 2D XY plane
                float angle = Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg * rotationMultiplier;
                Quaternion targetRot = Quaternion.Euler(0f, 0f, angle);
                Vector3 targetScale = Vector3.one;

                // Apply Hover offset & un-tilt
                if (cardView == _hoveredCard && _draggedCard == null)
                {
                    targetPos += new Vector3(0f, hoverLiftY, 0f);
                    targetScale = Vector3.one * hoverScale;

                    if (straightenOnHover)
                    {
                        targetRot = Quaternion.identity;
                    }

                    // Hovered card renders above all others
                    cardView.transform.SetAsLastSibling();
                }
                else
                {
                    // Natural left-to-right sorting order
                    if (_hoveredCard == null && _draggedCard == null)
                    {
                        cardView.transform.SetSiblingIndex(i);
                    }
                }

                float duration = immediate ? 0f : (cardView.IsHovered ? 0.15f : (_newlySpawnedCards.Contains(cardView) ? drawAnimationDuration : reorderDuration));
                Ease ease = immediate ? Ease.Linear : (_newlySpawnedCards.Contains(cardView) ? drawEase : fanEase);

                if (immediate)
                {
                    cardView.KillTransformTweens();
                    cardView.transform.localPosition = targetPos;
                    cardView.transform.localRotation = targetRot;
                    cardView.transform.localScale = targetScale;
                }
                else
                {
                    cardView.AnimateTo(targetPos, targetRot, targetScale, duration, ease);
                }
            }

            _newlySpawnedCards.Clear();
        }

        #endregion

        #region Card Pointer Interactions

        /// <summary>
        /// Returns true if the player is alive and can play cards.
        /// </summary>
        public bool CanPlayerAct()
        {
            ICombatEntity entity = deckController != null ? deckController.CombatEntity : null;
            if (entity != null && (!(entity is UnityEngine.Object uo) || uo != null))
            {
                if (!entity.IsAlive) return false;
            }
            else
            {
                var player = FindFirstObjectByType<PlayerCombatEntity>();
                if (player != null && !player.IsAlive) return false;
            }

            // Chặn đánh bài khi mọi entity enemy đã chết
            if (!Game.Gameplay.Combat.EnemyWaveManager.HasLivingEnemyInScene())
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// Displays top screen feedback when user tries to act while dead or combat ended.
        /// </summary>
        public void NotifyPlayerDefeated()
        {
            if (InvalidTargetBannerUI.Instance != null)
            {
                if (!Game.Gameplay.Combat.EnemyWaveManager.HasLivingEnemyInScene())
                {
                    InvalidTargetBannerUI.Instance.Show("All enemies defeated! Combat ended.");
                }
                else
                {
                    InvalidTargetBannerUI.Instance.Show("You are defeated! Cannot play cards.");
                }
            }
        }

        public void OnCardPointerEnter(CardVisualUI card)
        {
            if (_draggedCard != null) return;

            _hoveredCard = card;
            UpdateCardLayout(immediate: false);
        }

        public void OnCardPointerExit(CardVisualUI card)
        {
            if (_draggedCard != null) return;

            if (_hoveredCard == card)
            {
                _hoveredCard = null;
                UpdateCardLayout(immediate: false);
            }
        }

        public void OnCardBeginDrag(CardVisualUI card, PointerEventData eventData)
        {
            if (card == null || card.RuntimeCard == null || !card.RuntimeCard.IsReady)
            {
                return;
            }

            // Block drag if player is dead
            ICombatEntity casterCheck = deckController != null ? deckController.CombatEntity : null;
            if (casterCheck is UnityEngine.Object uoCaster0 && uoCaster0 == null) casterCheck = null;
            if (casterCheck != null && !casterCheck.IsAlive)
            {
                card.PlayCooldownLockShake();
                if (InvalidTargetBannerUI.Instance != null)
                {
                    InvalidTargetBannerUI.Instance.Show("You are defeated! Cannot play cards.");
                }
                return;
            }

            _draggedCard = card;
            _hoveredCard = null;

            card.KillTransformTweens();
            card.transform.SetAsLastSibling();
            card.transform.DOScale(Vector3.one * 1.1f, 0.15f);

            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                cardContainer,
                eventData.position,
                eventData.pressEventCamera,
                out Vector2 localPoint);

            _dragStartLocalPos = localPoint;
            dragSway.Begin(card.RectTransform.localPosition, card.RectTransform.localEulerAngles.z);
        }

        public void OnCardDrag(CardVisualUI card, PointerEventData eventData)
        {
            if (_draggedCard != card) return;

            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                cardContainer,
                eventData.position,
                eventData.pressEventCamera,
                out Vector2 localPoint);

            card.RectTransform.localPosition = localPoint;

            // 2D World Raycasting to detect hovered combat entities (Player, Boss)
            Ray ray = Camera.main != null ? Camera.main.ScreenPointToRay(eventData.position) : default;
            RaycastHit2D hit = Physics2D.GetRayIntersection(ray);
            CombatTargetReceiver targetReceiver = (hit.collider != null) ? hit.collider.GetComponentInParent<CombatTargetReceiver>() : null;

            if (targetReceiver != _hoveredTargetReceiver)
            {
                if (_hoveredTargetReceiver != null)
                {
                    _hoveredTargetReceiver.SetHighlight(TargetHighlightState.None);
                }
                _hoveredTargetReceiver = targetReceiver;
            }

            if (_hoveredTargetReceiver != null && _hoveredTargetReceiver.CombatEntity != null)
            {
                var receiverEntity = _hoveredTargetReceiver.CombatEntity;
                if (receiverEntity is UnityEngine.Object uoRec && uoRec == null) receiverEntity = null;

                if (receiverEntity != null)
                {
                    ICombatEntity casterCheck = deckController != null ? deckController.CombatEntity : null;
                    if (casterCheck is UnityEngine.Object uoCas && uoCas == null) casterCheck = null;

                    var validation = TargetValidationHelper.Validate(
                        card.RuntimeCard.Data,
                        casterCheck,
                        receiverEntity);

                    _hoveredTargetReceiver.SetHighlight(validation.IsValid ? TargetHighlightState.ValidHover : TargetHighlightState.InvalidHover);
                }
            }
        }

        public void OnCardEndDrag(CardVisualUI card, PointerEventData eventData)
        {
            if (_draggedCard != card) return;

            _draggedCard = null;

            // Clear target highlight
            CombatTargetReceiver droppedReceiver = _hoveredTargetReceiver;
            if (_hoveredTargetReceiver != null)
            {
                _hoveredTargetReceiver.SetHighlight(TargetHighlightState.None);
                _hoveredTargetReceiver = null;
            }

            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                cardContainer,
                eventData.position,
                eventData.pressEventCamera,
                out Vector2 localPoint);

            bool canPlay = deckController != null && deckController.CanPlayCard(card.RuntimeCard);
            if (!canPlay)
            {
                UpdateCardLayout(immediate: false);
                return;
            }

            ICombatEntity caster = deckController != null ? deckController.CombatEntity : null;
            if (caster is UnityEngine.Object uoCaster && uoCaster == null) caster = null;
            if (caster != null && !caster.IsAlive)
            {
                card.PlayCooldownLockShake();
                if (InvalidTargetBannerUI.Instance != null)
                {
                    InvalidTargetBannerUI.Instance.Show("You are defeated! Cannot play cards.");
                }
                UpdateCardLayout(immediate: false);
                return;
            }

            // Case 1: Dropped onto a World Combat Entity
            if (droppedReceiver != null && droppedReceiver.CombatEntity != null)
            {
                var receiverEntity = droppedReceiver.CombatEntity;
                if (receiverEntity is UnityEngine.Object uoRec && uoRec == null) receiverEntity = null;
                if (receiverEntity != null)
                {
                    var validation = TargetValidationHelper.Validate(card.RuntimeCard.Data, caster, receiverEntity);
                    if (!validation.IsValid)
                    {
                        if (InvalidTargetBannerUI.Instance != null)
                        {
                            InvalidTargetBannerUI.Instance.Show(validation.FailureReason);
                        }
                        UpdateCardLayout(immediate: false);
                        return;
                    }

                    // Target is valid! Play card
                    deckController.TryPlayCard(card.RuntimeCard, target: receiverEntity);
                    return;
                }
            }

            // Case 2: Dropped into play area without target
            bool aboveThreshold = localPoint.y >= playThresholdY;
            if (aboveThreshold)
            {
                if (card.RuntimeCard.Data.TargetType == TargetType.Self)
                {
                    deckController.TryPlayCard(card.RuntimeCard, target: caster);
                    return;
                }

                // Luôn hỗ trợ auto-target hoặc fallback mượt mà cho WaveCombat / Boss
                ICombatEntity autoTarget = ResolveDefaultTarget(card.RuntimeCard.Data, caster);
                if (autoTarget != null)
                {
                    var validation = TargetValidationHelper.Validate(card.RuntimeCard.Data, caster, autoTarget);
                    if (validation.IsValid)
                    {
                        deckController.TryPlayCard(card.RuntimeCard, target: autoTarget);
                        return;
                    }
                }

                if (targetingOption != DragTargetingOption.SmartDropOrAutoTarget)
                {
                    if (InvalidTargetBannerUI.Instance != null)
                    {
                        InvalidTargetBannerUI.Instance.Show("Drag onto a target (Player or Enemy) to cast!");
                    }
                }
            }

            // Snap back to spline slot
            UpdateCardLayout(immediate: false);
        }

        public void OnCardClicked(CardVisualUI card)
        {
            if (card == null || card.RuntimeCard == null || !card.RuntimeCard.IsReady) return;

            ICombatEntity caster = deckController != null ? deckController.CombatEntity : null;
            if (caster is UnityEngine.Object uoCaster && uoCaster == null) caster = null;

            if (caster != null && !caster.IsAlive)
            {
                card.PlayCooldownLockShake();
                if (InvalidTargetBannerUI.Instance != null)
                {
                    InvalidTargetBannerUI.Instance.Show("You are defeated! Cannot play cards.");
                }
                return;
            }

            if (deckController != null && deckController.CanPlayCard(card.RuntimeCard))
            {
                ICombatEntity target = ResolveDefaultTarget(card.RuntimeCard.Data, caster);
                if (target == null && (card.RuntimeCard.Data.TargetType == TargetType.SingleEnemy || card.RuntimeCard.Data.TargetType == TargetType.SingleAlly))
                {
                    card.PlayCooldownLockShake();
                    if (InvalidTargetBannerUI.Instance != null)
                    {
                        InvalidTargetBannerUI.Instance.Show("No living target available!");
                    }
                    return;
                }
                if (target != null && !target.IsAlive)
                {
                    card.PlayCooldownLockShake();
                    if (InvalidTargetBannerUI.Instance != null)
                    {
                        InvalidTargetBannerUI.Instance.Show("Target is already defeated!");
                    }
                    return;
                }
                deckController.TryPlayCard(card.RuntimeCard, target: target);
            }
        }

        private ICombatEntity ResolveDefaultTarget(CardDataSO card, ICombatEntity caster)
        {
            if (card == null) return null;

            bool isHelpful = (card.TargetType == TargetType.SingleAlly) || (card.TargetType == TargetType.Self);
            if (!isHelpful && card.Effects != null)
            {
                for (int i = 0; i < card.Effects.Count; i++)
                {
                    var eff = card.Effects[i];
                    if (eff is Game.Core.Cards.Effects.HealEffectSO || eff is Game.Core.Cards.Effects.ShieldEffectSO)
                    {
                        isHelpful = true;
                        break;
                    }
                }
            }

            if (isHelpful)
            {
                if (caster != null && (!(caster is UnityEngine.Object uoCaster) || uoCaster != null))
                {
                    return caster;
                }
                return FindFirstObjectByType<PlayerCombatEntity>();
            }

            var boss = FindFirstObjectByType<BossCombatEntity>();
            if (boss != null && boss.IsAlive)
            {
                return boss;
            }

            // Fallback: Tìm quái còn sống từ EnemyWaveManager hoặc trong Scene
            if (Game.Gameplay.Combat.EnemyWaveManager.Instance != null && Game.Gameplay.Combat.EnemyWaveManager.Instance.ActiveEnemies.Count > 0)
            {
                var enemies = Game.Gameplay.Combat.EnemyWaveManager.Instance.ActiveEnemies;
                for (int i = 0; i < enemies.Count; i++)
                {
                    if (enemies[i] != null && enemies[i].IsAlive) return enemies[i];
                }
            }

            var allEnemies = FindObjectsByType<EnemyCombatEntity>(FindObjectsSortMode.None);
            for (int i = 0; i < allEnemies.Length; i++)
            {
                if (allEnemies[i] != null && allEnemies[i].IsAlive) return allEnemies[i];
            }

            return null;
        }

        #endregion

        #region Helpers

        private CardVisualUI FindCardView(RuntimeCard card)
        {
            for (int i = 0; i < _spawnedCards.Count; i++)
            {
                if (_spawnedCards[i] != null && _spawnedCards[i].RuntimeCard == card)
                {
                    return _spawnedCards[i];
                }
            }
            return null;
        }

        private void ClearAllSpawnedCards()
        {
            for (int i = 0; i < _spawnedCards.Count; i++)
            {
                if (_spawnedCards[i] != null && _spawnedCards[i].gameObject != null)
                {
                    Destroy(_spawnedCards[i].gameObject);
                }
            }
            _spawnedCards.Clear();
            _hoveredCard = null;
            _draggedCard = null;
        }

        #endregion
    }
}
