using BepInEx.Configuration;
using Il2CppInterop.Runtime.Attributes;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace BigWalk.Assist;

public sealed partial class AssistBehaviour
{
    private Font? _font;
    private GUIStyle? _label, _small, _title, _button, _toggle, _marker;
    private static readonly Color Panel = new(0.035f, 0.055f, 0.065f, 0.94f);
    private static readonly Color Muted = new(0.64f, 0.72f, 0.74f);
    private static readonly Color Ink = new(0.93f, 0.96f, 0.96f);

    public void OnGUI()
    {
        var matrix = GUI.matrix;
        var color = GUI.color;
        try
        {
            EnsureStyles();
            GUI.color = Color.white;
            var scale = Mathf.Clamp(Screen.height / 900f, 0.65f, 1.8f);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1));
            var width = Screen.width / scale;
            var height = Screen.height / scale;
            if (_player)
            {
                if (S.Team.Value && S.TeamLabels.Value) DrawWorldLabels(scale);
                if (S.Map.Value) DrawMap(width);
                Text(new Rect(18, height - 33, width - 36, 26),
                    $"{S.MenuKey.Value} 设置   {S.MapKey.Value} 小地图   {S.NightKey.Value} 夜视 {OnOff(S.Night.Value)}   {S.MovementKey.Value} 移动 {OnOff(S.Movement.Value)}   {S.PinKey.Value} 标记", Muted, _small);
            }
            else if (!_menu)
            {
                Fill(new Rect(18, 18, 320, 38), Panel);
                Text(new Rect(30, 24, 300, 28), $"Big Walk Assist 已加载 · {S.MenuKey.Value} 设置", WorldMarkers.Cyan);
            }
            if (_menu) DrawSettings(width, height);
            if (Time.unscaledTime < _noticeUntil)
            {
                var r = new Rect(Mathf.Max(12, width / 2 - 300), height - 90, 600, 40);
                Fill(r, Panel);
                Text(new Rect(r.x + 12, r.y + 9, r.width - 24, 26), _notice, Ink, _small);
            }
        }
        catch (Exception ex)
        {
            if (!_errors.TryGetValue("GUI", out var time) || Time.unscaledTime - time > 15)
            {
                _errors["GUI"] = Time.unscaledTime;
                Plugin.Logger.LogError($"GUI: {ex}");
            }
        }
        finally { GUI.matrix = matrix; GUI.color = color; }
    }

    [HideFromIl2Cpp]
    private void EnsureStyles()
    {
        if (_label != null) return;
        // The retail player strips the convenience factory and its array constructor.
        // Allocate the IL2CPP Font and call the surviving engine binding directly.
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Font).TypeHandle);
        _font = new Font(IL2CPP.il2cpp_object_new(Il2CppClassPointerStore<Font>.NativeClassPtr));
        Font.Internal_CreateDynamicFont(_font, new Il2CppStringArray(new[] { "Microsoft YaHei", "Arial" }), 16);
        _label = new GUIStyle(GUI.skin.label) { font = _font, fontSize = 16, richText = false, clipping = TextClipping.Clip };
        _label.normal.textColor = Ink;
        _small = new GUIStyle(_label) { fontSize = 13 };
        _title = new GUIStyle(_label) { fontSize = 23, fontStyle = FontStyle.Bold };
        _button = new GUIStyle(GUI.skin.button) { font = _font, fontSize = 14, richText = false };
        _toggle = new GUIStyle(GUI.skin.toggle) { font = _font, fontSize = 16, richText = false };
        _marker = new GUIStyle(_label) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
    }

    [HideFromIl2Cpp]
    private void DrawMap(float width)
    {
        var size = S.MapSize.Value;
        var frame = new Rect(width - size - 34, 18, size + 20, size + 92);
        Fill(frame, Panel);
        Text(new Rect(frame.x + 10, 24, size, 27), $"小地图  ·  {S.Radius.Value:0} m", Ink);
        var map = new Rect(frame.x + 10, 56, size, size);
        Fill(map, new Color(0.08f, 0.13f, 0.14f));
        if (S.Terrain.Value && _mapCamera.Texture)
        {
            GUI.color = new Color(0.9f, 0.95f, 0.95f, 0.86f);
            GUI.DrawTexture(map, _mapCamera.Texture, ScaleMode.StretchToFill, false);
            GUI.color = Color.white;
        }
        for (var i = 1; i < 4; i++)
        {
            Fill(new Rect(map.x + size * i / 4, map.y, 1, size), new Color(0.6f, 0.8f, 0.8f, 0.12f));
            Fill(new Rect(map.x, map.y + size * i / 4, size, 1), new Color(0.6f, 0.8f, 0.8f, 0.12f));
        }
        var origin = Position(_player!);
        var goals = VisibleGoals().ToList();
        foreach (var goal in goals) DrawMarker(map, origin, goal, false);
        foreach (var pin in _markers.Pins) DrawMarker(map, origin, pin, true);
        if (S.Team.Value)
            foreach (var teammate in _markers.Teammates) DrawMarker(map, origin, teammate, true);
        var forward = _mainCamera ? _mainCamera!.transform.forward : _player!.transform.forward;
        var angle = (Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg - _yaw) * Mathf.Deg2Rad;
        var center = map.center;
        var direction = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
        var side = new Vector2(-direction.y, direction.x);
        var tip = center + direction * 12;
        var left = center - direction * 7 + side * 6;
        var right = center - direction * 7 - side * 6;
        Line(tip, left, Color.white, 3); Line(tip, right, Color.white, 3); Line(left, right, Color.white, 2);
        Text(new Rect(map.center.x - 10, map.y + 2, 30, 24), "N", Ink, _small);

        if (_menu && Event.current.type == EventType.MouseDown && Event.current.button == 1 && map.Contains(Event.current.mousePosition))
        {
            var point = Event.current.mousePosition;
            var offset = MapMath.Unproject((point.x - map.center.x) / (size / 2), (point.y - map.center.y) / (size / 2), _yaw, S.Radius.Value);
            var position = origin + new Vector3(offset.X, 0, offset.Z);
            if (Physics.Raycast(position + Vector3.up * 1000, Vector3.down, out RaycastHit hit, 2000, -1, QueryTriggerInteraction.Ignore)) position = hit.point;
            _selected = _markers.AddPin(position).Id;
            Event.current.Use();
        }
        Text(new Rect(map.x, map.yMax + 6, size, 20), "金：未解锁  绿：待收取  灰：状态未知", Muted, _small);
        Text(new Rect(map.x, map.yMax + 27, size, 20), _menu ? "左键追踪目标 · 右键添加标记" : "箭头是自己 · 边缘圆点指向远处队友", Muted, _small);
        var rowY = frame.yMax + 8;
        var selected = goals.Concat(_markers.Pins).Concat(_markers.Teammates).FirstOrDefault(m => m.Id == _selected);
        if (selected != null)
        {
            Fill(new Rect(frame.x, rowY, frame.width, 49), Panel);
            Text(new Rect(frame.x + 10, rowY + 3, size, 25), $"追踪  {selected.Name} · {Vector3.Distance(origin, selected.Position):0} m", selected.Color);
            Text(new Rect(frame.x + 10, rowY + 27, size, 20), selected.Detail, Muted, _small);
            rowY += 57;
        }
        if (S.Team.Value && _markers.Teammates.Count > 0)
        {
            var team = _markers.Teammates.OrderBy(m => (m.Position - origin).sqrMagnitude).ToList();
            Fill(new Rect(frame.x, rowY, frame.width, 30 + team.Count * 26), Panel);
            Text(new Rect(frame.x + 10, rowY + 3, size, 25), $"队友  {team.Count}", Muted, _small);
            for (var i = 0; i < team.Count; i++)
            {
                var p = team[i];
                Text(new Rect(frame.x + 10, rowY + 29 + i * 26, size - 70, 25), p.Name, p.Color);
                Text(new Rect(frame.x + size - 66, rowY + 29 + i * 26, 75, 25), $"{Vector3.Distance(origin, p.Position):0} m", Ink, _small);
            }
        }
    }

    [HideFromIl2Cpp]
    private IEnumerable<Marker> VisibleGoals()
    {
        foreach (var marker in _markers.Goals)
            if ((marker.Kind == MarkerKind.Reward ? S.Goals.Value : S.Progress.Value) && (!marker.Completed || S.Completed.Value))
                yield return marker;
    }

    [HideFromIl2Cpp]
    private void DrawMarker(Rect map, Vector3 origin, Marker m, bool showOutside)
    {
        var p = MapMath.Project(m.Position.x - origin.x, m.Position.z - origin.z, _yaw, S.Radius.Value);
        if (p.Outside && !showOutside && m.Id != _selected) return;
        var half = map.width / 2;
        var center = map.center + new Vector2(Mathf.Clamp(p.X * half, -half + 10, half - 10), Mathf.Clamp(p.Y * half, -half + 10, half - 10));
        var r = new Rect(center.x - 10, center.y - 10, 20, 20);
        if (m.Id == _selected)
        {
            Fill(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), new Color(1, 1, 1, 0.35f));
        }
        var symbol = m.Kind == MarkerKind.Teammate ? "●" : m.Kind == MarkerKind.Pin ? "+" : "◆";
        GUI.color = m.Color;
        if (_menu)
        {
            if (GUI.Button(r, new GUIContent(symbol, $"{m.Name} · {m.Detail}"), _marker)) _selected = m.Id;
        }
        else GUI.Label(r, symbol, _marker);
        GUI.color = Color.white;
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
    private void DrawSettings(float width, float height)
    {
        var x = 20f;
        var y = 64f;
        const float w = 464;
        Fill(new Rect(x, y, w, 766), Panel);
        Text(new Rect(x + 18, y + 13, w - 100, 38), "BIG WALK / 探索助手", Ink, _title);
        if (GUI.Button(new Rect(x + w - 65, y + 16, 46, 28), "关闭", _button)) { CloseMenu(); return; }
        Text(new Rect(x + 18, y + 52, w - 36, 25), _player ? "点击地图目标追踪，右键打点。" : "进入游戏后显示地图与队友。", Muted, _small);
        var left = x + 20;
        var row = y + 90;
        Toggle(S.Map, new Rect(left, row, 205, 28), "显示小地图");
        Toggle(S.Terrain, new Rect(left + 220, row, 205, 28), "场景俯视图"); row += 32;
        Toggle(S.Team, new Rect(left, row, 205, 28), "队友实时位置");
        Toggle(S.TeamLabels, new Rect(left + 220, row, 205, 28), "画面内队友标签"); row += 32;
        Toggle(S.Goals, new Rect(left, row, 205, 28), "任务 / 奖励点");
        Toggle(S.Completed, new Rect(left + 220, row, 205, 28), "显示已收纳奖励"); row += 32;
        Toggle(S.Progress, new Rect(left, row, 420, 28), "显示进度机关（额外标记）"); row += 36;
        Slider(S.Radius, left, row, 420, "地图半径", " m", 30, 600, 10); row += 53;
        Toggle(S.Night, new Rect(left, row, 210, 28), $"夜视 · {S.NightKey.Value}"); row += 32;
        Slider(S.Brightness, left, row, 420, "夜视亮度", "", 0.5f, 3, 0.1f); row += 57;
        Toggle(S.Movement, new Rect(left, row, 420, 28), $"移动 / 跳跃增强 · {S.MovementKey.Value}"); row += 32;
        Slider(S.Speed, left, row, 420, "移动速度", "×", 1, 3, 0.1f); row += 53;
        Slider(S.Jump, left, row, 420, "跳跃力度", "×", 1, 2.5f, 0.1f); row += 51;
        Text(new Rect(left, row, 420, 23), _movement.Status, S.Movement.Value ? WorldMarkers.Cyan : Muted, _small); row += 30;
        if (GUI.Button(new Rect(left, row, 205, 31), "关闭夜视与移动增强", _button))
        { S.Night.Value = false; S.Movement.Value = false; }
        if (GUI.Button(new Rect(left + 220, row, 200, 31), "清除自定义标记", _button))
        { _markers.Pins.Clear(); if (_selected?.StartsWith("pin:") == true) _selected = null; }
        row += 43;
        Text(new Rect(left, row, 420, 25), $"附近目标 · 已知奖励点 {_markers.Goals.Count(m => m.Kind == MarkerKind.Reward)}", Muted, _small); row += 27;
        if (_player)
        {
            var origin = Position(_player!);
            foreach (var target in VisibleGoals().OrderBy(g => (g.Position - origin).sqrMagnitude).Take(3))
            {
                if (GUI.Button(new Rect(left, row, 420, 27), $"{target.Name} · {target.Detail} · {Vector3.Distance(origin, target.Position):0} m", _button)) _selected = target.Id;
                row += 30;
            }
        }
        Text(new Rect(left, y + 735, 420, 24), "设置自动保存 · 自定义标记在离开房间后清除", Muted, _small);
    }

    [HideFromIl2Cpp]
    private void Toggle(ConfigEntry<bool> entry, Rect r, string title)
    {
        var value = GUI.Toggle(r, entry.Value, title, _toggle);
        if (value != entry.Value) entry.Value = value;
    }

    [HideFromIl2Cpp]
    private void Slider(ConfigEntry<float> entry, float x, float y, float width, string title, string unit, float min, float max, float step)
    {
        Text(new Rect(x, y, width, 25), $"{title}   {entry.Value:0.#}{unit}", Ink, _small);
        var value = GUI.HorizontalSlider(new Rect(x, y + 28, width, 18), entry.Value, min, max);
        value = Mathf.Clamp(Mathf.Round(value / step) * step, min, max);
        if (!Mathf.Approximately(value, entry.Value)) entry.Value = value;
    }

    [HideFromIl2Cpp]
    private void Text(Rect r, string text, Color color, GUIStyle? style = null)
    {
        var s = style ?? _label!;
        var old = s.normal.textColor;
        s.normal.textColor = color;
        GUI.Label(r, text, s);
        s.normal.textColor = old;
    }

    [HideFromIl2Cpp]
    private static void Fill(Rect r, Color color)
    {
        var previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    [HideFromIl2Cpp]
    private static void Line(Vector2 from, Vector2 to, Color color, float thickness)
    {
        var matrix = GUI.matrix;
        var delta = to - from;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, from);
        Fill(new Rect(from.x, from.y - thickness / 2, delta.magnitude, thickness), color);
        GUI.matrix = matrix;
    }
}
