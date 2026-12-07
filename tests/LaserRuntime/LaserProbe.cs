using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Steamworks;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BigWalk.Assist.RuntimeTests;

[BepInPlugin("local.bigwalk.assist.laser-probe", "Big Walk Laser Isolated Probe", Plugin.Version)]
[BepInDependency(Plugin.Id)]
public sealed class LaserProbePlugin : BasePlugin
{
    public override void Load()
    {
        var config = Path.Combine(Path.GetDirectoryName(GetType().Assembly.Location)!, "output-path.txt");
        if (!File.Exists(config)) return;
        var output = File.ReadAllText(config).Trim();
        if (!File.Exists(Path.Combine(output, ".allow-assist-runtime-tests"))) return;
        LaserProbe.Output = output; AddComponent<LaserProbe>();
    }
}

// Isolated synthetic fixture in the menu; does not enter a room or touch saves.
public sealed class LaserProbe : MonoBehaviour
{
    internal static string Output = "";
    private readonly List<object> _results = new();
    private readonly List<GameObject> _destroyed = new();
    private readonly LaserVisual _visual = new();
    private GameObject? _source, _target;
    private Prop? _prop;
    private Transform? _endpoint;
    private PropKernal? _originalKernal;
    private Vector3 _before;
    private int _step;
    private bool _done;
    public LaserProbe(IntPtr pointer) : base(pointer) { }
    public void Update()
    {
        if (_done || Time.realtimeSinceStartup < 12) return;
        try
        {
            if (WorldManager.instance || WorldManager.localPlayerCharacter) throw new InvalidOperationException("World present; isolated probe refuses to run.");
            switch (_step++)
            {
                case 0:
                    Check("native_interaction_hooks", new[] { (typeof(PlayerActions), "ActionPickUpProp"), (typeof(PlayerActions), "ActionUseWorldSwitch"),
                        (typeof(PlayerActions), "ActionDropPropOrPlayer"), (typeof(PlayerActions), "ActionPickUpPlayer"), (typeof(PlayerActions), "ActionEnterPose"),
                        (typeof(PlayerDecisions), "UseCastableTarget"), (typeof(PlayerDecisions), "UseCastSwitch"), (typeof(PlayerHands), "PickUp") }
                        .All(t => Harmony.GetPatchInfo(AccessTools.Method(t.Item1, t.Item2))?.Owners.Contains("local.bigwalk.assist.pocket-laser") == true));
                    _source = new GameObject("LaserProp.AssistTest"); _source.SetActive(false);
                    _source.transform.position = new Vector3(20000, 0, 20000);
                    _prop = _source.AddComponent<Prop>();
                    var model = new GameObject("LaserKernal"); model.transform.SetParent(_source.transform, false); _prop.kernal = model.transform;
                    // Match the runtime structure created by the game's Prop.Awake.
                    // A serialized scene-only fixture misses this component and
                    // previously let the broken BeamCaster-only filter pass.
                    _originalKernal = model.AddComponent<PropKernal>(); _originalKernal.prop = _prop;
                    var emitter = new GameObject("BeamEmitter"); emitter.transform.SetParent(model.transform, false);
                    var endpoint = new GameObject("Endpoint"); endpoint.transform.SetParent(emitter.transform, false); _endpoint = endpoint.transform;
                    var beam = emitter.AddComponent<BeamCaster>(); beam.placeAtHit = _endpoint; beam.maxDistance = 20; beam.layerMask = 1 << 30;
                    var collider = model.AddComponent<BoxCollider>();
                    _before = _endpoint.position;
                    _target = GameObject.CreatePrimitive(PrimitiveType.Cube); _target.layer = 30; _target.transform.position = _source.transform.position + Vector3.forward * 5;
                    Check("initialized_template_discovery", LaserVisual.FindTemplate()?.Pointer == _prop.Pointer);
                    _visual.Create(_prop);
                    var root = _visual.Root!;
                    Check("visual_only_no_gameplay_components", root.GetComponentsInChildren<Prop>(true).Length == 0 && root.GetComponentsInChildren<Mirror.NetworkIdentity>(true).Length == 0 && root.GetComponentsInChildren<Rigidbody>(true).Length == 0);
                    Check("cloned_propkernal_removed_before_activation", root.GetComponentsInChildren<PropKernal>(true).Length == 0);
                    Check("original_propkernal_reference_preserved", _originalKernal && _originalKernal.enabled && _originalKernal.prop.Pointer == _prop.Pointer);
                    Check("cloned_colliders_disabled", root.GetComponentsInChildren<Collider>(true).All(c => !c.enabled) && collider.enabled);
                    Check("endpoint_remapped_into_clone", root.GetComponentInChildren<BeamCaster>().placeAtHit.IsChildOf(root.transform));
                    _visual.Aim(_source.transform.position, _target.transform.position);
                    Physics.SyncTransforms();
                    root.GetComponentInChildren<BeamCaster>().Update();
                    Check("aim_direction", Vector3.Dot(root.GetComponentInChildren<BeamCaster>().transform.forward, Vector3.forward) > 0.999f);
                    break;
                case 1: break; // let native BeamCaster.Update run
                case 2:
                    var liveBeam = _visual.Root!.GetComponentInChildren<BeamCaster>();
                    liveBeam.Update();
                    _results.Add(new { name = "beam_diagnostic", passed = true, hit = liveBeam.hit.point.ToString(), endpoint = liveBeam.placeAtHit.position.ToString(), target = _target!.transform.position.ToString() });
                    Check("native_beam_raycast", liveBeam.hit.collider && liveBeam.hit.collider.gameObject.Pointer == _target!.Pointer && Vector3.Distance(liveBeam.placeAtHit.position, _target.transform.position) < 1f);
                    Check("original_template_unchanged", _endpoint!.position == _before && !_source!.activeSelf);
                    _destroyed.Add(_visual.Root!); _visual.Dispose();
                    Check("recall_hides_immediately", !_visual.Active && !_destroyed[0].activeSelf);
                    for (var i = 0; i < 8; i++) { _visual.Create(_prop!); _destroyed.Add(_visual.Root!); _visual.Dispose(); }
                    break;
                case 3:
                    Check("repeated_recall_leaves_no_owned_objects", _destroyed.All(o => !o));
                    Check("recall_preserves_original_prop", _source && _prop && _endpoint);
                    _prop!.kernal.GetComponentInChildren<BeamCaster>().placeAtHit = null;
                    _visual.Create(_prop);
                    Check("original_style_null_hit_marker_supported", _visual.Active);
                    _visual.Dispose();
                    _prop!.kernal.GetComponentInChildren<BeamCaster>().placeAtHit = _target!.transform;
                    var rejected = false;
                    try { _visual.Create(_prop); } catch (InvalidOperationException) { rejected = true; }
                    Check("foreign_endpoint_rejected_and_hidden", rejected && !_visual.Active);
                    var identity = new SteamNetworkingIdentity(); const ulong exampleId = 0x0110000100000001; identity.SetSteamID64(exampleId);
                    Check("steam_identity_round_trip", identity.GetSteamID64() == exampleId);
                    try
                    {
                        var messages = new Il2CppStructArray<IntPtr>(2);
                        var count = SteamNetworkingMessages.ReceiveMessagesOnChannel(LaserPeers.Channel + 1, messages, 2);
                        for (var i = 0; i < count; i++) SteamNetworkingMessage_t.Release(messages[i]);
                        Check("steam_receive_wrapper", count >= 0 && count <= 2);
                    }
                    catch (Il2CppInterop.Runtime.Il2CppException ex) when (ex.Message.Contains("Steamworks is not initialized"))
                    { _results.Add(new { name = "steam_receive_wrapper", skipped = true, detail = "Steamworks is not initialized in this menu session; live-room networking still requires testing." }); }
                    break;
                case 4:
                    Check("failed_clone_cleanup", !Resources.FindObjectsOfTypeAll<GameObject>().Any(o => o && o.name == "BigWalkAssist.PocketLaser"));
                    Finish(); break;
            }
        }
        catch (Exception ex) { _results.Add(new { name = "exception", passed = false, detail = ex.ToString() }); Finish(); }
    }
    [HideFromIl2Cpp] private void Check(string name, bool passed)
    { _results.Add(new { name, passed }); if (!passed) throw new InvalidOperationException(name); }
    [HideFromIl2Cpp] private void Finish()
    {
        _done = true; _visual.Dispose(); if (_source) Object.Destroy(_source); if (_target) Object.Destroy(_target);
        File.WriteAllText(Path.Combine(Output, "results.json"), System.Text.Json.JsonSerializer.Serialize(_results, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    }
}
