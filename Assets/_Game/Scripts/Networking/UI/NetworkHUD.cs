using UnityEngine;
using Unity.Behavior;
using Game.Gameplay.Combat;
using Game.Gameplay.Combat.Entities;
using Game.Networking.Connection;

namespace Game.Networking.UI
{
    /// <summary>
    /// Giao diện HUD điều khiển mạng LAN tiện lợi (OnGUI) trên scene BossWithBT_Viet.
    /// Vị trí góc trên bên phải (Top-Right), không bị đè lên Debug Panel (F1 / Tab) ở góc trái.
    /// Hỗ trợ phím tắt F2 hoặc nút [-] để thu nhỏ / phóng to.
    /// </summary>
    public class NetworkHUD : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private string targetIp = "127.0.0.1";
        [SerializeField] private ushort targetPort = 7777;
        [SerializeField] private bool showHUD = true;
        [SerializeField] private bool isMinimized = false;

#if UNITY_EDITOR
        private string targetPortInput = "7777";
        private bool isReconnecting = false;
#endif

        [Header("Scene References")]
        [SerializeField] private BehaviorGraphAgent bossBehaviorAgent;

        private void Start()
        {
            if (bossBehaviorAgent == null)
            {
                bossBehaviorAgent = FindFirstObjectByType<BehaviorGraphAgent>();
            }

            var manager = NetworkConnectionManager.Instance;
            if (manager != null)
            {
                targetPort = NetworkConnectionManager.GetLastActiveHostPort(manager.ServerPort);
#if UNITY_EDITOR
                targetPortInput = targetPort.ToString();
#endif
                manager.OnRoleStarted += HandleRoleStarted;
                if (manager.IsConnected)
                {
                    ConfigureBossAuthority(manager.IsHost);
                }
            }
        }

        private void OnDestroy()
        {
            var manager = NetworkConnectionManager.Instance;
            if (manager != null)
            {
                manager.OnRoleStarted -= HandleRoleStarted;
            }
        }

        private void HandleRoleStarted(NetworkRole role)
        {
            ConfigureBossAuthority(role == NetworkRole.Host);
        }

#if UNITY_EDITOR
        private System.Collections.IEnumerator ReconnectRoutine(string ip, ushort port)
        {
            if (isReconnecting) yield break;
            isReconnecting = true;

            var manager = NetworkConnectionManager.Instance;
            if (manager != null)
            {
                Debug.Log($"<color=yellow>[NetworkHUD] Cleaning up previous connection before reconnecting...</color>");
                manager.Disconnect();
                yield return new WaitForSeconds(0.25f);

                if (ip == "127.0.0.1" || ip == "localhost")
                {
                    port = NetworkConnectionManager.GetLastActiveHostPort(port);
                    targetPort = port;
                    targetPortInput = port.ToString();
                }

                Debug.Log($"<color=#33ccff>[NetworkHUD] Reconnecting Client to {ip}:{port}...</color>");
                manager.StartClient(ip, port);
                ConfigureBossAuthority(isHost: false);
            }

            yield return new WaitForSeconds(0.5f);
            isReconnecting = false;
        }

        private void Update()
        {
            // Phím F2 để đóng/mở nhanh Network HUD
#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.f2Key.wasPressedThisFrame)
            {
                isMinimized = !isMinimized;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F2))
            {
                isMinimized = !isMinimized;
            }
#endif
        }

        private void OnGUI()
        {
            if (!showHUD) return;

            var manager = NetworkConnectionManager.Instance;
            if (manager == null) return;

            // Đặt panel ở góc trên bên phải (Top-Right), hoàn toàn tách biệt khỏi Deck Debug Panel ở góc trái
            float panelWidth = 270f;
            float xPos = Screen.width - panelWidth - 15f;
            float yPos = 15f;

            if (isMinimized)
            {
                GUILayout.BeginArea(new Rect(xPos, yPos, panelWidth, 34), GUI.skin.box);
                GUILayout.BeginHorizontal();
                string statusText = manager.IsConnected ? $"<color=#55ff55>{manager.CurrentRole}</color>" : "Offline";
                GUILayout.Label($"<b>[F2] LAN: {statusText}</b>");
                if (GUILayout.Button("[+]", GUILayout.Width(35), GUILayout.Height(22)))
                {
                    isMinimized = false;
                }
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
                return;
            }

            int currentMemberCount = manager.IsHost ? (manager.HostSession?.PlayerCount ?? 1) : (NetworkCombatBridge.Instance?.LatestSnapshot.Players?.Length ?? 1);
            float panelHeight = manager.IsConnected ? Mathf.Max(420f, 310f + currentMemberCount * 26f) : 290f;
            GUILayout.BeginArea(new Rect(xPos, yPos, panelWidth, panelHeight), GUI.skin.box);

            // Header với nút thu nhỏ
            GUILayout.BeginHorizontal();
            GUILayout.Label("<color=#33ccff><b>[NETWORK LAN CONTROLLER]</b></color>");
            if (GUILayout.Button("[-]", GUILayout.Width(28), GUILayout.Height(20)))
            {
                isMinimized = true;
            }
            GUILayout.EndHorizontal();

            if (!manager.IsEffectivelyConnected)
            {
                if (manager.IsConnected && manager.HasConnectedBefore)
                {
                    // Chỉ hiển thị khi ĐÃ TỪNG KẾT NỐI VÀ ĐANG TRONG TRẬN THỰC TẾ nhưng sau đó bị đứt kết nối
                    GUILayout.Space(5);
                    GUILayout.Label("<color=#ff4444><b>[!] LOST CONNECTION TO HOST</b></color>");
                    GUILayout.Space(5);

                    GUILayout.BeginHorizontal();
                    GUILayout.Label("IP:", GUILayout.Width(25));
                    targetIp = GUILayout.TextField(targetIp, GUILayout.Width(110));
                    GUILayout.Label("Port:", GUILayout.Width(32));
                    targetPortInput = GUILayout.TextField(targetPortInput);
                    if (ushort.TryParse(targetPortInput, out ushort parsedPortLost)) targetPort = parsedPortLost;
                    GUILayout.EndHorizontal();

                    GUILayout.Space(4);
                    if (GUILayout.Button(isReconnecting ? "Reconnecting..." : $"Reconnect Client ({targetIp}:{targetPort})", GUILayout.Height(32)) && !isReconnecting)
                    {
                        StartCoroutine(ReconnectRoutine(targetIp, targetPort));
                    }
                    GUILayout.Space(3);
                    if (GUILayout.Button("Reset to Offline", GUILayout.Height(25)))
                    {
                        manager.Disconnect();
                        ConfigureBossAuthority(isHost: true);
                    }
                    GUILayout.Space(3);
                    if (GUILayout.Button("<- Return to Lobby", GUILayout.Height(24)))
                    {
                        manager.Disconnect();
                        UnityEngine.SceneManagement.SceneManager.LoadScene("Lobby_Viet");
                    }
                }
                else
                {
                    // Bình thường khi Offline
                    GUILayout.Space(5);
                    if (GUILayout.Button("1. Start Host (LAN Server + P1)", GUILayout.Height(35)))
                    {
                        manager.StartHost();
                        ConfigureBossAuthority(isHost: true);
                    }

                    GUILayout.Space(5);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("IP:", GUILayout.Width(25));
                    targetIp = GUILayout.TextField(targetIp, GUILayout.Width(110));
                    GUILayout.Label("Port:", GUILayout.Width(32));
                    targetPortInput = GUILayout.TextField(targetPortInput);
                    if (ushort.TryParse(targetPortInput, out ushort parsedPortOffline)) targetPort = parsedPortOffline;
                    GUILayout.EndHorizontal();

                    GUILayout.Space(4);
                    if (GUILayout.Button($"2. Join Client ({targetIp}:{targetPort})", GUILayout.Height(30)))
                    {
                        manager.StartClient(targetIp, targetPort);
                        ConfigureBossAuthority(isHost: false);
                    }

                    GUILayout.Space(4);
                    if (GUILayout.Button("<- Return to Lobby", GUILayout.Height(24)))
                    {
                        manager.Disconnect();
                        UnityEngine.SceneManagement.SceneManager.LoadScene("Lobby_Viet");
                    }
                }
            }
            else
            {
                GUILayout.Space(5);
                GUILayout.Label($"Role: <b><color=#55ff55>{manager.CurrentRole}</color></b> (Port: <b>{manager.ServerPort}</b>)");
                GUILayout.Label($"Connected: <b>YES</b>");

                if (manager.IsHost && manager.HostSession != null)
                {
                    GUILayout.Label($"Server Tick: <b>{manager.HostSession.CurrentTick}</b>");
                    GUILayout.Label($"Players in Session: <b>{manager.HostSession.PlayerCount}</b>");

                    // Đồng bộ chuẩn xác theo thực thể Boss trong Scene (500 HP)
                    if (manager.HostSession.Boss != null)
                    {
                        var boss = manager.HostSession.Boss;
                        GUILayout.Label($"Boss HP: <b>{boss.CurrentHp} / {boss.MaxHp}</b>");
                        GUILayout.Label($"Break Gauge: <b>{boss.CurrentBreakGauge:F0} / {boss.MaxBreakGauge:F0}</b>");
                        GUILayout.Label($"Boss Broken: <b>{(boss.IsBroken ? "<color=yellow>YES (x1.5 Dmg)</color>" : "No")}</b>");
                    }

                    // Thông tin Party Members (Hỗ trợ 1 - 4 người chơi thời gian thực)
                    GUILayout.Space(3);
                    GUILayout.Label("<b>--- PARTY MEMBERS ---</b>");
                    foreach (var kvp in manager.HostSession.Players)
                    {
                        var p = kvp.Value;
                        string hpText = p.IsAlive ? $"{p.CurrentHp}/{p.MaxHp} HP" : "<color=red>DEFEATED</color>";
                        string tag = kvp.Key == 0 ? "<color=#55ff55>[P1/Host]</color>" : $"<color=#33ccff>[P{kvp.Key + 1}]</color>";
                        GUILayout.Label($"{tag} {p.PlayerName}: <b>{hpText}</b>");
                    }

                    // Nút hỗ trợ hồi sinh người chơi nếu bị Boss đánh bại trong lúc thử nghiệm
                    var scenePlayer = FindFirstObjectByType<PlayerCombatEntity>();
                    if (scenePlayer != null && !scenePlayer.IsAlive)
                    {
                        if (GUILayout.Button("<color=#ff6666><b>Revive Player (Heal 100)</b></color>", GUILayout.Height(24)))
                        {
                            scenePlayer.Revive(100);
                        }
                    }

                    // Hỗ trợ mô phỏng kiểm thử 2, 3, 4 người chơi ngay trên 1 màn hình
                    GUILayout.Space(4);
                    if (manager.HostSession.PlayerCount < 4)
                    {
                        ulong nextSimId = (ulong)manager.HostSession.PlayerCount;
                        if (GUILayout.Button($"<color=#ffff55>+ Simulate P{nextSimId + 1} Join (Local Test)</color>", GUILayout.Height(22)))
                        {
                            var startingCards = new System.Collections.Generic.List<Game.Core.Cards.CardDataSO>();
                            var deckCtrl = FindFirstObjectByType<PlayerDeckController>();
                            if (deckCtrl != null && deckCtrl.DeckSystem != null)
                            {
                                foreach (var c in deckCtrl.Hand) { if (c?.Data != null) startingCards.Add(c.Data); }
                            }
                            manager.HostSession.AddPlayer(nextSimId, $"Player {nextSimId + 1} (Mock)", startingCards, 100, $"player_{nextSimId}");
                            Debug.Log($"<color=#55ffff><b>[Simulation] Simulated Player {nextSimId + 1} has joined the session!</b></color>");
                        }
                    }

                    // Cho phép mô phỏng từng player đánh bài
                    if (manager.HostSession.PlayerCount > 1)
                    {
                        for (ulong simId = 1; simId < (ulong)manager.HostSession.PlayerCount; simId++)
                        {
                            var simP = manager.HostSession.GetPlayer(simId);
                            if (simP != null && simP.IsAlive && GUILayout.Button($"P{simId + 1}: Attack Boss with Card", GUILayout.Height(20)))
                            {
                                if (simP.DeckSystem != null && simP.DeckSystem.Hand.Count > 0 && manager.HostSession.Boss != null)
                                {
                                    var card = simP.DeckSystem.Hand[0];
                                    var action = new Game.Networking.Shared.Contracts.PlayCardAction(card.RuntimeInstanceId, manager.HostSession.Boss.EntityId);
                                    manager.HostSession.ProcessAction(action, simId, out var res);
                                    Debug.Log($"<color=#ffff55><b>[Simulation] P{simId + 1} played {card.Data?.CardName ?? "Card"} on Boss! Valid: {res.IsValid}</b></color>");
                                }
                            }
                        }
                    }
                }
                else
                {
                    // Giao diện Client hiển thị từ Server Snapshot
                    var bridge = NetworkCombatBridge.Instance != null ? NetworkCombatBridge.Instance : FindFirstObjectByType<NetworkCombatBridge>();
                    if (bridge != null && bridge.HasSnapshot)
                    {
                        var snapshot = bridge.LatestSnapshot;
                        GUILayout.Label($"Server Tick: <b>{snapshot.ServerTick}</b>");
                        GUILayout.Label($"Players in Session: <b>{(snapshot.Players != null ? snapshot.Players.Length : 1)}</b>");

                        if (snapshot.Boss.MaxHp > 0)
                        {
                            var b = snapshot.Boss;
                            GUILayout.Label($"Boss HP: <b>{b.CurrentHp} / {b.MaxHp}</b>");
                            GUILayout.Label($"Break Gauge: <b>{b.CurrentBreakGauge:F0} / {b.MaxBreakGauge:F0}</b>");
                            GUILayout.Label($"Boss Broken: <b>{(b.IsBroken ? "<color=yellow>YES (x1.5 Dmg)</color>" : "No")}</b>");
                        }

                        // Danh sách toàn bộ Party từ góc nhìn của Client
                        if (snapshot.Players != null && snapshot.Players.Length > 0)
                        {
                            GUILayout.Space(3);
                            GUILayout.Label("<b>--- PARTY MEMBERS ---</b>");
                            for (int i = 0; i < snapshot.Players.Length; i++)
                            {
                                var p = snapshot.Players[i];
                                string hpText = p.IsAlive ? $"{p.CurrentHp}/{p.MaxHp} HP" : "<color=red>DEFEATED</color>";
                                string tag = p.ClientId == bridge.LocalClientId ? "<color=#ffff55>[You]</color>" : (p.ClientId == 0 ? "<color=#55ff55>[P1/Host]</color>" : $"<color=#33ccff>[P{p.ClientId + 1}]</color>");
                                GUILayout.Label($"{tag} {p.PlayerName}: <b>{hpText}</b>");
                            }
                        }
                    }
                    else
                    {
                        GUILayout.Label("<i>Syncing with Host...</i>");
                    }
                }

                GUILayout.Space(5);
                if (GUILayout.Button("Disconnect", GUILayout.Height(26)))
                {
                    manager.Disconnect();
                    ConfigureBossAuthority(isHost: true);
                }

                GUILayout.Space(3);
                if (GUILayout.Button("<- Return to Lobby", GUILayout.Height(24)))
                {
                    manager.Disconnect();
                    UnityEngine.SceneManagement.SceneManager.LoadScene("Lobby_Viet");
                }
            }

            GUILayout.EndArea();
        }
#endif

        private void ConfigureBossAuthority(bool isHost)
        {
            if (bossBehaviorAgent == null)
            {
                bossBehaviorAgent = FindFirstObjectByType<BehaviorGraphAgent>();
            }

            if (bossBehaviorAgent != null)
            {
                // Chỉ có Host mới chạy Behavior Tree của Boss
                bossBehaviorAgent.enabled = isHost;
                Debug.Log($"[NetworkHUD] Boss BehaviorGraphAgent enabled = {isHost} (Authority: {(isHost ? "Host" : "Client")})");
            }
        }
    }
}
