using UnityEngine;
using Object = UnityEngine.Object;

namespace BigWalk.Assist;

internal sealed class Marker
{
    public string Id = "";
    public string Name = "";
    public string Detail = "";
    public string Description = "";
    public Vector3 Position;
    public Color Color;
    public MarkerKind Kind;
    public bool Completed;
}

internal sealed class WorldMarkers
{
    private readonly Dictionary<int, Vector3> _locations = new();
    private readonly Dictionary<int, string> _names = new();
    private readonly UnlockMarkers _unlocks = new();
    private RewardGourd[] _rewards = Array.Empty<RewardGourd>();
    private GourdFlag[] _flags = Array.Empty<GourdFlag>();
    private ProgressTracker[] _progress = Array.Empty<ProgressTracker>();
    private float _nextScan;
    private float _nextGoals;
    private int _lastCount = -1;
    private int _nextPin = 1;
    public readonly List<Marker> Teammates = new();
    public readonly List<Marker> Goals = new();
    public readonly List<Marker> Pins = new();
    public static readonly Color Cyan = new(0.25f, 0.88f, 0.96f);
    public static readonly Color Gold = new(1f, 0.77f, 0.28f);
    public static readonly Color Green = new(0.45f, 0.91f, 0.58f);
    public static readonly Color Purple = new(0.76f, 0.57f, 1f);
    private static readonly Color[] TeamColors = { Cyan, Green, Purple, new(1f, 0.55f, 0.45f), new(0.6f, 0.7f, 1f) };

    public void Tick(PlayerCharacter local)
    {
        Teammates.Clear();
        var players = PlayerCharacter.allPlayerCharacters;
        if (players != null)
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (!p || p.Pointer == local.Pointer || !p.gameObject.activeInHierarchy) continue;
                var info = p.playerNetworking;
                var name = info ? info.username : "队友";
                if (string.IsNullOrWhiteSpace(name)) name = "队友";
                name = name.Replace('\n', ' ').Replace('\r', ' ');
                if (name.Length > 24) name = name[..24];
                Teammates.Add(new Marker
                {
                    Id = $"player:{p.netId}", Name = name, Position = AssistBehaviour.Position(p),
                    Kind = MarkerKind.Teammate, Color = TeamColors[(int)(p.netId % TeamColors.Length)]
                });
            }
        if (Time.unscaledTime >= _nextScan)
        {
            _nextScan = Time.unscaledTime + 5;
            Scan();
        }
        if (Time.unscaledTime >= _nextGoals)
        {
            _nextGoals = Time.unscaledTime + 0.5f;
            RefreshGoals();
        }
    }

    private void Scan()
    {
        _locations.Clear();
        _names.Clear();
        foreach (var data in Resources.FindObjectsOfTypeAll<GourdPositionData>())
        {
            if (!data || data.gourdListings == null) continue;
            for (var i = 0; i < data.gourdListings.Count; i++)
            {
                var item = data.gourdListings[i];
                var key = (int)item.saveablePropName;
                _locations[key] = item.position;
                _names[key] = MarkerCatalog.RewardName(key, item.isVariantChallenge);
            }
        }
        _rewards = Resources.FindObjectsOfTypeAll<RewardGourd>().Where(InScene).ToArray();
        _flags = Resources.FindObjectsOfTypeAll<GourdFlag>().Where(InScene).ToArray();
        _progress = Resources.FindObjectsOfTypeAll<ProgressTracker>().Where(InScene).ToArray();
        _unlocks.Scan();
        foreach (var reward in _rewards)
        {
            if (!reward.prop) continue;
            var key = (int)reward.prop.saveablePropName;
            if (!_locations.ContainsKey(key)) _locations[key] = reward.GetMapPosition();
            if (!_names.ContainsKey(key)) _names[key] = MarkerCatalog.RewardName(key, reward.isVariantChallenge);
        }
        if (_lastCount != _locations.Count)
        {
            _lastCount = _locations.Count;
            Plugin.Logger.LogInfo($"Map data: {_locations.Count} reward locations, {_rewards.Length} live rewards, {_progress.Length} progress machines.");
        }
    }

    private void RefreshGoals()
    {
        var states = new Dictionary<int, GourdFlag.GourdState>();
        foreach (var flag in _flags)
            if (flag && flag.gameObject.activeInHierarchy) states[(int)flag.saveablePropName] = flag.gourdState;
        var positions = new Dictionary<int, Vector3>(_locations);
        foreach (var reward in _rewards)
        {
            if (!reward || !reward.prop || reward.netId == 0) continue;
            var key = (int)reward.prop.saveablePropName;
            states[key] = reward.gourdState;
            // An unlocked reward can move or be carried. Keep its current map location.
            if (reward.gourdState == GourdFlag.GourdState.Loose) positions[key] = reward.GetMapPosition();
        }
        Goals.Clear();
        foreach (var pair in positions)
        {
            var detail = "状态未知";
            var color = new Color(0.65f, 0.68f, 0.72f);
            var completed = false;
            if (states.TryGetValue(pair.Key, out var state))
            {
                (detail, color, completed) = state switch
                {
                    GourdFlag.GourdState.Locked => ("未解锁", Gold, false),
                    GourdFlag.GourdState.Loose => ("已解锁，未收纳（可拿取或搬运）", Green, false),
                    GourdFlag.GourdState.Stashed => ("已收纳", new Color(0.4f, 0.5f, 0.48f), true),
                    GourdFlag.GourdState.Hidden => ("隐藏奖励", Purple, false),
                    _ => ("状态未知", color, false)
                };
            }
            Goals.Add(new Marker { Id = $"reward:{pair.Key}", Name = _names.GetValueOrDefault(pair.Key, MarkerCatalog.RewardName(pair.Key)),
                Detail = detail, Description = "谜题奖励物 / 控制面板部件。颜色表示奖励状态，并不表示不同的机关种类。", Position = pair.Value, Color = color, Kind = MarkerKind.Reward, Completed = completed });
        }
        foreach (var tracker in _progress)
        {
            if (!tracker || !tracker.isActiveAndEnabled || tracker.requiredIncrements <= 0) continue;
            var count = tracker.currentValue;
            Goals.Add(new Marker
            {
                Id = $"progress:{tracker.GetInstanceID()}", Name = "进度机关", Position = tracker.transform.position,
                Detail = $"{count}/{tracker.requiredIncrements}", Kind = MarkerKind.Progress,
                Description = "需要累计完成指定次数或步骤的计数机关。这里只识别进度计数器，不包含所有谜题装置。",
                Completed = count >= tracker.requiredIncrements, Color = Purple
            });
        }
        Goals.AddRange(_unlocks.Read());
    }

    private static bool InScene(Component component) => component && component.gameObject.scene.IsValid() && component.gameObject.scene.isLoaded;

    public Marker AddPin(Vector3 position)
    {
        if (Pins.Count >= 24) Pins.RemoveAt(0);
        var marker = new Marker { Id = $"pin:{_nextPin}", Name = $"标记 {_nextPin++}", Position = position,
            Kind = MarkerKind.Pin, Color = Cyan, Detail = "本次游戏的自定义标记" };
        Pins.Add(marker);
        return marker;
    }

    public void Reset()
    {
        Teammates.Clear(); Goals.Clear(); Pins.Clear(); _locations.Clear(); _names.Clear();
        _unlocks.Reset();
        _rewards = Array.Empty<RewardGourd>(); _flags = Array.Empty<GourdFlag>();
        _progress = Array.Empty<ProgressTracker>(); _nextScan = _nextGoals = 0; _lastCount = -1;
    }
}
