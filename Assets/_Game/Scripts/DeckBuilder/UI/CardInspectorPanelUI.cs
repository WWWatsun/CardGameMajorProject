using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.Presentation.UI;

namespace Game.DeckBuilder.UI
{
    /// <summary>
    /// Hover detail panel displaying a card (or active leader) and its effects in a clear, readable layout.
    /// </summary>
    public class CardInspectorPanelUI : MonoBehaviour
    {
        [Header("States")]
        [SerializeField] private GameObject emptyStateGroup;
        [SerializeField] private TextMeshProUGUI emptyStateText;
        [SerializeField] private GameObject cardContentGroup;

        [Header("Full Card Preview")]
        [SerializeField] private GameObject cardPreviewContainer;
        [SerializeField] private CardDisplayUI cardPreview;

        [Header("Card Detail Bindings")]
        [SerializeField] private Image rarityHeaderBar;
        [SerializeField] private TextMeshProUGUI cardNameText;
        [SerializeField] private Image elementBadgeImage;
        [SerializeField] private TextMeshProUGUI elementBadgeText;
        [SerializeField] private TextMeshProUGUI rarityTypeText;
        [SerializeField] private Image artworkFrame;
        [SerializeField] private Image artworkImage;
        [SerializeField] private Image artworkFallbackBg;
        [SerializeField] private TextMeshProUGUI artworkFallbackText;
        [SerializeField] private TextMeshProUGUI cooldownValueText;
        [SerializeField] private TextMeshProUGUI castTimeValueText;
        [SerializeField] private TextMeshProUGUI targetValueText;
        [SerializeField] private TextMeshProUGUI rangeValueText;
        [SerializeField] private TextMeshProUGUI descriptionText;
        [SerializeField] private TextMeshProUGUI effectsBreakdownText;
        [SerializeField] private Image deckStatusBanner;
        [SerializeField] private TextMeshProUGUI deckStatusText;

        private CardDataSO _inspectedCard;
        private DeckBuilderModel _model;

        public void ShowCard(CardDataSO card, DeckBuilderModel model)
        {
            _inspectedCard = card;
            _model = model;

            if (card == null)
            {
                Clear(model != null ? model.Leader : null);
                return;
            }

            if (emptyStateGroup != null) emptyStateGroup.SetActive(false);
            if (cardContentGroup != null) cardContentGroup.SetActive(true);

            if (cardPreviewContainer != null) cardPreviewContainer.SetActive(true);
            if (cardPreview != null)
            {
                cardPreview.SetCardData(card);
            }
            if (artworkFrame != null && cardPreview != null)
            {
                artworkFrame.gameObject.SetActive(false);
            }

            Color elementColor = CardColorUtility.GetElementColor(card.Element);
            Color rarityColor = CardColorUtility.GetRarityColor(card.Rarity);
            Color typeColor = CardColorUtility.GetCardTypeColor(card.Type);

            if (rarityHeaderBar != null) rarityHeaderBar.color = rarityColor;

            if (cardNameText != null)
            {
                cardNameText.text = card.CardName;
                cardNameText.color = Color.Lerp(rarityColor, Color.white, 0.35f);
            }

            if (elementBadgeImage != null) elementBadgeImage.color = elementColor;
            if (elementBadgeText != null)
            {
                elementBadgeText.text = CardColorUtility.GetElementDisplayName(card.Element).ToUpperInvariant();
                elementBadgeText.color = IsBrightColor(elementColor) ? new Color(0.08f, 0.09f, 0.12f, 1f) : Color.white;
            }

            if (rarityTypeText != null)
            {
                string typeHex = "#" + ColorUtility.ToHtmlStringRGB(typeColor);
                string rarHex = CardColorUtility.GetRarityHex(card.Rarity);
                rarityTypeText.text = $"<color={rarHex}><b>{card.Rarity}</b></color>  ·  <color={typeHex}><b>{card.Type}</b></color>";
            }

            if (artworkFrame != null) artworkFrame.color = elementColor;

            if (artworkImage != null)
            {
                if (card.CardArtwork != null)
                {
                    artworkImage.sprite = card.CardArtwork;
                    artworkImage.color = Color.white;
                    artworkImage.enabled = true;
                    if (artworkFallbackText != null) artworkFallbackText.gameObject.SetActive(false);
                }
                else
                {
                    artworkImage.enabled = false;
                    if (artworkFallbackBg != null)
                    {
                        artworkFallbackBg.color = CardColorUtility.GetElementDarkBackground(card.Element);
                    }
                    if (artworkFallbackText != null)
                    {
                        artworkFallbackText.gameObject.SetActive(true);
                        artworkFallbackText.text = $"{CardColorUtility.GetElementDisplayName(card.Element).ToUpperInvariant()}\n{card.Type.ToString().ToUpperInvariant()}";
                        artworkFallbackText.color = Color.Lerp(elementColor, Color.white, 0.25f);
                    }
                }
            }

            if (cooldownValueText != null)
            {
                cooldownValueText.text = $"{card.InitialCooldown:0.#}s";
            }

            if (castTimeValueText != null)
            {
                castTimeValueText.text = card.CastTime <= 0.01f ? "Instant" : $"{card.CastTime:0.#}s";
            }

            if (targetValueText != null)
            {
                targetValueText.text = CardColorUtility.FormatTargetType(card.TargetType);
            }

            if (rangeValueText != null)
            {
                string rangeStr = card.CastRange > 0f ? $"{card.CastRange:0.#}m" : "Self";
                if (card.EffectRadius > 0f && (card.TargetType == TargetType.GroundArea || card.TargetType == TargetType.AllEnemies || card.TargetType == TargetType.AllAllies || card.TargetType == TargetType.SingleEnemy))
                {
                    rangeStr += $" (AoE {card.EffectRadius:0.#}m)";
                }
                rangeValueText.text = rangeStr;
            }

            if (descriptionText != null)
            {
                descriptionText.text = !string.IsNullOrEmpty(card.Description)
                    ? card.Description
                    : "No card description available.";
            }

            if (effectsBreakdownText != null)
            {
                effectsBreakdownText.text = CardColorUtility.FormatCardEffects(card);
            }

            UpdateDeckStatusBanner(card, model);
        }

        public void ShowLeader(LeaderCardSO leader)
        {
            _inspectedCard = null;

            if (leader == null)
            {
                Clear(null);
                return;
            }

            if (emptyStateGroup != null) emptyStateGroup.SetActive(false);
            if (cardContentGroup != null) cardContentGroup.SetActive(true);
            if (cardPreviewContainer != null) cardPreviewContainer.SetActive(false);
            if (artworkFrame != null) artworkFrame.gameObject.SetActive(true);

            Color pColor = CardColorUtility.GetElementColor(leader.PrimaryElement);
            string pHex = CardColorUtility.GetElementHex(leader.PrimaryElement);
            string sHex = CardColorUtility.GetElementHex(leader.SecondaryElement);
            string pName = CardColorUtility.GetElementDisplayName(leader.PrimaryElement);
            string sName = CardColorUtility.GetElementDisplayName(leader.SecondaryElement);

            if (rarityHeaderBar != null) rarityHeaderBar.color = pColor;
            if (cardNameText != null)
            {
                cardNameText.text = leader.LeaderName;
                cardNameText.color = Color.white;
            }

            if (elementBadgeImage != null) elementBadgeImage.color = pColor;
            if (elementBadgeText != null)
            {
                elementBadgeText.text = "LEADER";
                elementBadgeText.color = IsBrightColor(pColor) ? new Color(0.08f, 0.09f, 0.12f, 1f) : Color.white;
            }

            if (rarityTypeText != null)
            {
                rarityTypeText.text = $"<color={pHex}><b>{pName}</b></color> + <color={sHex}><b>{sName}</b></color>";
            }

            if (artworkFrame != null) artworkFrame.color = CardColorUtility.GetElementColor(leader.SecondaryElement);
            if (artworkImage != null)
            {
                if (leader.LeaderPortrait != null)
                {
                    artworkImage.sprite = leader.LeaderPortrait;
                    artworkImage.color = Color.white;
                    artworkImage.enabled = true;
                    if (artworkFallbackText != null) artworkFallbackText.gameObject.SetActive(false);
                }
                else
                {
                    artworkImage.enabled = false;
                    if (artworkFallbackBg != null) artworkFallbackBg.color = CardColorUtility.GetElementDarkBackground(leader.PrimaryElement);
                    if (artworkFallbackText != null)
                    {
                        artworkFallbackText.gameObject.SetActive(true);
                        artworkFallbackText.text = $"{pName.ToUpperInvariant()} / {sName.ToUpperInvariant()}";
                        artworkFallbackText.color = Color.white;
                    }
                }
            }

            if (cooldownValueText != null) cooldownValueText.text = $"{leader.CooldownRecoveryRate:0.0#}x CD";
            if (castTimeValueText != null) castTimeValueText.text = $"+{leader.BaseBonusHp} HP";
            if (targetValueText != null) targetValueText.text = "Leader";
            if (rangeValueText != null) rangeValueText.text = $"Ult: {leader.UltimateChargeRequired:0}";

            if (descriptionText != null)
            {
                descriptionText.text = leader.CharacterLore;
            }

            if (effectsBreakdownText != null)
            {
                string passiveStr = leader.PassiveSkill != null
                    ? $"<b>Passive ({leader.PassiveSkill.SkillName}):</b>\n{leader.PassiveSkill.Description}"
                    : "No Passive";
                string ultStr = leader.UltimateAbilityCard != null
                    ? $"\n\n<b>Ultimate ({leader.UltimateAbilityCard.CardName}):</b>\n{leader.UltimateAbilityCard.Description}"
                    : "";
                effectsBreakdownText.text = passiveStr + ultStr;
            }

            if (deckStatusBanner != null) deckStatusBanner.color = new Color(0.16f, 0.22f, 0.30f, 1f);
            if (deckStatusText != null)
            {
                deckStatusText.text = $"Allowed deck colors: {pName}, {sName}, Neutral";
            }
        }

        public void RefreshIfShowingCurrentCard()
        {
            if (_inspectedCard != null && _model != null)
            {
                UpdateDeckStatusBanner(_inspectedCard, _model);
            }
        }

        public void Clear(LeaderCardSO activeLeader = null)
        {
            if (activeLeader == null && _model != null && _model.Leader != null)
            {
                activeLeader = _model.Leader;
            }
            if (activeLeader == null && SelectedDeckHolder.SelectedLeader != null)
            {
                activeLeader = SelectedDeckHolder.SelectedLeader;
            }

            _inspectedCard = null;
            if (cardContentGroup != null) cardContentGroup.SetActive(false);
            if (emptyStateGroup != null) emptyStateGroup.SetActive(true);

            if (emptyStateText != null)
            {
                if (activeLeader != null)
                {
                    string pHex = CardColorUtility.GetElementHex(activeLeader.PrimaryElement);
                    string sHex = CardColorUtility.GetElementHex(activeLeader.SecondaryElement);
                    string pName = CardColorUtility.GetElementDisplayName(activeLeader.PrimaryElement);
                    string sName = CardColorUtility.GetElementDisplayName(activeLeader.SecondaryElement);
                    string passiveBlock = activeLeader.PassiveSkill != null
                        ? $"\n\n<color=#FFD166><b>Leader Passive ({activeLeader.PassiveSkill.SkillName}):</b></color>\n{activeLeader.PassiveSkill.Description}"
                        : "";

                    emptyStateText.text =
                        "<b>Hover over any card</b> in the Database or Current Deck to inspect its stats and effects.\n\n" +
                        $"Active Leader: <b>{activeLeader.LeaderName}</b>\n" +
                        $"Colors: <color={pHex}><b>{pName}</b></color> + <color={sHex}><b>{sName}</b></color> + Neutral" +
                        passiveBlock;
                }
                else
                {
                    emptyStateText.text = "<b>Hover over a Leader card</b> in the left window to view its 2 colors, passive ability, and ultimate skill.";
                }
            }
        }

        private void UpdateDeckStatusBanner(CardDataSO card, DeckBuilderModel model)
        {
            if (deckStatusText == null || deckStatusBanner == null) return;

            var leader = (model != null && model.HasLeader) ? model.Leader : SelectedDeckHolder.SelectedLeader;
            if (leader == null)
            {
                deckStatusBanner.color = new Color(0.22f, 0.22f, 0.28f, 1f);
                deckStatusText.text = "No leader selected";
                return;
            }

            int copies = model != null ? model.GetCopyCount(card) : 0;
            bool allowed = leader.SupportsElement(card.Element);

            string packTag = string.Empty;
            if (Game.Core.Deck.PlayerRunInventory.Instance != null)
            {
                var st = Game.Core.Deck.PlayerRunInventory.Instance.GetLastSessionCardStatus(card);
                int gained = Game.Core.Deck.PlayerRunInventory.Instance.GetLastSessionCopiesGained(card);
                if (st == CardPackAcquisitionStatus.New)
                {
                    packTag = "  •  <color=#FFD166><b>★ MỚI TỪ GÓI VỪA MỞ (NEW)</b></color>";
                }
                else if (st == CardPackAcquisitionStatus.MoreCopies)
                {
                    packTag = gained > 1 
                        ? $"  •  <color=#55FF88><b>+{gained} BẢN SAO TỪ GÓI VỪA MỞ</b></color>"
                        : "  •  <color=#55FF88><b>+1 BẢN SAO TỪ GÓI VỪA MỞ</b></color>";
                }
            }

            if (!allowed)
            {
                deckStatusBanner.color = new Color(0.45f, 0.16f, 0.18f, 1f);
                string elName = CardColorUtility.GetElementDisplayName(card.Element);
                deckStatusText.text = $"LOCKED — Requires {elName} Leader{packTag}";
            }
            else if (copies >= DeckBuilderModel.MaxCopiesPerCard)
            {
                deckStatusBanner.color = new Color(0.45f, 0.34f, 0.12f, 1f);
                deckStatusText.text = $"In Deck: {copies}/{DeckBuilderModel.MaxCopiesPerCard} (Copy Limit Reached){packTag}";
            }
            else
            {
                deckStatusBanner.color = new Color(0.14f, 0.34f, 0.24f, 1f);
                deckStatusText.text = $"In Deck: {copies}/{DeckBuilderModel.MaxCopiesPerCard}  (Click or drag to add){packTag}";
            }
        }

        private static bool IsBrightColor(Color c)
        {
            return (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) > 0.62f;
        }
    }
}
