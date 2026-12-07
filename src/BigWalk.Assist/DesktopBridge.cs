using System.Text.Json;
using BepInEx;
using BigWalk.Shared;
using UnityEngine;

namespace BigWalk.Assist;

// Runs on Unity's main thread. The only accepted commands alter this plugin's
// options or local pins; no arbitrary code, file paths or network endpoints.
internal sealed class DesktopBridge : IDisposable
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true, MaxDepth = 12 };
    private readonly string _session = Guid.NewGuid().ToString("N");
    private readonly string _root = Path.Combine(Paths.ConfigPath, "BigWalkAssist.Desktop");
    private readonly HashSet<string> _seen = new();
    private readonly Queue<string> _order = new();
    private DateTime _lastWrite;
    private float _pollAt, _publishAt;
    private DesktopState? _state;
    private string _lastId = "", _message = "桌面连接已就绪";
    private bool _lastOk;

    public void Tick(Settings settings, bool inWorld, PocketLaser? laser, int teammates = 0, int goals = 0, Action? clearPins = null)
    {
        if (Time.unscaledTime >= _pollAt)
        {
            _pollAt = Time.unscaledTime + 0.1f;
            var requestPath = Path.Combine(_root, "request.json");
            if (File.Exists(requestPath))
            {
                var written = File.GetLastWriteTimeUtc(requestPath);
                if (written != _lastWrite)
                {
                    _lastWrite = written;
                    Process(AtomicFile.ReadText(requestPath, 16384), settings, laser, clearPins);
                    _publishAt = 0;
                }
            }
        }
        if (Time.unscaledTime < _publishAt) return;
        _publishAt = Time.unscaledTime + 0.5f;
        _state = new DesktopState
        {
            Session = _session, Utc = DateTime.UtcNow.ToString("o"), ProcessId = Environment.ProcessId,
            Alive = true, InWorld = inWorld, Teammates = teammates, Goals = goals,
            LaserActive = laser?.Active ?? false, LaserStatus = laser == null ? "激光笔组件未就绪" : laser.Status + "\n" + laser.PeerStatus,
            Options = settings.Snapshot(), LastCommandId = _lastId, LastCommandOk = _lastOk, Message = _message
        };
        Publish();
    }

    private void Process(string raw, Settings settings, PocketLaser? laser, Action? clearPins)
    {
        DesktopRequest? request;
        try { request = JsonSerializer.Deserialize<DesktopRequest>(raw, Json); }
        catch (JsonException) { _message = "忽略无法读取的桌面请求。"; return; }
        if (request == null || !Protocol.IsId(request.Id) || _seen.Contains(request.Id)) return;
        _seen.Add(request.Id); _order.Enqueue(request.Id);
        if (_order.Count > 128) _seen.Remove(_order.Dequeue());
        _lastId = request.Id;
        var error = Protocol.Validate(request, _session, DateTime.UtcNow);
        _lastOk = error == null;
        if (error != null) { _message = error; return; }
        try
        {
            switch (request.Operation)
            {
                case "options": settings.Apply(request.Options); _message = "设置已应用并保存"; break;
                case "recall-laser": laser?.Recall(); _message = "随身激光笔已收回"; break;
#if !LASER_ONLY
                case "clear-pins": clearPins?.Invoke(); _message = "本次游戏的自定义标记已清除"; break;
#endif
            }
        }
        catch (Exception ex) { _lastOk = false; _message = "应用失败：" + ex.Message; }
    }

    private void Publish()
    { AtomicFile.WriteText(Path.Combine(_root, "status.json"), JsonSerializer.Serialize(_state, Json)); }

    public void Dispose()
    {
        if (_state == null) return;
        _state.Alive = false; _state.Utc = DateTime.UtcNow.ToString("o"); Publish();
    }
}
