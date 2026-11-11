using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Game.Networking.CustomTransport
{
    public enum PacketType : byte
    {
        Handshake = 0,
        Disconnect = 1,
        RegisterHand = 2,
        PlayCard = 3,
        ActionRejected = 4,
        Snapshot = 5,
        RoomMembers = 6,
        DeckSelection = 7,
        SyncDeckSelections = 8,
        RequestState = 9,
        MapState = 10,
        SceneChange = 11,
        Ping = 12,
        Pong = 13
    }

    /// <summary>
    /// Custom TCP Socket Transport thay thế FishNet cho Đồ án.
    /// Hoạt động theo mô hình Client-Server authoritative, stream framing 7-byte header [Magic:2][Type:1][Length:4].
    /// Tự động dispatch gói tin an toàn lên Unity Main Thread qua ConcurrentQueue.
    /// </summary>
    public sealed class CustomNetworkTransport : MonoBehaviour
    {
        public static CustomNetworkTransport Instance { get; private set; }

        private const byte Magic0 = 0x43; // 'C'
        private const byte Magic1 = 0x47; // 'G'
        private const int HeaderSize = 7;
        private const int MaxPacketSize = 512 * 1024; // 512 KB
        private const int MaxClients = 4;

        public event Action<ulong> OnClientConnected;
        public event Action<ulong> OnClientDisconnected;
        public event Action OnDisconnectedFromServer;
        public event Action<ulong, PacketType, string> OnServerPacketReceived;
        public event Action<PacketType, string> OnClientPacketReceived;

        public bool IsServerStarted => _tcpListener != null;
        public bool IsClientStarted => _clientSocket != null && _clientSocket.Connected;
        public bool IsActive => IsServerStarted || IsClientStarted;
        public ulong LocalClientId { get; private set; } = 0;

        private readonly ConcurrentQueue<Action> _mainThreadQueue = new ConcurrentQueue<Action>();

        // Server state
        private TcpListener _tcpListener;
        private CancellationTokenSource _serverCts;
        private readonly Dictionary<ulong, ServerClientConnection> _serverClients = new Dictionary<ulong, ServerClientConnection>();
        private readonly object _serverClientsLock = new object();
        private ulong _nextClientId = 1;

        // Client state
        private TcpClient _clientSocket;
        private CancellationTokenSource _clientCts;
        private NetworkStream _clientStream;
        private readonly object _clientSendLock = new object();

        private sealed class ServerClientConnection
        {
            public ulong ClientId;
            public TcpClient Socket;
            public NetworkStream Stream;
            public readonly object SendLock = new object();
            public CancellationTokenSource Cts;
        }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Application.runInBackground = true;
        }

        private void Update()
        {
            while (_mainThreadQueue.TryDequeue(out var action))
            {
                try
                {
                    action?.Invoke();
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        private void OnDestroy()
        {
            StopAll();
        }

        private void OnApplicationQuit()
        {
            StopAll();
        }

        #region Server Methods

        public bool StartServer(int port)
        {
            StopAll();
            try
            {
                _serverCts = new CancellationTokenSource();
                _tcpListener = new TcpListener(IPAddress.Any, port);
                _tcpListener.Server.NoDelay = true;
                _tcpListener.Start(MaxClients);
                LocalClientId = 0;
                _nextClientId = 1;

                Task.Run(() => ServerAcceptLoop(_serverCts.Token));
                Debug.Log($"<color=#55ff55>[CustomNetworkTransport] Server listening on TCP port {port}.</color>");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[CustomNetworkTransport] Failed to start server on port {port}: {ex.Message}");
                StopServer();
                return false;
            }
        }

        private async Task ServerAcceptLoop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested && _tcpListener != null)
            {
                try
                {
                    var client = await _tcpListener.AcceptTcpClientAsync();
                    client.NoDelay = true;

                    ulong assignedId;
                    ServerClientConnection conn;
                    lock (_serverClientsLock)
                    {
                        if (_serverClients.Count >= MaxClients)
                        {
                            client.Close();
                            continue;
                        }

                        assignedId = _nextClientId++;
                        conn = new ServerClientConnection
                        {
                            ClientId = assignedId,
                            Socket = client,
                            Stream = client.GetStream(),
                            Cts = CancellationTokenSource.CreateLinkedTokenSource(ct)
                        };
                        _serverClients[assignedId] = conn;
                    }

                    // Gửi Handshake thông báo ClientId được cấp
                    ServerSend(assignedId, PacketType.Handshake, assignedId.ToString());

                    _mainThreadQueue.Enqueue(() =>
                    {
                        Debug.Log($"<color=#33ccff>[CustomNetworkTransport] Server accepted Client {assignedId}.</color>");
                        OnClientConnected?.Invoke(assignedId);
                    });

                    _ = Task.Run(() => ServerClientReadLoop(conn, conn.Cts.Token));
                }
                catch (ObjectDisposedException) { break; }
                catch (Exception ex)
                {
                    if (ct.IsCancellationRequested) break;
                    Debug.LogWarning($"[CustomNetworkTransport] Accept loop error: {ex.Message}");
                }
            }
        }

        private void ServerClientReadLoop(ServerClientConnection conn, CancellationToken ct)
        {
            byte[] headerBuffer = new byte[HeaderSize];
            while (!ct.IsCancellationRequested && conn.Socket != null && conn.Socket.Connected)
            {
                try
                {
                    if (!ReadExact(conn.Stream, headerBuffer, 0, HeaderSize)) break;

                    if (headerBuffer[0] != Magic0 || headerBuffer[1] != Magic1)
                    {
                        Debug.LogWarning($"[CustomNetworkTransport] Invalid magic byte from Client {conn.ClientId}.");
                        break;
                    }

                    PacketType type = (PacketType)headerBuffer[2];
                    int length = BitConverter.ToInt32(headerBuffer, 3);
                    if (length < 0 || length > MaxPacketSize)
                    {
                        Debug.LogWarning($"[CustomNetworkTransport] Invalid payload length ({length}) from Client {conn.ClientId}.");
                        break;
                    }

                    byte[] payload = new byte[length];
                    if (length > 0 && !ReadExact(conn.Stream, payload, 0, length)) break;

                    string json = length > 0 ? Encoding.UTF8.GetString(payload) : string.Empty;

                    if (type == PacketType.Pong) continue;

                    _mainThreadQueue.Enqueue(() =>
                    {
                        OnServerPacketReceived?.Invoke(conn.ClientId, type, json);
                    });
                }
                catch { break; }
            }

            RemoveServerClient(conn.ClientId);
        }

        private void RemoveServerClient(ulong clientId)
        {
            ServerClientConnection conn = null;
            lock (_serverClientsLock)
            {
                if (_serverClients.TryGetValue(clientId, out conn))
                {
                    _serverClients.Remove(clientId);
                }
            }

            if (conn != null)
            {
                try { conn.Cts?.Cancel(); } catch { }
                try { conn.Stream?.Close(); } catch { }
                try { conn.Socket?.Close(); } catch { }

                _mainThreadQueue.Enqueue(() =>
                {
                    Debug.Log($"<color=#ff6666>[CustomNetworkTransport] Client {clientId} disconnected from server.</color>");
                    OnClientDisconnected?.Invoke(clientId);
                });
            }
        }

        public void ServerBroadcast(PacketType type, string json, ulong excludeClientId = 0)
        {
            List<ServerClientConnection> clients;
            lock (_serverClientsLock)
            {
                clients = new List<ServerClientConnection>(_serverClients.Values);
            }

            foreach (var client in clients)
            {
                if (client.ClientId == excludeClientId) continue;
                SendFramedPacket(client.Stream, client.SendLock, type, json);
            }
        }

        public void ServerSend(ulong targetClientId, PacketType type, string json)
        {
            ServerClientConnection conn;
            lock (_serverClientsLock)
            {
                _serverClients.TryGetValue(targetClientId, out conn);
            }

            if (conn != null)
            {
                SendFramedPacket(conn.Stream, conn.SendLock, type, json);
            }
        }

        public List<ulong> GetConnectedClientIds()
        {
            var list = new List<ulong> { 0 }; // Host client is always 0
            lock (_serverClientsLock)
            {
                foreach (var k in _serverClients.Keys)
                {
                    list.Add(k);
                }
            }
            return list;
        }

        public void StopServer()
        {
            try { _serverCts?.Cancel(); } catch { }
            try { _tcpListener?.Stop(); } catch { }
            _tcpListener = null;

            lock (_serverClientsLock)
            {
                foreach (var client in _serverClients.Values)
                {
                    try { client.Cts?.Cancel(); } catch { }
                    try { client.Stream?.Close(); } catch { }
                    try { client.Socket?.Close(); } catch { }
                }
                _serverClients.Clear();
            }
        }

        #endregion

        #region Client Methods

        public bool StartClient(string host, int port)
        {
            StopAll();
            try
            {
                _clientCts = new CancellationTokenSource();
                _clientSocket = new TcpClient();
                _clientSocket.NoDelay = true;
                _clientSocket.Connect(host, port);
                _clientStream = _clientSocket.GetStream();

                Task.Run(() => ClientReadLoop(_clientCts.Token));
                Debug.Log($"<color=#33ccff>[CustomNetworkTransport] Client connected to TCP {host}:{port}.</color>");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[CustomNetworkTransport] Client connection failed to {host}:{port}: {ex.Message}");
                StopClient();
                return false;
            }
        }

        private void ClientReadLoop(CancellationToken ct)
        {
            byte[] headerBuffer = new byte[HeaderSize];
            while (!ct.IsCancellationRequested && _clientSocket != null && _clientSocket.Connected)
            {
                try
                {
                    if (!ReadExact(_clientStream, headerBuffer, 0, HeaderSize)) break;

                    if (headerBuffer[0] != Magic0 || headerBuffer[1] != Magic1)
                    {
                        Debug.LogWarning("[CustomNetworkTransport] Invalid magic byte from server.");
                        break;
                    }

                    PacketType type = (PacketType)headerBuffer[2];
                    int length = BitConverter.ToInt32(headerBuffer, 3);
                    if (length < 0 || length > MaxPacketSize)
                    {
                        Debug.LogWarning($"[CustomNetworkTransport] Invalid payload length ({length}) from server.");
                        break;
                    }

                    byte[] payload = new byte[length];
                    if (length > 0 && !ReadExact(_clientStream, payload, 0, length)) break;

                    string json = length > 0 ? Encoding.UTF8.GetString(payload) : string.Empty;

                    if (type == PacketType.Ping)
                    {
                        ClientSend(PacketType.Pong, string.Empty);
                        continue;
                    }

                    if (type == PacketType.Handshake)
                    {
                        if (ulong.TryParse(json, out ulong assignedId))
                        {
                            LocalClientId = assignedId;
                        }

                        _mainThreadQueue.Enqueue(() =>
                        {
                            Debug.Log($"<color=#55ff55>[CustomNetworkTransport] Client handshake successful! Assigned LocalClientId = {LocalClientId}</color>");
                            OnClientConnected?.Invoke(LocalClientId);
                        });
                        continue;
                    }

                    _mainThreadQueue.Enqueue(() =>
                    {
                        OnClientPacketReceived?.Invoke(type, json);
                    });
                }
                catch { break; }
            }

            _mainThreadQueue.Enqueue(() =>
            {
                Debug.LogWarning("<color=#ff6666>[CustomNetworkTransport] Client disconnected from server.</color>");
                StopClient();
                OnDisconnectedFromServer?.Invoke();
            });
        }

        public void ClientSend(PacketType type, string json)
        {
            if (_clientStream == null || _clientSocket == null || !_clientSocket.Connected) return;
            SendFramedPacket(_clientStream, _clientSendLock, type, json);
        }

        public void StopClient()
        {
            try { _clientCts?.Cancel(); } catch { }
            try { _clientStream?.Close(); } catch { }
            try { _clientSocket?.Close(); } catch { }
            _clientStream = null;
            _clientSocket = null;
        }

        #endregion

        public void StopAll()
        {
            StopServer();
            StopClient();
            LocalClientId = 0;
        }

        private static bool ReadExact(NetworkStream stream, byte[] buffer, int offset, int count)
        {
            int totalRead = 0;
            while (totalRead < count)
            {
                int read = stream.Read(buffer, offset + totalRead, count - totalRead);
                if (read <= 0) return false;
                totalRead += read;
            }
            return true;
        }

        private static void SendFramedPacket(NetworkStream stream, object sendLock, PacketType type, string json)
        {
            if (stream == null || !stream.CanWrite) return;
            try
            {
                byte[] payload = string.IsNullOrEmpty(json) ? Array.Empty<byte>() : Encoding.UTF8.GetBytes(json);
                byte[] header = new byte[HeaderSize];
                header[0] = Magic0;
                header[1] = Magic1;
                header[2] = (byte)type;
                byte[] lenBytes = BitConverter.GetBytes(payload.Length);
                Buffer.BlockCopy(lenBytes, 0, header, 3, 4);

                lock (sendLock)
                {
                    stream.Write(header, 0, HeaderSize);
                    if (payload.Length > 0)
                    {
                        stream.Write(payload, 0, payload.Length);
                    }
                    stream.Flush();
                }
            }
            catch { }
        }
    }
}
