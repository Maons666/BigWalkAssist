using System.Runtime.InteropServices;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Steamworks;
using UnityEngine;

namespace BigWalk.Assist;

// Uses a separate Steam messages channel. No Mirror handlers, game packets,
// lobby settings, shared props or save state are changed.
internal sealed class LaserPeers : IDisposable
{
    internal const int Channel = 26134;
    private sealed class Peer : IDisposable
    {
        internal readonly PlayerCharacter Player;
        internal readonly SteamNetworkingIdentity Identity;
        internal readonly LaserPeerSession Session;
        internal readonly LaserVisual Visual = new();
        internal Peer(PlayerCharacter player, ulong id, ulong nonce)
        { Player = player; Identity = new SteamNetworkingIdentity(); Identity.SetSteamID64(id); Session = new(nonce); }
        public void Dispose()
        {
            Visual.Dispose();
            var identity = Identity; SteamNetworkingMessages.CloseChannelWithUser(ref identity, Channel);
        }
    }
    private readonly Dictionary<ulong, Peer> _peers = new();
    private readonly Il2CppStructArray<IntPtr> _messages = new(16);
    private ulong _nonce;
    private uint _sequence;
    private float _scanAt, _helloAt, _sendAt, _retryAt;
    private bool _lastActive;
    internal string Status { get; private set; } = "Steam 队友需安装助手";
    internal int Connected => _peers.Values.Count(p => p.Session.Confirmed);

    internal void Tick(PlayerCharacter? local, bool enabled, bool active, Vector3 target, Func<Prop?> template)
    {
        if (!local || !enabled) { Reset(); return; }
        if (Time.unscaledTime < _retryAt) return;
        try
        {
            var network = local!.playerNetworking;
            if (!network || network.platform != Platforms.Steam || network.userPlatformId == 0 || SteamUser.GetSteamID().m_SteamID != network.userPlatformId)
            { Reset(); Status = "本地可用 · 队友同步仅支持 Steam"; return; }
            if (_nonce == 0) _nonce = NewNonce();
            if (Time.unscaledTime >= _scanAt)
            { _scanAt = Time.unscaledTime + 0.5f; Scan(local); }
            if (Time.unscaledTime >= _helloAt)
            {
                _helloAt = Time.unscaledTime + 2;
                foreach (var peer in _peers.Values) Send(peer, new(LaserPacket.Hello, _nonce, 0, 0, local.netId, false, 0, 0, 0), true);
            }
            Receive(local);
            if (active != _lastActive || Time.unscaledTime >= _sendAt)
            {
                _sendAt = Time.unscaledTime + (active ? 0.1f : 1f); _sequence++;
                foreach (var peer in _peers.Values.Where(p => p.Session.Confirmed))
                    Send(peer, new(LaserPacket.State, _nonce, peer.Session.RemoteNonce, _sequence, local.netId, active, target.x, target.y, target.z), active != _lastActive);
                _lastActive = active;
            }
            foreach (var peer in _peers.Values)
            {
                peer.Session.Expire(Time.unscaledTime);
                if (!peer.Player || !peer.Session.Active || peer.Player.hands == null || peer.Player.hands.isHoldingSomething)
                { peer.Visual.Dispose(); continue; }
                var p = peer.Session.Last;
                var aim = new Vector3(p.X, p.Y, p.Z);
                var anchor = peer.Player.hands.grasper;
                if (!anchor || (aim - anchor.position).sqrMagnitude > 1200 * 1200) { peer.Visual.Dispose(); continue; }
                if (!peer.Visual.Active)
                {
                    var original = template();
                    if (!original) continue;
                    peer.Visual.Create(original!);
                }
                peer.Visual.Aim(anchor.position, aim);
            }
            Status = Connected == 0 ? "Steam 队友需安装助手" : $"已连接 {Connected} 位激光笔队友";
        }
        catch (Exception ex)
        {
            Reset(); _retryAt = Time.unscaledTime + 15;
            Status = "本地可用 · 队友同步暂不可用";
            Plugin.Logger.LogWarning("Pocket laser peer sync: " + ex.Message);
        }
    }
    private void Scan(PlayerCharacter local)
    {
        var current = new Dictionary<ulong, PlayerCharacter>();
        var players = PlayerCharacter.allPlayerCharacters;
        if (players != null)
            for (var i = 0; i < players.Count && current.Count < 64; i++)
            {
                var p = players[i];
                if (!p || p.Pointer == local.Pointer || !p.gameObject.activeInHierarchy || p.netId == 0) continue;
                var info = p.playerNetworking;
                if (info && info.platform == Platforms.Steam && info.userPlatformId != 0) current.TryAdd(info.userPlatformId, p);
            }
        foreach (var pair in _peers.ToArray())
            if (!current.TryGetValue(pair.Key, out var player) || !pair.Value.Player || pair.Value.Player.Pointer != player.Pointer)
            { pair.Value.Dispose(); _peers.Remove(pair.Key); }
        foreach (var pair in current)
            if (!_peers.ContainsKey(pair.Key)) _peers.Add(pair.Key, new Peer(pair.Value, pair.Key, _nonce));
    }
    private void Receive(PlayerCharacter local)
    {
        var count = SteamNetworkingMessages.ReceiveMessagesOnChannel(Channel, _messages, _messages.Length);
        for (var i = 0; i < count; i++)
        {
            var pointer = _messages[i];
            try
            {
                var message = SteamNetworkingMessage_t.FromIntPtr(pointer);
                if (message.m_cbSize != LaserPacket.Size || message.m_nChannel != Channel ||
                    !_peers.TryGetValue(message.m_identityPeer.GetSteamID64(), out var peer) || !peer.Player) continue;
                var bytes = new byte[LaserPacket.Size]; Marshal.Copy(message.m_pData, bytes, 0, bytes.Length);
                if (!LaserPacket.TryDecode(bytes, out var packet) || !peer.Session.Receive(packet, peer.Player.netId, Time.unscaledTime)) continue;
                if (packet.Kind == LaserPacket.Hello)
                    Send(peer, new(LaserPacket.Ack, _nonce, packet.Sender, 0, local.netId, false, 0, 0, 0), true);
            }
            finally { SteamNetworkingMessage_t.Release(pointer); }
        }
    }
    private static unsafe void Send(Peer peer, LaserPacket packet, bool reliable)
    {
        var bytes = packet.Encode(); var identity = peer.Identity;
        fixed (byte* data = bytes)
            SteamNetworkingMessages.SendMessageToUser(ref identity, (IntPtr)data, (uint)bytes.Length, (reliable ? 8 : 0) | 32, Channel);
    }
    private static ulong NewNonce()
    { ulong value; do { value = BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0); } while (value == 0); return value; }
    internal void Reset()
    {
        foreach (var peer in _peers.Values) { try { peer.Dispose(); } catch (Exception ex) { Plugin.Logger.LogWarning("Laser cleanup: " + ex.Message); } }
        _peers.Clear(); _nonce = 0; _sequence = 0; _scanAt = _helloAt = _sendAt = 0; _lastActive = false;
    }
    public void Dispose() => Reset();
}
