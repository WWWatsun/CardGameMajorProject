using System;
using System.Collections.Generic;
using UnityEngine;
using NaughtyAttributes;

namespace Game.Core.Cards
{
    /// <summary>
    /// ScriptableObject storing a player's deck configuration (Leader Card + List of CardDataSO).
    /// Enforces MVP standards (e.g. 20 cards standard) and provides composition statistics.
    /// </summary>
    [CreateAssetMenu(fileName = "PlayerDeck_New", menuName = "Game/Cards/Player Deck Data", order = 10)]
    public class PlayerDeckDataSO : ScriptableObject
    {
        [BoxGroup("Deck Identity")]
        [SerializeField] private string deckName = "Test Player Deck";

        [BoxGroup("Deck Identity")]
        [SerializeField] private LeaderCardSO leaderCard;

        [BoxGroup("Deck Cards")]
        [Tooltip("List of cards in the deck. Standard MVP deck requires exactly 20 cards.")]
        [SerializeField] private List<CardDataSO> cards = new List<CardDataSO>();

        public string DeckName
        {
            get => deckName;
            set => deckName = value;
        }

        public LeaderCardSO LeaderCard
        {
            get => leaderCard;
            set => leaderCard = value;
        }

        public List<CardDataSO> Cards => cards;

        public int CardCount => cards != null ? cards.Count : 0;

        public int AttackCount
        {
            get
            {
                if (cards == null) return 0;
                int count = 0;
                for (int i = 0; i < cards.Count; i++)
                {
                    if (cards[i] != null && cards[i].Type == CardType.Attack) count++;
                }
                return count;
            }
        }

        public int SkillCount
        {
            get
            {
                if (cards == null) return 0;
                int count = 0;
                for (int i = 0; i < cards.Count; i++)
                {
                    if (cards[i] != null && cards[i].Type == CardType.Skill) count++;
                }
                return count;
            }
        }

        public int PowerCount
        {
            get
            {
                if (cards == null) return 0;
                int count = 0;
                for (int i = 0; i < cards.Count; i++)
                {
                    if (cards[i] != null && cards[i].Type == CardType.Power) count++;
                }
                return count;
            }
        }

        public int SummonCount
        {
            get
            {
                if (cards == null) return 0;
                int count = 0;
                for (int i = 0; i < cards.Count; i++)
                {
                    if (cards[i] != null && cards[i].Type == CardType.Summon) count++;
                }
                return count;
            }
        }

        public float AverageCooldown
        {
            get
            {
                if (cards == null || cards.Count == 0) return 0f;
                float total = 0f;
                int validCount = 0;
                for (int i = 0; i < cards.Count; i++)
                {
                    if (cards[i] != null)
                    {
                        total += cards[i].InitialCooldown;
                        validCount++;
                    }
                }
                return validCount > 0 ? total / validCount : 0f;
            }
        }

        /// <summary>
        /// Validates whether the deck conforms to the expected deck size (MVP default: 20 cards)
        /// and ensures no empty slots exist.
        /// </summary>
        public bool IsValid(int expectedSize, out string validationMessage)
        {
            if (cards == null)
            {
                validationMessage = "Deck card list is null.";
                return false;
            }

            if (cards.Count != expectedSize)
            {
                validationMessage = $"Deck contains {cards.Count}/{expectedSize} cards. Must contain exactly {expectedSize} cards to meet MVP standard.";
                return false;
            }

            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i] == null)
                {
                    validationMessage = $"Slot #{i + 1} contains an empty (null) card reference.";
                    return false;
                }
            }

            validationMessage = $"Valid MVP Deck ({expectedSize}/{expectedSize} cards).";
            return true;
        }

        /// <summary>
        /// Clears all cards in the deck.
        /// </summary>
        public void Clear()
        {
            cards.Clear();
        }

        /// <summary>
        /// Sets the deck list from an enumerable collection.
        /// </summary>
        public void SetCards(IEnumerable<CardDataSO> newCards)
        {
            cards.Clear();
            if (newCards != null)
            {
                cards.AddRange(newCards);
            }
        }
    }
}
