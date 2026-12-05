using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace BigWalk.Assist;

// Sprites come from the project's original SVG paths, not font glyphs or emoji.
internal sealed class MapIcons : IDisposable
{
    private const int TextureSize = 96;
    private readonly Dictionary<string, Texture2D> _textures = new();

    internal void Draw(Rect rect, MarkerKind kind, Color color, bool selected = false)
    {
        var previous = GUI.color;
        try
        {
            if (selected)
            {
                GUI.color = new Color(color.r, color.g, color.b, 0.85f);
                GUI.DrawTexture(new Rect(rect.x - 5, rect.y - 5, rect.width + 10, rect.height + 10), Texture("selection"));
            }
            GUI.color = color;
            GUI.DrawTexture(rect, Texture(AssetName(kind)));
        }
        finally { GUI.color = previous; }
    }

    private static string AssetName(MarkerKind kind) => kind switch
    {
        MarkerKind.KeyStation => "key-station", MarkerKind.KeySocket => "key-socket",
        _ => kind.ToString().ToLowerInvariant()
    };

    private Texture2D Texture(string name)
    {
        if (_textures.TryGetValue(name, out var cached) && cached) return cached;
        using var stream = typeof(MapIcons).Assembly.GetManifestResourceStream("BigWalk.MapIcons." + name + ".rgba")
            ?? throw new InvalidOperationException("Missing map icon: " + name);
        using var buffer = new MemoryStream(); stream.CopyTo(buffer);
        var pixels = buffer.ToArray();
        if (pixels.Length != TextureSize * TextureSize * 4) throw new InvalidDataException("Invalid map icon: " + name);
        var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false);
        try
        {
            texture.name = "BigWalkAssist.MapIcon." + name;
            texture.LoadRawTextureData(new Il2CppStructArray<byte>(pixels));
            texture.Apply(false, true);
            _textures[name] = texture;
            return texture;
        }
        catch { UnityEngine.Object.Destroy(texture); throw; }
    }

    public void Dispose()
    {
        foreach (var texture in _textures.Values) if (texture) UnityEngine.Object.Destroy(texture);
        _textures.Clear();
    }
}
