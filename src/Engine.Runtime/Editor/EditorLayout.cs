using Engine.Core.Maths;

namespace Engine.Runtime.Editor;

/// <summary>
/// The editor's panel geometry. Computed once per frame and shared by drawing and hit-testing,
/// so the chrome and the click targets can never disagree.
/// </summary>
public readonly record struct EditorLayout(Rect Palette, Rect Inspector, Rect Status, Rect Hints, Rect Viewport)
{
    public const int SidebarWidth = 200;
    public const int InspectorWidth = 240;
    public const int BarHeight = 24;

    public static EditorLayout For(int width, int height)
    {
        var bodyY = BarHeight;
        var bodyHeight = Math.Max(1, height - (BarHeight * 2));

        return new EditorLayout(
            Palette: new Rect(0, bodyY, SidebarWidth, bodyHeight),
            Inspector: new Rect(width - InspectorWidth, bodyY, InspectorWidth, bodyHeight),
            Status: new Rect(0, 0, width, BarHeight),
            Hints: new Rect(0, height - BarHeight, width, BarHeight),
            Viewport: new Rect(SidebarWidth, bodyY, Math.Max(1, width - SidebarWidth - InspectorWidth), bodyHeight));
    }

    /// <summary>True when the pointer is over the map area rather than the chrome.</summary>
    public bool IsWorld(Vec2 point) => Viewport.Contains(point);
}
