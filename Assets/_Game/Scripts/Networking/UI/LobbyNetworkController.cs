using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Game.Networking.Connection;

namespace Game.Networking.UI
{
    /// <summary>
    /// Lưu trữ thông số khởi chạy được chọn từ màn hình Lobby trước khi chuyển sang Scene chiến đấu.
    /// </summary>
    public static class LobbyLaunchConfig
    {
        public static bool HasConfig { get; set; } = false;
        public static NetworkRole DesiredRole { get; set; } = NetworkRole.None;
        public static string TargetIp { get; set; } = "127.0.0.1";
        public static ushort TargetPort { get; set; } = 7777;
        public static string LastErrorMessage { get; set; } = null;

        public static void Reset()
        {
            HasConfig = false;
            DesiredRole = NetworkRole.None;
            TargetIp = "127.0.0.1";
            TargetPort = 7777;
        }
    }

    /// <summary>
    /// Điều khiển giao diện màn hình Lobby (Lobby_Viet.unity).
    /// Cung cấp 2 lựa chọn chính: Host Game (Tạo phòng) hoặc Connect to Server (Vào phòng).
    /// </summary>
    public class LobbyNetworkController : MonoBehaviour
    {
        [Header("Scene Configuration")]
        [SerializeField] private string combatSceneName = "BossWithBT_Viet";

        [Header("Default Connection Settings")]
        [SerializeField] private string targetIp = "127.0.0.1";
        [SerializeField] private ushort targetPort = 7777;

        private string _portInput = "7777";
        private string _statusMessage = "Select an option to start:";
        private bool _isClone = false;

        private void Start()
        {
            _isClone = NetworkConnectionManager.IsParrelSyncClone();

            // Tự động phát hiện port của Host nếu Host đang chạy trên máy này
            ushort detectedPort = NetworkConnectionManager.GetLastActiveHostPort(targetPort);
            targetPort = detectedPort;
            _portInput = targetPort.ToString();

            if (!string.IsNullOrEmpty(LobbyLaunchConfig.LastErrorMessage))
            {
                _statusMessage = $"<color=#ff4444><b>[!] {LobbyLaunchConfig.LastErrorMessage}</b></color>";
                LobbyLaunchConfig.LastErrorMessage = null;
            }
            else if (_isClone)
            {
                _statusMessage = "<color=#33ccff>ParrelSync Clone detected. Ready to join Host!</color>";
            }
            else
            {
                _statusMessage = "<color=#55ff55>Ready to Host or Join game.</color>";
            }
        }

        public void HostGame()
        {
            if (ushort.TryParse(_portInput, out ushort parsedPort))
            {
                targetPort = parsedPort;
            }

            LobbyLaunchConfig.HasConfig = true;
            LobbyLaunchConfig.DesiredRole = NetworkRole.Host;
            LobbyLaunchConfig.TargetIp = "127.0.0.1";
            LobbyLaunchConfig.TargetPort = targetPort;

            _statusMessage = $"<color=#55ff55>Starting Authoritative LAN Host on port {targetPort}...</color>";
            Debug.Log($"[LobbyNetworkController] Host selected. Loading scene '{combatSceneName}'...");
            SceneManager.LoadScene(combatSceneName);
        }

        public void ConnectToServer()
        {
            if (ushort.TryParse(_portInput, out ushort parsedPort))
            {
                targetPort = parsedPort;
            }

            string resolvedIp = string.IsNullOrEmpty(targetIp) ? "127.0.0.1" : targetIp.Trim();

            // Kiểm tra trước: Nếu là localhost mà port đang trống (không có Host nào chạy) -> Dừng tại Lobby, không vô game!
            if (resolvedIp == "127.0.0.1" || resolvedIp == "localhost")
            {
                if (NetworkConnectionManager.IsPortAvailable(targetPort))
                {
                    _statusMessage = $"<color=#ff4444><b>[Connection Failed] No Host running on {resolvedIp}:{targetPort}!\nPlease start Host first.</b></color>";
                    Debug.LogWarning($"[LobbyNetworkController] Port {targetPort} is idle (no Host running). Staying in Lobby.");
                    return;
                }
            }

            LobbyLaunchConfig.HasConfig = true;
            LobbyLaunchConfig.DesiredRole = NetworkRole.Client;
            LobbyLaunchConfig.TargetIp = resolvedIp;
            LobbyLaunchConfig.TargetPort = targetPort;

            _statusMessage = $"<color=#33ccff>Connecting to {resolvedIp}:{targetPort}...</color>";
            Debug.Log($"[LobbyNetworkController] Host active. Loading scene '{combatSceneName}'...");
            SceneManager.LoadScene(combatSceneName);
        }

        private void OnGUI()
        {
            // Thiết kế giao diện trung tâm Lobby sang trọng phong cách Card Combat
            float boxWidth = 460f;
            float boxHeight = 420f;
            float xPos = (Screen.width - boxWidth) * 0.5f;
            float yPos = (Screen.height - boxHeight) * 0.5f;

            GUI.Box(new Rect(xPos, yPos, boxWidth, boxHeight), GUIContent.none);

            GUILayout.BeginArea(new Rect(xPos + 25f, yPos + 20f, boxWidth - 50f, boxHeight - 40f));

            // Title
            GUILayout.Space(10);
            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            GUILayout.Label("<color=#ffcc00>CARD BATTLE OVERLORD</color>", titleStyle);

            var subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Italic,
                alignment = TextAnchor.MiddleCenter
            };
            GUILayout.Label("<color=#cccccc>Authoritative LAN Co-op Combat</color>", subtitleStyle);

            GUILayout.Space(15);
            var statusStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleCenter
            };
            GUILayout.Label(_statusMessage, statusStyle);

            if (_isClone)
            {
                GUILayout.Label("<color=#33ffff><b>[ParrelSync Clone Instance]</b></color>", statusStyle);
            }

            GUILayout.Space(15);

            // Nút 1: Host Game
            var hostButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold
            };

            GUI.backgroundColor = new Color(0.2f, 0.8f, 0.3f, 1f); // Xanh lá nổi bật
            if (GUILayout.Button("1. HOST GAME (Create Room)", hostButtonStyle, GUILayout.Height(50)))
            {
                HostGame();
            }

            GUI.backgroundColor = Color.white;
            GUILayout.Space(15);

            // Cấu hình kết nối cho Client
            GUILayout.Label("<b>Join Existing Game (Client):</b>");
            GUILayout.BeginHorizontal();
            GUILayout.Label("IP:", GUILayout.Width(35));
            targetIp = GUILayout.TextField(targetIp, GUILayout.Width(180));
            GUILayout.Label("Port:", GUILayout.Width(35));
            _portInput = GUILayout.TextField(_portInput, GUILayout.Width(70));
            if (ushort.TryParse(_portInput, out ushort p)) targetPort = p;

            if (GUILayout.Button("Auto", GUILayout.Width(45)))
            {
                ushort detected = NetworkConnectionManager.GetLastActiveHostPort(7777);
                targetPort = detected;
                _portInput = detected.ToString();
                targetIp = "127.0.0.1";
                _statusMessage = $"<color=#55ff55>Detected active host port: {detected}</color>";
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(8);

            // Nút 2: Connect to Server
            var joinButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold
            };

            GUI.backgroundColor = new Color(0.2f, 0.6f, 1.0f, 1f); // Xanh dương sang trọng
            if (GUILayout.Button("2. CONNECT TO SERVER (Join Room)", joinButtonStyle, GUILayout.Height(50)))
            {
                ConnectToServer();
            }

            GUI.backgroundColor = Color.white;

            GUILayout.Space(15);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Quit Game", GUILayout.Height(28)))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }
    }
}
