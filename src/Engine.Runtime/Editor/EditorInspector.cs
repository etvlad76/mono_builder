using Engine.Core.Actors;
using Engine.Core.Maths;

namespace Engine.Runtime.Editor;

/// <summary>Which inspector field has keyboard focus.</summary>
public enum InspectorField
{
    None,
    Name,
    TypeId,
    SkinId,
    Dialogue,
    Cutscene,
    Once,
    State,
    Facing,
    Layer,
    Delete,
}

/// <summary>A laid-out inspector row. <see cref="Editable"/> marks text fields.</summary>
public readonly record struct InspectorRow(Rect Bounds, string Label, string Value, InspectorField Field, bool Editable);

/// <summary>
/// Field editing for the selected actor. Only one field is focused at a time and the buffer is
/// plain text, so commit is a single assignment per field and cancel is "throw the buffer away".
/// </summary>
public sealed class EditorInspector
{
    public const int HeaderHeight = 26;
    public const int RowHeight = 38;

    private string _buffer = string.Empty;

    public InspectorField Focus { get; private set; } = InspectorField.None;

    public string Buffer => _buffer;

    /// <summary>Why the last commit was refused, or null when it applied (or changed nothing).</summary>
    public string? Error { get; private set; }

    public void Begin(InspectorField field, string value)
    {
        Focus = field;
        _buffer = value ?? string.Empty;
    }

    public void Cancel()
    {
        Focus = InspectorField.None;
        _buffer = string.Empty;
    }

    public void Type(string text)
    {
        if (Focus != InspectorField.None)
        {
            _buffer += text;
        }
    }

    public void Backspace()
    {
        if (Focus != InspectorField.None && _buffer.Length > 0)
        {
            _buffer = _buffer[..^1];
        }
    }

    /// <summary>
    /// Applies the buffer to the actor. Returns true when the value actually changed, and sets
    /// <see cref="Error"/> when a field is refused. <paramref name="skinExists"/> is the editor's
    /// skin predicate; pass null to skip skin validation.
    /// </summary>
    public bool Commit(
        Actor actor,
        Func<string, bool>? skinExists = null,
        Func<string, bool>? dialogueExists = null,
        Func<string, bool>? cutsceneExists = null)
    {
        Error = null;

        var value = _buffer.Trim();
        var changed = false;

        switch (Focus)
        {
            case InspectorField.Name:
                if (value.Length == 0)
                {
                    // Every actor is addressed by name in JSON and by gameplay; a blank one is
                    // unfindable and would be written as an empty string.
                    Error = "actor name cannot be empty";
                    return false;
                }

                changed = actor.Name != value;
                actor.Name = value;
                break;

            case InspectorField.SkinId:
                if (skinExists is not null && !skinExists(value))
                {
                    Error = $"unknown skin '{value}'";
                    return false;
                }

                changed = actor.SkinId != value;
                actor.SkinId = value;
                break;

            case InspectorField.Dialogue:
                if (dialogueExists is not null && !dialogueExists(value))
                {
                    Error = $"unknown dialogue '{value}'";
                    return false;
                }

                changed = actor.DialogueId != value;
                actor.DialogueId = value;
                break;

            case InspectorField.Cutscene:
            {
                // One row does both jobs: typing an id makes the actor a trigger, clearing it
                // turns the trigger back into a plain actor. No separate "is trigger" toggle.
                if (value.Length > 0 && cutsceneExists is not null && !cutsceneExists(value))
                {
                    Error = $"unknown cutscene '{value}'";
                    return false;
                }

                if (value.Length == 0)
                {
                    changed = actor.Trigger is not null;
                    actor.Trigger = null;
                    break;
                }

                var zone = actor.Trigger ?? new TriggerZone(value);
                changed = zone.CutsceneId != value;
                actor.Trigger = zone with { CutsceneId = value };
                break;
            }

            case InspectorField.State:
                changed = actor.State != value;
                actor.State = value;
                break;
        }

        return changed;
    }

    /// <summary>Rows for the panel. The same list drives drawing and hit-testing.</summary>
    public List<InspectorRow> Layout(Rect panel, Actor? actor)
    {
        var rows = new List<InspectorRow>();
        var x = panel.X + 12f;
        var width = panel.Width - 24f;
        var y = panel.Y + 8f;

        rows.Add(new InspectorRow(new Rect(x, y, width, 18f), "INSPECTOR", string.Empty, InspectorField.None, false));
        y += HeaderHeight;

        if (actor is null)
        {
            rows.Add(new InspectorRow(new Rect(x, y, width, 18f), "NOTHING SELECTED", "CLICK AN ACTOR", InspectorField.None, false));
            return rows;
        }

        rows.Add(Row(x, y, width, "NAME", InspectorField.Name, actor.Name, editable: true));
        y += RowHeight;
        rows.Add(Row(x, y, width, "TYPE", InspectorField.TypeId, actor.TypeId, editable: false));
        y += RowHeight;
        rows.Add(Row(x, y, width, "SKIN", InspectorField.SkinId, actor.SkinId, editable: true));
        y += RowHeight;
        rows.Add(Row(x, y, width, "DIALOGUE", InspectorField.Dialogue, actor.DialogueId, editable: true));
        y += RowHeight;
        rows.Add(Row(x, y, width, "CUTSCENE", InspectorField.Cutscene, actor.Trigger?.CutsceneId ?? string.Empty, editable: true));
        y += RowHeight;

        // Only a trigger has a repeat policy, so the row appears once the actor is one.
        if (actor.Trigger is { } zone)
        {
            rows.Add(Row(
                x,
                y,
                width,
                "TRIGGER",
                InspectorField.Once,
                // "EVERY TIME" is 19 characters and the panel fits 16, so the row truncated to
                // "EVERY TIME (CLI.."; "REPEAT" says the same thing and fits.
                zone.Once ? "ONCE  (CLICK)" : "REPEAT  (CLICK)",
                editable: false));
            y += RowHeight;
        }
        rows.Add(Row(x, y, width, "FACING", InspectorField.Facing, actor.Facing.ToString().ToUpperInvariant() + "  (CLICK)", editable: false));
        y += RowHeight;
        rows.Add(Row(x, y, width, "STATE", InspectorField.State, actor.State, editable: true));
        y += RowHeight;
        rows.Add(Row(x, y, width, "LAYER", InspectorField.Layer, actor.Layer.ToString() + "  (CLICK)", editable: false));
        y += RowHeight;
        rows.Add(Row(x, y, width, "DELETE ACTOR", InspectorField.Delete, "CLICK TO REMOVE", editable: false));

        return rows;
    }

    private InspectorRow Row(float x, float y, float width, string label, InspectorField field, string value, bool editable)
    {
        // The focused field shows its live buffer, with an underscore as a text cursor.
        var shown = Focus == field ? _buffer + "_" : value ?? string.Empty;
        return new InspectorRow(new Rect(x, y, width, RowHeight - 4f), label, shown, field, editable);
    }
}
