using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.Presentation.UI;

namespace Game.Gameplay.UI
{
    public enum PackOpeningState
    {
        ReadyToOpen,
        OpeningPack,
        DealingCards,
        RevealingCards,
        AllRevealed
    }

    /// <summary>
    /// Orchestrates the 5-card Pack Opening scene.
    /// Manages pack data rolling, dealing animations, interactive flips, and loop reset.
    /// </summary>
    public class PackOpeningController : MonoBehaviour
    {
        [Header("Data References")]
        [SerializeField] private CardDatabaseSO cardDatabase;
        [SerializeField] private PackDataSO packData;

        [Header("Stage Visuals")]
        [SerializeField] private PackBoosterVisualUI boosterVisual;
        [SerializeField] private RectTransform cardsContainer;
        [SerializeField] private PackOpeningCardUI[] cardSlots = new PackOpeningCardUI[5];

        [Header("Action Buttons")]
        [SerializeField] private Button openPackButton;
        [SerializeField] private Button revealAllButton;
        [SerializeField] private Button openAgainButton;

        [Header("UI Feedback")]
        [SerializeField] private TextMeshProUGUI statusPromptText;
        [SerializeField] private TextMeshProUGUI packTitleText;

        [Header("Inspection Modal (Optional)")]
        [SerializeField] private GameObject inspectorModal;
        [SerializeField] private CardDisplayUI inspectorCardDisplay;
        [SerializeField] private Button inspectorCloseButton;

        // Runtime state
        private PackOpeningState _currentState = PackOpeningState.ReadyToOpen;
        private List<CardDataSO> _currentRolledCards = new List<CardDataSO>();
        private PackOpeningSessionResult _currentSession = null;
        private int _revealedCount = 0;

        // Rest positions and rotations for 5 cards in a horizontal arc
        private static readonly Vector3[] DefaultSlotPositions = new Vector3[]
        {
            new Vector3(-440f, -10f, 0f),
            new Vector3(-220f, 2f, 0f),
            new Vector3(0f, 10f, 0f),
            new Vector3(220f, 2f, 0f),
            new Vector3(440f, -10f, 0f)
        };

        private static readonly Vector3[] DefaultSlotRotations = new Vector3[]
        {
            new Vector3(0f, 0f, 4f),
            new Vector3(0f, 0f, 2f),
            new Vector3(0f, 0f, 0f),
            new Vector3(0f, 0f, -2f),
            new Vector3(0f, 0f, -4f)
        };

        private void Start()
        {
            EnsureDatabaseAndPackLoaded();
            SetupUIBindings();
            ResetToReadyState();
        }

        private void OnDestroy()
        {
            UnbindEvents();
        }

        private void EnsureDatabaseAndPackLoaded()
        {
            if (cardDatabase == null)
            {
#if UNITY_EDITOR
                cardDatabase = UnityEditor.AssetDatabase.LoadAssetAtPath<CardDatabaseSO>("Assets/_Game/ScriptableObjects/CardDatabase.asset");
#endif
            }

            if (cardDatabase != null)
            {
                cardDatabase.Initialize();
            }

            if (packData == null)
            {
#if UNITY_EDITOR
                packData = UnityEditor.AssetDatabase.LoadAssetAtPath<PackDataSO>("Assets/_Game/ScriptableObjects/Packs/Pack_Standard.asset");
#endif
                if (packData == null)
                {
                    // Create default in-memory configuration if no asset exists yet
                    packData = ScriptableObject.CreateInstance<PackDataSO>();
                }
            }

            if (boosterVisual != null && packData != null)
            {
                boosterVisual.SetPackInfo(packData.PackName, packData.PackAccentColor);
            }

            if (packTitleText != null && packData != null)
            {
                packTitleText.text = packData.PackName.ToUpper();
            }
        }

        private void SetupUIBindings()
        {
            if (boosterVisual != null)
            {
                boosterVisual.OnPackClicked += HandleBoosterClicked;
            }

            if (openPackButton != null)
            {
                openPackButton.onClick.AddListener(HandleBoosterClicked);
            }

            if (revealAllButton != null)
            {
                revealAllButton.onClick.AddListener(RevealAllCards);
            }

            if (openAgainButton != null)
            {
                openAgainButton.onClick.AddListener(ResetToReadyState);
            }

            if (inspectorCloseButton != null)
            {
                inspectorCloseButton.onClick.AddListener(CloseInspector);
            }

            for (int i = 0; i < cardSlots.Length; i++)
            {
                if (cardSlots[i] != null)
                {
                    cardSlots[i].OnCardFlipped += HandleCardFlipped;
                    cardSlots[i].OnCardInspected += HandleCardInspected;
                }
            }
        }

        private void UnbindEvents()
        {
            if (boosterVisual != null)
            {
                boosterVisual.OnPackClicked -= HandleBoosterClicked;
            }

            for (int i = 0; i < cardSlots.Length; i++)
            {
                if (cardSlots[i] != null)
                {
                    cardSlots[i].OnCardFlipped -= HandleCardFlipped;
                    cardSlots[i].OnCardInspected -= HandleCardInspected;
                }
            }
        }

        /// <summary>
        /// Resets the scene back to the unopened booster pack state.
        /// </summary>
        public void ResetToReadyState()
        {
            _currentState = PackOpeningState.ReadyToOpen;
            _revealedCount = 0;
            _currentRolledCards.Clear();
            _currentSession = null;

            // Hide inspection modal
            CloseInspector();

            // Hide cards stage
            if (cardsContainer != null)
            {
                cardsContainer.gameObject.SetActive(false);
            }

            for (int i = 0; i < cardSlots.Length; i++)
            {
                if (cardSlots[i] != null)
                {
                    cardSlots[i].gameObject.SetActive(false);
                }
            }

            // Buttons
            if (openPackButton != null) openPackButton.gameObject.SetActive(true);
            if (revealAllButton != null) revealAllButton.gameObject.SetActive(false);
            if (openAgainButton != null) openAgainButton.gameObject.SetActive(false);

            // Status prompt
            SetStatusPrompt("TAP PACK OR CLICK 'OPEN PACK' TO UNWRAP!");

            // Re-display booster pack
            if (boosterVisual != null)
            {
                boosterVisual.ResetVisual();
            }
        }

        private void HandleBoosterClicked()
        {
            if (_currentState != PackOpeningState.ReadyToOpen) return;

            OpenPack();
        }

        /// <summary>
        /// Rolls 5 cards and triggers the opening sequence.
        /// </summary>
        public void OpenPack()
        {
            if (_currentState != PackOpeningState.ReadyToOpen) return;
            _currentState = PackOpeningState.OpeningPack;

            if (openPackButton != null) openPackButton.gameObject.SetActive(false);

            // Roll cards from pack data
            _currentRolledCards = packData.OpenPack(cardDatabase);
            if (_currentRolledCards == null || _currentRolledCards.Count == 0)
            {
                Debug.LogWarning("[PackOpeningController] No cards could be rolled!");
                SetStatusPrompt("Error: No cards in database!");
                _currentState = PackOpeningState.ReadyToOpen;
                return;
            }

            if (PlayerRunInventory.Instance != null)
            {
                PlayerRunInventory.Instance.EnsureInitializedWithStartingDeck();
                _currentSession = PlayerRunInventory.Instance.CreatePackOpeningSession(_currentRolledCards);
            }

            SetStatusPrompt("OPENING PACK...");

            // Trigger pack shake and burst animation
            if (boosterVisual != null)
            {
                boosterVisual.AnimateOpen(() => StartCoroutine(DealCardsRoutine()));
            }
            else
            {
                StartCoroutine(DealCardsRoutine());
            }
        }

        private IEnumerator DealCardsRoutine()
        {
            _currentState = PackOpeningState.DealingCards;
            _revealedCount = 0;

            if (cardsContainer != null)
            {
                cardsContainer.gameObject.SetActive(true);
            }

            Vector3 packOrigin = boosterVisual != null ? boosterVisual.transform.localPosition : Vector3.zero;
            int count = Mathf.Min(cardSlots.Length, _currentRolledCards.Count);

            for (int i = 0; i < count; i++)
            {
                if (cardSlots[i] != null)
                {
                    cardSlots[i].gameObject.SetActive(true);
                    Vector3 restPos = i < DefaultSlotPositions.Length ? DefaultSlotPositions[i] : new Vector3((i - 2) * 220f, 0f, 0f);
                    Vector3 restRot = i < DefaultSlotRotations.Length ? DefaultSlotRotations[i] : Vector3.zero;

                    var slotStatus = (_currentSession != null && i < _currentSession.SlotStatuses.Count)
                        ? _currentSession.SlotStatuses[i]
                        : CardPackAcquisitionStatus.None;
                    var copiesGained = (_currentSession != null && i < _currentSession.SlotCopiesGained.Count)
                        ? _currentSession.SlotCopiesGained[i]
                        : 1;

                    cardSlots[i].Setup(_currentRolledCards[i], i, restPos, restRot, slotStatus, copiesGained);
                    cardSlots[i].AnimateDealIn(packOrigin, delay: i * 0.08f);
                }
            }

            // Wait for dealing animation to complete
            yield return new WaitForSeconds(0.45f + count * 0.08f);

            _currentState = PackOpeningState.RevealingCards;
            SetStatusPrompt("TAP EACH CARD TO REVEAL!");

            if (revealAllButton != null)
            {
                revealAllButton.gameObject.SetActive(true);
            }
        }

        private void HandleCardFlipped(PackOpeningCardUI card)
        {
            _revealedCount++;
            int total = Mathf.Min(cardSlots.Length, _currentRolledCards.Count);

            if (_revealedCount >= total)
            {
                CompleteOpening();
            }
        }

        /// <summary>
        /// Flips all remaining face-down cards in sequential order.
        /// </summary>
        public void RevealAllCards()
        {
            if (_currentState != PackOpeningState.RevealingCards) return;

            if (revealAllButton != null)
            {
                revealAllButton.gameObject.SetActive(false);
            }

            StartCoroutine(RevealAllRoutine());
        }

        private IEnumerator RevealAllRoutine()
        {
            for (int i = 0; i < cardSlots.Length; i++)
            {
                if (cardSlots[i] != null && !cardSlots[i].IsRevealed)
                {
                    cardSlots[i].FlipCard();
                    yield return new WaitForSeconds(0.12f);
                }
            }
        }

        private void CompleteOpening()
        {
            _currentState = PackOpeningState.AllRevealed;

            if (PlayerRunInventory.Instance != null && _currentRolledCards != null && _currentRolledCards.Count > 0)
            {
                if (_currentSession != null)
                {
                    PlayerRunInventory.Instance.CommitPackOpeningSession(_currentSession, _currentRolledCards);
                }
                else
                {
                    PlayerRunInventory.Instance.AddCards(_currentRolledCards);
                }
            }

            if (revealAllButton != null) revealAllButton.gameObject.SetActive(false);
            if (openAgainButton != null) openAgainButton.gameObject.SetActive(true);

            int newCardsCount = 0;
            int moreCopiesCount = 0;
            if (_currentSession != null)
            {
                foreach (var st in _currentSession.SlotStatuses)
                {
                    if (st == CardPackAcquisitionStatus.New) newCardsCount++;
                    else if (st == CardPackAcquisitionStatus.MoreCopies) moreCopiesCount++;
                }
            }

            if (newCardsCount > 0 || moreCopiesCount > 0)
            {
                SetStatusPrompt($"PACK COMPLETE! {newCardsCount} NEW, {moreCopiesCount} EXTRA COPIES. TAP ANY CARD TO INSPECT, OR OPEN AGAIN.");
            }
            else
            {
                SetStatusPrompt("PACK COMPLETE! TAP ANY CARD TO INSPECT, OR OPEN AGAIN.");
            }
        }

        private void HandleCardInspected(PackOpeningCardUI card)
        {
            if (card == null || card.CardData == null) return;

            if (inspectorModal != null && inspectorCardDisplay != null)
            {
                inspectorCardDisplay.SetCardData(card.CardData);
                inspectorModal.SetActive(true);

                // Punch scale animation for inspector card
                inspectorCardDisplay.transform.DOKill();
                inspectorCardDisplay.transform.localScale = Vector3.one * 0.7f;
                inspectorCardDisplay.transform.DOScale(Vector3.one, 0.25f).SetEase(Ease.OutBack);
            }
        }

        public void CloseInspector()
        {
            if (inspectorModal != null)
            {
                inspectorModal.SetActive(false);
            }
        }

        private void SetStatusPrompt(string message)
        {
            if (statusPromptText != null)
            {
                statusPromptText.text = message;
            }
        }
    }
}
