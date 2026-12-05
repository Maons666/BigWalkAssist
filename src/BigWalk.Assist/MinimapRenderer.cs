using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace BigWalk.Assist;

// A private copy of the game's renderer resources, without its sky, fog, UI,
// blur or other full-screen renderer features. Existing renderer instances and
// feature enabled states are never changed or rebuilt.
internal sealed class MinimapRenderer : IDisposable
{
    private UniversalRenderPipelineAsset? _asset;
    private UniversalRendererData? _data;
    private ScriptableRenderer? _renderer;
    private int _index = -1;
    internal int Index => _index;
    internal UniversalRendererData? Data => _data;

    internal void Attach(UniversalAdditionalCameraData cameraData, Camera main)
    {
        var asset = GraphicsSettings.currentRenderPipeline.TryCast<UniversalRenderPipelineAsset>();
        if (!asset) throw new InvalidOperationException("URP renderer is unavailable; use the radar map.");
        if (_asset && _asset!.Pointer == asset!.Pointer && _index >= 0 &&
            asset.m_RendererDataList.Length > _index && asset.m_RendererDataList[_index]?.Pointer == _data?.Pointer &&
            asset.m_Renderers.Length > _index && asset.m_Renderers[_index]?.Pointer == _renderer?.Pointer)
        { cameraData.SetRenderer(_index); return; }

        Dispose();
        var definitions = asset!.m_RendererDataList;
        var renderers = asset.m_Renderers;
        if (definitions == null || renderers == null || definitions.Length == 0 || definitions.Length != renderers.Length)
            throw new InvalidOperationException("URP renderer table is not ready; use the radar map.");
        var mainData = main.GetComponent<UniversalAdditionalCameraData>();
        var sourceIndex = mainData ? mainData.m_RendererIndex : -1;
        if (sourceIndex < 0) sourceIndex = asset.m_DefaultRendererIndex;
        if (sourceIndex < 0 || sourceIndex >= definitions.Length) throw new InvalidOperationException("Invalid main renderer index.");
        var source = definitions[sourceIndex]?.TryCast<UniversalRendererData>();
        if (!source) throw new InvalidOperationException("The main camera has no compatible terrain renderer.");

        try
        {
            _data = Object.Instantiate(source!.Cast<Object>()).TryCast<UniversalRendererData>();
            if (!_data) throw new InvalidOperationException("Could not clone minimap renderer resources.");
            _data!.name = "BigWalkAssist.TerrainRenderer";
            _data.hideFlags = HideFlags.HideAndDontSave;
            _data.m_RendererFeatures = new Il2CppSystem.Collections.Generic.List<ScriptableRendererFeature>();
            _data.m_RendererFeatureMap = new Il2CppSystem.Collections.Generic.List<long>();
            // Transparent weather/sky shells and screen-space materials are not
            // useful in a terrain map. Preserve the original opaque layer mask.
            _data.transparentLayerMask = 0;
            _renderer = _data.InternalCreateRenderer();
            if (_renderer == null) throw new InvalidOperationException("Could not create the isolated minimap renderer.");
            var nextDefinitions = new Il2CppReferenceArray<ScriptableRendererData>(definitions.Length + 1);
            var nextRenderers = new Il2CppReferenceArray<ScriptableRenderer>(renderers.Length + 1);
            for (var i = 0; i < definitions.Length; i++) { nextDefinitions[i] = definitions[i]; nextRenderers[i] = renderers[i]; }
            _index = definitions.Length;
            nextDefinitions[_index] = _data;
            nextRenderers[_index] = _renderer;
            _asset = asset;
            asset.m_RendererDataList = nextDefinitions;
            asset.m_Renderers = nextRenderers;
            cameraData.SetRenderer(_index);
            Plugin.Logger.LogInfo($"Isolated minimap renderer attached at slot {_index}; original renderer features preserved.");
        }
        catch { Dispose(); throw; }
    }

    public void Dispose()
    {
        if (_asset && _index >= 0)
        {
            var definitions = _asset!.m_RendererDataList;
            var renderers = _asset.m_Renderers;
            if (definitions != null && renderers != null && definitions.Length == renderers.Length && _index < definitions.Length &&
                definitions[_index]?.Pointer == _data?.Pointer && renderers[_index]?.Pointer == _renderer?.Pointer)
            {
                var length = _index == definitions.Length - 1 ? _index : definitions.Length;
                var nextDefinitions = new Il2CppReferenceArray<ScriptableRendererData>(length);
                var nextRenderers = new Il2CppReferenceArray<ScriptableRenderer>(length);
                for (var i = 0; i < length; i++)
                {
                    if (i == _index) continue;
                    nextDefinitions[i] = definitions[i]; nextRenderers[i] = renderers[i];
                }
                _asset.m_RendererDataList = nextDefinitions;
                _asset.m_Renderers = nextRenderers;
            }
        }
        _renderer?.Dispose();
        if (_data) Object.Destroy(_data);
        _renderer = null; _data = null; _asset = null; _index = -1;
    }
}
