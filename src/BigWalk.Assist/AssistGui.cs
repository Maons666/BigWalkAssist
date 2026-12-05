using Il2CppInterop.Runtime.Attributes;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace BigWalk.Assist;

public sealed partial class AssistBehaviour
{
    private Font? _font;
    private GUIStyle? _label, _small, _wrapped, _title, _button;
    private readonly List<(Rect Bounds, Marker Marker)> _mapHits = new();
    private float _selfHeading;
    private static readonly Color Panel = new(0.035f, 0.055f, 0.065f, 0.98f);
    private static readonly Color Muted = new(0.64f, 0.72f, 0.74f);
    private static readonly Color Ink = new(0.93f, 0.96f, 0.96f);

    public void OnGUI()
    {
        var matrix = GUI.matrix;
        var color = GUI.color;
        try
        {
            if (!_mapOpen && !(_player && S.Team.Value && S.TeamLabels.Value) && Time.unscaledTime >= _noticeUntil) return;
            EnsureStyles();
            GUI.color = Color.white;
            var scale = UiScale();
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1));
            var width = Screen.width / scale; var height = Screen.height / scale;
            if (_player)
            {
                if (_mapOpen) DrawWorldMap(width, height, Position(_player!), _mainCamera ? _mainCamera!.transform.forward : _player!.transform.forward);
                else if (S.Team.Value && S.TeamLabels.Value) DrawWorldLabels(scale);
            }
            if (Time.unscaledTime < _noticeUntil)
            {
                var r = new Rect(Mathf.Max(12, width / 2 - 300), height - 64, 600, 40);
                Fill(r, Panel); Text(new Rect(r.x + 12, r.y + 9, r.width - 24, 26), _notice, Ink, _small);
            }
        }
        catch (Exception ex)
        {
            if (!_errors.TryGetValue("GUI", out var time) || Time.unscaledTime - time > 15)
            { _errors["GUI"] = Time.unscaledTime; Plugin.Logger.LogError($"GUI: {ex}"); }
        }
        finally { GUI.matrix = matrix; GUI.color = color; }
    }

    [HideFromIl2Cpp] private static float UiScale() => Mathf.Clamp(Screen.height / 900f, 0.65f, 1.8f);
    [HideFromIl2Cpp] private static Rect MapRect(float width, float height) => new(40, 91, Mathf.Max(240, width - 342), Mathf.Max(240, height - 190));
    [HideFromIl2Cpp] private static float CurrentMapAspect()
    { var scale = UiScale(); var rect = MapRect(Screen.width / scale, Screen.height / scale); return rect.width / rect.height; }

    [HideFromIl2Cpp]
    private void EnsureStyles()
    {
        if (_label != null) return;
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Font).TypeHandle);
        _font = new Font(IL2CPP.il2cpp_object_new(Il2CppClassPointerStore<Font>.NativeClassPtr));
        Font.Internal_CreateDynamicFont(_font, new Il2CppStringArray(new[] { "Microsoft YaHei", "Arial" }), 16);
        _label = new GUIStyle(GUI.skin.label) { font = _font, fontSize = 16, richText = false, clipping = TextClipping.Clip };
        _label.normal.textColor = Ink;
        _small = new GUIStyle(_label) { fontSize = 13 };
        _wrapped = new GUIStyle(_small) { wordWrap = true };
        _title = new GUIStyle(_label) { fontSize = 25, fontStyle = FontStyle.Bold };
        _button = new GUIStyle(GUI.skin.button) { font = _font, fontSize = 14, richText = false };
    }

    [HideFromIl2Cpp]
    internal void DrawWorldMap(float width, float height, Vector3 position, Vector3 forward)
    {
        _mapHits.Clear();
        Fill(new Rect(0, 0, width, height), new Color(0.01f, 0.02f, 0.025f, 0.88f));
        Fill(new Rect(22, 22, width - 44, height - 44), Panel);
        Text(new Rect(40, 37, 360, 40), "BIG WALK / 大地图", Ink, _title);
        if (GUI.Button(new Rect(width - 384, 40, 100, 32), "显示全图", _button)) FitWorldMap();
        if (GUI.Button(new Rect(width - 272, 40, 100, 32), "定位自己", _button))
        { _mapView.Locate(position.x, position.z, S.Radius.Value); }
        if (GUI.Button(new Rect(width - 160, 40, 120, 32), $"{S.MapKey.Value}  收起地图", _button)) { CloseMap(); return; }
        var map = MapRect(width, height);
        Fill(map, new Color(0.08f, 0.13f, 0.14f));
        if (S.Terrain.Value && _mapCamera.IsActive && _mapCamera.Texture) GUI.DrawTexture(map, _mapCamera.Texture, ScaleMode.StretchToFill, false);
        for (var i = 1; i < 8; i++)
        {
            Fill(new Rect(map.x + map.width * i / 8, map.y, 1, map.height), new Color(0.6f, 0.8f, 0.8f, 0.13f));
            Fill(new Rect(map.x, map.y + map.height * i / 8, map.width, 1), new Color(0.6f, 0.8f, 0.8f, 0.13f));
        }
        var origin = new Vector3(_mapView.X, position.y, _mapView.Z);
        var goals = VisibleGoals().ToList();
        foreach (var goal in goals) DrawMarker(map, origin, goal, false);
        foreach (var pin in _markers.Pins) DrawMarker(map, origin, pin, true);
        if (S.Team.Value) foreach (var teammate in _markers.Teammates) DrawMarker(map, origin, teammate, true);
        if (forward.x * forward.x + forward.z * forward.z > 0.0001f) _selfHeading = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        var self = MapPoint(map, origin, position, out var selfOutside);
        MinimapOverlay.DrawSelf(self, _selfHeading - _yaw);
        if (selfOutside) Text(new Rect(Mathf.Clamp(self.x + 18, map.x + 2, map.xMax - 100), Mathf.Clamp(self.y - 10, map.y, map.yMax - 26), 100, 26), "自己（图外）", Ink, _small);
        Text(new Rect(map.center.x - 8, map.y + 4, 24, 24), "N", Ink);
        Text(new Rect(map.center.x - 8, map.yMax - 28, 24, 24), "S", Ink);
        Text(new Rect(map.x + 7, map.center.y - 12, 24, 24), "W", Ink);
        Text(new Rect(map.xMax - 25, map.center.y - 12, 24, 24), "E", Ink);

        var sidebar = new Rect(map.xMax + 22, map.y, 238, map.height);
        Text(new Rect(sidebar.x, sidebar.y, sidebar.width, 28), "图例 · 图标表示类型", Ink);
        var y = sidebar.y + 36;
        MinimapOverlay.DrawSelf(new Vector2(sidebar.x + 12, y + 14), 0);
        Text(new Rect(sidebar.x + 30, y + 3, 96, 24), "自己 / 视线", Ink, _small);
        _mapIcons.Draw(new Rect(sidebar.x + 128, y + 2, 24, 24), MarkerKind.Teammate, Ink);
        Text(new Rect(sidebar.x + 158, y + 3, 80, 24), "队友", Ink, _small); y += 28;
        foreach (var item in new[] { (MarkerKind.Reward, "谜题奖励部件", Ink), (MarkerKind.Progress, "进度计数机关", WorldMarkers.Purple),
            (MarkerKind.Collection, "收纳台 / 钥匙基座", WorldMarkers.Gold), (MarkerKind.KeyStation, "钥匙加工站", WorldMarkers.Cyan),
            (MarkerKind.KeySocket, "钥匙插槽 / 解锁目标", WorldMarkers.Cyan), (MarkerKind.Key, "可移动的大型钥匙", WorldMarkers.Gold),
            (MarkerKind.Pin, "自定义标记", WorldMarkers.Cyan) })
        {
            _mapIcons.Draw(new Rect(sidebar.x, y + 2, 24, 24), item.Item1, item.Item3);
            Text(new Rect(sidebar.x + 30, y + 3, sidebar.width - 30, 24), item.Item2, item.Item3, _small); y += 28;
        }
        Text(new Rect(sidebar.x, y + 5, sidebar.width, 64), "奖励颜色：金=未解锁，绿=待收取\n紫=隐藏，灰=未知，暗绿=已收纳", Muted, _wrapped); y += 70;
        var selected = goals.Concat(_markers.Pins).Concat(_markers.Teammates).FirstOrDefault(m => m.Id == _selected);
        y += 18;
        if (selected != null)
        {
            Text(new Rect(sidebar.x, y, sidebar.width, 42), selected.Name, selected.Color, _wrapped); y += 42;
            Text(new Rect(sidebar.x, y, sidebar.width, 42), MarkerCatalog.Category(selected.Kind) + $" · {Vector3.Distance(position, selected.Position):0} m", Muted, _wrapped); y += 42;
            Text(new Rect(sidebar.x, y, sidebar.width, 42), selected.Detail, Ink, _wrapped); y += 42;
            Text(new Rect(sidebar.x, y, sidebar.width, 74), selected.Description, Muted, _wrapped); y += 78;
        }
        if (S.Team.Value)
        {
            Text(new Rect(sidebar.x, y, sidebar.width, 26), $"队友  {_markers.Teammates.Count}", Ink); y += 30;
            if (_markers.Teammates.Count == 0) Text(new Rect(sidebar.x, y, sidebar.width, 45), "当前没有队友\n联机后在这里显示位置与距离", Muted, _small);
            var teamRows = Mathf.Max(0, Mathf.Min(8, Mathf.FloorToInt((sidebar.yMax - y) / 33)));
            foreach (var teammate in _markers.Teammates.OrderBy(m => (m.Position - position).sqrMagnitude).Take(teamRows))
            {
                if (GUI.Button(new Rect(sidebar.x, y, sidebar.width, 28), $"{teammate.Name} · {Vector3.Distance(position, teammate.Position):0} m", _button)) _selected = teammate.Id;
                y += 33;
            }
        }
        var sliderY = map.yMax + 24;
        Text(new Rect(map.x, sliderY - 4, 194, 27), $"缩放 {_mapView.Zoom:0.0}× · {_mapView.Radius:0} m", Ink, _small);
        var zoom = GUI.HorizontalSlider(new Rect(map.x + 200, sliderY + 3, map.width - 205, 20), _mapView.Slider, 0, 1);
        if (Math.Abs(zoom - _mapView.Slider) > 0.001f) _mapView.SetSlider(zoom);
        Text(new Rect(map.x, sliderY + 26, map.width, 26), "滚轮 / 滑条缩放 · 拖拽平移 · 左键查看（重叠点重复点击切换）· 右键打点", Muted, _small);
        HandleMapInput(map, origin);
    }

    [HideFromIl2Cpp]
    private void HandleMapInput(Rect map, Vector3 origin)
    {
        var ev = Event.current;
        var inside = map.Contains(ev.mousePosition);
        var x = (ev.mousePosition.x - map.center.x) / (map.width / 2); var y = (ev.mousePosition.y - map.center.y) / (map.height / 2);
        var aspect = map.width / map.height;
        if (inside && ev.type == EventType.ScrollWheel)
        { _mapView.ZoomAt(Mathf.Pow(1.15f, ev.delta.y), x, y, _yaw, aspect); ev.Use(); }
        else if (inside && ev.type == EventType.MouseDown && ev.button == 1)
        {
            var offset = MapMath.Unproject(x, y, _yaw, _mapView.Radius, aspect); var point = origin + new Vector3(offset.X, 0, offset.Z);
            if (Physics.Raycast(point + Vector3.up * 5000, Vector3.down, out RaycastHit hit, 10000, -1, QueryTriggerInteraction.Ignore)) point = hit.point;
            _selected = _markers.AddPin(point).Id; ev.Use();
        }
        else if (inside && ev.type == EventType.MouseDown && (ev.button == 0 || ev.button == 2))
        {
            var hits = ev.button == 0 ? _mapHits.Where(h => h.Bounds.Contains(ev.mousePosition)).Select(h => h.Marker).ToList() : new List<Marker>();
            if (hits.Count > 0)
            {
                var current = hits.FindIndex(m => m.Id == _selected);
                _selected = hits[current < 0 ? hits.Count - 1 : (current + 1) % hits.Count].Id; _dragMap = false;
            }
            else _dragMap = true;
            ev.Use();
        }
        else if (_dragMap && ev.type == EventType.MouseDrag)
        { _mapView.Pan(-ev.delta.x / (map.width / 2), -ev.delta.y / (map.height / 2), _yaw, aspect); ev.Use(); }
        else if (ev.type == EventType.MouseUp) _dragMap = false;
    }

    [HideFromIl2Cpp]
    private IEnumerable<Marker> VisibleGoals()
    {
        foreach (var marker in _markers.Goals)
            if ((marker.Kind switch { MarkerKind.Reward => S.Goals.Value, MarkerKind.Progress => S.Progress.Value, _ => S.Keys.Value }) &&
                (!marker.Completed || S.Completed.Value)) yield return marker;
    }

    [HideFromIl2Cpp]
    private Vector2 MapPoint(Rect map, Vector3 origin, Vector3 position, out bool outside)
    {
        var p = MapMath.Project(position.x - origin.x, position.z - origin.z, _yaw, _mapView.Radius, map.width / map.height);
        outside = p.Outside;
        return map.center + new Vector2(Mathf.Clamp(p.X * map.width / 2, -map.width / 2 + 20, map.width / 2 - 20),
            Mathf.Clamp(p.Y * map.height / 2, -map.height / 2 + 20, map.height / 2 - 20));
    }

    [HideFromIl2Cpp]
    private void DrawMarker(Rect map, Vector3 origin, Marker marker, bool showOutside)
    {
        var center = MapPoint(map, origin, marker.Position, out var outside);
        if (outside && !showOutside && marker.Id != _selected) return;
        var r = new Rect(center.x - 15, center.y - 15, 30, 30);
        _mapIcons.Draw(r, marker.Kind, marker.Color, marker.Id == _selected);
        _mapHits.Add((r, marker));
    }

    [HideFromIl2Cpp]
    private void DrawWorldLabels(float scale)
    {
        if (!_mainCamera || !_player) return;
        foreach (var m in _markers.Teammates)
        {
            var screen = _mainCamera!.WorldToScreenPoint(m.Position + Vector3.up * 2);
            if (screen.z <= 0 || screen.x < 0 || screen.x > Screen.width || screen.y < 0 || screen.y > Screen.height) continue;
            var r = new Rect(screen.x / scale - 105, (Screen.height - screen.y) / scale - 25, 210, 26);
            Fill(r, new Color(0.025f, 0.04f, 0.05f, 0.72f));
            Text(new Rect(r.x + 6, r.y + 3, r.width - 12, r.height), $"{m.Name} · {Vector3.Distance(Position(_player!), m.Position):0} m", m.Color, _small);
        }
    }

    [HideFromIl2Cpp]
    private void Text(Rect r, string text, Color color, GUIStyle? style = null)
    {
        var s = style ?? _label!; var old = s.normal.textColor;
        try { s.normal.textColor = color; GUI.Label(r, text, s); }
        finally { s.normal.textColor = old; }
    }

    [HideFromIl2Cpp]
    private static void Fill(Rect r, Color color)
    {
        var previous = GUI.color;
        try { GUI.color = color; GUI.DrawTexture(r, Texture2D.whiteTexture); }
        finally { GUI.color = previous; }
    }
}
