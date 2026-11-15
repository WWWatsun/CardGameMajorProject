using System;
using System.Collections.Generic;
using UnityEngine;
using NaughtyAttributes;

namespace Game.Core.Cards
{
    [CreateAssetMenu(fileName = "Pack_New", menuName = "Game/Cards/Pack Data", order = 10)]
    public class PackDataSO : ScriptableObject
    {
        [BoxGroup("1. Pack Information")]
        [SerializeField] private string packId = "pack_standard";
        [BoxGroup("1. Pack Information")]
        [SerializeField] private string packName = "Standard Booster Pack";
        [BoxGroup("1. Pack Information"), ResizableTextArea]
        [SerializeField] private string description = "Contains 5 random cards. Guaranteed at least 1 Rare or higher card!";
        [BoxGroup("1. Pack Information")]
        [SerializeField] private Sprite packArtwork;
        [BoxGroup("1. Pack Information")]
        [SerializeField] private Color packAccentColor = new Color(0.95f, 0.75f, 0.2f, 1f);

        [BoxGroup("2. Pack Rules")]
        [SerializeField] private int cardsPerPack = 5;

        [BoxGroup("3. Drop Rate Weights")]
        [SerializeField, Range(0, 100)] private float commonWeight = 65f;
        [BoxGroup("3. Drop Rate Weights")]
        [SerializeField, Range(0, 100)] private float uncommonWeight = 23f;
        [BoxGroup("3. Drop Rate Weights")]
        [SerializeField, Range(0, 100)] private float rareWeight = 8.5f;
        [BoxGroup("3. Drop Rate Weights")]
        [SerializeField, Range(0, 100)] private float epicWeight = 3.0f;
        [BoxGroup("3. Drop Rate Weights")]
        [SerializeField, Range(0, 100)] private float legendaryWeight = 0.5f;

        [BoxGroup("4. Guaranteed Slot Rules")]
        [Tooltip("If true, the final (5th) card is guaranteed to be at least the specified minimum rarity.")]
        [SerializeField] private bool hasGuaranteedSlot = true;
        [BoxGroup("4. Guaranteed Slot Rules")]
        [ShowIf("hasGuaranteedSlot")]
        [SerializeField] private CardRarity guaranteedMinRarity = CardRarity.Rare;

        // Public Properties
        public string PackId => packId;
        public string PackName => packName;
        public string Description => description;
        public Sprite PackArtwork => packArtwork;
        public Color PackAccentColor => packAccentColor;
        public int CardsPerPack => cardsPerPack;

        /// <summary>
        /// Rolls and returns exactly [cardsPerPack] cards from the given database according to drop weights.
        /// If leaderFilter is provided, rolls exclusively cards that match the leader's allowed colors (+ Neutral).
        /// </summary>
        public List<CardDataSO> OpenPack(CardDatabaseSO database, LeaderCardSO leaderFilter = null)
        {
            var results = new List<CardDataSO>();
            if (database == null || database.AllCards == null || database.AllCards.Count == 0)
            {
                Debug.LogWarning("[PackDataSO] Database is null or has no cards!");
                return results;
            }

            // If leaderFilter is provided, prioritize cards that match the leader's allowed elements (+ Neutral)
            List<CardDataSO> candidateCards = new List<CardDataSO>();
            if (leaderFilter != null)
            {
                foreach (var card in database.AllCards)
                {
                    if (card != null && leaderFilter.SupportsElement(card.Element))
                    {
                        candidateCards.Add(card);
                    }
                }
            }

            // Fallback to all cards if no leader or candidate pool empty
            if (candidateCards.Count == 0)
            {
                candidateCards = new List<CardDataSO>(database.AllCards);
            }

            // Group candidate cards by rarity
            var cardsByRarity = new Dictionary<CardRarity, List<CardDataSO>>();
            foreach (CardRarity rarity in Enum.GetValues(typeof(CardRarity)))
            {
                cardsByRarity[rarity] = new List<CardDataSO>();
            }

            foreach (var card in candidateCards)
            {
                if (card != null)
                {
                    cardsByRarity[card.Rarity].Add(card);
                }
            }

            int count = Mathf.Max(1, cardsPerPack);
            for (int slot = 0; slot < count; slot++)
            {
                bool isGuaranteedSlot = hasGuaranteedSlot && (slot == count - 1);
                CardRarity rolledRarity = RollRarity(isGuaranteedSlot);

                // Find card of rolled rarity, fallback if category empty
                CardDataSO pickedCard = PickRandomCardWithFallback(rolledRarity, cardsByRarity, candidateCards);
                if (pickedCard != null)
                {
                    results.Add(pickedCard);
                }
            }

            return results;
        }

        private CardRarity RollRarity(bool isGuaranteed)
        {
            float cW = commonWeight;
            float uW = uncommonWeight;
            float rW = rareWeight;
            float eW = epicWeight;
            float lW = legendaryWeight;

            // Apply guarantee filter if required
            if (isGuaranteed)
            {
                if (guaranteedMinRarity > CardRarity.Common) cW = 0f;
                if (guaranteedMinRarity > CardRarity.Uncommon) uW = 0f;
                if (guaranteedMinRarity > CardRarity.Rare) rW = 0f;
                if (guaranteedMinRarity > CardRarity.Epic) eW = 0f;
            }

            float totalWeight = cW + uW + rW + eW + lW;
            if (totalWeight <= 0f)
            {
                return guaranteedMinRarity;
            }

            float roll = UnityEngine.Random.Range(0f, totalWeight);
            float cumulative = 0f;

            cumulative += cW;
            if (roll <= cumulative) return CardRarity.Common;

            cumulative += uW;
            if (roll <= cumulative) return CardRarity.Uncommon;

            cumulative += rW;
            if (roll <= cumulative) return CardRarity.Rare;

            cumulative += eW;
            if (roll <= cumulative) return CardRarity.Epic;

            return CardRarity.Legendary;
        }

        private CardDataSO PickRandomCardWithFallback(CardRarity targetRarity, Dictionary<CardRarity, List<CardDataSO>> cardsByRarity, IReadOnlyList<CardDataSO> allCards)
        {
            if (cardsByRarity.TryGetValue(targetRarity, out var list) && list.Count > 0)
            {
                return list[UnityEngine.Random.Range(0, list.Count)];
            }

            // Fallback search downward from target rarity
            for (int r = (int)targetRarity; r >= 0; r--)
            {
                CardRarity fallbackRarity = (CardRarity)r;
                if (cardsByRarity.TryGetValue(fallbackRarity, out var fallbackList) && fallbackList.Count > 0)
                {
                    return fallbackList[UnityEngine.Random.Range(0, fallbackList.Count)];
                }
            }

            // Fallback search upward
            for (int r = (int)targetRarity + 1; r <= (int)CardRarity.Legendary; r++)
            {
                CardRarity fallbackRarity = (CardRarity)r;
                if (cardsByRarity.TryGetValue(fallbackRarity, out var fallbackList) && fallbackList.Count > 0)
                {
                    return fallbackList[UnityEngine.Random.Range(0, fallbackList.Count)];
                }
            }

            // Ultimate fallback: any random card
            return allCards[UnityEngine.Random.Range(0, allCards.Count)];
        }
    }
}
