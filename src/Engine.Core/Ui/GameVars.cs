namespace Engine.Core.Ui;

/// <summary>
/// Session-scoped variables dialogue and UI read: named flags and item counts.
/// <para>
/// Deliberately not persisted to the level file. Flags and inventory belong to a run, not to the
/// authored document, so a playtest always starts from a known-empty state and saving a level
/// never bakes gameplay progress into it.
/// </para>
/// <para>
/// Each item also remembers the highest count it has ever reached, which gives a HUD bar
/// something honest to fill against without the UI knowing any key names.
/// </para>
/// </summary>
public sealed class GameVars
{
    private readonly Dictionary<string, bool> _flags = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _items = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _highs = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Every flag ever named, with its current value.</summary>
    public IReadOnlyDictionary<string, bool> Flags => _flags;

    /// <summary>Held items and their counts.</summary>
    public IReadOnlyDictionary<string, int> Items => _items;

    public bool GetFlag(string id) => id is not null && _flags.TryGetValue(id, out var value) && value;

    public void SetFlag(string id, bool value)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            _flags[id] = value;
        }
    }

    public int GetItemCount(string id) => id is not null && _items.TryGetValue(id, out var count) ? count : 0;

    /// <summary>Highest count this item has held, so a bar can show progress against it.</summary>
    public int GetItemLimit(string id) => id is not null && _highs.TryGetValue(id, out var limit) ? limit : 0;

    public void GiveItem(string id, int amount)
    {
        if (string.IsNullOrWhiteSpace(id) || amount == 0)
        {
            return;
        }

        var count = GetItemCount(id) + amount;
        if (count < 0)
        {
            count = 0;
        }

        _items[id] = count;
        _highs[id] = Math.Max(GetItemLimit(id), count);
    }

    /// <summary>Removes items, clamping at zero.</summary>
    public void TakeItem(string id, int amount)
    {
        if (string.IsNullOrWhiteSpace(id) || amount <= 0)
        {
            return;
        }

        _items[id] = Math.Max(0, GetItemCount(id) - amount);
    }

    public void Clear()
    {
        _flags.Clear();
        _items.Clear();
        _highs.Clear();
    }
}
