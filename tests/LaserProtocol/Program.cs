using BigWalk.Assist;

var checks = 0;
void Check(string name, bool value) { if (!value) throw new Exception(name); Console.WriteLine("PASS " + name); checks++; }
var sample = new LaserPacket(LaserPacket.State, 100, 200, 1, 5, true, -12.4f, 2, 1000);
Check("44-byte wire round trip", LaserPacket.TryDecode(sample.Encode(), out var decoded) && decoded == sample);
Check("length bounded", !LaserPacket.TryDecode(sample.Encode()[..43], out _) && !LaserPacket.TryDecode(sample.Encode().Concat(new byte[] { 0 }).ToArray(), out _));
foreach (var offset in new[] { 0, 4, 5, 6, 7 }) { var b = sample.Encode(); b[offset] = 255; Check("reject malformed header " + offset, !LaserPacket.TryDecode(b, out _)); }
foreach (var invalid in new[] { float.NaN, float.PositiveInfinity, 100001f })
    Check("reject invalid coordinate " + invalid, !LaserPacket.TryDecode((sample with { X = invalid }).Encode(), out _));
Check("reject zero sender nonce", !LaserPacket.TryDecode((sample with { Sender = 0 }).Encode(), out _));
Check("reject zero recipient for state", !LaserPacket.TryDecode((sample with { Recipient = 0 }).Encode(), out _));
var peer = new LaserPeerSession(200);
Check("ignore state before handshake", !peer.Receive(sample, 5, 0));
Check("ignore player from another room", !peer.Receive(new(LaserPacket.Hello, 100, 0, 0, 8, false, 0, 0, 0), 5, 0));
Check("receive hello", peer.Receive(new(LaserPacket.Hello, 100, 0, 0, 5, false, 0, 0, 0), 5, 0) && !peer.Confirmed);
Check("ignore stale-room acknowledgement", !peer.Receive(new(LaserPacket.Ack, 100, 199, 0, 5, false, 0, 0, 0), 5, 0));
Check("confirm nonce challenge", peer.Receive(new(LaserPacket.Ack, 100, 200, 0, 5, false, 0, 0, 0), 5, 0) && peer.Confirmed);
Check("activate remote pointer", peer.Receive(sample, 5, 0) && peer.Active);
Check("duplicate packets ignored", !peer.Receive(sample, 5, 1));
Check("recall accepted", peer.Receive(sample with { Sequence = 2, Active = false }, 5, 1) && !peer.Active);
Check("delayed active cannot undo recall", !peer.Receive(sample, 5, 2) && !peer.Active);
Check("next activation accepted", peer.Receive(sample with { Sequence = 3 }, 5, 2));
peer.Expire(5.01); Check("lost connection clears pointer", !peer.Active);
Check("new peer room resets visible state", peer.Receive(new(LaserPacket.Hello, 101, 0, 0, 5, false, 0, 0, 0), 5, 6) && !peer.Active && !peer.Confirmed);
Check("old peer session cannot reactivate", !peer.Receive(sample with { Sequence = 4 }, 5, 6));
var nextRoom = new LaserPeerSession(201);
Check("old room packet cannot activate next room", !nextRoom.Receive(sample with { Sequence = 5 }, 5, 7));
var wrap = new LaserPeerSession(200);
wrap.Receive(new(LaserPacket.Ack, 100, 200, 0, 5, false, 0, 0, 0), 5, 0);
Check("sequence wrap preserves ordering", wrap.Receive(sample with { Sequence = uint.MaxValue }, 5, 0) && wrap.Receive(sample with { Sequence = 0 }, 5, 0.1));
Console.WriteLine($"All {checks} laser protocol checks passed.");
