namespace BigWalk.Assist;

// Navigation in metres, independent of Unity and the current screen resolution.
internal sealed class WorldMapView
{
    internal const float MinimumRadius = 30;
    internal float X { get; private set; }
    internal float Z { get; private set; }
    internal float Radius { get; private set; } = 600;
    internal float FullRadius { get; private set; } = 600;
    internal bool HasView { get; private set; }
    internal float Zoom => Math.Max(1, FullRadius / Radius);
    internal float Slider => FullRadius <= MinimumRadius ? 0 : MathF.Log(FullRadius / Radius) / MathF.Log(FullRadius / MinimumRadius);

    // A view belongs to the current room only. Closing the map does not change it.
    internal void Open(IEnumerable<(float X, float Z)> points, float yaw, float aspect)
    { if (!HasView) Fit(points, yaw, aspect); }

    internal void Reset()
    { X = Z = 0; Radius = FullRadius = 600; HasView = false; }

    internal void Fit(IEnumerable<(float X, float Z)> points, float yaw, float aspect)
    {
        var angle = yaw * MathF.PI / 180;
        var c = MathF.Cos(angle); var s = MathF.Sin(angle);
        float minX = float.PositiveInfinity, maxX = float.NegativeInfinity, minZ = float.PositiveInfinity, maxZ = float.NegativeInfinity;
        foreach (var p in points)
        {
            if (!float.IsFinite(p.X) || !float.IsFinite(p.Z) || Math.Abs(p.X) > 1000000 || Math.Abs(p.Z) > 1000000) continue;
            var x = p.X * c - p.Z * s; var z = p.X * s + p.Z * c;
            minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minZ = Math.Min(minZ, z); maxZ = Math.Max(maxZ, z);
        }
        if (!float.IsFinite(minX)) return;
        var center = MapMath.Unproject((minX + maxX) / 2, -(minZ + maxZ) / 2, yaw, 1);
        X = center.X; Z = center.Z;
        FullRadius = Radius = Math.Max(100, Math.Max((maxZ - minZ) / 2, (maxX - minX) / (2 * Math.Max(0.1f, aspect))) * 1.08f + 20);
        HasView = true;
    }

    internal void SetSlider(float value) => Radius = FullRadius / MathF.Pow(Math.Max(1, FullRadius / MinimumRadius), Math.Clamp(value, 0, 1));
    internal void Locate(float x, float z) { X = x; Z = z; }
    internal void Pan(float normalizedX, float normalizedY, float yaw, float aspect)
    {
        var offset = MapMath.Unproject(normalizedX, normalizedY, yaw, Radius, aspect);
        X += offset.X; Z += offset.Z;
    }
    internal void ZoomAt(float factor, float normalizedX, float normalizedY, float yaw, float aspect)
    {
        if (!float.IsFinite(factor) || factor <= 0) return;
        var before = MapMath.Unproject(normalizedX, normalizedY, yaw, Radius, aspect);
        Radius = Math.Clamp(Radius * factor, MinimumRadius, FullRadius);
        var after = MapMath.Unproject(normalizedX, normalizedY, yaw, Radius, aspect);
        X += before.X - after.X; Z += before.Z - after.Z;
    }
}
