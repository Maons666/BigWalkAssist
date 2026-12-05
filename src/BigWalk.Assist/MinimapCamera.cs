using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace BigWalk.Assist;

internal sealed class MinimapCamera : IDisposable
{
    private GameObject? _root;
    private Camera? _camera;
    private UniversalAdditionalCameraData? _cameraData;
    private readonly MinimapRenderer _renderer = new();
    internal MinimapRenderer Renderer => _renderer;
    internal RenderTexture? Texture { get; private set; }
    internal bool IsActive => _camera && _camera!.enabled;

    public void Tick(Vector3? center, Camera? main, bool enabled, float radius, float yaw, float aspect = 1)
    {
        if (!enabled || center == null || !main)
        {
            if (_camera) _camera!.enabled = false;
            return;
        }
        if (!_root)
        {
            _root = new GameObject("BigWalkAssist.MinimapCamera");
            _root.hideFlags = HideFlags.DontSave;
            Object.DontDestroyOnLoad(_root);
            _camera = _root.AddComponent<Camera>();
            _camera.enabled = false;
            _camera.orthographic = true;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.05f, 0.09f, 0.10f);
            _camera.nearClipPlane = 1;
            _camera.farClipPlane = 10000;
            // The convenience setter restores a stripped MarshalNotNull<Camera>
            // generic instantiation. Use the surviving engine binding instead.
            Camera.set_depth_Injected(_camera.GetCachedPtr(), -100);
            _camera.allowHDR = false;
            _camera.allowMSAA = false;
            _camera.useOcclusionCulling = false;
            Texture = new RenderTexture(1024, 1024, 24);
            Texture.name = "BigWalkAssist.Map";
            Texture.Create();
            _camera.targetTexture = Texture;
            var data = _cameraData = _root.AddComponent<UniversalAdditionalCameraData>();
            data.renderType = CameraRenderType.Base;
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.requiresDepthTexture = false;
            data.requiresColorTexture = false;
            data.antialiasing = AntialiasingMode.None;
            data.volumeLayerMask = 0;
        }
        _camera!.enabled = false;
        _renderer.Attach(_cameraData!, main!);
        _camera.orthographicSize = Mathf.Clamp(radius, 30, 100000);
        _camera.aspect = Mathf.Clamp(aspect, 0.5f, 4);
        var mask = main!.cullingMask;
        foreach (var name in new[] { "UI", "Player", "PlayerSegment", "GhostPlayer" })
        {
            var layer = LayerMask.NameToLayer(name);
            if (layer >= 0) mask &= ~(1 << layer);
        }
        _camera.cullingMask = mask;
        _camera.transform.position = center.Value + Vector3.up * 4000;
        _camera.transform.rotation = Quaternion.Euler(90, yaw, 0);
        _camera.enabled = true;
    }

    public void Dispose()
    {
        if (_camera) { _camera!.enabled = false; _camera.targetTexture = null; }
        _renderer.Dispose();
        if (_root) Object.Destroy(_root);
        if (Texture) { Texture!.Release(); Object.Destroy(Texture); }
        _root = null;
        _camera = null;
        _cameraData = null;
        Texture = null;
    }
}
