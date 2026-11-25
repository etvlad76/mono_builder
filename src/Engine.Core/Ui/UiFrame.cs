using Engine.Core.Maths;

namespace Engine.Core.Ui;

/// <summary>
/// A node with its geometry solved, in draw order. Drawing and hit-testing both read these,
/// so the button you see is the button you click.
/// </summary>
public readonly record struct UiFrame(
    UiNodeKind Kind,
    string Id,
    Rect Bounds,
    string Text,
    float Fill,
    UiTone Tone,
    int Scale,
    bool Highlighted,
    string SkinId);
