using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Core.Cards;
using Game.Core.Inventory;

namespace Game.Core.Deck
{
    /// <summary>
    /// Lưu trữ Thủ lĩnh và bộ bài 20 lá được người chơi chọn từ phòng chọn bài (DeckSelection_Viet).
    /// Dữ liệu tồn tại xuyên suốt giữa các Scene và được lưu vào PlayerPrefs để ghi nhớ.
    /// </summary>
    public static class SelectedDeckHolder
    {
        private const string PrefsKey = "PlayerSelectedDeck_CardIds";
        private const string LeaderPrefsKey = "PlayerSelectedDeck_LeaderId";
        private const string DeckNamePrefsKey = "PlayerSelectedDeck_DeckName";
        public const int RequiredDeckSize = 20;

        private static readonly List<CardDataSO> _selectedCards = new List<CardDataSO>();
        public static CardDatabaseSO Database { get; set; }
        public static LeaderCardSO SelectedLeader { get; set; }
        public static PlayerDeckDataSO SelectedDeckData { get; set; }
        public static string SelectedDeckName { get; set; } = "Custom Deck";
        public static string TargetCombatScene { get; set; } = "WaveCombat_Viet";

        public static IReadOnlyList<CardDataSO> SelectedCards => _selectedCards;
        public static bool HasValidDeck => _selectedCards != null && _selectedCards.Count == RequiredDeckSize;

        private static readonly string[] PrebuiltDeckNames = new string[]
        {
            "Deck_Valeria",
            "Deck_Ignis",
            "Deck_Lyra",
            "Deck_Zephyr"
        };

        private static readonly string[] PrebuiltLeaderNames = new string[]
        {
            "Valeria",
            "Ignis",
            "Lyra",
            "Zephyr"
        };

        private static readonly Color[] PrebuiltLeaderColors = new Color[]
        {
            new Color(0.85f, 0.65f, 0.3f, 1f), // Valeria (Earth/Gold)
            new Color(1.0f, 0.35f, 0.2f, 1f),  // Ignis (Fire Red/Orange)
            new Color(0.4f, 0.9f, 0.7f, 1f),   // Lyra (Holy/Soul Teal)
            new Color(0.3f, 0.75f, 1.0f, 1f)   // Zephyr (Wind Cyan)
        };

        private static PlayerDeckDataSO[] _cachedPrebuiltDecks;

        public static void SetPrebuiltDecks(PlayerDeckDataSO[] decks)
        {
            if (decks != null && decks.Length > 0)
            {
                _cachedPrebuiltDecks = decks;
            }
        }

        public static PlayerDeckDataSO[] GetPrebuiltDecks()
        {
            if (_cachedPrebuiltDecks != null && _cachedPrebuiltDecks.Length == 4 && _cachedPrebuiltDecks[0] != null)
                return _cachedPrebuiltDecks;

            var list = new List<PlayerDeckDataSO>();
            for (int i = 0; i < PrebuiltDeckNames.Length; i++)
            {
                string name = PrebuiltDeckNames[i];
                var deck = Resources.Load<PlayerDeckDataSO>($"Decks/{name}");
#if UNITY_EDITOR
                if (deck == null)
                {
                    deck = UnityEditor.AssetDatabase.LoadAssetAtPath<PlayerDeckDataSO>($"Assets/_Game/ScriptableObjects/Decks/{name}.asset");
                }
                if (deck == null)
                {
                    string[] guids = UnityEditor.AssetDatabase.FindAssets($"{name} t:PlayerDeckDataSO");
                    if (guids != null && guids.Length > 0)
                    {
                        string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]);
                        deck = UnityEditor.AssetDatabase.LoadAssetAtPath<PlayerDeckDataSO>(path);
                    }
                }
#endif
                if (deck != null) list.Add(deck);
            }
            if (list.Count > 0) _cachedPrebuiltDecks = list.ToArray();
            return _cachedPrebuiltDecks;
        }

        public static PlayerDeckDataSO GetPrebuiltDeck(int index)
        {
            var decks = GetPrebuiltDecks();
            if (decks != null && index >= 0 && index < decks.Length)
                return decks[index];
            return (decks != null && decks.Length > 0) ? decks[0] : null;
        }

        public static PlayerDeckDataSO GetPrebuiltDeckForLeader(LeaderCardSO leader)
        {
            if (leader == null) return GetPrebuiltDeck(0);
            var decks = GetPrebuiltDecks();
            if (decks != null)
            {
                for (int i = 0; i < decks.Length; i++)
                {
                    if (decks[i] != null && decks[i].LeaderCard == leader)
                        return decks[i];
                    if (decks[i] != null && leader.LeaderName != null && decks[i].name.IndexOf(leader.LeaderName, StringComparison.OrdinalIgnoreCase) >= 0)
                        return decks[i];
                }
            }
            return GetPrebuiltDeck(0);
        }

        public static PlayerDeckDataSO GetPrebuiltDeckForLeaderId(string leaderId)
        {
            if (string.IsNullOrEmpty(leaderId)) return GetPrebuiltDeck(0);
            var decks = GetPrebuiltDecks();
            if (decks != null)
            {
                for (int i = 0; i < decks.Length; i++)
                {
                    if (decks[i] != null && decks[i].LeaderCard != null && string.Equals(decks[i].LeaderCard.LeaderId, leaderId, StringComparison.OrdinalIgnoreCase))
                        return decks[i];
                    if (decks[i] != null && decks[i].name.IndexOf(leaderId, StringComparison.OrdinalIgnoreCase) >= 0)
                        return decks[i];
                }
            }
            return GetPrebuiltDeck(0);
        }

        public static string GetLeaderName(int index)
        {
            if (index >= 0 && index < PrebuiltLeaderNames.Length) return PrebuiltLeaderNames[index];
            return "Thủ lĩnh";
        }

        public static Color GetLeaderColor(int index)
        {
            if (index >= 0 && index < PrebuiltLeaderColors.Length) return PrebuiltLeaderColors[index];
            return Color.white;
        }

        private static readonly string[] PrebuiltLeaderIds = new string[]
        {
            "leader_valeria",
            "leader_ignis",
            "leader_lyra",
            "leader_zephyr"
        };

        public static string GetLeaderId(int index)
        {
            var prebuilt = GetPrebuiltDeck(index);
            if (prebuilt != null && prebuilt.LeaderCard != null && !string.IsNullOrEmpty(prebuilt.LeaderCard.LeaderId))
            {
                return prebuilt.LeaderCard.LeaderId;
            }

            if (index >= 0 && index < PrebuiltLeaderIds.Length) return PrebuiltLeaderIds[index];
            return string.Empty;
        }

        public static bool IsLeaderUnlocked(int index)
        {
            string id = GetLeaderId(index);
            Debug.Log($"[SelectedDeckHolder] {id}");
            if (string.IsNullOrEmpty(id)) return false;
            return PlayerInventoryManager.IsLeaderOwned(id);
        }

        public static CardDatabaseSO GetDatabase()
        {
            if (Database != null)
            {
                Database.Initialize();
                return Database;
            }

            // 1. Thử load từ Resources nếu có
            Database = Resources.Load<CardDatabaseSO>("CardDatabase");
            if (Database != null)
            {
                Database.Initialize();
                return Database;
            }

#if UNITY_EDITOR
            // 2. Thử load asset trực tiếp trong Editor (fallback)
            Database = UnityEditor.AssetDatabase.LoadAssetAtPath<CardDatabaseSO>("Assets/_Game/ScriptableObjects/CardDatabase.asset");
            if (Database == null)
            {
                string[] guids = UnityEditor.AssetDatabase.FindAssets("t:CardDatabaseSO");
                if (guids != null && guids.Length > 0)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]);
                    Database = UnityEditor.AssetDatabase.LoadAssetAtPath<CardDatabaseSO>(path);
                }
            }
            if (Database != null)
            {
                Database.Initialize();
                return Database;
            }
#endif
            Debug.LogWarning("[SelectedDeckHolder] CardDatabase is null! Make sure CardDatabase is assigned in the Inspector (e.g. LobbyNetworkController).");
            return null;
        }

        public static void SetDeck(IEnumerable<CardDataSO> cards)
        {
            _selectedCards.Clear();
            if (cards != null)
            {
                foreach (var c in cards)
                {
                    if (c != null) _selectedCards.Add(c);
                }
            }
        }

        public static void SetLeaderAndDeck(LeaderCardSO leader, IEnumerable<CardDataSO> cards, PlayerDeckDataSO deckData = null)
        {
            SelectedLeader = leader;
            SelectedDeckData = deckData;
            SetDeck(cards);
        }

        public static List<CardDataSO> GetSelectedCards()
        {
            return new List<CardDataSO>(_selectedCards);
        }

        public static void SaveToPrefs()
        {
            if (SelectedLeader != null && !string.IsNullOrEmpty(SelectedLeader.LeaderId))
            {
                PlayerPrefs.SetString(LeaderPrefsKey, SelectedLeader.LeaderId);
            }

            if (!string.IsNullOrEmpty(SelectedDeckName))
            {
                PlayerPrefs.SetString(DeckNamePrefsKey, SelectedDeckName);
            }

            if (_selectedCards.Count == 0) return;

            var ids = new List<string>();
            foreach (var c in _selectedCards)
            {
                if (c != null && !string.IsNullOrEmpty(c.CardId))
                {
                    ids.Add(c.CardId);
                }
            }

            PlayerPrefs.SetString(PrefsKey, string.Join(";", ids));
            PlayerPrefs.Save();
        }

        public static bool LoadFromPrefs(CardDatabaseSO db = null)
        {
            if (db == null) db = GetDatabase();
            if (db == null) return false;

            db.Initialize();

            if (PlayerPrefs.HasKey(DeckNamePrefsKey))
            {
                SelectedDeckName = PlayerPrefs.GetString(DeckNamePrefsKey, "Custom Deck");
            }

            // Load Leader
            if (PlayerPrefs.HasKey(LeaderPrefsKey))
            {
                string leaderId = PlayerPrefs.GetString(LeaderPrefsKey, string.Empty);
                if (!string.IsNullOrEmpty(leaderId) && db.TryGetLeader(leaderId, out var leader))
                {
                    SelectedLeader = leader;
                }
            }

            if (SelectedLeader == null && PlayerPrefs.HasKey("Lobby_SelectedLeaderIndex"))
            {
                int idx = PlayerPrefs.GetInt("Lobby_SelectedLeaderIndex", 0);
                var prebuilt = GetPrebuiltDeck(idx);
                if (prebuilt != null && prebuilt.LeaderCard != null)
                {
                    SelectedLeader = prebuilt.LeaderCard;
                }
            }

            if (SelectedLeader != null && SelectedDeckData == null)
            {
                SelectedDeckData = GetPrebuiltDeckForLeader(SelectedLeader);
            }

            if (!PlayerPrefs.HasKey(PrefsKey)) return false;

            string saved = PlayerPrefs.GetString(PrefsKey, string.Empty);
            if (string.IsNullOrEmpty(saved)) return false;

            string[] ids = saved.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            if (ids == null || ids.Length == 0) return false;

            var loaded = new List<CardDataSO>();
            foreach (var id in ids)
            {
                if (db.TryGetCard(id, out var card) && card != null)
                {
                    loaded.Add(card);
                }
            }

            if (loaded.Count == RequiredDeckSize)
            {
                _selectedCards.Clear();
                _selectedCards.AddRange(loaded);
                return true;
            }

            return false;
        }
    }
}
