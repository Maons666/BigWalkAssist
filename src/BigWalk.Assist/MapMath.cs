namespace BigWalk.Assist;

// Pure geometry, shared by the renderer and the standalone verification program.
internal static class MapMath
{
    public static (float X, float Y, bool Outside) Project(float dx, float dz, float yawDegrees, float radius, float aspect = 1)
    {
        radius = Math.Max(1, radius);
        var angle = yawDegrees * MathF.PI / 180;
        aspect = Math.Max(0.1f, aspect);
        var x = (dx * MathF.Cos(angle) - dz * MathF.Sin(angle)) / (radius * aspect);
        var y = -(dx * MathF.Sin(angle) + dz * MathF.Cos(angle)) / radius;
        var largest = Math.Max(Math.Abs(x), Math.Abs(y));
        var outside = largest > 1;
        if (outside) { x /= largest; y /= largest; }
        return (x, y, outside);
    }

    public static (float X, float Z) Unproject(float x, float y, float yawDegrees, float radius, float aspect = 1)
    {
        x *= Math.Max(0.1f, aspect);
        var angle = yawDegrees * MathF.PI / 180;
        return ((x * MathF.Cos(angle) - y * MathF.Sin(angle)) * radius,
                (-x * MathF.Sin(angle) - y * MathF.Cos(angle)) * radius);
    }
}
