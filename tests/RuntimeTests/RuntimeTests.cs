using BepInEx;
using BepInEx.Unity.IL2CPP;
using BigWalk.Assist;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace BigWalk.Assist.RuntimeTests;

[BepInPlugin("local.bigwalk.assist.runtime-tests", "Big Walk Assist Runtime Tests", Plugin.Version)]
[BepInDependency(Plugin.Id)]
public sealed class RuntimeTestsPlugin : BasePlugin
{
    private RuntimeProbe? _probe;
    public override void Load()
    {
        var output = Environment.GetEnvironmentVariable("BIGWALK_ASSIST_TEST_OUTPUT");
        var outputFile = Path.Combine(Path.GetDirectoryName(GetType().Assembly.Location)!, "output-path.txt");
        if (string.IsNullOrEmpty(output) && File.Exists(outputFile)) output = File.ReadAllText(outputFile).Trim();
        if (string.IsNullOrEmpty(output) || !File.Exists(Path.Combine(output, ".allow-assist-runtime-tests"))) return;
        RuntimeProbe.Output = output;
        _probe = AddComponent<RuntimeProbe>();
        Log.LogInfo($"Offline probe attached: {_probe.GetInstanceID()}, enabled={_probe.enabled}; output={output}");
    }
}

// This separate test DLL is excluded from release packages. It exercises isolated
// objects in the real Unity player without creating or joining a room.
public sealed class RuntimeProbe : MonoBehaviour
{
    internal static string Output = "";
    private readonly List<object> _results = new();
    private readonly List<Material> _materials = new();
    private readonly MinimapCamera _map = new();
    private readonly NightVision _night = new();
    private GameObject? _root;
    private Camera? _view;
    private RenderTexture? _viewTexture;
    private int _stage;
    private float _next, _baseline;
    private bool _done, _previousBackground, _seenUpdate;
    private readonly Vector3 _origin = new(20000, 0, 20000);
    private UniversalRenderPipelineAsset? _pipeline;
    private IntPtr[] _originalDefinitions = Array.Empty<IntPtr>(), _originalRenderers = Array.Empty<IntPtr>();
    private string _originalFeatures = "";
    private AssistBehaviour? _preview;
    private WorldMarkers? _previewMarkers;
    private MapIcons? _previewIcons;
    private System.Reflection.MethodInfo? _previewStyles;
    private bool _arrowCaptured, _mapCaptured;
    private int _guiFrames;

    public RuntimeProbe(IntPtr ptr) : base(ptr) { }

    public void Start()
    {
        _previousBackground = Application.runInBackground;
        Application.runInBackground = true;
        Plugin.Logger.LogInfo("Offline probe Start reached; background execution enabled for test duration.");
    }

    public void Update()
    {
        if (!_seenUpdate)
        {
            _seenUpdate = true;
            File.AppendAllText(Path.Combine(Output, "trace.txt"), $"Update pid={Environment.ProcessId}; realtime={Time.realtimeSinceStartup}; unscaled={Time.unscaledTime}\n");
        }
        if (_done || Time.realtimeSinceStartup < 8 || Time.unscaledTime < _next) return;
        if (WorldManager.instance || WorldManager.localPlayerCharacter)
        {
            Record("isolation", false, "A game world exists; probe refuses to run.");
            Finish();
            return;
        }
        try
        {
            switch (_stage++)
            {
                case 0:
                    File.AppendAllText(Path.Combine(Output, "trace.txt"), "Begin tuning test\n");
                    TestTuning();
                    File.AppendAllText(Path.Combine(Output, "trace.txt"), "Begin render fixture\n");
                    CreateTestScene();
                    _map.Tick(_origin, _view, true, 30, 0);
                    Record("isolated_renderer", _map.Renderer.Data != null && _map.Renderer.Data.rendererFeatures.Count == 0 &&
                        (int)_map.Renderer.Data.transparentLayerMask == 0, "Map renderer has no full-screen features or transparent weather shells.");
                    Record("preserve_game_renderers", RenderersPreserved(true), "Existing renderer instances, definitions and feature enabled states are unchanged.");
                    File.AppendAllText(Path.Combine(Output, "trace.txt"), "Minimap initialized\n");
                    _next = Time.unscaledTime + 3;
                    break;
                case 1:
                    File.AppendAllText(Path.Combine(Output, "trace.txt"), "Begin minimap capture\n");
                    var mapPixels = Capture(_map.Texture!, "minimap.png");
                    Record("minimap_render", HasVariation(mapPixels), $"{mapPixels.Length} pixels from the production minimap camera.");
                    _baseline = Average(Capture(_viewTexture!, "night-off.png"));
                    _night.Tick(_view, true, 1.2f);
                    Record("night_enable", _night.IsActive, "Production night-vision objects activated.");
                    _next = Time.unscaledTime + 2;
                    break;
                case 2:
                    var lit = Average(Capture(_viewTexture!, "night-on.png"));
                    Record("night_brightness", lit > _baseline + 0.015f, $"Off={_baseline:F4}; on={lit:F4}");
                    _night.Tick(_view, false, 1.2f);
                    _map.Tick(_origin, _view, false, 30, 0);
                    Record("feature_disable", !_night.IsActive && !_map.IsActive, "Both render features disabled.");
                    _next = Time.unscaledTime + 2;
                    break;
                case 3:
                    var restored = Average(Capture(_viewTexture!, "night-restored.png"));
                    Record("night_restore", Math.Abs(restored - _baseline) < 0.02f, $"Original={_baseline:F4}; restored={restored:F4}");
                    _map.Tick(_origin, _view, true, 30, 90);
                    _next = Time.unscaledTime + 2;
                    break;
                case 4:
                    Capture(_map.Texture!, "minimap-rotated.png");
                    Cleanup();
                    _next = Time.unscaledTime + 1;
                    break;
                default:
                    var leftovers = Resources.FindObjectsOfTypeAll<GameObject>().Count(g => g && g.name.StartsWith("BigWalkAssist."));
                    Record("cleanup", leftovers == 0, $"Owned render objects remaining: {leftovers}");
                    Record("renderer_cleanup", RenderersPreserved(false), "Original renderer table restored after map disposal.");
                    var iconTextures = Resources.FindObjectsOfTypeAll<Texture2D>().Count(t => t && t.name.StartsWith("BigWalkAssist.MapIcon."));
                    Record("icon_cleanup", iconTextures == 0, $"Owned map icon textures remaining: {iconTextures}");
                    Finish();
                    break;
            }
        }
        catch (Exception ex) { Record("stage_" + (_stage - 1), false, ex.ToString()); Finish(); }
    }

    [HideFromIl2Cpp]
    private void TestTuning()
    {
        var t = new PlayerTunings
        {
            forwardSpeed = 3, forwardSprintSpeed = 5, crouchForwardSpeed = 1.5f, crouchForwardSprintSpeed = 2,
            swimForwardSpeed = 2.5f, swimForwardSprintSpeed = 4, jumpForce = 6, maxUpwardsVelocity = 12
        };
        var initial = TuningOverride.Read(t);
        var edit = new TuningOverride(t);
        edit.Apply(1.6f, 1.5f);
        Record("tuning_apply", Math.Abs(t.forwardSpeed - 4.8f) < 0.001f && Math.Abs(t.jumpForce - 9) < 0.001f && Math.Abs(t.swimForwardSprintSpeed - 6.4f) < 0.001f,
            "Production override wrote actual IL2CPP PlayerTunings fields.");
        edit.Apply(1.6f, 1.5f);
        Record("tuning_no_compounding", Math.Abs(t.forwardSpeed - 4.8f) < 0.001f, "Repeated frames do not compound the multiplier.");
        edit.Restore();
        Record("tuning_restore", Equal(TuningOverride.Read(t), initial), "All eight original parameters restored.");
        edit.Apply(float.NaN, float.PositiveInfinity);
        Record("tuning_finite", Equal(TuningOverride.Read(t), initial), "Non-finite multipliers fall back to 1.");
        edit.Apply(20, -3);
        Record("tuning_limits", Math.Abs(t.forwardSpeed - 9) < 0.001f && Math.Abs(t.jumpForce - 6) < 0.001f, "Multipliers clamped to supported ranges.");
        t.forwardSpeed = 77;
        edit.Restore();
        Record("tuning_preserve_external", t.forwardSpeed == 77 && t.jumpForce == 6, "An intervening external edit survives restoration.");
    }

    [HideFromIl2Cpp]
    private void CreateTestScene()
    {
        _preview = Resources.FindObjectsOfTypeAll<AssistBehaviour>().First();
        const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        _previewMarkers = (WorldMarkers)typeof(AssistBehaviour).GetField("_markers", fields)!.GetValue(_preview)!;
        _previewIcons = (MapIcons)typeof(AssistBehaviour).GetField("_mapIcons", fields)!.GetValue(_preview)!;
        _previewMarkers.Goals.Add(new Marker { Id="test:reward", Name=MarkerCatalog.RewardName(101), Detail="未解锁", Position=new Vector3(400,0,500), Kind=MarkerKind.Reward, Color=WorldMarkers.Gold });
        _previewMarkers.Goals.Add(new Marker { Id="test:loose", Name="Test loose reward", Detail="Loose", Position=new Vector3(-600,0,-400), Kind=MarkerKind.Reward, Color=WorldMarkers.Green });
        _previewMarkers.Goals.Add(new Marker { Id="test:collection", Name="红桥钥匙机关", Detail="奖励插槽 2/4 · 基座上未见钥匙", Description="放入谜题奖励部件的收纳装置。插槽占用和钥匙是否在场分别显示，未见钥匙不等于已完成。", Position=new Vector3(-350,0,400), Kind=MarkerKind.Collection, Color=WorldMarkers.Gold });
        _previewMarkers.Goals.Add(new Marker { Id="test:station", Name="钥匙加工站 1", Position=new Vector3(-200,0,-100), Kind=MarkerKind.KeyStation, Color=WorldMarkers.Cyan });
        _previewMarkers.Goals.Add(new Marker { Id="test:socket", Name="钥匙插槽", Position=new Vector3(700,0,-450), Kind=MarkerKind.KeySocket, Color=WorldMarkers.Cyan });
        _previewMarkers.Goals.Add(new Marker { Id="test:key", Name="红桥钥匙", Position=new Vector3(650,0,300), Kind=MarkerKind.Key, Color=WorldMarkers.Gold });
        _previewMarkers.Goals.Add(new Marker { Id="test:progress", Name="进度机关", Position=new Vector3(-650,0,100), Kind=MarkerKind.Progress, Color=WorldMarkers.Purple });
        typeof(AssistBehaviour).GetField("_selected", fields)!.SetValue(_preview, "test:collection");
        _previewMarkers.Pins.Add(new Marker { Id="test:pin", Name="Test pin", Position=new Vector3(150,0,-300), Kind=MarkerKind.Pin, Color=WorldMarkers.Cyan });
        _previewMarkers.Teammates.Add(new Marker { Id="test:teammate", Name="TEST teammate", Position=new Vector3(300,0,200), Kind=MarkerKind.Teammate, Color=WorldMarkers.Cyan });
        var view = (WorldMapView)typeof(AssistBehaviour).GetField("_mapView", fields)!.GetValue(_preview)!;
        var scale = Mathf.Clamp(Screen.height / 900f, 0.65f, 1.8f);
        view.Fit(new[] { (X: -900f, Z: -650f), (X: 900f, Z: 650f) }, 0, (Screen.width / scale - 342) / (Screen.height / scale - 190));
        _previewStyles = typeof(AssistBehaviour).GetMethod("EnsureStyles", fields)!;
        const int layer = 0;
        _root = new GameObject("BigWalkAssist.RuntimeTest");
        Object.DontDestroyOnLoad(_root);
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) throw new InvalidOperationException("URP Lit shader unavailable for render fixture.");
        var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.TryCast<UniversalRenderPipelineAsset>();
        _pipeline = pipeline;
        _originalDefinitions = pipeline!.m_RendererDataList.Select(r => r?.Pointer ?? IntPtr.Zero).ToArray();
        _originalRenderers = pipeline.m_Renderers.Select(r => r?.Pointer ?? IntPtr.Zero).ToArray();
        _originalFeatures = FeatureSnapshot();
        if (pipeline)
            foreach (var renderer in pipeline!.m_RendererDataList)
            {
                var forward = renderer.TryCast<UniversalRendererData>();
                File.AppendAllText(Path.Combine(Output, "trace.txt"), $"Renderer {renderer.name}, opaque mask={forward?.opaqueLayerMask}, transparent mask={forward?.transparentLayerMask}\n");
            }
        Cube("floor", new Vector3(0, -1, 0), new Vector3(50, 1, 50), new Color(0.16f, 0.16f, 0.16f), shader, layer);
        Cube("north", new Vector3(0, 2, 13), new Vector3(6, 5, 6), new Color(0.5f, 0.1f, 0.05f), shader, layer);
        Cube("east", new Vector3(13, 2, 0), new Vector3(5, 4, 5), new Color(0.05f, 0.4f, 0.08f), shader, layer);
        Cube("west", new Vector3(-12, 2, 0), new Vector3(4, 4, 4), new Color(0.08f, 0.12f, 0.5f), shader, layer);
        var viewObject = new GameObject("BigWalkAssist.TestView");
        viewObject.transform.SetParent(_root.transform);
        _view = viewObject.AddComponent<Camera>();
        _view.transform.position = _origin + Vector3.up * 40;
        _view.transform.rotation = Quaternion.Euler(90, 0, 0);
        _view.orthographic = true;
        _view.orthographicSize = 30;
        _view.cullingMask = 1 << layer;
        _view.clearFlags = CameraClearFlags.SolidColor;
        _view.backgroundColor = Color.black;
        _view.nearClipPlane = 1;
        _view.farClipPlane = 100;
        _viewTexture = new RenderTexture(256, 256, 24);
        _viewTexture.Create();
        _view.targetTexture = _viewTexture;
        var data = viewObject.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.renderShadows = false;
        data.volumeLayerMask = 1 << layer;
        var lightObject = new GameObject("BigWalkAssist.TestLight");
        lightObject.transform.SetParent(_root.transform);
        lightObject.transform.rotation = Quaternion.Euler(60, 20, 0);
        var light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 0.2f;
        light.cullingMask = 1 << layer;
        light.shadows = LightShadows.None;
        Record("fixture", true, "Isolated geometry at (20000,0,20000); no game world or lobby created.");
    }

    [HideFromIl2Cpp]
    private string FeatureSnapshot() => string.Join("|", _pipeline!.m_RendererDataList.Take(_originalDefinitions.Length)
        .SelectMany(d => d.rendererFeatures.ToArray()).Select(f => $"{f.Pointer}:{f.isActive}"));

    [HideFromIl2Cpp]
    private bool RenderersPreserved(bool attached)
    {
        var definitions = _pipeline!.m_RendererDataList; var renderers = _pipeline.m_Renderers;
        return definitions.Length == _originalDefinitions.Length + (attached ? 1 : 0) && renderers.Length == definitions.Length &&
            definitions.Take(_originalDefinitions.Length).Select(r => r?.Pointer ?? IntPtr.Zero).SequenceEqual(_originalDefinitions) &&
            renderers.Take(_originalRenderers.Length).Select(r => r?.Pointer ?? IntPtr.Zero).SequenceEqual(_originalRenderers) && FeatureSnapshot() == _originalFeatures;
    }

    public void OnGUI()
    {
        if (_stage < 1 || _stage >= 5 || _done || WorldManager.instance || WorldManager.localPlayerCharacter) return;
        var matrix = GUI.matrix; var color = GUI.color;
        try
        {
            if (_stage >= 3)
            {
                _previewStyles!.Invoke(_preview, null);
                var scale = Mathf.Clamp(Screen.height / 900f, 0.65f, 1.8f);
                GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1));
                GUI.color = Color.white;
                _preview!.DrawWorldMap(Screen.width / scale, Screen.height / scale, Vector3.zero, new Vector3(1,0,1));
                GUI.matrix = Matrix4x4.identity;
                GUI.Label(new Rect(32, Screen.height - 20, 600, 20), "ISOLATED UI FIXTURE - positions and teammate are simulated, not multiplayer validation.");
                if (!_mapCaptured && Event.current.type == EventType.Repaint)
                {
                    CaptureScreen("world-map.bmp"); _mapCaptured = true;
                    Record("world_map_preview", true, "Production map with original icon sprites, selection ring and details rendered. Marker positions and teammate are simulated; this does not verify live-world scanning or multiplayer.");
                }
                return;
            }
            GUI.matrix = Matrix4x4.identity; GUI.color = new Color(0.035f, 0.055f, 0.065f, 1);
            GUI.DrawTexture(new Rect(15, 160, Screen.width - 30, 470), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(30, 170, Screen.width - 60, 30), "Arrow regression: each white arrow must remain inside its square at every UI scale and heading.");
            var scales = new[] { 0.65f, 0.8f, 1f, 1.2f, 1.8f };
            for (var col = 0; col < scales.Length; col++)
            {
                var x = 70 + col * (Screen.width - 140) / 5f;
                GUI.matrix = Matrix4x4.identity; GUI.Label(new Rect(x - 25, 205, 130, 25), $"Scale {scales[col]:0.00}");
                for (var row = 0; row < 4; row++)
                {
                    var center = new Vector2(x + 38, 280 + row * 88);
                    GUI.matrix = Matrix4x4.identity; GUI.color = new Color(0.13f, 0.22f, 0.23f, 1);
                    GUI.DrawTexture(new Rect(center.x - 37, center.y - 37, 74, 74), Texture2D.whiteTexture);
                    GUI.color = Color.white;
                    GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scales[col], scales[col], 1));
                    MinimapOverlay.DrawSelf(center / scales[col], row * 90);
                }
            }
            if (!_arrowCaptured && Event.current.type == EventType.Repaint && ++_guiFrames >= 3)
            {
                var pixels = CaptureScreen("arrows.bmp");
                var count = 0;
                for (var col = 0; col < scales.Length; col++)
                for (var row = 0; row < 4; row++)
                {
                    var cx = 108 + col * (Screen.width - 140) / 5f; var cy = 280 + row * 88;
                    var white = 0;
                    for (var y = (int)cy - 35; y <= (int)cy + 35; y++)
                    for (var x = (int)cx - 35; x <= (int)cx + 35; x++)
                    {
                        var p = pixels[(Screen.height - 1 - y) * Screen.width + x];
                        if (p.r > 0.85f && p.g > 0.85f && p.b > 0.85f) white++;
                    }
                    if (white > 10) count++;
                }
                Record("arrow_positions", count == 20, $"{count}/20 arrows detected at expected screen positions across five UI scales and four headings.");
                _arrowCaptured = true;
            }
        }
        catch (Exception ex) { if (!_errorsShown) { _errorsShown = true; Record("arrow_gui", false, ex.ToString()); } }
        finally { GUI.matrix = matrix; GUI.color = color; }
    }
    private bool _errorsShown;

    [HideFromIl2Cpp]
    private Color[] CaptureScreen(string name)
    {
        var previous = RenderTexture.active;
        var texture = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
        try
        {
            RenderTexture.active = null;
            texture.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0); texture.Apply();
            var pixels = texture.GetPixels().ToArray();
            WriteBitmap(Path.Combine(Output, name), texture.width, texture.height, pixels);
            return pixels;
        }
        finally { RenderTexture.active = previous; Object.Destroy(texture); }
    }

    [HideFromIl2Cpp]
    private void Cube(string name, Vector3 position, Vector3 scale, Color color, Shader shader, int layer)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "BigWalkAssist.Test." + name;
        cube.layer = layer;
        cube.transform.SetParent(_root!.transform);
        cube.transform.position = _origin + position;
        cube.transform.localScale = scale;
        var material = new Material(shader);
        material.color = color;
        _materials.Add(material);
        cube.GetComponent<Renderer>().sharedMaterial = material;
    }

    [HideFromIl2Cpp]
    private Color[] Capture(RenderTexture renderTexture, string filename)
    {
        var old = RenderTexture.active;
        var image = new Texture2D(renderTexture.width, renderTexture.height, TextureFormat.RGB24, false);
        try
        {
            RenderTexture.active = renderTexture;
            image.ReadPixels(new Rect(0, 0, renderTexture.width, renderTexture.height), 0, 0);
            image.Apply();
            var pixels = image.GetPixels().ToArray();
            WriteBitmap(Path.ChangeExtension(Path.Combine(Output, filename), ".bmp"), image.width, image.height, pixels);
            return pixels;
        }
        finally { RenderTexture.active = old; Object.Destroy(image); }
    }

    [HideFromIl2Cpp]
    private static void WriteBitmap(string path, int width, int height, Color[] pixels)
    {
        // Avoid the player's stripped PNG encoder. BMP rows match Unity's
        // bottom-to-top GetPixels order and require no extra native bindings.
        var stride = (width * 3 + 3) & ~3;
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write((ushort)0x4D42); writer.Write(54 + stride * height);
        writer.Write(0); writer.Write(54); writer.Write(40);
        writer.Write(width); writer.Write(height); writer.Write((ushort)1); writer.Write((ushort)24);
        writer.Write(0); writer.Write(stride * height); writer.Write(0); writer.Write(0); writer.Write(0); writer.Write(0);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var c = pixels[y * width + x];
                writer.Write((byte)Math.Clamp((int)(c.b * 255), 0, 255));
                writer.Write((byte)Math.Clamp((int)(c.g * 255), 0, 255));
                writer.Write((byte)Math.Clamp((int)(c.r * 255), 0, 255));
            }
            for (var pad = width * 3; pad < stride; pad++) writer.Write((byte)0);
        }
    }

    [HideFromIl2Cpp]
    private static float Average(Color[] pixels) => pixels.Average(c => (c.r + c.g + c.b) / 3);
    [HideFromIl2Cpp]
    private static bool HasVariation(Color[] pixels) => pixels.Max(c => c.r + c.g + c.b) - pixels.Min(c => c.r + c.g + c.b) > 0.08f;
    [HideFromIl2Cpp]
    private static bool Equal(float[] a, float[] b) => a.Zip(b).All(pair => Math.Abs(pair.First - pair.Second) < 0.001f);

    [HideFromIl2Cpp]
    private void Record(string name, bool passed, string detail)
    {
        _results.Add(new { name, passed, detail });
        File.WriteAllText(Path.Combine(Output, "results.partial.json"), System.Text.Json.JsonSerializer.Serialize(_results, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        Plugin.Logger.LogInfo($"Runtime test {name}: {(passed ? "PASS" : "FAIL")} {detail}");
    }

    [HideFromIl2Cpp]
    private void Cleanup()
    {
        _previewMarkers?.Reset();
        _previewIcons?.Dispose();
        _night.Dispose(); _map.Dispose();
        if (_view) _view!.targetTexture = null;
        if (_viewTexture) { _viewTexture!.Release(); Object.Destroy(_viewTexture); }
        if (_root) Object.Destroy(_root);
        foreach (var material in _materials) if (material) Object.Destroy(material);
        _materials.Clear(); _root = null; _view = null; _viewTexture = null;
    }

    [HideFromIl2Cpp]
    private void Finish()
    {
        _done = true;
        try { Cleanup(); } catch (Exception ex) { Record("cleanup_exception", false, ex.ToString()); }
        Application.runInBackground = _previousBackground;
        File.WriteAllText(Path.Combine(Output, "results.json"), System.Text.Json.JsonSerializer.Serialize(_results, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        Plugin.Logger.LogInfo("Offline runtime tests complete. No room was created.");
    }
}
