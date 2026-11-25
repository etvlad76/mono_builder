using System.Text.Json;

namespace Engine.Core.Dialogue;

/// <summary>
/// Reads <c>dialogues/&lt;id&gt;.json</c>. Hand-written in the same tolerant style as
/// <see cref="Serialization.LevelJson"/>: property lookup ignores case, comments and trailing
/// commas are accepted, and missing optional fields fall back instead of throwing.
/// <para>
/// Structural mistakes are the exception: a <c>next</c> that names no node, or a <c>start</c> that
/// does not exist, is a <see cref="FormatException"/> at load time. A conversation that silently
/// stops halfway is far harder to notice than a file that refuses to open.
/// </para>
/// </summary>
public static class DialogueJson
{
    private static readonly JsonDocumentOptions ReadOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static DialogueScript Load(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return Deserialize(File.ReadAllText(path));
    }

    public static DialogueScript Deserialize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        using var document = Parse(json);
        var root = document.RootElement;

        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Dialogue JSON must be an object.");
        }

        var id = Text(root, "id") ?? "dialogue";
        var speed = Number(root, "speed");

        var speakers = new Dictionary<string, DialogueSpeaker>(StringComparer.OrdinalIgnoreCase);
        if (Property(root, "speakers") is { ValueKind: JsonValueKind.Object } speakerTable)
        {
            foreach (var entry in speakerTable.EnumerateObject())
            {
                speakers[entry.Name] = new DialogueSpeaker(
                    Text(entry.Value, "name") ?? entry.Name,
                    Text(entry.Value, "skinId") ?? string.Empty);
            }
        }

        if (Property(root, "nodes") is not { ValueKind: JsonValueKind.Object } nodeTable)
        {
            throw new FormatException($"Dialogue '{id}' has no 'nodes' object.");
        }

        var nodes = new Dictionary<string, DialogueNode>(StringComparer.Ordinal);
        foreach (var entry in nodeTable.EnumerateObject())
        {
            if (entry.Value.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException($"Dialogue '{id}' node '{entry.Name}' must be an object.");
            }

            nodes[entry.Name] = new DialogueNode(
                entry.Name,
                Text(entry.Value, "speaker") ?? string.Empty,
                Text(entry.Value, "portrait"),
                Text(entry.Value, "text") ?? string.Empty,
                Number(entry.Value, "speed"),
                Text(entry.Value, "next"),
                ReadChoices(entry.Value),
                ReadEffects(entry.Value));
        }

        if (nodes.Count == 0)
        {
            throw new FormatException($"Dialogue '{id}' has no nodes.");
        }

        var start = Text(root, "start");
        if (string.IsNullOrEmpty(start))
        {
            start = nodes.Keys.First();
        }

        if (!nodes.ContainsKey(start!))
        {
            throw new FormatException($"Dialogue '{id}' starts at '{start}', which is not a node.");
        }

        foreach (var node in nodes.Values)
        {
            RequireTarget(nodes, id, node.Id, node.Next);
            foreach (var choice in node.Choices)
            {
                RequireTarget(nodes, id, node.Id, choice.Next);
            }
        }

        return new DialogueScript(id, start!, speed, speakers, nodes);
    }

    private static IReadOnlyList<DialogueChoice> ReadChoices(JsonElement node)
    {
        if (Property(node, "choices") is not { ValueKind: JsonValueKind.Array } table)
        {
            return Array.Empty<DialogueChoice>();
        }

        var choices = new List<DialogueChoice>();

        foreach (var entry in table.EnumerateArray())
        {
            var text = Text(entry, "text");
            if (string.IsNullOrEmpty(text))
            {
                continue;
            }

            choices.Add(new DialogueChoice(
                text!,
                Text(entry, "next"),
                Text(entry, "needsFlag"),
                Text(entry, "needsItem")));
        }

        return choices;
    }

    /// <summary>
    /// Effects are written as one-key objects: <c>{ "giveItem": "apple", "amount": 2 }</c>.
    /// The property name is the kind, so the file stays readable without a nested "kind" field.
    /// </summary>
    private static IReadOnlyList<DialogueEffect> ReadEffects(JsonElement node)
    {
        if (Property(node, "effects") is not { ValueKind: JsonValueKind.Array } table)
        {
            return Array.Empty<DialogueEffect>();
        }

        var effects = new List<DialogueEffect>();

        foreach (var entry in table.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var amount = Number(entry, "amount");

            foreach (var property in entry.EnumerateObject())
            {
                DialogueEffectKind? kind = property.Name.ToLowerInvariant() switch
                {
                    "setflag" => DialogueEffectKind.SetFlag,
                    "clearflag" => DialogueEffectKind.ClearFlag,
                    "giveitem" => DialogueEffectKind.GiveItem,
                    "takeitem" => DialogueEffectKind.TakeItem,
                    _ => null,
                };

                if (kind is null || property.Value.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                var key = property.Value.GetString();
                if (string.IsNullOrWhiteSpace(key))
                {
                    continue;
                }

                effects.Add(new DialogueEffect(kind.Value, key!, amount <= 0 ? 1 : amount));
            }
        }

        return effects;
    }

    private static void RequireTarget(
        IReadOnlyDictionary<string, DialogueNode> nodes,
        string scriptId,
        string from,
        string? target)
    {
        if (string.IsNullOrEmpty(target))
        {
            return;
        }

        if (!nodes.ContainsKey(target!))
        {
            throw new FormatException(
                $"Dialogue '{scriptId}' node '{from}' points at '{target}', which is not a node.");
        }
    }

    private static JsonDocument Parse(string json)
    {
        try
        {
            return JsonDocument.Parse(json, ReadOptions);
        }
        catch (JsonException ex)
        {
            throw new FormatException($"Dialogue JSON is malformed: {ex.Message}", ex);
        }
    }

    /// <summary>Property lookup that tolerates hand-edited casing.</summary>
    private static JsonElement? Property(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (element.TryGetProperty(name, out var exact))
        {
            return exact;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return property.Value;
            }
        }

        return null;
    }

    private static string? Text(JsonElement element, string name) =>
        Property(element, name) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;

    private static int Number(JsonElement element, string name) =>
        Property(element, name) is { ValueKind: JsonValueKind.Number } value && value.TryGetInt32(out var number)
            ? number
            : 0;
}
