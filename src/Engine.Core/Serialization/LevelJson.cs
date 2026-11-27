using System.Globalization;
using System.Text;
using System.Text.Json;
using Engine.Core.Actors;
using Engine.Core.Audio;
using Engine.Core.Maths;
using Engine.Core.World;

namespace Engine.Core.Serialization;

/// <summary>
/// Human-readable JSON persistence for levels.
/// <para>
/// The document is written by hand rather than through <see cref="JsonSerializer"/> so the tile
/// arrays can be laid out one map row per line. A 30x18 level is 18 lines per layer instead of
/// 540 values on their own lines, which keeps the file diffable and editable by hand.
/// </para>
/// <para>
/// Reading accepts both that row layout and the older flat array, so a level saved by a previous
/// build still opens.
/// </para>
/// </summary>
public static class LevelJson
{
    private static readonly JsonDocumentOptions ReadOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static string Serialize(Level level)
    {
        ArgumentNullException.ThrowIfNull(level);

        var map = level.Map;
        var json = new StringBuilder();

        json.Append("{\n");
        json.Append("  \"name\": ").Append(Quote(level.Name)).Append(",\n");
        json.Append("  \"width\": ").Append(map.Width).Append(",\n");
        json.Append("  \"height\": ").Append(map.Height).Append(",\n");
        json.Append("  \"tileSize\": ").Append(map.TileSize).Append(",\n");

        if (level.Music is { } music && !string.IsNullOrWhiteSpace(music.Id))
        {
            AppendMusic(json, music);
        }

        json.Append("  \"layers\": [");
        for (var i = 0; i < map.Layers.Count; i++)
        {
            AppendLayer(json, map.Layers[i], comma: i > 0);
        }

        json.Append(map.Layers.Count == 0 ? "],\n" : "\n  ],\n");

        var actors = level.Actors.All.ToArray();
        json.Append("  \"actors\": [");
        for (var i = 0; i < actors.Length; i++)
        {
            AppendActor(json, actors[i], comma: i > 0);
        }

        json.Append(actors.Length == 0 ? "]\n" : "\n  ]\n");
        json.Append("}\n");

        return json.ToString();
    }

    public static Level Deserialize(string json, TileCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(catalog);

        using var document = Parse(json);
        var root = document.RootElement;

        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Level JSON must be an object.");
        }

        var width = Number(root, "width");
        var height = Number(root, "height");
        if (width <= 0 || height <= 0)
        {
            throw new FormatException("Level JSON has no valid dimensions.");
        }

        var tileSize = Number(root, "tileSize");
        var map = new TileMap(width, height, tileSize <= 0 ? 16 : tileSize, catalog);

        if (Property(root, "layers") is { ValueKind: JsonValueKind.Array } layers)
        {
            foreach (var layer in layers.EnumerateArray())
            {
                var target = map.AddLayer(Text(layer, "name") ?? "layer");
                target.Visible = Bool(layer, "visible", true);
                target.Load(ReadTiles(layer));
            }
        }

        var music = Property(root, "music") is { ValueKind: JsonValueKind.Object } musicElement
            ? ReadMusic(musicElement)
            : null;

        var actors = new ActorRegistry();
        if (Property(root, "actors") is { ValueKind: JsonValueKind.Array } list)
        {
            foreach (var actor in list.EnumerateArray())
            {
                actors.Spawn(new ActorSpawn(
                    Text(actor, "typeId") ?? "unknown",
                    new Vec2(Float(actor, "x"), Float(actor, "y")),
                    ParseFacing(Text(actor, "facing")),
                    Text(actor, "state") ?? "idle",
                    Text(actor, "skinId"),
                    Number(actor, "layer"),
                    Text(actor, "name") ?? string.Empty,
                    Text(actor, "dialogueId") ?? string.Empty,
                    ReadTrigger(actor)));
            }
        }

        return new Level(Text(root, "name") ?? "untitled", map, actors) { Music = music };
    }

    public static void Save(Level level, string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(path, Serialize(level));
    }

    public static Level Load(string path, TileCatalog catalog) => Deserialize(File.ReadAllText(path), catalog);

    private static void AppendLayer(StringBuilder json, TileLayer layer, bool comma)
    {
        json.Append(comma ? ",\n" : "\n");
        json.Append("    {\n");
        json.Append("      \"name\": ").Append(Quote(layer.Name)).Append(",\n");
        json.Append("      \"visible\": ").Append(layer.Visible ? "true" : "false").Append(",\n");
        json.Append("      \"tiles\": [\n");

        var tiles = layer.ToArray();
        for (var y = 0; y < layer.Height; y++)
        {
            json.Append("        ");

            for (var x = 0; x < layer.Width; x++)
            {
                if (x > 0)
                {
                    json.Append(", ");
                }

                json.Append(tiles[(y * layer.Width) + x].Value);
            }

            json.Append(y < layer.Height - 1 ? ",\n" : "\n");
        }

        json.Append("      ]\n");
        json.Append("    }");
    }

    /// <summary>
    /// The music block, indented like the rest of the document. Written only when a track is set:
    /// a silent level says nothing about audio instead of writing a block of nulls.
    /// </summary>
    private static void AppendMusic(StringBuilder json, MusicTrack music)
    {
        json.Append("  \"music\": {\n");
        json.Append("    \"track\": ").Append(Quote(music.Id)).Append(",\n");
        json.Append("    \"bpm\": ").Append(Decimal((float)music.Bpm)).Append(",\n");
        json.Append("    \"beatsPerBar\": ").Append(music.BeatsPerBar).Append(",\n");
        json.Append("    \"offset\": ").Append(Decimal((float)music.OffsetSeconds)).Append(",\n");

        // Only written when it differs from the asset duration, which is the usual case.
        if (music.LoopSeconds > 0d)
        {
            json.Append("    \"loopSeconds\": ").Append(Decimal((float)music.LoopSeconds)).Append(",\n");
        }

        json.Append("    \"volume\": ").Append(Decimal(music.Volume)).Append(",\n");
        json.Append("    \"loop\": ").Append(music.Loop ? "true" : "false").Append('\n');
        json.Append("  },\n");
    }

    /// <summary>
    /// Reads the music block. <c>track</c> is the only required field; a block without one is
    /// treated as no music, so a half-written block never stops a level from opening.
    /// </summary>
    private static MusicTrack? ReadMusic(JsonElement element)
    {
        var id = Text(element, "track");
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        var bpm = Float(element, "bpm");
        var beatsPerBar = Number(element, "beatsPerBar");
        var volume = Property(element, "volume") is { ValueKind: JsonValueKind.Number } ? Float(element, "volume") : 0.7f;

        return new MusicTrack
        {
            Id = id.Trim(),
            Bpm = bpm > 0f ? bpm : 120d,
            BeatsPerBar = beatsPerBar > 0 ? beatsPerBar : 4,
            OffsetSeconds = Math.Max(0f, Float(element, "offset")),
            LoopSeconds = Math.Max(0f, Float(element, "loopSeconds")),
            Volume = Math.Clamp(volume, 0f, 1f),
            Loop = Bool(element, "loop", true),
        };
    }

    private static void AppendActor(StringBuilder json, Actor actor, bool comma)
    {
        json.Append(comma ? ",\n" : "\n");
        json.Append("    {\n");
        json.Append("      \"name\": ").Append(Quote(actor.Name)).Append(",\n");
        json.Append("      \"typeId\": ").Append(Quote(actor.TypeId)).Append(",\n");

        // Omitted when there is no skin, matching the previous writer's null handling.
        if (!string.IsNullOrEmpty(actor.SkinId))
        {
            json.Append("      \"skinId\": ").Append(Quote(actor.SkinId)).Append(",\n");
        }

        // Same rule as skinId: an actor with nothing to say writes no dialogue field.
        if (!string.IsNullOrEmpty(actor.DialogueId))
        {
            json.Append("      \"dialogueId\": ").Append(Quote(actor.DialogueId)).Append(",\n");
        }

        // A trigger is written as a nested block so the actor stays a plain actor with one extra
        // optional concept, exactly like dialogueId.
        if (actor.Trigger is { } trigger && !string.IsNullOrWhiteSpace(trigger.CutsceneId))
        {
            json.Append("      \"trigger\": {\n");
            json.Append("        \"cutscene\": ").Append(Quote(trigger.CutsceneId)).Append(",\n");
            json.Append("        \"size\": [").Append(Math.Max(1, trigger.Width)).Append(", ").Append(Math.Max(1, trigger.Height)).Append("],\n");
            json.Append("        \"once\": ").Append(trigger.Once ? "true" : "false").Append('\n');
            json.Append("      },\n");
        }

        json.Append("      \"x\": ").Append(Decimal(actor.Position.X)).Append(",\n");
        json.Append("      \"y\": ").Append(Decimal(actor.Position.Y)).Append(",\n");
        json.Append("      \"facing\": ").Append(Quote(actor.Facing.ToString())).Append(",\n");
        json.Append("      \"state\": ").Append(Quote(actor.State)).Append(",\n");
        json.Append("      \"layer\": ").Append(actor.Layer).Append('\n');
        json.Append("    }");
    }

    /// <summary>Reads a layer's tiles, flattening nested rows into the row-major array the map wants.</summary>
    private static int[] ReadTiles(JsonElement layer)
    {
        if (Property(layer, "tiles") is not { ValueKind: JsonValueKind.Array } tiles)
        {
            return Array.Empty<int>();
        }

        var values = new List<int>();

        foreach (var entry in tiles.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.Array)
            {
                foreach (var nested in entry.EnumerateArray())
                {
                    if (nested.ValueKind == JsonValueKind.Number && nested.TryGetInt32(out var value))
                    {
                        values.Add(value);
                    }
                }
            }
            else if (entry.ValueKind == JsonValueKind.Number && entry.TryGetInt32(out var value))
            {
                values.Add(value);
            }
        }

        return values.ToArray();
    }

    private static JsonDocument Parse(string json)
    {
        try
        {
            return JsonDocument.Parse(json, ReadOptions);
        }
        catch (JsonException ex)
        {
            throw new FormatException($"Level JSON is malformed: {ex.Message}", ex);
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

    private static float Float(JsonElement element, string name) =>
        Property(element, name) is { ValueKind: JsonValueKind.Number } value ? (float)value.GetDouble() : 0f;

    private static bool Bool(JsonElement element, string name, bool fallback) =>
        Property(element, name)?.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => fallback,
        };

    /// <summary>Reads an actor's optional trigger block; a block without a cutscene id is ignored.</summary>
    private static TriggerZone? ReadTrigger(JsonElement actor)
    {
        if (Property(actor, "trigger") is not { ValueKind: JsonValueKind.Object } block)
        {
            return null;
        }

        var cutscene = Text(block, "cutscene");

        if (string.IsNullOrWhiteSpace(cutscene))
        {
            return null;
        }

        return new TriggerZone(
            cutscene!.Trim(),
            Math.Max(1, ArrayItem(block, "size", 0, 1)),
            Math.Max(1, ArrayItem(block, "size", 1, 1)),
            Bool(block, "once", true));
    }

    /// <summary>One number out of an authored pair such as <c>"size": [2, 1]</c>, with a fallback.</summary>
    private static int ArrayItem(JsonElement element, string name, int index, int fallback)
    {
        if (Property(element, name) is { ValueKind: JsonValueKind.Array } array
            && array.GetArrayLength() > index
            && array[index] is { ValueKind: JsonValueKind.Number } value
            && value.TryGetInt32(out var number))
        {
            return number;
        }

        return fallback;
    }

    private static string Quote(string? value) => JsonSerializer.Serialize(value ?? string.Empty);
    private static string Decimal(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static Facing ParseFacing(string? value) =>
        Enum.TryParse<Facing>(value, ignoreCase: true, out var facing) ? facing : Facing.Down;
}
