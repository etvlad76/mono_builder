using Engine.Core.Maths;

namespace Engine.Core.Ui;

/// <summary>What a UI node draws. Panels hold children; the rest are leaves.</summary>
public enum UiNodeKind
{
    /// <summary>Background box. Its children are stacked by <see cref="UiNode.Flow"/>.</summary>
    Panel,

    /// <summary>A selectable list entry: background plus one line of text.</summary>
    Row,

    /// <summary>Static text, one or more lines separated by <c>\n</c>.</summary>
    Label,

    /// <summary>A progress bar filled to <see cref="UiNode.Fill"/>.</summary>
    Bar,

    /// <summary>A skin frame cropped straight from a 2D template skin.</summary>
    Portrait,
}

/// <summary>Direction a panel stacks its children.</summary>
public enum UiFlow
{
    Column,
    Row,
}

/// <summary>Emphasis, not colour: the renderer decides what each tone looks like.</summary>
public enum UiTone
{
    Text,
    Dim,
    Accent,
}

/// <summary>
/// One node of a UI tree, composed in code and solved by <see cref="UiLayout"/>.
/// <para>
/// The tree carries geometry, text and identity only - never game data. A bar is filled by
/// whoever sets <see cref="Fill"/>, a label shows whatever text the caller passes, and an
/// interactive row is found again by its <see cref="Id"/>, so the same primitives serve a
/// dialogue box, a HUD and the editor without either of them knowing about the other.
/// </para>
/// </summary>
public sealed class UiNode
{
    public UiNode(UiNodeKind kind)
    {
        Kind = kind;
    }

    public UiNodeKind Kind { get; }

    /// <summary>Action/identity string, e.g. <c>choice:1</c>. Empty for decoration.</summary>
    public string Id { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;

    /// <summary>Skin used by a <see cref="UiNodeKind.Portrait"/>.</summary>
    public string SkinId { get; set; } = string.Empty;

    /// <summary>Where this node sits in the viewport. Only read for the root of a solve.</summary>
    public UiAnchor Anchor { get; set; } = UiAnchor.TopLeft;

    /// <summary>Which corner of this node lands on the anchor. -1 offsets still move down/right.</summary>
    public UiAnchor Pivot { get; set; } = UiAnchor.TopLeft;

    public Vec2 Offset { get; set; } = Vec2.Zero;

    /// <summary>Explicit size. A zero axis means "measure the content".</summary>
    public Vec2 Size { get; set; } = Vec2.Zero;

    /// <summary>Inset for panels and rows. Labels and bars are not padded.</summary>
    public float Padding { get; set; }

    /// <summary>Gap between children in a panel.</summary>
    public float Spacing { get; set; }

    public UiFlow Flow { get; set; } = UiFlow.Column;

    public UiTone Tone { get; set; } = UiTone.Text;

    /// <summary>Text scale in pixels per font pixel. 2 is the readable default.</summary>
    public int Scale { get; set; } = 2;

    /// <summary>Bar fill, 0..1.</summary>
    public float Fill { get; set; }

    public bool Highlighted { get; set; }

    public List<UiNode> Children { get; } = new();

    public UiNode Add(UiNode child)
    {
        Children.Add(child);
        return this;
    }
}
