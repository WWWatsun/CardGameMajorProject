using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;
using Game.Networking.Shared.DTOs;

namespace Game.Networking.Discovery
{
    /// <summary>
    /// Lightweight UDP LAN discovery for pre-connection room browsing.
    /// FishNet remains responsible for the actual game connection and authority.
    /// </summary>
    public sealed class LanRoomDiscoveryService : MonoBehaviour
    {
        public const int DiscoveryPort = 47777;
        public const int ProtocolVersion = 1;
        public const int MaxPacketSize = 1024;
        public const float QueryIntervalSeconds = 2f;
        public const float AdvertisementIntervalSeconds = 1.5f;
        public const float RoomTtlSeconds = 5f;

        private const int Magic = 0x4347524D;
        private const int MaxTextBytes = 96;
        private const byte Query = 1;
        private const byte Advertisement = 2;
        private const byte Goodbye = 3;

        private UdpClient _browseSocket;
        private UdpClient _advertiseSocket;
        private bool _browsing;
        private bool _advertising;
        private float _nextQueryTime;
        private float _nextAdvertisementTime;
        private string _roomId;
        private RoomAdvertisementDto _advertisement;
        private readonly Dictionary<string, RoomAdvertisementDto> _rooms = new Dictionary<string, RoomAdvertisementDto>();

        public event Action<RoomAdvertisementDto> RoomAdvertised;
        public event Action<string> RoomRemoved;
        public IReadOnlyDictionary<string, RoomAdvertisementDto> Rooms => _rooms;
        public bool IsAdvertising => _advertising;

        public void StartBrowsing()
        {
            if (_browsing) return;
            try
            {
                _browseSocket = CreateSocket(true);
                _browsing = true;
                _nextQueryTime = 0f;
                SendQuery();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LanRoomDiscovery] Could not start browser: {ex.Message}");
                DisposeBrowseSocket();
            }
        }

        public void StopBrowsing()
        {
            _browsing = false;
            ClearRooms();
            if (!_advertising) DisposeBrowseSocket();
        }

        public void StartAdvertising(RoomAdvertisementDto advertisement)
        {
            if (advertisement == null || string.IsNullOrEmpty(advertisement.RoomId) || advertisement.GameplayPort == 0) return;
            StopAdvertising();
            try
            {
                _advertiseSocket = CreateSocket(true);
                _advertiseSocket.EnableBroadcast = true;
                _advertisement = advertisement.Clone();
                _roomId = _advertisement.RoomId;
                _advertising = true;
                _nextAdvertisementTime = 0f;
                SendAdvertisement(null);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LanRoomDiscovery] Could not advertise room: {ex.Message}");
                _advertising = false;
                DisposeAdvertiseSocket();
            }
        }

        public void UpdateAdvertisement(RoomAdvertisementDto advertisement)
        {
            if (!_advertising || advertisement == null || advertisement.RoomId != _roomId) return;
            _advertisement = advertisement.Clone();
            SendAdvertisement(null);
        }

        public void StopAdvertising()
        {
            if (_advertising && _advertisement != null)
            {
                try { SendPacket(Encode(Goodbye, _advertisement), new IPEndPoint(IPAddress.Broadcast, DiscoveryPort), _advertiseSocket); }
                catch { }
            }
            _advertising = false;
            _advertisement = null;
            _roomId = null;
            if (!_browsing) DisposeAdvertiseSocket();
        }

        private void Update()
        {
            if (_browsing)
            {
                if (Time.unscaledTime >= _nextQueryTime)
                {
                    _nextQueryTime = Time.unscaledTime + QueryIntervalSeconds;
                    SendQuery();
                }
            }

            if (_advertising)
            {
                if (Time.unscaledTime >= _nextAdvertisementTime)
                {
                    _nextAdvertisementTime = Time.unscaledTime + AdvertisementIntervalSeconds;
                    SendAdvertisement(null);
                }
            }

            ReceivePackets();
            ExpireRooms();
        }

        private void ReceivePackets()
        {
            ReceivePackets(_browseSocket);
            ReceivePackets(_advertiseSocket);
        }

        private void ReceivePackets(UdpClient socket)
        {
            if (socket == null) return;
            try
            {
                while (socket.Available > 0)
                {
                    IPEndPoint source = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = socket.Receive(ref source);
                    if (data == null || data.Length == 0 || data.Length > MaxPacketSize) continue;
                    DecodeAndHandle(data, source);
                }
            }
            catch (SocketException) { }
            catch (ObjectDisposedException) { }
            catch (Exception ex) { Debug.LogWarning($"[LanRoomDiscovery] Receive failed: {ex.Message}"); }
        }

        private void SendQuery()
        {
            if (_browseSocket == null || !_browsing) return;
            try
            {
                SendPacket(Encode(Query, null), new IPEndPoint(IPAddress.Broadcast, DiscoveryPort), _browseSocket);
            }
            catch (Exception ex) { Debug.LogWarning($"[LanRoomDiscovery] Query failed: {ex.Message}"); }
        }

        private void SendAdvertisement(IPEndPoint target)
        {
            if (_advertiseSocket == null || !_advertising || _advertisement == null) return;
            try
            {
                byte[] packet = Encode(Advertisement, _advertisement);
                SendPacket(packet, target ?? new IPEndPoint(IPAddress.Broadcast, DiscoveryPort), _advertiseSocket);
            }
            catch (Exception ex) { Debug.LogWarning($"[LanRoomDiscovery] Advertisement failed: {ex.Message}"); }
        }

        private static void SendPacket(byte[] packet, IPEndPoint endpoint, UdpClient socket)
        {
            if (packet == null || packet.Length > MaxPacketSize || socket == null) return;

            if (endpoint.Address.Equals(IPAddress.Broadcast))
            {
                var broadcastAddresses = GetBroadcastAddresses();
                for (int i = 0; i < broadcastAddresses.Count; i++)
                {
                    try
                    {
                        socket.Send(packet, packet.Length, new IPEndPoint(broadcastAddresses[i], endpoint.Port));
                    }
                    catch { }
                }
            }
            else
            {
                try
                {
                    socket.Send(packet, packet.Length, endpoint);
                }
                catch { }
            }
        }

        private static List<IPAddress> GetBroadcastAddresses()
        {
            var list = new List<IPAddress>();
            try
            {
                foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up)
                        continue;
                    if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback ||
                        ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Tunnel)
                        continue;

                    var ipProps = ni.GetIPProperties();
                    foreach (var u in ipProps.UnicastAddresses)
                    {
                        if (u.Address.AddressFamily != AddressFamily.InterNetwork)
                            continue;
                        if (u.IPv4Mask == null)
                            continue;

                        byte[] ipBytes = u.Address.GetAddressBytes();
                        byte[] maskBytes = u.IPv4Mask.GetAddressBytes();
                        if (ipBytes.Length != 4 || maskBytes.Length != 4)
                            continue;

                        byte[] bcastBytes = new byte[4];
                        for (int i = 0; i < 4; i++)
                            bcastBytes[i] = (byte)(ipBytes[i] | ~maskBytes[i]);

                        var bcast = new IPAddress(bcastBytes);
                        if (!list.Contains(bcast))
                            list.Add(bcast);
                    }
                }
            }
            catch { }

            if (!list.Contains(IPAddress.Broadcast))
                list.Add(IPAddress.Broadcast);

            return list;
        }

        private void DecodeAndHandle(byte[] data, IPEndPoint source)
        {
            using (var stream = new MemoryStream(data, false))
            using (var reader = new BinaryReader(stream, Encoding.UTF8))
            {
                if (data.Length < 6 || reader.ReadInt32() != Magic || reader.ReadByte() != ProtocolVersion) return;
                byte type = reader.ReadByte();
                if (type == Query)
                {
                    if (_advertising) SendAdvertisement(source);
                    return;
                }
                if (type != Advertisement && type != Goodbye) return;

                var room = ReadAdvertisement(reader, source);
                if (room == null) return;
                if (type == Goodbye)
                {
                    RemoveRoom(room.RoomId);
                    return;
                }

                room.LastSeenUtcTicks = DateTime.UtcNow.Ticks;
                _rooms[room.RoomId] = room;
                RoomAdvertised?.Invoke(room.Clone());
            }
        }

        private RoomAdvertisementDto ReadAdvertisement(BinaryReader reader, IPEndPoint source)
        {
            try
            {
                string roomId = ReadText(reader);
                string roomName = ReadText(reader);
                string mode = ReadText(reader);
                string state = ReadText(reader);
                ushort port = reader.ReadUInt16();
                int count = reader.ReadByte();
                int max = reader.ReadByte();
                if (string.IsNullOrEmpty(roomId) || port == 0 || max <= 0 || count < 0 || count > max) return null;
                return new RoomAdvertisementDto
                {
                    RoomId = roomId,
                    RoomName = string.IsNullOrEmpty(roomName) ? "LAN Room" : roomName,
                    HostAddress = source.Address.ToString(),
                    GameplayPort = port,
                    PlayerCount = count,
                    MaxPlayers = max,
                    Mode = string.IsNullOrEmpty(mode) ? "LAN" : mode,
                    State = string.IsNullOrEmpty(state) ? "Open" : state
                };
            }
            catch (Exception) { return null; }
        }

        private static byte[] Encode(byte type, RoomAdvertisementDto room)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Encoding.UTF8))
            {
                writer.Write(Magic);
                writer.Write((byte)ProtocolVersion);
                writer.Write(type);
                if (type != Query)
                {
                    WriteText(writer, room?.RoomId);
                    WriteText(writer, room?.RoomName);
                    WriteText(writer, room?.Mode);
                    WriteText(writer, room?.State);
                    writer.Write(room?.GameplayPort ?? 0);
                    writer.Write((byte)Mathf.Clamp(room?.PlayerCount ?? 0, 0, 255));
                    writer.Write((byte)Mathf.Clamp(room?.MaxPlayers ?? 0, 0, 255));
                }
                byte[] result = stream.ToArray();
                if (result.Length > MaxPacketSize) throw new InvalidDataException("Discovery packet exceeds maximum size.");
                return result;
            }
        }

        private static void WriteText(BinaryWriter writer, string value)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(value ?? string.Empty);
            if (bytes.Length > MaxTextBytes) Array.Resize(ref bytes, MaxTextBytes);
            writer.Write((byte)bytes.Length);
            writer.Write(bytes);
        }

        private static string ReadText(BinaryReader reader)
        {
            int length = reader.ReadByte();
            if (length > MaxTextBytes) throw new InvalidDataException("Text field is too long.");
            byte[] bytes = reader.ReadBytes(length);
            if (bytes.Length != length) throw new EndOfStreamException();
            return Encoding.UTF8.GetString(bytes);
        }

        private void ExpireRooms()
        {
            long cutoff = DateTime.UtcNow.AddSeconds(-RoomTtlSeconds).Ticks;
            var expired = new List<string>();
            foreach (var pair in _rooms)
            {
                if (pair.Value.LastSeenUtcTicks < cutoff) expired.Add(pair.Key);
            }
            foreach (string roomId in expired) RemoveRoom(roomId);
        }

        private void RemoveRoom(string roomId)
        {
            if (string.IsNullOrEmpty(roomId) || !_rooms.Remove(roomId)) return;
            RoomRemoved?.Invoke(roomId);
        }

        private void ClearRooms()
        {
            var ids = new List<string>(_rooms.Keys);
            _rooms.Clear();
            foreach (string id in ids) RoomRemoved?.Invoke(id);
        }

        private static UdpClient CreateSocket(bool bindDiscoveryPort)
        {
            var socket = new UdpClient(AddressFamily.InterNetwork);
            socket.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            socket.EnableBroadcast = true;
            socket.Client.Bind(new IPEndPoint(IPAddress.Any, bindDiscoveryPort ? DiscoveryPort : 0));
            return socket;
        }

        private void DisposeBrowseSocket()
        {
            if (_browseSocket == null) return;
            try { _browseSocket.Close(); } catch { }
            _browseSocket = null;
        }

        private void DisposeAdvertiseSocket()
        {
            if (_advertiseSocket == null) return;
            try { _advertiseSocket.Close(); } catch { }
            _advertiseSocket = null;
        }

        private void OnDestroy()
        {
            StopAdvertising();
            StopBrowsing();
            DisposeBrowseSocket();
            DisposeAdvertiseSocket();
        }
    }
}
