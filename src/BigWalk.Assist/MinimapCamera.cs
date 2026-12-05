using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace BigWalk.Assist;

internal sealed class MinimapCamera : IDisposable
{
    private GameObject? _root;
    private Camera? _camera;
    internal RenderTexture? Texture { get; private set; }
    internal bool IsActive => _camera && _camera!.enabled;

    public void Tick(Vector3? center, Camera? main, bool enabled, float radius, float yaw)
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
            _camera.orthographic = true;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.05f, 0.09f, 0.10f);
            _camera.nearClipPlane = 1;
            _camera.farClipPlane = 1800;
            // The convenience setter restores a stripped MarshalNotNull<Camera>
            // generic instantiation. Use the surviving engine binding instead.
            Camera.set_depth_Injected(_camera.GetCachedPtr(), -100);
            _camera.allowHDR = false;
            _camera.allowMSAA = false;
            _camera.useOcclusionCulling = false;
            Texture = new RenderTexture(384, 384, 24);
            Texture.name = "BigWalkAssist.Map";
            Texture.Create();
            _camera.targetTexture = Texture;
            var data = _root.AddComponent<UniversalAdditionalCameraData>();
            data.renderType = CameraRenderType.Base;
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.requiresDepthTexture = false;
            data.requiresColorTexture = false;
            data.antialiasing = AntialiasingMode.None;
        }
        _camera!.enabled = true;
        _camera.orthographicSize = Mathf.Clamp(radius, 30, 600);
        _camera.aspect = 1;
        var mask = main!.cullingMask;
        foreach (var name in new[] { "UI", "Player", "PlayerSegment", "GhostPlayer" })
        {
            var layer = LayerMask.NameToLayer(name);
            if (layer >= 0) mask &= ~(1 << layer);
        }
        _camera.cullingMask = mask;
        _camera.transform.position = center.Value + Vector3.up * 700;
        _camera.transform.rotation = Quaternion.Euler(90, yaw, 0);
    }

    public void Dispose()
    {
        if (_camera) _camera!.targetTexture = null;
        if (_root) Object.Destroy(_root);
        if (Texture) { Texture!.Release(); Object.Destroy(Texture); }
        _root = null;
        _camera = null;
        Texture = null;
    }
}
