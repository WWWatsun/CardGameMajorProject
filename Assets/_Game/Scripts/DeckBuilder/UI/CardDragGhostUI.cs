using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using Game.Core.Cards;
using Game.Shared;

namespace Game.DeckBuilder.UI
{
    public enum GhostActionState
    {
        NeutralPool = 0,
        AddValid = 1,
        AddInvalid = 2,
        NeutralDeck = 3,
        RemoveValid = 4
    }

    /// <summary>
    /// Non-raycast-blocking floating card preview shown under the pointer while dragging cards
    /// between the Card Database and Current Deck panels.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [RequireComponent(typeof(CanvasGroup))]
    public class CardDragGhostUI : MonoBehaviour
    {
        private static readonly Vector2 CardSize = new Vector2(158f, 214f);

        private static readonly Color ColorNeutral = new Color(0.32f, 0.56f, 0.88f, 0.95f);
        private static readonly Color ColorAddValid = new Color(0.18f, 0.82f, 0.45f, 0.98f);
        private static readonly Color ColorInvalidOrRemove = new Color(0.90f, 0.28f, 0.28f, 0.98f);
        private static readonly Color ColorDeckNeutral = new Color(0.88f, 0.72f, 0.28f, 0.95f);

        private RectTransform _rectTransform;
        private CanvasGroup _canvasGroup;
        private DeckBuilderCardThumbnailUI _thumbnailInstance;
        private Image _glowBorder;
        private Image _actionPillBg;
        private TextMeshProUGUI _actionPillText;
        private TextMeshProUGUI _fallbackTitleText;
        private Image _fallbackBg;
        private TMP_FontAsset _font;
        private Tween _scaleTween;
        private Tween _fadeTween;
        private bool _built;
        private readonly CardDragSway _dragSway = new CardDragSway();
        private bool _syncSwayOnNextPosition;

        public RectTransform RectTransform => _rectTransform != null ? _rectTransform : (_rectTransform = GetComponent<RectTransform>());

        public void Initialize(DeckBuilderCardThumbnailUI thumbnailPrefab, TMP_FontAsset fallbackFont = null)
        {
            if (_built) return;
            _built = true;

            _rectTransform = GetComponent<RectTransform>();
            _rectTransform.sizeDelta = CardSize;
            _rectTransform.pivot = new Vector2(0.5f, 0.5f);

            _canvasGroup = GetComponent<CanvasGroup>();
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.interactable = false;

            _font = fallbackFont != null ? fallbackFont : TMP_Settings.defaultFontAsset;

            BuildVisuals(thumbnailPrefab);
            DisableAllRaycasts();
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            KillTweens();
        }

        public void Show(CardDataSO card, int copyCount, int maxCopies, bool isElementAllowed, bool isDeckFull)
        {
            if (card == null) return;

            KillTweens();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            RectTransform.localRotation = Quaternion.identity;
            _dragSway.Reset(0f);
            _syncSwayOnNextPosition = true;

            if (_thumbnailInstance != null)
            {
                _thumbnailInstance.Setup(card);
                _thumbnailInstance.RefreshState(copyCount, maxCopies, isElementAllowed, isDeckFull);
                var thumbGroup = _thumbnailInstance.GetComponent<CanvasGroup>();
                if (thumbGroup != null)
                {
                    thumbGroup.alpha = 1f;
                    thumbGroup.blocksRaycasts = false;
                    thumbGroup.interactable = false;
                }
            }
            else if (_fallbackBg != null && _fallbackTitleText != null)
            {
                _fallbackBg.color = CardColorUtility.GetElementDarkBackground(card.Element);
                _fallbackTitleText.text = card.CardName;
            }

            DisableAllRaycasts();

            _canvasGroup.alpha = 0.96f;
            _rectTransform.localScale = Vector3.one * 0.92f;
            _scaleTween = _rectTransform.DOScale(Vector3.one * 1.06f, 0.12f).SetEase(Ease.OutBack).SetUpdate(true);
        }

        public void SetAnchoredPosition(Vector2 anchoredPosition)
        {
            RectTransform.anchoredPosition = anchoredPosition;
            if (_syncSwayOnNextPosition)
            {
                _dragSway.SyncPosition(anchoredPosition);
                _syncSwayOnNextPosition = false;
            }
        }

        private void LateUpdate()
        {
            if (!gameObject.activeInHierarchy || _syncSwayOnNextPosition) return;

            float angle = _dragSway.Step(RectTransform.anchoredPosition, Time.unscaledDeltaTime);
            RectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        public void SetActionState(GhostActionState state, string badgeLabel)
        {
            Color stateColor = state switch
            {
                GhostActionState.AddValid => ColorAddValid,
                GhostActionState.AddInvalid => ColorInvalidOrRemove,
                GhostActionState.RemoveValid => ColorInvalidOrRemove,
                GhostActionState.NeutralDeck => ColorDeckNeutral,
                _ => ColorNeutral
            };

            if (_glowBorder != null)
            {
                _glowBorder.color = new Color(stateColor.r, stateColor.g, stateColor.b, 0.85f);
            }

            if (_actionPillBg != null)
            {
                _actionPillBg.color = new Color(stateColor.r * 0.35f, stateColor.g * 0.35f, stateColor.b * 0.35f, 0.95f);
            }

            if (_actionPillText != null)
            {
                _actionPillText.text = string.IsNullOrEmpty(badgeLabel) ? string.Empty : badgeLabel;
                _actionPillText.color = Color.Lerp(stateColor, Color.white, 0.55f);
            }

            if (_actionPillBg != null)
            {
                _actionPillBg.gameObject.SetActive(!string.IsNullOrEmpty(badgeLabel));
            }
        }

        public void Hide()
        {
            KillTweens();
            _dragSway.Reset(0f);
            _syncSwayOnNextPosition = false;
            if (_rectTransform != null)
            {
                _rectTransform.localRotation = Quaternion.identity;
            }
            gameObject.SetActive(false);
        }

        private void BuildVisuals(DeckBuilderCardThumbnailUI thumbnailPrefab)
        {
            // Outer glow border behind the card ghost
            var borderObj = new GameObject("GlowBorder", typeof(RectTransform));
            borderObj.transform.SetParent(transform, false);
            var borderRt = borderObj.GetComponent<RectTransform>();
            borderRt.anchorMin = Vector2.zero;
            borderRt.anchorMax = Vector2.one;
            borderRt.offsetMin = new Vector2(-5f, -5f);
            borderRt.offsetMax = new Vector2(5f, 5f);
            _glowBorder = borderObj.AddComponent<Image>();
            _glowBorder.color = ColorNeutral;
            _glowBorder.raycastTarget = false;

            if (thumbnailPrefab != null)
            {
                _thumbnailInstance = Instantiate(thumbnailPrefab, transform);
                _thumbnailInstance.name = "GhostThumbnail";
                var thumbRt = _thumbnailInstance.GetComponent<RectTransform>();
                thumbRt.anchorMin = Vector2.zero;
                thumbRt.anchorMax = Vector2.one;
                thumbRt.offsetMin = Vector2.zero;
                thumbRt.offsetMax = Vector2.zero;
                thumbRt.localScale = Vector3.one;

                if (_font == null)
                {
                    var anyTmp = _thumbnailInstance.GetComponentInChildren<TextMeshProUGUI>(true);
                    if (anyTmp != null) _font = anyTmp.font;
                }
            }
            else
            {
                var fallbackObj = new GameObject("FallbackCard", typeof(RectTransform));
                fallbackObj.transform.SetParent(transform, false);
                var fbRt = fallbackObj.GetComponent<RectTransform>();
                fbRt.anchorMin = Vector2.zero;
                fbRt.anchorMax = Vector2.one;
                fbRt.offsetMin = Vector2.zero;
                fbRt.offsetMax = Vector2.zero;
                _fallbackBg = fallbackObj.AddComponent<Image>();
                _fallbackBg.color = new Color(0.12f, 0.15f, 0.22f, 1f);
                _fallbackBg.raycastTarget = false;

                var titleObj = new GameObject("FallbackTitle", typeof(RectTransform));
                titleObj.transform.SetParent(fallbackObj.transform, false);
                var tRt = titleObj.GetComponent<RectTransform>();
                tRt.anchorMin = new Vector2(0.08f, 0.1f);
                tRt.anchorMax = new Vector2(0.92f, 0.9f);
                tRt.offsetMin = Vector2.zero;
                tRt.offsetMax = Vector2.zero;
                _fallbackTitleText = titleObj.AddComponent<TextMeshProUGUI>();
                if (_font != null) _fallbackTitleText.font = _font;
                _fallbackTitleText.fontSize = 15;
                _fallbackTitleText.fontStyle = FontStyles.Bold;
                _fallbackTitleText.alignment = TextAlignmentOptions.Center;
                _fallbackTitleText.color = Color.white;
                _fallbackTitleText.raycastTarget = false;
            }

            // Action badge pill anchored below the ghost card
            var pillObj = new GameObject("ActionPill", typeof(RectTransform));
            pillObj.transform.SetParent(transform, false);
            var pillRt = pillObj.GetComponent<RectTransform>();
            pillRt.anchorMin = new Vector2(0.5f, 0f);
            pillRt.anchorMax = new Vector2(0.5f, 0f);
            pillRt.pivot = new Vector2(0.5f, 1f);
            pillRt.anchoredPosition = new Vector2(0f, -8f);
            pillRt.sizeDelta = new Vector2(176f, 28f);

            _actionPillBg = pillObj.AddComponent<Image>();
            _actionPillBg.color = new Color(0.08f, 0.11f, 0.16f, 0.95f);
            _actionPillBg.raycastTarget = false;

            var pillTextObj = new GameObject("ActionText", typeof(RectTransform));
            pillTextObj.transform.SetParent(pillObj.transform, false);
            var ptRt = pillTextObj.GetComponent<RectTransform>();
            ptRt.anchorMin = Vector2.zero;
            ptRt.anchorMax = Vector2.one;
            ptRt.offsetMin = new Vector2(6f, 2f);
            ptRt.offsetMax = new Vector2(-6f, -2f);

            _actionPillText = pillTextObj.AddComponent<TextMeshProUGUI>();
            if (_font != null) _actionPillText.font = _font;
            _actionPillText.fontSize = 12f;
            _actionPillText.fontStyle = FontStyles.Bold;
            _actionPillText.alignment = TextAlignmentOptions.Center;
            _actionPillText.textWrappingMode = TextWrappingModes.NoWrap;
            _actionPillText.overflowMode = TextOverflowModes.Ellipsis;
            _actionPillText.raycastTarget = false;
        }

        private void DisableAllRaycasts()
        {
            var graphics = GetComponentsInChildren<Graphic>(true);
            for (int i = 0; i < graphics.Length; i++)
            {
                if (graphics[i] != null)
                {
                    graphics[i].raycastTarget = false;
                }
            }
        }

        private void KillTweens()
        {
            _scaleTween?.Kill();
            _scaleTween = null;
            _fadeTween?.Kill();
            _fadeTween = null;
        }
    }
}
