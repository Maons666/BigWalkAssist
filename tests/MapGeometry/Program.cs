using BigWalk.Assist;

static void Near(float actual, float expected)
{
    if (Math.Abs(actual - expected) > 0.001f) throw new Exception($"Expected {expected}, got {actual}");
}
var north = MapMath.Project(0, 50, 0, 100);
Near(north.X, 0); Near(north.Y, -0.5f);
var east = MapMath.Project(50, 0, 0, 100);
Near(east.X, 0.5f); Near(east.Y, 0);
var rotated = MapMath.Project(50, 0, 90, 100);
Near(rotated.X, 0); Near(rotated.Y, -0.5f);
var distant = MapMath.Project(200, 100, 0, 100);
Near(distant.X, 1); Near(distant.Y, -0.5f);
if (!distant.Outside) throw new Exception("Distant teammates must be placed on the edge.");
foreach (var yaw in new[] { 0, 30, 90, 180, 270, 359 })
{
    foreach (var point in new[] { (X: 21f, Z: -38f), (X: -39f, Z: 20f), (X: 0f, Z: 0f) })
    {
        var projected = MapMath.Project(point.X, point.Z, yaw, 150);
        if (projected.Outside) throw new Exception("Nearby point incorrectly clipped.");
        var restored = MapMath.Unproject(projected.X, projected.Y, yaw, 150);
        Near(restored.X, point.X); Near(restored.Z, point.Z);
    }
}
Console.WriteLine("PASS: compass directions, camera rotation, distant-player clipping, right-click pin round trips (6 headings).");
