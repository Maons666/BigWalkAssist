using BepInEx;
using BepInEx.Unity.IL2CPP;
using BigWalk.Assist;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace BigWalk.Assist.RuntimeTests;

[BepInPlugin("local.bigwalk.assist.runtime-tests", "Big Walk Assist Runtime Tests", "0.1.0")]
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
        const int layer = 0;
        _root = new GameObject("BigWalkAssist.RuntimeTest");
        Object.DontDestroyOnLoad(_root);
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) throw new InvalidOperationException("URP Lit shader unavailable for render fixture.");
        var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.TryCast<UniversalRenderPipelineAsset>();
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
