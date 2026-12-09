using System.Collections.Generic;
using UnityEngine;
using NaughtyAttributes;

namespace Game.Core.Cards
{
    [CreateAssetMenu(fileName = "CardDatabase", menuName = "Game/Cards/Card Database", order = 5)]
    public class CardDatabaseSO : ScriptableObject
    {
        [BoxGroup("Registered Cards")]
        [SerializeField] private List<CardDataSO> allCards = new List<CardDataSO>();

        [BoxGroup("Registered Leaders")]
        [SerializeField] private List<LeaderCardSO> allLeaders = new List<LeaderCardSO>();

        private readonly Dictionary<string, CardDataSO> _cardCache = new Dictionary<string, CardDataSO>();
        private readonly Dictionary<string, LeaderCardSO> _leaderCache = new Dictionary<string, LeaderCardSO>();
        private bool _isInitialized;

        public IReadOnlyList<CardDataSO> AllCards => allCards;
        public IReadOnlyList<LeaderCardSO> AllLeaders => allLeaders;

        /// <summary>
        /// Khởi tạo Cache tra cứu nhanh O(1).
        /// </summary>
        public void Initialize()
        {
            _cardCache.Clear();
            for (int i = 0; i < allCards.Count; i++)
            {
                var card = allCards[i];
                if (card != null && !string.IsNullOrEmpty(card.CardId))
                {
                    _cardCache[card.CardId] = card;
                }
            }

            _leaderCache.Clear();
            for (int i = 0; i < allLeaders.Count; i++)
            {
                var leader = allLeaders[i];
                if (leader != null && !string.IsNullOrEmpty(leader.LeaderId))
                {
                    _leaderCache[leader.LeaderId] = leader;
                }
            }

            _isInitialized = true;
        }

        public bool TryGetCard(string cardId, out CardDataSO card)
        {
            if (!_isInitialized)
            {
                Initialize();
            }

            return _cardCache.TryGetValue(cardId, out card);
        }

        public bool TryGetCardByName(string cardName, out CardDataSO card)
        {
            if (string.IsNullOrEmpty(cardName))
            {
                card = null;
                return false;
            }

            if (TryGetCard(cardName, out card))
            {
                return true;
            }

            if (allCards != null)
            {
                for (int i = 0; i < allCards.Count; i++)
                {
                    var candidate = allCards[i];
                    if (candidate != null && string.Equals(candidate.CardName, cardName, System.StringComparison.OrdinalIgnoreCase))
                    {
                        card = candidate;
                        return true;
                    }
                }
            }

            card = null;
            return false;
        }

        public bool TryGetLeader(string leaderId, out LeaderCardSO leader)
        {
            if (!_isInitialized)
            {
                Initialize();
            }

            if (string.IsNullOrEmpty(leaderId))
            {
                leader = null;
                return false;
            }

            if (_leaderCache.TryGetValue(leaderId, out leader))
            {
                return true;
            }

            // Case-insensitive / partial match fallback
            if (allLeaders != null)
            {
                for (int i = 0; i < allLeaders.Count; i++)
                {
                    var l = allLeaders[i];
                    if (l == null) continue;
                    if (string.Equals(l.LeaderId, leaderId, System.StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(l.name, leaderId, System.StringComparison.OrdinalIgnoreCase) ||
                        l.name.IndexOf(leaderId, System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        (!string.IsNullOrEmpty(l.LeaderName) && l.LeaderName.IndexOf(leaderId, System.StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        leader = l;
                        return true;
                    }
                }
            }

            leader = null;
            return false;
        }

        /// <summary>
        /// Returns all cards whose element is Neutral or matches either of the given elements.
        /// </summary>
        public List<CardDataSO> GetCardsByElements(ElementType primary, ElementType secondary)
        {
            var result = new List<CardDataSO>();
            for (int i = 0; i < allCards.Count; i++)
            {
                var card = allCards[i];
                if (card == null) continue;
                if (card.Element == ElementType.Neutral ||
                    card.Element == primary ||
                    card.Element == secondary)
                {
                    result.Add(card);
                }
            }
            return result;
        }

        /// <summary>
        /// Returns all cards allowed for the specified leader (their two colors + Neutral).
        /// </summary>
        public List<CardDataSO> GetCardsForLeader(LeaderCardSO leader)
        {
            if (leader == null) return new List<CardDataSO>();
            return GetCardsByElements(leader.PrimaryElement, leader.SecondaryElement);
        }

#if UNITY_EDITOR
        [Button("Auto Register All Cards In Project")]
        private void AutoRegisterAllAssets()
        {
            allCards.Clear();
            string[] cardGuids = UnityEditor.AssetDatabase.FindAssets("t:CardDataSO");
            foreach (string guid in cardGuids)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                CardDataSO card = UnityEditor.AssetDatabase.LoadAssetAtPath<CardDataSO>(path);
                if (card != null && !allCards.Contains(card))
                {
                    allCards.Add(card);
                }
            }

            allLeaders.Clear();
            string[] leaderGuids = UnityEditor.AssetDatabase.FindAssets("t:LeaderCardSO");
            foreach (string guid in leaderGuids)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                LeaderCardSO leader = UnityEditor.AssetDatabase.LoadAssetAtPath<LeaderCardSO>(path);
                if (leader != null && !allLeaders.Contains(leader))
                {
                    allLeaders.Add(leader);
                }
            }

            UnityEditor.EditorUtility.SetDirty(this);
            Debug.Log($"[CardDatabaseSO] Tự động đăng ký {allCards.Count} thẻ bài và {allLeaders.Count} thủ lĩnh!");
        }
#endif
    }
}
