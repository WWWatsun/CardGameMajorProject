using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Game.Core.Cards;

namespace Game.DeckBuilder.UI
{
    /// <summary>
    /// Window showing the cards currently in the deck, copy counts, allowed leader colors, and composition stats.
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

        private readonly List<DeckListEntryUI> _entryPool = new List<DeckListEntryUI>();
        private DeckBuilderModel _model;

        public event Action<CardDataSO> OnAddCopyRequested;
        public event Action<CardDataSO> OnRemoveCopyRequested;
        public event Action<CardDataSO> OnCardHovered;
        public event Action<CardDataSO> OnCardUnhovered;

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
                    Destroy(_entryPool[i].gameObject);
                }
            }
            _entryPool.Clear();
        }

        public void Initialize(DeckBuilderModel model)
        {
            _model = model;
            RefreshView();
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
                    ? "Your deck is empty.\n\nClick cards in the Card Database to add up to 3 copies of each card until you reach 25 cards."
                    : "No Leader chosen yet.\n\nPick a Leader card from the left window first to choose your deck's 2 colors.";
            }

            if (entriesContainer == null || entryPrefab == null) return;

            EnsurePoolSize(grouped.Count);

            for (int i = 0; i < _entryPool.Count; i++)
            {
                if (i < grouped.Count)
                {
                    var group = grouped[i];
                    bool canAddMore = _model.CanAddCard(group.Card);
                    _entryPool[i].Setup(group.Card, group.Count, DeckBuilderModel.MaxCopiesPerCard, canAddMore);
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
                _entryPool.Add(entry);
            }
        }

        private void HandleAddClicked(CardDataSO card) => OnAddCopyRequested?.Invoke(card);
        private void HandleRemoveClicked(CardDataSO card) => OnRemoveCopyRequested?.Invoke(card);
        private void HandleCardHovered(CardDataSO card) => OnCardHovered?.Invoke(card);
        private void HandleCardUnhovered(CardDataSO card) => OnCardUnhovered?.Invoke(card);
    }
}
