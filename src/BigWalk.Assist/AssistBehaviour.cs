using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace BigWalk.Assist;

public sealed partial class AssistBehaviour : MonoBehaviour
{
    private readonly Movement _movement = new();
    private readonly NightVision _night = new();
    private readonly MinimapCamera _mapCamera = new();
    private readonly WorldMarkers _markers = new();
    private readonly DesktopBridge _desktop = new();
    private bool _previousBackground, _backgroundCaptured;
    private readonly Dictionary<string, float> _errors = new();
    private PlayerCharacter? _player;
    private Camera? _mainCamera;
    private WorldManager? _world;
    private int _worldId;
    private float _yaw;
    private bool _menu;
    private bool _ownsUi;
    private CursorLockMode _previousLock;
    private bool _previousVisible;
    private string? _selected;
    private string _notice = "";
    private float _noticeUntil;
    private Settings S { [HideFromIl2Cpp] get => Plugin.Options; }

    public AssistBehaviour(IntPtr pointer) : base(pointer) { }

    public void Start()
    {
        _previousBackground = Application.runInBackground;
        _backgroundCaptured = true;
        Application.runInBackground = true;
    }

    public void Update()
    {
        Run("session", RefreshSession);
        Run("hotkeys", ReadKeys);
        Run("desktop", () => _desktop.Tick(S, _player, _markers.Teammates.Count, _markers.Goals.Count, ClearPins));
        Run("movement", () => _movement.Tick(_player, S.Movement.Value, S.Speed.Value, S.Jump.Value));
    }

    public void LateUpdate()
    {
        if (_player) Run("markers", () => _markers.Tick(_player!));
        Run("night vision", () => _night.Tick(_mainCamera, S.Night.Value && _player, S.Brightness.Value));
        Run("minimap", () => _mapCamera.Tick(_player ? Position(_player!) : null, _mainCamera, S.Map.Value && S.Terrain.Value, S.Radius.Value, _yaw));
        if (_menu)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    [HideFromIl2Cpp]
    private void RefreshSession()
    {
        var world = WorldManager.instance;
        var id = world ? world.GetInstanceID() : 0;
        if (id != _worldId)
        {
            CloseMenu();
            _movement.Restore();
            _night.Dispose();
            _mapCamera.Dispose();
            _markers.Reset();
            _selected = null;
            _worldId = id;
            _world = world;
            _yaw = 0;
            if (world) _yaw = GPSTracker.ToNorth().eulerAngles.y;
            Plugin.Logger.LogInfo(world ? "World entered. Waiting for local player." : "World exited; local effects restored.");
        }
        _player = world ? WorldManager.localPlayerCharacter : null;
        _mainCamera = world && world.playerCameraReferences ? world.playerCameraReferences.playerCamera : null;
        if (!_player) _mainCamera = null;
    }

    [HideFromIl2Cpp]
    private void ReadKeys()
    {
        if (!Application.isFocused) return;
        if (Input.GetKeyDown(S.MenuKey.Value))
        {
            if (_menu) CloseMenu(); else OpenMenu();
        }
        if (Input.GetKeyDown(S.MapKey.Value)) { S.Map.Value = !S.Map.Value; Notify($"小地图：{OnOff(S.Map.Value)}"); }
        if (Input.GetKeyDown(S.NightKey.Value)) { S.Night.Value = !S.Night.Value; Notify($"夜视：{OnOff(S.Night.Value)}"); }
        if (Input.GetKeyDown(S.MovementKey.Value)) { S.Movement.Value = !S.Movement.Value; Notify($"移动增强：{OnOff(S.Movement.Value)}"); }
        if (Input.GetKeyDown(S.PinKey.Value) && _player)
        {
            var position = Position(_player!);
            if (_mainCamera && Physics.Raycast(_mainCamera!.transform.position, _mainCamera.transform.forward,
                    out RaycastHit hit, 300, _mainCamera.cullingMask, QueryTriggerInteraction.Ignore)) position = hit.point;
            _selected = _markers.AddPin(position).Id;
            Notify("已添加标记：瞄准处有地面时标在瞄准处，否则标在脚下");
        }
    }

    [HideFromIl2Cpp]
    private void OpenMenu()
    {
        _previousLock = Cursor.lockState;
        _previousVisible = Cursor.visible;
        _ownsUi = _world && !_world!.inUI;
        if (_ownsUi) WorldManager.SetToUIMode();
        _menu = true;
    }

    [HideFromIl2Cpp]
    private void CloseMenu()
    {
        if (!_menu) return;
        _menu = false;
        if (_ownsUi && _world) WorldManager.SetToGameMode();
        Cursor.lockState = _previousLock;
        Cursor.visible = _previousVisible;
        _ownsUi = false;
        S.Save();
    }

    public void OnDestroy()
    {
        Run("desktop close", _desktop.Dispose);
        Run("close menu", CloseMenu);
        Run("restore movement", _movement.Restore);
        Run("dispose night vision", _night.Dispose);
        Run("dispose minimap", _mapCamera.Dispose);
        if (_font) UnityEngine.Object.Destroy(_font);
        if (_backgroundCaptured) Application.runInBackground = _previousBackground;
    }

    [HideFromIl2Cpp]
    private void ClearPins()
    {
        _markers.Pins.Clear();
        if (_selected?.StartsWith("pin:") == true) _selected = null;
    }

    [HideFromIl2Cpp]
    private void Run(string area, Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            if (!_errors.TryGetValue(area, out var time) || Time.unscaledTime - time > 15)
            {
                _errors[area] = Time.unscaledTime;
                Plugin.Logger.LogError($"{area}: {ex}");
                Notify($"{area} 暂不可用，请查看插件日志");
            }
        }
    }

    [HideFromIl2Cpp]
    internal static Vector3 Position(PlayerCharacter p) => p.kernal ? p.kernal.position : p.transform.position;
    [HideFromIl2Cpp]
    private void Notify(string text) { _notice = text; _noticeUntil = Time.unscaledTime + 4; }
    [HideFromIl2Cpp]
    private static string OnOff(bool enabled) => enabled ? "开启" : "关闭";
}
