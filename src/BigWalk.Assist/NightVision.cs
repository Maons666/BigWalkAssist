using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace BigWalk.Assist;

internal sealed class NightVision : IDisposable
{
    private GameObject? _root;
    private Light? _light;
    private Volume? _volume;
    private VolumeProfile? _profile;
    private ColorAdjustments? _color;
    internal bool IsActive => _root && _root!.activeSelf;

    public void Tick(Camera? camera, bool enabled, float brightness)
    {
        if (!enabled || !camera)
        {
            if (_root) _root!.SetActive(false);
            return;
        }
        if (!_root)
        {
            _root = new GameObject("BigWalkAssist.NightVision");
            _root.hideFlags = HideFlags.DontSave;
            Object.DontDestroyOnLoad(_root);
            _light = _root.AddComponent<Light>();
            _light.type = LightType.Point;
            // Avoid stripped generic marshalling in the convenience setters.
            Light.set_range_Injected(_light.GetCachedPtr(), 110);
            _light.shadows = LightShadows.None;
            _light.color = new Color(0.78f, 0.9f, 1f);
            Light.set_renderMode_Injected(_light.GetCachedPtr(), LightRenderMode.ForcePixel);
            _volume = _root.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 10000;
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _color = _profile.Add<ColorAdjustments>(true);
            _color.colorFilter.overrideState = false;
            _color.saturation.overrideState = false;
            _color.hueShift.overrideState = false;
            _color.contrast.overrideState = false;
            _volume.sharedProfile = _profile;
        }
        _root!.SetActive(true);
        _root.transform.position = camera!.transform.position + Vector3.up * 2;
        _light!.cullingMask = camera.cullingMask;
        _light.intensity = Mathf.Clamp(brightness, 0.5f, 3) * 3;
        _color!.postExposure.value = Mathf.Clamp(brightness, 0.5f, 3) * 0.65f;
        // Use a layer the player's post processing camera actually reads.
        var cameraData = camera.GetComponent<UniversalAdditionalCameraData>();
        var mask = cameraData ? (int)cameraData.volumeLayerMask : 1;
        for (var layer = 0; layer < 32; layer++)
            if ((mask & (1 << layer)) != 0) { _root.layer = layer; break; }
    }

    public void Dispose()
    {
        if (_root) Object.Destroy(_root);
        if (_profile) Object.Destroy(_profile);
        _root = null;
        _profile = null;
        _light = null;
        _volume = null;
        _color = null;
    }
}
