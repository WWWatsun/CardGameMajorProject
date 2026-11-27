using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using Game.Core.Cards;

namespace Game.DeckBuilder.UI
{
    /// <summary>
    /// Visual card representation of a Leader in the Step 1 Leader Picker panel.
    /// Shows both leader colors, bonus stats, passive, and ultimate skill.
    /// </summary>
    public class LeaderPickerCardUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        [Header("Bindings")]
        [SerializeField] private Image cardBackground;
        [SerializeField] private Image selectionBorder;
        [SerializeField] private Image hoverHighlight;
        [SerializeField] private Image portraitImage;
        [SerializeField] private Image portraitFallbackBg;
        [SerializeField] private Image primaryArtBand;
        [SerializeField] private Image secondaryArtBand;
        [SerializeField] private TextMeshProUGUI portraitInitialsText;
        [SerializeField] private TextMeshProUGUI nameText;
        [SerializeField] private Image primaryElementBadge;
        [SerializeField] private TextMeshProUGUI primaryElementText;
        [SerializeField] private Image secondaryElementBadge;
        [SerializeField] private TextMeshProUGUI secondaryElementText;
        [SerializeField] private TextMeshProUGUI statsText;
        [SerializeField] private TextMeshProUGUI passiveText;
        [SerializeField] private TextMeshProUGUI ultimateText;
        [SerializeField] private Button selectButton;

        private LeaderCardSO _leader;
        private bool _isLocked;

        public LeaderCardSO Leader => _leader;

        public event Action<LeaderCardSO> OnSelected;
        public event Action<LeaderCardSO> OnHovered;
        public event Action<LeaderCardSO> OnUnhovered;

        private void Awake()
        {
            if (selectButton != null)
            {
                selectButton.onClick.AddListener(HandleClicked);
            }

            if (hoverHighlight != null)
            {
                hoverHighlight.gameObject.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (selectButton != null)
            {
                selectButton.onClick.RemoveListener(HandleClicked);
            }
        }

        public void Setup(LeaderCardSO leader, bool isSelected)
        {
            _leader = leader;
            if (_leader == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);

            Color primaryColor = CardColorUtility.GetElementColor(_leader.PrimaryElement);
            Color secondaryColor = CardColorUtility.GetElementColor(_leader.SecondaryElement);

            if (nameText != null)
            {
                nameText.text = _leader.LeaderName;
            }

            // Dual element badges
            SetElementBadge(primaryElementBadge, primaryElementText, _leader.PrimaryElement, primaryColor);
            SetElementBadge(secondaryElementBadge, secondaryElementText, _leader.SecondaryElement, secondaryColor);

            // Portrait or stylized dual-color crest fallback
            if (primaryArtBand != null) primaryArtBand.color = primaryColor;
            if (secondaryArtBand != null) secondaryArtBand.color = secondaryColor;

            if (portraitImage != null)
            {
                if (_leader.LeaderPortrait != null)
                {
                    portraitImage.sprite = _leader.LeaderPortrait;
                    portraitImage.color = Color.white;
                    portraitImage.enabled = true;
                    if (portraitInitialsText != null) portraitInitialsText.gameObject.SetActive(false);
                }
                else
                {
                    portraitImage.enabled = false;
                    if (portraitFallbackBg != null)
                    {
                        portraitFallbackBg.color = CardColorUtility.GetElementDarkBackground(_leader.PrimaryElement);
                    }
                    if (portraitInitialsText != null)
                    {
                        portraitInitialsText.gameObject.SetActive(true);
                        portraitInitialsText.text = GetInitials(_leader.LeaderName);
                        portraitInitialsText.color = Color.Lerp(primaryColor, Color.white, 0.35f);
                    }
                }
            }

            if (statsText != null)
            {
                statsText.text = $"Bonus HP: <color=#55FF88><b>+{_leader.BaseBonusHp}</b></color>   |   CD Speed: <color=#66EEFF><b>{_leader.CooldownRecoveryRate:0.0#}x</b></color>";
            }

            if (passiveText != null)
            {
                if (_leader.PassiveSkill != null)
                {
                    passiveText.text = $"<color=#FFD166><b>Passive — {_leader.PassiveSkill.SkillName}:</b></color>\n{_leader.PassiveSkill.Description}";
                }
                else
                {
                    passiveText.text = "<color=#8899AA>No Passive Skill</color>";
                }
            }

            if (ultimateText != null)
            {
                ultimateText.text = _leader.UltimateAbilityCard != null
                    ? $"<color=#FF9E64><b>Ultimate:</b></color> {_leader.UltimateAbilityCard.CardName}"
                    : "<color=#8899AA>No Ultimate Card</color>";
            }

            SetSelected(isSelected);
        }

        public void SetSelected(bool selected)
        {
            if (selectionBorder != null)
            {
                selectionBorder.gameObject.SetActive(selected);
            }
        }

        public void SetLocked(bool locked)
        {
            _isLocked = locked;
            if (selectButton != null)
            {
                selectButton.interactable = !locked;
            }
            if (cardBackground != null)
            {
                cardBackground.color = locked ? new Color(0.16f, 0.16f, 0.19f, 0.55f) : Color.white;
            }
        }

        private void HandleClicked()
        {
            if (_isLocked) return;
            if (_leader != null)
            {
                OnSelected?.Invoke(_leader);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (hoverHighlight != null) hoverHighlight.gameObject.SetActive(true);
            if (_leader != null) OnHovered?.Invoke(_leader);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (hoverHighlight != null) hoverHighlight.gameObject.SetActive(false);
            if (_leader != null) OnUnhovered?.Invoke(_leader);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                HandleClicked();
            }
        }

        private static void SetElementBadge(Image bg, TextMeshProUGUI label, ElementType element, Color color)
        {
            if (bg != null) bg.color = color;
            if (label != null)
            {
                label.text = CardColorUtility.GetElementDisplayName(element).ToUpperInvariant();
                label.color = IsBrightColor(color) ? new Color(0.08f, 0.09f, 0.12f, 1f) : Color.white;
            }
        }

        private static bool IsBrightColor(Color c)
        {
            return (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) > 0.62f;
        }

        private static string GetInitials(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "?";
            string trimmed = name.Trim();
            int commaIdx = trimmed.IndexOf(',');
            string firstPart = commaIdx > 0 ? trimmed.Substring(0, commaIdx) : trimmed;
            return firstPart.Length >= 2 ? firstPart.Substring(0, 2).ToUpperInvariant() : firstPart.ToUpperInvariant();
        }
    }
}
