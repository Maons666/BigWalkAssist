#if LASER_ONLY
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Attributes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace BigWalk.Assist;

public sealed class AssistBehaviour : MonoBehaviour
{
    private readonly DesktopBridge _desktop = new();
    private readonly Dictionary<string, float> _errors = new();
    private PocketLaser? _laser;
    private int _worldId;
    private bool _background, _captured;
    private Font? _font;
    private GUIStyle? _style;
    private string _notice = "";
    private float _noticeUntil;
    public AssistBehaviour(IntPtr pointer) : base(pointer) { }
    public void Start()
    {
        _background = Application.runInBackground; _captured = true; Application.runInBackground = true;
        Run("laser setup", () => _laser = new PocketLaser());
    }
    public void Update()
    {
        Run("laser", () =>
        {
            var world = WorldManager.instance;
            var id = world ? world.GetInstanceID() : 0;
            if (id != _worldId) { _laser?.Reset(); _worldId = id; }
            var player = world ? WorldManager.localPlayerCharacter : null;
            var camera = player && world && world.playerCameraReferences ? world.playerCameraReferences.playerCamera : null;
            var settings = Plugin.Options;
            _desktop.Tick(settings, player, _laser);
            _laser?.Tick(player, camera, settings.Laser.Value, settings.LaserKey.Value, Notify);
        });
    }
    public void LateUpdate() => Run("laser aim", () => _laser?.LateUpdate());
    public void OnDestroy()
    {
        Run("laser close", () => _laser?.Dispose()); Run("desktop close", _desktop.Dispose);
        if (_font) UnityEngine.Object.Destroy(_font);
        if (_captured) Application.runInBackground = _background;
    }
    public void OnGUI()
    {
        if (Time.unscaledTime >= _noticeUntil) return;
        Run("laser notice", () =>
        {
            if (_style == null)
            {
                System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Font).TypeHandle);
                _font = new Font(IL2CPP.il2cpp_object_new(Il2CppClassPointerStore<Font>.NativeClassPtr));
                Font.Internal_CreateDynamicFont(_font, new Il2CppStringArray(new[] { "Microsoft YaHei", "Arial" }), 16);
                _style = new GUIStyle(GUI.skin.box) { font = _font, fontSize = 16, richText = false, wordWrap = true };
            }
            GUI.Box(new Rect(Mathf.Max(12, Screen.width / 2 - 300), Screen.height - 72, 600, 48), _notice, _style);
        });
    }
    [HideFromIl2Cpp] private void Notify(string text) { _notice = text; _noticeUntil = Time.unscaledTime + 4; }
    [HideFromIl2Cpp] private void Run(string area, Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            if (!_errors.TryGetValue(area, out var at) || Time.unscaledTime - at > 15)
            { _errors[area] = Time.unscaledTime; Plugin.Logger.LogError($"{area}: {ex}"); Notify(area + " 暂不可用，请查看插件日志"); }
        }
    }
}
#endif
