using HarmonyLib;
using UnityEngine;

namespace BigWalk.Assist;

internal sealed class PocketLaser : IDisposable
{
    private readonly LaserVisual _visual = new();
    private readonly LaserPeers _peers = new();
    private readonly Harmony _patches = new("local.bigwalk.assist.pocket-laser");
    private PlayerCharacter? _player;
    private Camera? _camera;
    private Prop? _template;
    private bool _enabled;
    private static PocketLaser? _instance;
    internal string Status { get; private set; } = "等待进入房间";
    internal bool Active => _visual.Active;
    internal string PeerStatus => _peers.Status;
    private Vector3 _target;
    private float _templateAt;
    private string? _resourceError, _templateDiagnostic;

    internal PocketLaser()
    {
        _instance = this;
        try
        {
            foreach (var name in new[] { "ActionPickUpProp", "ActionPickUpPlayer", "ActionEnterPose", "ActionPlaceInHome", "ActionUseWorldSwitch", "ActionUseHeldAsKey" })
                Patch(typeof(PlayerActions), name, nameof(BeforeAction));
            Patch(typeof(PlayerActions), "ActionDropPropOrPlayer", nameof(BeforeDrop));
            Patch(typeof(PlayerDecisions), "UseCastableTarget", nameof(BeforeDecision));
            Patch(typeof(PlayerDecisions), "UseCastSwitch", nameof(BeforeDecision));
            Patch(typeof(PlayerHands), "PickUp", nameof(BeforePickUp));
        }
        catch { _patches.UnpatchSelf(); _instance = null; throw; }
    }

    private void Patch(Type type, string method, string prefix)
    {
        var target = AccessTools.Method(type, method) ?? throw new MissingMethodException(type.FullName, method);
        _patches.Patch(target, prefix: new HarmonyMethod(typeof(PocketLaser), prefix));
    }

    internal void Tick(PlayerCharacter? player, Camera? camera, bool enabled, KeyCode key, Action<string> notify)
    {
        if ((_player?.Pointer ?? IntPtr.Zero) != (player?.Pointer ?? IntPtr.Zero)) Reset();
        _player = player; _camera = camera; _enabled = enabled;
        if (!player || !camera) { Recall(); Status = "等待进入房间"; return; }
        if (!enabled) { Recall(); Status = "已关闭"; return; }
        if (!WorldManager.instance || WorldManager.instance.inUI || ControlsManager.textInputModeActive || ControlsManager.rebindModeActive)
        { Recall(); Status = "关闭菜单后按 L 使用"; return; }
        if (Active && player!.hands != null && player.hands.isHoldingSomething) Recall();
        if (Application.isFocused && Input.GetKeyDown(key))
        {
            if (Active) { Recall(); notify("激光笔已收回"); }
            else if (player!.hands == null || player.hands.isHoldingSomething) notify("请先放下手中物品，再取出激光笔");
            else
            {
                GetTemplate();
                if (!_template) { Status = _resourceError = "激光笔模型未就绪，详情已记录到插件日志"; notify(Status); return; }
                _visual.Create(_template!);
                notify("激光笔已取出；按 L 或与其他物品互动时收回");
            }
        }
        Status = Active ? "已取出 · 再按 L 或互动时收回" : _resourceError ?? "就绪 · 按 L 取出";
    }

    internal void LateUpdate()
    {
        if (!_player || !_camera) { _peers.Reset(); return; }
        var camera = _camera!;
        if (Active)
        {
            var origin = camera.transform.position;
            var direction = camera.transform.forward;
            _target = origin + direction * 1000;
            if (Physics.Raycast(origin, direction, out RaycastHit hit, 1000, camera.cullingMask, QueryTriggerInteraction.Ignore)) _target = hit.point;
            var anchor = _player!.hands?.grasper;
            var position = anchor ? anchor!.position : camera.transform.TransformPoint(new Vector3(0.16f, -0.18f, 0.35f));
            _visual.Aim(position, _target);
        }
        _peers.Tick(_player, _enabled, Active, _target, GetTemplate);
    }

    private Prop? GetTemplate()
    {
        if (!_template && Time.unscaledTime >= _templateAt)
        {
            _templateAt = Time.unscaledTime + 2;
            _template = LaserVisual.FindTemplate(out var diagnostic);
            if (_template) _resourceError = null;
            if (diagnostic != _templateDiagnostic)
            {
                _templateDiagnostic = diagnostic;
                if (_template) Plugin.Logger.LogInfo(diagnostic); else Plugin.Logger.LogWarning(diagnostic);
            }
        }
        return _template;
    }

    internal void Recall()
    {
        _visual.Dispose();
        Status = _player ? (_enabled ? "就绪 · 按 L 取出" : "已关闭") : "等待进入房间";
    }
    internal void Reset() { Recall(); _peers.Reset(); _template = null; _templateAt = 0; _resourceError = _templateDiagnostic = null; _player = null; _camera = null; }
    public void Dispose() { Reset(); _patches.UnpatchSelf(); if (_instance == this) _instance = null; }

    private static bool RecallFor(PlayerCharacter? player)
    {
        var instance = _instance;
        if (instance == null || !instance.Active || !player || !instance._player || player!.Pointer != instance._player!.Pointer) return false;
        instance.Recall(); return true;
    }
    private static void BeforeAction(PlayerActions __instance) => RecallFor(__instance.playerCharacter);
    private static void BeforeDecision(PlayerDecisions __instance) => RecallFor(__instance.playerCharacter);
    private static void BeforePickUp(PlayerHands __instance) => RecallFor(__instance.playerCharacter);
    private static bool BeforeDrop(PlayerActions __instance) => !RecallFor(__instance.playerCharacter);
}
