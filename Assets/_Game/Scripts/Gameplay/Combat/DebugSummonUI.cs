using UnityEngine;
using Game.Core.Entities;
using Game.Networking.Connection;

namespace Game.Gameplay.Combat
{
    /// <summary>
    /// Giao diện Debug hiển thị 3 nút ở góc trên bên phải màn hình để thử nghiệm triệu hồi Creep, Elite Creep và Boss.
    /// Quyền hạn sinh Boss và quái do Host quản lý.
    /// </summary>
    public class DebugSummonUI : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private bool onlyShowOnHost = false;

        private GUIStyle _boxStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _labelStyle;
        private bool _stylesInitialized = false;

        private void InitStyles()
        {
            if (_stylesInitialized) return;

            _boxStyle = new GUIStyle(GUI.skin.box);
            _boxStyle.normal.background = MakeTex(2, 2, new Color(0.08f, 0.08f, 0.12f, 0.90f));

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _headerStyle.normal.textColor = new Color(1.0f, 0.85f, 0.2f);

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter
            };
            _labelStyle.normal.textColor = Color.white;

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold
            };

            _stylesInitialized = true;
        }

        private Texture2D MakeTex(int width, int height, Color col)
        {
            Color[] pix = new Color[width * height];
            for (int i = 0; i < pix.Length; ++i)
                pix[i] = col;
            Texture2D result = new Texture2D(width, height);
            result.SetPixels(pix);
            result.Apply();
            return result;
        }

        private void OnGUI()
        {
            var manager = NetworkConnectionManager.Instance;
            bool isNetworkActive = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
            bool isHost = !isNetworkActive || (manager != null && manager.IsHost);

            if (onlyShowOnHost && isNetworkActive && !isHost) return;

            InitStyles();

            float panelWidth = 200f;
            float panelHeight = 175f;
            float margin = 15f;
            float startX = Screen.width - panelWidth - margin;
            float startY = margin;

            GUI.Box(new Rect(startX, startY, panelWidth, panelHeight), GUIContent.none, _boxStyle);

            GUILayout.BeginArea(new Rect(startX + 8, startY + 8, panelWidth - 16, panelHeight - 16));

            string roleTag = !isNetworkActive ? "<color=#55ff55>[OFFLINE]</color>" : (isHost ? "<color=#55ff55>[HOST]</color>" : "<color=#ffaa55>[CLIENT]</color>");
            GUILayout.Label($"<b>SUMMON DEBUG {roleTag}</b>", _headerStyle);

            int aliveCount = EnemyWaveManager.Instance != null ? EnemyWaveManager.Instance.ActiveEnemyCount : 0;
            GUILayout.Label($"Enemies Alive: <b>{aliveCount}</b>", _labelStyle);
            GUILayout.Space(4);

            // Luôn cho phép bấm nút: Host/Offline thì triệu hồi trực tiếp, Client thì gửi yêu cầu lên Host
            GUI.enabled = true;

            // 1. Nút Summon Creep (Xanh lá)
            GUI.color = new Color(0.4f, 0.95f, 0.4f);
            if (GUILayout.Button("⚔ Summon Creep", _buttonStyle, GUILayout.Height(28)))
            {
                if (EnemyWaveManager.Instance != null)
                {
                    EnemyWaveManager.Instance.RequestSummon(EnemyTier.Creep);
                }
            }

            // 2. Nút Summon Elite Creep (Cam)
            GUI.color = new Color(1.0f, 0.65f, 0.2f);
            if (GUILayout.Button("★ Summon Elite", _buttonStyle, GUILayout.Height(28)))
            {
                if (EnemyWaveManager.Instance != null)
                {
                    EnemyWaveManager.Instance.RequestSummon(EnemyTier.EliteCreep);
                }
            }

            // 3. Nút Summon Boss (Đỏ / Tím)
            GUI.color = new Color(1.0f, 0.35f, 0.45f);
            if (GUILayout.Button("☠ Summon Boss", _buttonStyle, GUILayout.Height(28)))
            {
                if (EnemyWaveManager.Instance != null)
                {
                    EnemyWaveManager.Instance.RequestSummon(EnemyTier.Boss);
                }
            }

            GUI.color = Color.white;

            if (isNetworkActive && !isHost)
            {
                GUILayout.Label("<color=#aaaaaa><i>(Requests Host to spawn)</i></color>", _labelStyle);
            }

            GUILayout.EndArea();
        }
    }
}
