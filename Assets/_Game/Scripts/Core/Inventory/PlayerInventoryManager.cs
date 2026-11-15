using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Core.Deck;

namespace Game.Core.Inventory
{
    /// <summary>
    /// Quản lý dữ liệu người chơi bao gồm số lượng Coin và danh sách các Thủ lĩnh (Leader) đã sở hữu.
    /// Dữ liệu được lưu trữ và tải tự động thông qua PlayerPrefs.
    /// </summary>
    public static class PlayerInventoryManager
    {
        private const string CoinsPrefsKey = "PlayerInventory_Coins";
        private const string OwnedLeadersPrefsKey = "PlayerInventory_OwnedLeaders";

        // Mặc định cho tài khoản mới
        private const int DefaultInitialCoins = 1000;
        private const string DefaultStarterLeaderId = "leader_valeria";

        private static int _coins;
        private static readonly HashSet<string> _ownedLeaderIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static bool _isInitialized;

        public static int Coins
        {
            get
            {
                EnsureInitialized();
                return _coins;
            }
        }

        #region Initialization & Persistence

        private static void EnsureInitialized()
        {
            if (_isInitialized) return;

            // Load Coins
            if (PlayerPrefs.HasKey(CoinsPrefsKey))
            {
                _coins = PlayerPrefs.GetInt(CoinsPrefsKey, DefaultInitialCoins);
            }
            else
            {
                _coins = DefaultInitialCoins;
                PlayerPrefs.SetInt(CoinsPrefsKey, _coins);
            }

            // Load Owned Leaders
            _ownedLeaderIds.Clear();
            if (PlayerPrefs.HasKey(OwnedLeadersPrefsKey))
            {
                string rawIds = PlayerPrefs.GetString(OwnedLeadersPrefsKey, string.Empty);
                if (!string.IsNullOrEmpty(rawIds))
                {
                    string[] ids = rawIds.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (var id in ids)
                    {
                        if (!string.IsNullOrWhiteSpace(id))
                        {
                            _ownedLeaderIds.Add(id.Trim());
                        }
                    }
                }
            }

            // Nếu người chơi mới chưa có leader nào, tặng thủ lĩnh khởi đầu mặc định
            if (_ownedLeaderIds.Count == 0 && !string.IsNullOrEmpty(DefaultStarterLeaderId))
            {
                _ownedLeaderIds.Add(DefaultStarterLeaderId);
                SaveOwnedLeaders();
            }

            _isInitialized = true;
        }

        private static void SaveCoins()
        {
            PlayerPrefs.SetInt(CoinsPrefsKey, _coins);
            PlayerPrefs.Save();
        }

        private static void SaveOwnedLeaders()
        {
            string joined = string.Join(";", _ownedLeaderIds);
            PlayerPrefs.SetString(OwnedLeadersPrefsKey, joined);
            PlayerPrefs.Save();
        }

        #endregion

        #region Coin Methods

        /// <summary>
        /// Thêm số lượng coin vào tài khoản người chơi.
        /// </summary>
        public static void AddCoins(int amount)
        {
            if (amount <= 0) return;

            EnsureInitialized();
            _coins += amount;
            SaveCoins();
        }

        /// <summary>
        /// Tiêu hao coin. Trả về true nếu đủ tiền và giao dịch thành công.
        /// </summary>
        public static bool SpendCoins(int amount)
        {
            if (amount <= 0) return true;

            EnsureInitialized();
            if (_coins < amount)
            {
                return false;
            }

            _coins -= amount;
            SaveCoins();
            return true;
        }

        #endregion

        #region Leader Methods

        /// <summary>
        /// Lấy danh sách ID các Leader mà người chơi đã sở hữu.
        /// </summary>
        public static List<string> GetLeaderIds()
        {
            EnsureInitialized();
            return new List<string>(_ownedLeaderIds);
        }

        /// <summary>
        /// Mở khóa thêm một Leader. Trả về true nếu mở khóa thành công, false nếu đã sở hữu từ trước.
        /// </summary>
        public static bool UnlockLeader(string leaderId)
        {
            if (string.IsNullOrWhiteSpace(leaderId)) return false;

            EnsureInitialized();
            string trimmedId = leaderId.Trim();
            if (_ownedLeaderIds.Contains(trimmedId))
            {
                return false;
            }

            _ownedLeaderIds.Add(trimmedId);
            SaveOwnedLeaders();
            return true;
        }

        /// <summary>
        /// Kiểm tra xem Leader có ID này đã được người chơi sở hữu hay chưa.
        /// </summary>
        public static bool IsLeaderOwned(string leaderId)
        {
            if (string.IsNullOrWhiteSpace(leaderId)) return false;

            bool owned = _ownedLeaderIds.Contains(leaderId.Trim());
            Debug.Log($"[PlayerInventoryManager] {leaderId} {owned}");
            EnsureInitialized();
            return owned; //_ownedLeaderIds.Contains(leaderId.Trim());
        }

        /// <summary>
        /// In ra Console danh sách tên các Leader mà người chơi đang sở hữu.
        /// </summary>
#if UNITY_EDITOR
        [UnityEditor.MenuItem("Tools/Card Game/Debug Owned Leaders")]
#endif
        public static void DebugLeadersName()
        {
            EnsureInitialized();

            var db = SelectedDeckHolder.GetDatabase();
            var names = new List<string>();

            foreach (var id in _ownedLeaderIds)
            {
                if (db != null && db.TryGetLeader(id, out var leader) && leader != null)
                {
                    names.Add(leader.LeaderName);
                }
                else
                {
                    names.Add(id);
                }
            }

            Debug.Log($"<color=#33ccff><b>[PlayerInventoryManager] Các Leader đang sở hữu ({names.Count}):</b> {string.Join(", ", names)}</color>");
        }

        #endregion

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Tools/Card Game/Reset All PlayerPrefs & Inventory")]
        public static void ResetData()
        {
            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
            _isInitialized = false;
            EnsureInitialized();
            Debug.Log("<color=#55ff55><b>[PlayerInventoryManager] PlayerPrefs and Inventory have been reset to defaults!</b></color>");
        }
#endif
    }
}

