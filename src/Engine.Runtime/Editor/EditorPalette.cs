using Engine.Core.Maths;
using Engine.Core.World;

namespace Engine.Runtime.Editor;

/// <summary>What a left click on the map does.</summary>
public enum EditorTool
{
    /// <summary>Pick and drag existing actors.</summary>
    Select,

    /// <summary>Paint the selected tile on the selected layer.</summary>
    Paint,

    /// <summary>Place a new actor of the selected type.</summary>
    Actor,
}

/// <summary>
/// One row of the palette: either a tool, a tile stamp, or an actor stamp. A single record keeps
/// selection a single index, which is what lets the palette stay a list instead of a widget tree.
/// </summary>
public sealed record PaletteItem(
    string Group,
    string Label,
    EditorTool Tool,
    int Layer = 0,
    TileId Tile = default,
    string TypeId = "",
    string SkinId = "");

/// <summary>A laid-out palette row. <see cref="ItemIndex"/> is -1 for a group header.</summary>
public readonly record struct PaletteRow(Rect Bounds, int ItemIndex, string Label, bool IsHeader);

/// <summary>
/// The stamp list: tools, tiles per layer, and actor types. Contents are data, so adding a tile
/// or an enemy is one line here rather than new UI code.
/// </summary>
public sealed class EditorPalette
{
    public const int HeaderHeight = 20;
    public const int RowHeight = 26;

    private static readonly PaletteItem[] Stamps =
    {
        new("TOOLS", "select", EditorTool.Select),
        new("FLOOR", "floor", EditorTool.Paint, Layer: 0, Tile: new TileId(1)),
        new("FLOOR", "empty", EditorTool.Paint, Layer: 0, Tile: TileId.Empty),
        new("WALLS", "wall", EditorTool.Paint, Layer: 1, Tile: new TileId(2)),
        new("WALLS", "empty", EditorTool.Paint, Layer: 1, Tile: TileId.Empty),
        new("ACTORS", "player", EditorTool.Actor, TypeId: "player", SkinId: "skins/template.png"),
        new("ACTORS", "slime", EditorTool.Actor, TypeId: "slime", SkinId: "proc:slime"),
        new("ACTORS", "crate", EditorTool.Actor, TypeId: "crate", SkinId: "proc:crate"),
        new("ACTORS", "npc", EditorTool.Actor, TypeId: "npc", SkinId: "proc:slime"),
        new("ACTORS", "trigger", EditorTool.Actor, TypeId: "trigger", SkinId: "proc:trigger"),
    };

    public IReadOnlyList<PaletteItem> Items => Stamps;

    public int Selected { get; private set; }

    public PaletteItem Current => Stamps[Selected];

    public void Select(int index) => Selected = Math.Clamp(index, 0, Stamps.Length - 1);

    /// <summary>
    /// Rows for the panel, including group headers. The same list drives drawing and hit-testing,
    /// so a row cannot be painted in one place and clicked in another.
    /// </summary>
    public List<PaletteRow> LayoutRows(Rect panel)
    {
        var rows = new List<PaletteRow>();
        var y = panel.Y + 8f;
        var width = panel.Width - 16f;
        var x = panel.X + 8f;
        string? group = null;

        for (var i = 0; i < Stamps.Length; i++)
        {
            var item = Stamps[i];

            if (!string.Equals(group, item.Group, StringComparison.Ordinal))
            {
                group = item.Group;
                rows.Add(new PaletteRow(new Rect(x, y, width, HeaderHeight), -1, group, IsHeader: true));
                y += HeaderHeight;
            }

            rows.Add(new PaletteRow(new Rect(x, y, width, RowHeight - 2f), i, item.Label, IsHeader: false));
            y += RowHeight;
        }

        return rows;
    }
}
