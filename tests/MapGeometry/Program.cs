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

foreach (var aspect in new[] { 0.75f, 1f, 1.77778f, 2.4f })
foreach (var yaw in new[] { 0, 37, 90, 180, 275 })
{
    var points = new[] { (X: -2000f, Z: -900f), (X: 3100f, Z: -900f), (X: -2000f, Z: 1700f), (X: 3100f, Z: 1700f) };
    var view = new WorldMapView(); view.Open(points, yaw, aspect);
    foreach (var p in points)
    {
        var projected = MapMath.Project(p.X - view.X, p.Z - view.Z, yaw, view.Radius, aspect);
        if (projected.Outside || Math.Abs(projected.X) > 0.99 || Math.Abs(projected.Y) > 0.99) throw new Exception("Full map does not contain all terrain corners.");
        var restored = MapMath.Unproject(projected.X, projected.Y, yaw, view.Radius, aspect);
        Near(restored.X, p.X - view.X); Near(restored.Z, p.Z - view.Z);
    }
    var before = MapMath.Unproject(0.42f, -0.36f, yaw, view.Radius, aspect);
    var anchor = (X: view.X + before.X, Z: view.Z + before.Z);
    view.ZoomAt(0.25f, 0.42f, -0.36f, yaw, aspect);
    var after = MapMath.Unproject(0.42f, -0.36f, yaw, view.Radius, aspect);
    Near(view.X + after.X, anchor.X); Near(view.Z + after.Z, anchor.Z);
    view.SetSlider(1); Near(view.Radius, WorldMapView.MinimumRadius);
    view.SetSlider(0); Near(view.Radius, view.FullRadius);
    var center = (X: view.X, Z: view.Z);
    view.Pan(0.3f, -0.2f, yaw, aspect); view.Pan(-0.3f, 0.2f, yaw, aspect);
    Near(view.X, center.X); Near(view.Z, center.Z);
    foreach (var slider in new[] { 0f, 0.37f, 1f })
    {
        view.SetSlider(slider);
        var scale = (view.Radius, view.FullRadius, view.Zoom, view.Slider);
        view.Locate(123, 456); Near(view.X, 123); Near(view.Z, 456);
        Near(view.Radius, scale.Radius); Near(view.FullRadius, scale.FullRadius); Near(view.Zoom, scale.Zoom); Near(view.Slider, scale.Slider);
        view.Pan(0.18f, -0.23f, yaw, aspect);
        var remembered = (view.X, view.Z);
        // Reopening must not refit even if newly loaded terrain changes the bounds.
        view.Open(new[] { (X: -9000f, Z: -9000f), (X: 9000f, Z: 9000f) }, yaw, aspect);
        Near(view.X, remembered.X); Near(view.Z, remembered.Z);
        Near(view.Radius, scale.Radius); Near(view.FullRadius, scale.FullRadius); Near(view.Zoom, scale.Zoom); Near(view.Slider, scale.Slider);
    }
    view.Fit(points, yaw, aspect); Near(view.Zoom, 1); Near(view.Slider, 0);
    var full = (view.X, view.Z, view.Radius);
    view.Open(Array.Empty<(float X, float Z)>(), yaw, aspect);
    Near(view.X, full.X); Near(view.Z, full.Z); Near(view.Radius, full.Radius);
    view.Reset(); if (view.HasView) throw new Exception("Room exit must forget the previous map view.");
    view.Open(Array.Empty<(float X, float Z)>(), yaw, aspect);
    if (view.HasView) throw new Exception("Empty bounds must not initialize the new room's view.");
    var nextRoom = new[] { (X: 10000f, Z: 12000f), (X: 11000f, Z: 13000f) };
    view.Open(nextRoom, yaw, aspect);
    if (!view.HasView) throw new Exception("The next room must initialize its own full view.");
    Near(view.X, 10500); Near(view.Z, 12500); Near(view.Zoom, 1); Near(view.Slider, 0);
}
Console.WriteLine("PASS: entire-world fit, rectangular projection, cursor-anchored zoom, slider limits, reversible pan and locate-self (20 views).");
Console.WriteLine("PASS: room-scoped position/zoom memory, center-only locate at 3 zoom levels, explicit full-map reset and next-room initialization (20 views).");

if (!MarkerCatalog.RewardName(101).Contains("高处按钮") || !MarkerCatalog.RewardName(108).Contains("同步按钮") ||
    !MarkerCatalog.RewardName(112).Contains("插板") || !MarkerCatalog.RewardName(116).Contains("望远镜")) throw new Exception("Intro puzzle labels lost their meaning.");
if (MarkerCatalog.IsKeyGroup(19) || MarkerCatalog.IsKeyGroup(33) || !MarkerCatalog.IsKeyGroup(32) || !MarkerCatalog.IsKeyGroup(36)) throw new Exception("Reward props must not be classified as key slots.");
if (!MarkerCatalog.IsKeyBase(210) || MarkerCatalog.IsKeyBase(211) || !MarkerCatalog.KeyBaseName(210).Contains("红桥")) throw new Exception("Red bridge key base classification failed.");
if (MarkerCatalog.CollectorGroup("monoumentIntroSlot3") != "monoumentIntro" || MarkerCatalog.CollectorGroup("bigKeyPlinthIntro") != null) throw new Exception("Collection slots must group independently from key bases.");
if (!MarkerCatalog.RewardName(999999).Contains("#999999")) throw new Exception("Unknown puzzles must keep an explicit unidentified fallback.");
Console.WriteLine("PASS: readable intro reward names, key-vs-reward filtering, red bridge base and collection grouping.");
