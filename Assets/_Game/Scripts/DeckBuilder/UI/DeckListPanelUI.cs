using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using Game.Core.Cards;

namespace Game.DeckBuilder.UI
{
    public enum DropZoneVisualState
    {
        Hidden = 0,
        ReadyForAdd = 1,
        AddValid = 2,
        AddInvalid = 3,
        RemovePending = 4
    }

    /// <summary>
    /// Window showing the cards currently in the deck, copy counts, allowed leader colors, and composition stats.
    /// Acts as the drop target for adding cards from the pool and tracks drag-out gestures to remove copies.
    /// </summary>
    public class DeckListPanelUI : MonoBehaviour
    {
        [Header("Bindings")]
        [SerializeField] private Transform entriesContainer;
        [SerializeField] private DeckListEntryUI entryPrefab;
        [SerializeField] private TextMeshProUGUI deckCountText;
        [SerializeField] private Image progressFillImage;
        [SerializeField] private TextMeshProUGUI allowedColorsText;
        [SerializeField] private TextMeshProUGUI statsSummaryText;
        [SerializeField] private GameObject emptyDeckHint;
        [SerializeField] private TextMeshProUGUI emptyDeckHintText;

        [Header("Drag & Drop")]
        [SerializeField] private RectTransform dropAreaRect;
        [SerializeField] private Image dropHighlightOverlay;
        [SerializeField] private GameObject dropPromptBanner;
        [SerializeField] private TextMeshProUGUI dropPromptText;

        private readonly List<DeckListEntryUI> _entryPool = new List<DeckListEntryUI>();
        private readonly List<Image> _dropBorderEdges = new List<Image>(4);
        private DeckBuilderModel _model;

        public bool SuppressHover { get; set; }
        public bool IsReadOnly { get; set; } = false;

        public event Action<CardDataSO> OnAddCopyRequested;
        public event Action<CardDataSO> OnRemoveCopyRequested;
        public event Action<CardDataSO> OnCardHovered;
        public event Action<CardDataSO> OnCardUnhovered;
        public event Action<DeckListEntryUI, PointerEventData> OnEntryDragStarted;
        public event Action<DeckListEntryUI, PointerEventData> OnEntryDragging;
        public event Action<DeckListEntryUI, PointerEventData> OnEntryDragEnded;

        private void Awake()
        {
            if (dropAreaRect == null)
            {
                dropAreaRect = GetComponent<RectTransform>();
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _entryPool.Count; i++)
            {
                if (_entryPool[i] != null)
                {
                    _entryPool[i].OnAddClicked -= HandleAddClicked;
                    _entryPool[i].OnRemoveClicked -= HandleRemoveClicked;
                    _entryPool[i].OnHovered -= HandleCardHovered;
                    _entryPool[i].OnUnhovered -= HandleCardUnhovered;
                    _entryPool[i].OnDragStarted -= HandleEntryDragStarted;
                    _entryPool[i].OnDragging -= HandleEntryDragging;
                    _entryPool[i].OnDragEnded -= HandleEntryDragEnded;
                    Destroy(_entryPool[i].gameObject);
                }
            }
            _entryPool.Clear();
        }

        public void Initialize(DeckBuilderModel model)
        {
            _model = model;
            EnsureDropOverlayVisuals();
            SetDropZoneVisual(DropZoneVisualState.Hidden);
            RefreshView();
        }

        public bool IsScreenPointInsideDropArea(Vector2 screenPosition, Camera uiCamera)
        {
            RectTransform targetRect = dropAreaRect != null ? dropAreaRect : GetComponent<RectTransform>();
            if (targetRect == null) return false;
            return RectTransformUtility.RectangleContainsScreenPoint(targetRect, screenPosition, uiCamera);
        }

        public void SetDropZoneVisual(DropZoneVisualState state, string message = null)
        {
            EnsureDropOverlayVisuals();
            if (dropHighlightOverlay == null) return;

            if (state == DropZoneVisualState.Hidden)
            {
                dropHighlightOverlay.gameObject.SetActive(false);
                if (dropPromptBanner != null) dropPromptBanner.SetActive(false);
                return;
            }

            dropHighlightOverlay.gameObject.SetActive(true);
            dropHighlightOverlay.transform.SetAsLastSibling();

            Color accentColor;
            float fillAlpha;
            switch (state)
            {
                case DropZoneVisualState.AddValid:
                    accentColor = new Color(0.22f, 0.88f, 0.48f, 1f);
                    fillAlpha = 0.16f;
                    break;
                case DropZoneVisualState.AddInvalid:
                case DropZoneVisualState.RemovePending:
                    accentColor = new Color(0.92f, 0.30f, 0.30f, 1f);
                    fillAlpha = 0.14f;
                    break;
                default: // ReadyForAdd
                    accentColor = new Color(0.32f, 0.68f, 0.98f, 1f);
                    fillAlpha = 0.08f;
                    break;
            }

            dropHighlightOverlay.color = new Color(accentColor.r, accentColor.g, accentColor.b, fillAlpha);
            for (int i = 0; i < _dropBorderEdges.Count; i++)
            {
                if (_dropBorderEdges[i] != null)
                {
                    _dropBorderEdges[i].color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.92f);
                }
            }

            if (dropPromptBanner != null && dropPromptText != null)
            {
                bool showPrompt = !string.IsNullOrEmpty(message);
                dropPromptBanner.SetActive(showPrompt);
                if (showPrompt)
                {
                    dropPromptText.text = message;
                    dropPromptText.color = Color.Lerp(accentColor, Color.white, 0.45f);
                    var bannerImg = dropPromptBanner.GetComponent<Image>();
                    if (bannerImg != null)
                    {
                        bannerImg.color = new Color(accentColor.r * 0.22f, accentColor.g * 0.22f, accentColor.b * 0.22f, 0.94f);
                    }
                }
            }
        }

        public void RefreshView()
        {
            if (_model == null) return;

            int count = _model.CardCount;
            int max = DeckBuilderModel.MaxDeckSize;
            bool complete = _model.IsDeckComplete;

            if (deckCountText != null)
            {
                string colorHex = complete ? "#55FF88" : "#FFD166";
                deckCountText.text = $"<color={colorHex}><b>{count} / {max}</b></color> Cards";
            }

            if (progressFillImage != null)
            {
                progressFillImage.fillAmount = Mathf.Clamp01((float)count / max);
                progressFillImage.color = complete
                    ? new Color(0.28f, 0.85f, 0.45f, 1f)
                    : new Color(0.25f, 0.65f, 0.98f, 1f);
            }

            if (allowedColorsText != null)
            {
                if (_model.Leader != null)
                {
                    string pHex = CardColorUtility.GetElementHex(_model.Leader.PrimaryElement);
                    string sHex = CardColorUtility.GetElementHex(_model.Leader.SecondaryElement);
                    string pName = CardColorUtility.GetElementDisplayName(_model.Leader.PrimaryElement);
                    string sName = CardColorUtility.GetElementDisplayName(_model.Leader.SecondaryElement);
                    allowedColorsText.text = $"Colors: <color={pHex}><b>{pName}</b></color> + <color={sHex}><b>{sName}</b></color> + <color=#B3BFCC>Neutral</color>";
                }
                else
                {
                    allowedColorsText.text = "<color=#FF8888>No Leader Selected</color>";
                }
            }

            if (statsSummaryText != null)
            {
                int atk = _model.GetCountByType(CardType.Attack);
                int skl = _model.GetCountByType(CardType.Skill);
                int pwr = _model.GetCountByType(CardType.Power);
                int smn = _model.GetCountByType(CardType.Summon);
                float avgCd = _model.GetAverageCooldown();
                statsSummaryText.text = $"<color=#FF6B6B>Atk:{atk}</color>  |  <color=#66BBFF>Skl:{skl}</color>  |  <color=#FFD166>Pwr:{pwr}</color>  |  <color=#CC88FF>Smn:{smn}</color>  |  Avg CD: <b>{avgCd:0.0#}s</b>";
            }

            List<DeckEntryGroup> grouped = _model.GetGroupedCardsSorted();

            if (emptyDeckHint != null)
            {
                emptyDeckHint.SetActive(grouped.Count == 0);
            }

            if (emptyDeckHintText != null && grouped.Count == 0)
            {
                emptyDeckHintText.text = _model.HasLeader
                    ? $"Your deck is empty.\n\nClick or drag cards from the Card Database here to add up to {DeckBuilderModel.MaxCopiesPerCard} copies of each card until you reach {DeckBuilderModel.MaxDeckSize} cards."
                    : "No Leader chosen yet.\n\nPick a Leader card from the left window first to choose your deck's 2 colors.";
            }

            if (entriesContainer == null || entryPrefab == null) return;

            EnsurePoolSize(grouped.Count);

            for (int i = 0; i < _entryPool.Count; i++)
            {
                if (i < grouped.Count)
                {
                    var group = grouped[i];
                    bool canAddMore = !IsReadOnly && _model.CanAddCard(group.Card);
                    _entryPool[i].Setup(group.Card, group.Count, DeckBuilderModel.MaxCopiesPerCard, canAddMore, IsReadOnly);
                    _entryPool[i].transform.SetSiblingIndex(i);
                }
                else
                {
                    _entryPool[i].gameObject.SetActive(false);
                }
            }
        }

        private void EnsurePoolSize(int required)
        {
            while (_entryPool.Count < required)
            {
                var entry = Instantiate(entryPrefab, entriesContainer);
                entry.OnAddClicked += HandleAddClicked;
                entry.OnRemoveClicked += HandleRemoveClicked;
                entry.OnHovered += HandleCardHovered;
                entry.OnUnhovered += HandleCardUnhovered;
                entry.OnDragStarted += HandleEntryDragStarted;
                entry.OnDragging += HandleEntryDragging;
                entry.OnDragEnded += HandleEntryDragEnded;
                _entryPool.Add(entry);
            }
        }

        private void EnsureDropOverlayVisuals()
        {
            if (dropHighlightOverlay != null)
            {
                CacheBorderEdgesIfNeeded();
                return;
            }

            Transform existing = transform.Find("DropHighlightOverlay");
            if (existing != null)
            {
                dropHighlightOverlay = existing.GetComponent<Image>();
                if (dropPromptBanner == null)
                {
                    Transform bannerTr = existing.Find("DropPromptBanner");
                    if (bannerTr != null)
                    {
                        dropPromptBanner = bannerTr.gameObject;
                        dropPromptText = bannerTr.GetComponentInChildren<TextMeshProUGUI>(true);
                    }
                }
                CacheBorderEdgesIfNeeded();
                return;
            }

            var overlayObj = new GameObject("DropHighlightOverlay", typeof(RectTransform));
            overlayObj.transform.SetParent(transform, false);
            var rt = overlayObj.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var le = overlayObj.AddComponent<LayoutElement>();
            le.ignoreLayout = true;

            dropHighlightOverlay = overlayObj.AddComponent<Image>();
            dropHighlightOverlay.color = new Color(0.22f, 0.88f, 0.48f, 0.14f);
            dropHighlightOverlay.raycastTarget = false;

            CreateBorderEdge(overlayObj.transform, "EdgeTop", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -3f), Vector2.zero);
            CreateBorderEdge(overlayObj.transform, "EdgeBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 3f));
            CreateBorderEdge(overlayObj.transform, "EdgeLeft", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(3f, 0f));
            CreateBorderEdge(overlayObj.transform, "EdgeRight", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-3f, 0f), Vector2.zero);

            var bannerObj = new GameObject("DropPromptBanner", typeof(RectTransform));
            bannerObj.transform.SetParent(overlayObj.transform, false);
            var bannerRt = bannerObj.GetComponent<RectTransform>();
            bannerRt.anchorMin = new Vector2(0.5f, 0f);
            bannerRt.anchorMax = new Vector2(0.5f, 0f);
            bannerRt.pivot = new Vector2(0.5f, 0f);
            bannerRt.anchoredPosition = new Vector2(0f, 16f);
            bannerRt.sizeDelta = new Vector2(230f, 34f);

            var bannerImg = bannerObj.AddComponent<Image>();
            bannerImg.color = new Color(0.06f, 0.14f, 0.10f, 0.94f);
            bannerImg.raycastTarget = false;

            var textObj = new GameObject("DropPromptText", typeof(RectTransform));
            textObj.transform.SetParent(bannerObj.transform, false);
            var textRt = textObj.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(8f, 2f);
            textRt.offsetMax = new Vector2(-8f, -2f);

            var tmp = textObj.AddComponent<TextMeshProUGUI>();
            if (deckCountText != null && deckCountText.font != null) tmp.font = deckCountText.font;
            tmp.fontSize = 13f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;

            dropPromptBanner = bannerObj;
            dropPromptText = tmp;
            overlayObj.SetActive(false);
        }

        private void CreateBorderEdge(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var edgeObj = new GameObject(name, typeof(RectTransform));
            edgeObj.transform.SetParent(parent, false);
            var rt = edgeObj.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            var img = edgeObj.AddComponent<Image>();
            img.raycastTarget = false;
            _dropBorderEdges.Add(img);
        }

        private void CacheBorderEdgesIfNeeded()
        {
            if (_dropBorderEdges.Count > 0 || dropHighlightOverlay == null) return;
            for (int i = 0; i < dropHighlightOverlay.transform.childCount; i++)
            {
                Transform child = dropHighlightOverlay.transform.GetChild(i);
                if (child.name.StartsWith("Edge", StringComparison.Ordinal))
                {
                    var img = child.GetComponent<Image>();
                    if (img != null) _dropBorderEdges.Add(img);
                }
            }
        }

        private void HandleAddClicked(CardDataSO card) { if (!IsReadOnly) OnAddCopyRequested?.Invoke(card); }
        private void HandleRemoveClicked(CardDataSO card) { if (!IsReadOnly) OnRemoveCopyRequested?.Invoke(card); }
        private void HandleCardHovered(CardDataSO card)
        {
            if (!SuppressHover) OnCardHovered?.Invoke(card);
        }
        private void HandleCardUnhovered(CardDataSO card)
        {
            if (!SuppressHover) OnCardUnhovered?.Invoke(card);
        }
        private void HandleEntryDragStarted(DeckListEntryUI entry, PointerEventData eventData) { if (!IsReadOnly) OnEntryDragStarted?.Invoke(entry, eventData); }
        private void HandleEntryDragging(DeckListEntryUI entry, PointerEventData eventData) { if (!IsReadOnly) OnEntryDragging?.Invoke(entry, eventData); }
        private void HandleEntryDragEnded(DeckListEntryUI entry, PointerEventData eventData) { if (!IsReadOnly) OnEntryDragEnded?.Invoke(entry, eventData); }
    }
}
