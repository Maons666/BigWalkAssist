using UnityEngine;

namespace BigWalk.Assist;

internal static class MinimapOverlay
{
    internal static void DrawSelf(Vector2 center, float headingDegrees)
    {
        var angle = headingDegrees * Mathf.Deg2Rad;
        var direction = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
        var side = new Vector2(-direction.y, direction.x);
        var tip = center + direction * 13;
        var left = center - direction * 7 + side * 7;
        var right = center - direction * 7 - side * 7;
        var outline = new Color(0.015f, 0.025f, 0.03f, 1);
        Line(tip, left, outline, 7); Line(left, right, outline, 7); Line(right, tip, outline, 7);
        Line(tip, left, Color.white, 3); Line(left, right, Color.white, 3); Line(right, tip, Color.white, 3);
        var color = GUI.color;
        try { GUI.color = Color.white; GUI.DrawTexture(new Rect(center.x - 2, center.y - 2, 4, 4), Texture2D.whiteTexture); }
        finally { GUI.color = color; }
    }

    private static void Line(Vector2 from, Vector2 to, Color color, float thickness)
    {
        var matrix = GUI.matrix;
        var previous = GUI.color;
        try
        {
            var delta = to - from;
            // Compose in logical GUI space, BEFORE the screen/UI scale. The
            // RotateAroundPivot helper prepends a screen-space rotation and
            // moves separate arrow edges to unrelated pivots at non-1 UI scales.
            GUI.matrix = matrix * Matrix4x4.TRS(new Vector3(from.x, from.y, 0),
                Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg), Vector3.one);
            GUI.color = color;
            GUI.DrawTexture(new Rect(0, -thickness / 2, delta.magnitude, thickness), Texture2D.whiteTexture);
        }
        finally { GUI.matrix = matrix; GUI.color = previous; }
    }
}
