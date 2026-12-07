using System.Buffers.Binary;

namespace BigWalk.Assist;

// Fixed-size, versioned state only. No object IDs to spawn, commands or paths.
internal readonly record struct LaserPacket(byte Kind, ulong Sender, ulong Recipient, uint Sequence, uint PlayerId, bool Active, float X, float Y, float Z)
{
    internal const int Size = 44;
    internal const byte Hello = 1, Ack = 2, State = 3;
    internal byte[] Encode()
    {
        var b = new byte[Size]; var s = b.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(s, 0x4C505742);
        b[4] = 1; b[5] = Kind; b[6] = Active ? (byte)1 : (byte)0;
        BinaryPrimitives.WriteUInt64LittleEndian(s[8..], Sender); BinaryPrimitives.WriteUInt64LittleEndian(s[16..], Recipient);
        BinaryPrimitives.WriteUInt32LittleEndian(s[24..], Sequence); BinaryPrimitives.WriteUInt32LittleEndian(s[28..], PlayerId);
        BinaryPrimitives.WriteSingleLittleEndian(s[32..], X); BinaryPrimitives.WriteSingleLittleEndian(s[36..], Y); BinaryPrimitives.WriteSingleLittleEndian(s[40..], Z);
        return b;
    }
    internal static bool TryDecode(ReadOnlySpan<byte> b, out LaserPacket packet)
    {
        packet = default;
        if (b.Length != Size || BinaryPrimitives.ReadUInt32LittleEndian(b) != 0x4C505742 || b[4] != 1 ||
            b[5] < Hello || b[5] > State || b[6] > 1 || b[7] != 0) return false;
        packet = new LaserPacket(b[5], BinaryPrimitives.ReadUInt64LittleEndian(b[8..]), BinaryPrimitives.ReadUInt64LittleEndian(b[16..]),
            BinaryPrimitives.ReadUInt32LittleEndian(b[24..]), BinaryPrimitives.ReadUInt32LittleEndian(b[28..]), b[6] == 1,
            BinaryPrimitives.ReadSingleLittleEndian(b[32..]), BinaryPrimitives.ReadSingleLittleEndian(b[36..]), BinaryPrimitives.ReadSingleLittleEndian(b[40..]));
        return packet.Sender != 0 && packet.PlayerId != 0 && Finite(packet.X) && Finite(packet.Y) && Finite(packet.Z) &&
            (packet.Kind == Hello ? packet.Recipient == 0 : packet.Recipient != 0) && (packet.Kind == State || !packet.Active);
    }
    private static bool Finite(float x) => float.IsFinite(x) && Math.Abs(x) <= 100000;
}

// A fresh nonce is generated for each room/player lifetime. Delayed packets from
// a previous room cannot turn a laser back on after recall or reconnect.
internal sealed class LaserPeerSession
{
    internal readonly ulong LocalNonce;
    internal ulong RemoteNonce { get; private set; }
    internal bool Confirmed { get; private set; }
    internal bool Active { get; private set; }
    internal LaserPacket Last { get; private set; }
    private uint _sequence;
    private bool _received;
    private double _lastState;
    internal LaserPeerSession(ulong localNonce) => LocalNonce = localNonce;
    internal bool Receive(LaserPacket p, uint playerId, double now)
    {
        if (p.PlayerId != playerId || p.Sender == 0) return false;
        if (p.Kind == LaserPacket.Hello)
        {
            if (p.Recipient != 0) return false;
            if (p.Sender != RemoteNonce) { RemoteNonce = p.Sender; Confirmed = Active = _received = false; }
            return true;
        }
        if (p.Recipient != LocalNonce) return false;
        if (p.Kind == LaserPacket.Ack)
        {
            if (RemoteNonce != p.Sender) { RemoteNonce = p.Sender; Active = _received = false; }
            Confirmed = true; return true;
        }
        if (p.Kind != LaserPacket.State || !Confirmed || p.Sender != RemoteNonce ||
            (_received && unchecked((int)(p.Sequence - _sequence)) <= 0)) return false;
        _sequence = p.Sequence; _received = true; _lastState = now; Last = p; Active = p.Active; return true;
    }
    internal void Expire(double now) { if (now - _lastState > 3) Active = false; }
}
