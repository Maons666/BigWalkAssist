using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace BigWalk.Assist;

public sealed partial class AssistBehaviour : MonoBehaviour
{
    private readonly MinimapCamera _mapCamera = new();
    private readonly WorldMarkers _markers = new();
    private readonly MapIcons _mapIcons = new();
    private readonly DesktopBridge _desktop = new();
    private readonly Movement _movement = new();
    private readonly NightVision _night = new();
    private PocketLaser? _laser;
    private bool _previousBackground, _backgroundCaptured;
    private readonly Dictionary<string, float> _errors = new();
    private PlayerCharacter? _player;
    private Camera? _mainCamera;
    private WorldManager? _world;
    private int _worldId;
    private float _yaw;
    private bool _mapOpen, _prepareMap, _dragMap;
    private readonly WorldMapView _mapView = new();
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
        Run("laser setup", () => _laser = new PocketLaser());
    }

    public void Update()
    {
        Run("session", RefreshSession);
        Run("hotkeys", ReadKeys);
        Run("desktop", () => _desktop.Tick(S, _player, _laser, _markers.Teammates.Count, _markers.Goals.Count, ClearPins));
        Run("laser", () => _laser?.Tick(_player, _mainCamera, S.Laser.Value, S.LaserKey.Value, Notify));
        Run("movement", () => _movement.Tick(_player, S.Movement.Value, S.Speed.Value, S.Jump.Value));
        Run("night vision", () => _night.Tick(_mainCamera, S.Night.Value, S.Brightness.Value));
    }

    public void LateUpdate()
    {
        Run("laser aim", () => _laser?.LateUpdate());
        if (_player) Run("markers", () => _markers.Tick(_player!));
        if (_mapOpen && (!S.Map.Value || !_player)) CloseMap();
        if (_mapOpen && _prepareMap) Run("map view", PrepareWorldMap);
        Run("map terrain", () => _mapCamera.Tick(_player ? new Vector3(_mapView.X, Position(_player!).y, _mapView.Z) : null,
            _mainCamera, _mapOpen && S.Terrain.Value, _mapView.Radius, _yaw, CurrentMapAspect()));
        if (_mapOpen)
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
            _laser?.Reset();
            _movement.Restore();
            _night.Dispose();
            CloseMap();
            _mapCamera.Dispose();
            _markers.Reset();
            _mapView.Reset();
            _prepareMap = false;
            _selected = null;
            _worldId = id;
            _world = world;
            _yaw = 0;
            _selfHeading = 0;
            if (world) _yaw = GPSTracker.ToNorth().eulerAngles.y;
            Plugin.Logger.LogInfo(world ? "World entered. Waiting for local player." : "World exited; map view and markers cleared.");
        }
        _player = world ? WorldManager.localPlayerCharacter : null;
        _mainCamera = world && world.playerCameraReferences ? world.playerCameraReferences.playerCamera : null;
        if (!_player) _mainCamera = null;
    }

    [HideFromIl2Cpp]
    private void ReadKeys()
    {
        if (!Application.isFocused) return;
        if (Input.GetKeyDown(S.NightKey.Value)) { S.Night.Value = !S.Night.Value; S.Save(); Notify(S.Night.Value ? "夜视已开启" : "夜视已关闭"); }
        if (Input.GetKeyDown(S.MovementKey.Value)) { S.Movement.Value = !S.Movement.Value; S.Save(); Notify(S.Movement.Value ? "移动辅助已开启" : "移动辅助已关闭"); }
        if (Input.GetKeyDown(S.MapKey.Value))
        {
            if (_mapOpen) CloseMap(); else OpenMap();
        }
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
    private void OpenMap()
    {
        if (!_player || !_world) return;
        if (!S.Map.Value) { Notify("大地图已停用，请在桌面 EXE 中开启。"); return; }
        if (_world!.inUI) { Notify("请先关闭游戏菜单，再按 M 打开地图。"); return; }
        _previousLock = Cursor.lockState;
        _previousVisible = Cursor.visible;
        _ownsUi = _world && !_world!.inUI;
        if (_ownsUi) WorldManager.SetToUIMode();
        _mapOpen = true;
        _prepareMap = true;
        _dragMap = false;
    }

    [HideFromIl2Cpp]
    private void CloseMap()
    {
        if (!_mapOpen) return;
        _mapOpen = false;
        _dragMap = false;
        if (_ownsUi && _world) WorldManager.SetToGameMode();
        Cursor.lockState = _previousLock;
        Cursor.visible = _previousVisible;
        _ownsUi = false;
    }

    [HideFromIl2Cpp]
    private void PrepareWorldMap()
    {
        _mapView.Open(WorldMapPoints(), _yaw, CurrentMapAspect());
        _prepareMap = !_mapView.HasView;
    }

    [HideFromIl2Cpp]
    private void FitWorldMap()
    {
        _mapView.Fit(WorldMapPoints(), _yaw, CurrentMapAspect());
        _prepareMap = !_mapView.HasView;
    }

    [HideFromIl2Cpp]
    private IEnumerable<(float X, float Z)> WorldMapPoints()
    {
        if (_player) { var p = Position(_player!); yield return (p.x, p.z); }
        foreach (var marker in _markers.Goals.Concat(_markers.Pins).Concat(_markers.Teammates)) yield return (marker.Position.x, marker.Position.z);
        foreach (var terrain in UnityEngine.Resources.FindObjectsOfTypeAll<Terrain>())
        {
            if (!terrain || !terrain.gameObject.scene.IsValid() || !terrain.gameObject.scene.isLoaded || !terrain.terrainData) continue;
            var p = terrain.transform.position; var size = terrain.terrainData.size;
            yield return (p.x, p.z); yield return (p.x + size.x, p.z);
            yield return (p.x, p.z + size.z); yield return (p.x + size.x, p.z + size.z);
        }
    }

    public void OnDestroy()
    {
        Run("laser close", () => _laser?.Dispose());
        Run("restore movement", _movement.Restore);
        Run("dispose night vision", _night.Dispose);
        Run("desktop close", _desktop.Dispose);
        Run("close map", CloseMap);
        Run("dispose minimap", _mapCamera.Dispose);
        Run("dispose map icons", _mapIcons.Dispose);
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
}
