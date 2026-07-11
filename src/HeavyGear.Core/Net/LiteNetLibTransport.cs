using LiteNetLib;
using LiteNetLib.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace HeavyGear.Net
{
    /// <summary>
    /// LAN transport backed by LiteNetLib 1.3.x UDP.
    ///
    /// Host  : LiteNetLibTransport.CreateHost(port)
    /// Client: LiteNetLibTransport.Connect(address, port)
    ///
    /// Discovery: call DiscoverLAN(port) on a background thread; it fires
    /// SessionDiscovered for each host that responds within DiscoveryTimeoutMs ms.
    /// </summary>
    public sealed class LiteNetLibTransport : ITransport, INetEventListener
    {
        // ── Constants ─────────────────────────────────────────────────────
        public const int DefaultPort = 7777;
        public const int DiscoveryTimeoutMs = 1500;
        private const string ConnectionKey = "HeavyGear";

        // Reserved leading bytes for transport-level control messages. Real
        // application packets always start with a HeavyGear.PacketType byte
        // (0-6), so these are chosen well clear of that range.
        private const byte ControlStartGame = 0xFF;
        private const byte ControlAssignIndex = 0xFE;
        private const byte ControlRosterCount = 0xFD;
        private const byte ControlRelayed = 0xFC;

        // ── State ─────────────────────────────────────────────────────────
        private readonly NetManager _manager;
        private readonly bool _isHost;
        private bool _gameStarted;
        private bool _disposed;

        // Host-only: stable index assigned to each connected peer (host is
        // always 0; the first remote peer is 1, and so on). Indices are never
        // reused within a session, so a mid-game disconnect/reconnect can't
        // collide with a still-referenced index elsewhere in game state.
        private readonly Dictionary<NetPeer, int> _peerIndices = new Dictionary<NetPeer, int>();
        private int _nextPlayerIndex = 1;

        // Client-only: this transport's own assigned index (-1 until the host's
        // handshake arrives) and the most recently known total player count.
        private int _localPlayerIndex;
        private int _knownPlayerCount = 1;

        // ── ITransport ────────────────────────────────────────────────────
        public bool IsHost => _isHost;
        public bool IsConnected => _manager.ConnectedPeersCount > 0;
        public int PlayerCount => _isHost ? _peerIndices.Count + 1 : _knownPlayerCount;
        public int LocalPlayerIndex => _localPlayerIndex;

        public event Action<int, string> PlayerJoined;
        public event Action<int> PlayerLeft;
        public event Action SessionEnded;
        public event Action<BinaryReader, int> PacketReceived;

        // ── Discovery ─────────────────────────────────────────────────────
        /// <summary>Fired on any thread when a LAN host is found during DiscoverLAN.</summary>
        public static event Action<IPEndPoint, string> SessionDiscovered;

        // ── Factory ───────────────────────────────────────────────────────
        /// <summary>Start hosting on the given port.</summary>
        public static LiteNetLibTransport CreateHost(int port = DefaultPort)
        {
            var t = new LiteNetLibTransport(isHost: true);
            t._manager.Start(port);
            return t;
        }

        /// <summary>Connect to a specific host as a client.</summary>
        public static LiteNetLibTransport Connect(string address, int port = DefaultPort)
        {
            var t = new LiteNetLibTransport(isHost: false);
            t._manager.Start();
            t._manager.Connect(address, port, ConnectionKey);
            return t;
        }

        /// <summary>
        /// Broadcast a UDP discovery request and collect responses for DiscoveryTimeoutMs ms.
        /// Fires SessionDiscovered for each host found. Safe to call on a background thread.
        /// </summary>
        public static void DiscoverLAN(int port = DefaultPort)
        {
            var listener = new EventBasedNetListener();
            var probe = new NetManager(listener) { UnconnectedMessagesEnabled = true };
            probe.Start();

            listener.NetworkReceiveUnconnectedEvent += (ep, reader, type) =>
            {
                if (type != UnconnectedMessageType.BasicMessage) return;
                string name = reader.AvailableBytes > 0 ? reader.GetString() : ep.ToString();
                reader.Recycle();
                SessionDiscovered?.Invoke(ep, name);
            };

            try
            {
                var writer = new NetDataWriter();
                writer.Put("discover");
                probe.SendUnconnectedMessage(writer, new IPEndPoint(IPAddress.Broadcast, port));

                int elapsed = 0;
                while (elapsed < DiscoveryTimeoutMs)
                {
                    probe.PollEvents();
                    Thread.Sleep(50);
                    elapsed += 50;
                }
            }
            finally
            {
                probe.Stop();
            }
        }

        // ── Constructor ───────────────────────────────────────────────────
        private LiteNetLibTransport(bool isHost)
        {
            _isHost = isHost;
            _localPlayerIndex = isHost ? 0 : -1;
            _manager = new NetManager(this) { UnconnectedMessagesEnabled = true };
        }

        // ── ITransport ────────────────────────────────────────────────────
        public void Update() => _manager?.PollEvents();

        public void SendToAll(byte[] data, bool reliable = true)
        {
            var method = reliable ? DeliveryMethod.ReliableOrdered : DeliveryMethod.Unreliable;
            _manager.SendToAll(data, method);
        }

        public void SendToHost(byte[] data, bool reliable = true)
        {
            var method = reliable ? DeliveryMethod.ReliableOrdered : DeliveryMethod.Unreliable;
            _manager.FirstPeer?.Send(data, method);
        }

        public void StartGame()
        {
            if (!_isHost || _gameStarted) return;
            _gameStarted = true;
            var writer = new NetDataWriter();
            writer.Put(ControlStartGame);
            _manager.SendToAll(writer, DeliveryMethod.ReliableOrdered);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _manager?.Stop();
        }

        // ── INetEventListener ─────────────────────────────────────────────
        public void OnPeerConnected(NetPeer peer)
        {
            if (!_isHost)
                return; // client: its own index/roster count arrive via OnNetworkReceive

            int index = _nextPlayerIndex++;
            _peerIndices[peer] = index;

            // Tell the new peer its own assigned index.
            var assign = new NetDataWriter();
            assign.Put(ControlAssignIndex);
            assign.Put(index);
            peer.Send(assign, DeliveryMethod.ReliableOrdered);

            // Tell every connected peer (including the new one) the current
            // roster size, so each client creates a placeholder Player for
            // every seat -- not just the ones it happened to be told about
            // individually.
            var roster = new NetDataWriter();
            roster.Put(ControlRosterCount);
            roster.Put(_peerIndices.Count + 1);
            _manager.SendToAll(roster, DeliveryMethod.ReliableOrdered);

            PlayerJoined?.Invoke(index, peer.Id.ToString());
        }

        public void OnPeerDisconnected(NetPeer peer, DisconnectInfo info)
        {
            if (_isHost && _peerIndices.TryGetValue(peer, out int index))
            {
                _peerIndices.Remove(peer);
                PlayerLeft?.Invoke(index);
            }

            if (_manager.ConnectedPeersCount == 0 && !_isHost)
                SessionEnded?.Invoke();
        }

        public void OnNetworkReceive(NetPeer peer, NetPacketReader reader, byte channel, DeliveryMethod deliveryMethod)
        {
            // Copy bytes before recycling the reader
            byte[] data = new byte[reader.AvailableBytes];
            reader.GetBytes(data, data.Length);
            reader.Recycle();

            if (data.Length == 0)
                return;

            switch (data[0])
            {
                case ControlStartGame:
                    _gameStarted = true;
                    return;

                case ControlAssignIndex:
                    // Client only: "you are player X".
                    _localPlayerIndex = BitConverter.ToInt32(data, 1);
                    return;

                case ControlRosterCount:
                    {
                        // Client only: current total player count. Fire PlayerJoined
                        // for every seat up to that count so HeavyGearManager creates
                        // a Player for seats we weren't told about individually.
                        int count = BitConverter.ToInt32(data, 1);
                        for (int i = _knownPlayerCount; i < count; i++)
                            PlayerJoined?.Invoke(i, "Player " + (i + 1));
                        _knownPlayerCount = count;
                    }
                    return;

                case ControlRelayed:
                    {
                        // Client only: the host relayed another client's packet to us.
                        int originalSender = BitConverter.ToInt32(data, 1);
                        int payloadLength = data.Length - 5;
                        using var ms = new MemoryStream(data, 5, payloadLength);
                        using var br = new BinaryReader(ms);
                        PacketReceived?.Invoke(br, originalSender);
                    }
                    return;
            }

            // Ordinary application packet (a HeavyGear.PacketType byte first).
            int senderIndex;
            if (_isHost)
            {
                if (!_peerIndices.TryGetValue(peer, out senderIndex))
                    return; // unknown/already-disconnected peer, ignore defensively
            }
            else
            {
                senderIndex = 0; // clients only ever talk directly to the host
            }

            using (var ms = new MemoryStream(data))
            using (var br = new BinaryReader(ms))
                PacketReceived?.Invoke(br, senderIndex);

            // Relay to every other client so 3-4 player LAN games stay in sync:
            // clients only connect to the host (star topology), so without this,
            // one client's actions would never reach any other client.
            if (_isHost)
            {
                var relay = new NetDataWriter();
                relay.Put(ControlRelayed);
                relay.Put(senderIndex);
                relay.Put(data);
                foreach (var kvp in _peerIndices)
                {
                    if (kvp.Key != peer)
                        kvp.Key.Send(relay, deliveryMethod);
                }
            }
        }

        public void OnNetworkError(IPEndPoint endPoint, SocketError socketError) { }

        public void OnNetworkLatencyUpdate(NetPeer peer, int latency) { }

        public void OnConnectionRequest(ConnectionRequest request)
        {
            if (_isHost)
                request.AcceptIfKey(ConnectionKey);
            else
                request.Reject();
        }

        public void OnNetworkReceiveUnconnected(IPEndPoint remoteEndPoint, NetPacketReader reader, UnconnectedMessageType messageType)
        {
            if (!_isHost) return;
            if (messageType == UnconnectedMessageType.Broadcast && reader.AvailableBytes > 0)
            {
                string msg = reader.GetString();
                reader.Recycle();
                if (msg == "discover")
                {
                    var writer = new NetDataWriter();
                    writer.Put(System.Net.Dns.GetHostName());
                    _manager.SendUnconnectedMessage(writer, remoteEndPoint);
                }
            }
        }
    }
}
