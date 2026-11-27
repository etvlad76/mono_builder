using System.Text.Json;
using Engine.Core.Audio;
using Engine.Core.Maths;

namespace Engine.Core.Cutscene;

/// <summary>
/// Reads <c>cutscenes/&lt;id&gt;.json</c>.
/// <para>
/// Same tolerance as <see cref="Dialogue.DialogueJson"/> and <see cref="Serialization.LevelJson"/>:
/// property lookup ignores case, comments and trailing commas are accepted, and unknown fields are
/// ignored. Structural mistakes are the exception - an unknown step type, a missing actor, a cell
/// that is not a pair - and every one of them is a <see cref="FormatException"/> whose message
/// names the offending step by path, such as <c>steps[1].steps[0].to</c>.
/// </para>
/// <para>
/// Parallel is written explicitly as <c>{ "type": "parallel", "steps": [ ... ] }</c>; a bare array
/// inside <c>steps</c> is refused with that spelling, because "an array means together" is
/// invisible in review and impossible to give options to later.
/// </para>
/// </summary>
public static class CutsceneJson
{
    private static readonly JsonDocumentOptions ReadOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private const string KnownTypes =
        "sequence, parallel, moveActor, faceActor, playAnimation, say, wait, cameraPan, " +
        "playSound, playMusic, stopMusic, setFlag, clearFlag";

    public static CutsceneScript Load(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return Deserialize(File.ReadAllText(path));
    }

    public static CutsceneScript Deserialize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        using var document = Parse(json);
        var root = document.RootElement;

        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Cutscene JSON must be an object with a 'steps' array.");
        }

        var id = Text(root, "id") ?? "cutscene";

        if (Property(root, "steps") is not { ValueKind: JsonValueKind.Array } table)
        {
            throw new FormatException($"Cutscene '{id}' has no 'steps' array.");
        }

        return new CutsceneScript(id, ReadSteps(table, "steps"));
    }

    private static List<CutsceneStep> ReadSteps(JsonElement table, string path)
    {
        var steps = new List<CutsceneStep>();
        var index = 0;

        foreach (var entry in table.EnumerateArray())
        {
            steps.Add(ReadStep(entry, $"{path}[{index}]"));
            index++;
        }

        if (steps.Count == 0)
        {
            throw new FormatException($"{path} is empty; a cutscene needs at least one step.");
        }

        return steps;
    }

    private static CutsceneStep ReadStep(JsonElement entry, string path)
    {
        if (entry.ValueKind == JsonValueKind.Array)
        {
            throw new FormatException(
                $"{path} is an array. Write parallel steps as {{ \"type\": \"parallel\", \"steps\": [ ... ] }}.");
        }

        if (entry.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException($"{path} must be an object with a 'type'.");
        }

        var type = (Text(entry, "type") ?? string.Empty).Trim().ToLowerInvariant();

        switch (type)
        {
            case "sequence":
                return new SequenceStep(ReadContainer(entry, path, "sequence"));

            case "parallel":
                return new ParallelStep(ReadContainer(entry, path, "parallel"), ReadMode(entry, path));

            case "moveactor":
                return new MoveActorStep(RequiredText(entry, "actor", path), ReadCell(entry, "to", path), ReadSpeed(entry));

            case "faceactor":
                return new FaceActorStep(RequiredText(entry, "actor", path), ReadFacing(entry, path));

            case "playanimation":
                return new PlayAnimationStep(
                    RequiredText(entry, "actor", path),
                    RequiredText(entry, "state", path),
                    Math.Max(0f, Float(entry, "seconds", 0f)));

            case "say":
                return new SayStep(RequiredText(entry, "dialogue", path), Text(entry, "node"));

            case "wait":
                return new WaitStep(Math.Max(0f, RequiredFloat(entry, "seconds", path)));

            case "camerapan":
                return new CameraPanStep(
                    ReadCell(entry, "to", path),
                    Math.Max(0f, Float(entry, "seconds", CutsceneDefaults.CameraPanSeconds)));

            case "playsound":
                return new PlaySoundStep(
                    RequiredText(entry, "sound", path),
                    Float(entry, "volume", 1f),
                    Float(entry, "pitch", 0f),
                    Float(entry, "pan", 0f));

            case "playmusic":
                return new PlayMusicStep(ReadTrack(entry, path), Math.Max(0f, Float(entry, "fade", 0f)));

            case "stopmusic":
                return new StopMusicStep(Math.Max(0f, Float(entry, "fade", 0f)));

            case "setflag":
                return new SetFlagStep(RequiredText(entry, "flag", path), Bool(entry, "value", true));

            case "clearflag":
                return new SetFlagStep(RequiredText(entry, "flag", path), false);

            default:
                throw new FormatException(
                    $"{path} has unknown type '{type}'. Known types: {KnownTypes}.");
        }
    }

    private static IReadOnlyList<CutsceneStep> ReadContainer(JsonElement entry, string path, string kind)
    {
        if (Property(entry, "steps") is not { ValueKind: JsonValueKind.Array } table)
        {
            throw new FormatException($"{path}: a {kind} needs a 'steps' array.");
        }

        return ReadSteps(table, $"{path}.steps");
    }

    private static ParallelMode ReadMode(JsonElement entry, string path)
    {
        var mode = (Text(entry, "mode") ?? "all").Trim().ToLowerInvariant();

        return mode switch
        {
            "all" => ParallelMode.All,
            "any" => ParallelMode.Any,
            _ => throw new FormatException($"{path}: unknown parallel mode '{mode}' (all, any)."),
        };
    }

    private static float ReadSpeed(JsonElement entry)
    {
        var speed = Float(entry, "speed", CutsceneDefaults.MoveSpeed);
        return speed <= 0f ? CutsceneDefaults.MoveSpeed : speed;
    }

    private static GridPos ReadCell(JsonElement entry, string name, string path)
    {
        if (Property(entry, name) is not { ValueKind: JsonValueKind.Array } cell || cell.GetArrayLength() < 2)
        {
            throw new FormatException($"{path}: '{name}' must be a [x, y] cell pair.");
        }

        return new GridPos(Cell(cell[0], path, name), Cell(cell[1], path, name));
    }

    private static int Cell(JsonElement element, string path, string name)
    {
        if (element.ValueKind == JsonValueKind.Number)
        {
            if (element.TryGetInt32(out var exact))
            {
                return exact;
            }

            if (element.TryGetDouble(out var loose))
            {
                return (int)MathF.Floor((float)loose);
            }
        }

        throw new FormatException($"{path}: '{name}' must hold whole cell numbers.");
    }

    private static Facing ReadFacing(JsonElement entry, string path)
    {
        var facing = (Text(entry, "facing") ?? "down").Trim().ToLowerInvariant();

        return facing switch
        {
            "down" => Facing.Down,
            "left" => Facing.Left,
            "right" => Facing.Right,
            "up" => Facing.Up,
            _ => throw new FormatException($"{path}: unknown facing '{facing}' (down, left, right, up)."),
        };
    }

    /// <summary>Reads the same forgiving block a level's <c>music</c> uses, so one track format serves both.</summary>
    private static MusicTrack ReadTrack(JsonElement entry, string path)
    {
        var id = RequiredText(entry, "track", path);
        var bpm = Float(entry, "bpm", (float)CutsceneDefaults.Tempo);

        return new MusicTrack
        {
            Id = id,
            Bpm = bpm <= 0f ? CutsceneDefaults.Tempo : bpm,
            BeatsPerBar = Math.Max(1, Integer(entry, "beatsPerBar", 4)),
            OffsetSeconds = Math.Max(0f, Float(entry, "offset", 0f)),
            LoopSeconds = Math.Max(0f, Float(entry, "loopSeconds", 0f)),
            Volume = Math.Clamp(Float(entry, "volume", CutsceneDefaults.MusicVolume), 0f, 1f),
            Loop = Bool(entry, "loop", true),
        };
    }

    private static JsonDocument Parse(string json)
    {
        try
        {
            return JsonDocument.Parse(json, ReadOptions);
        }
        catch (JsonException ex)
        {
            throw new FormatException($"Cutscene JSON is malformed: {ex.Message}", ex);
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

    private static string RequiredText(JsonElement element, string name, string path)
    {
        var text = Text(element, name);

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new FormatException($"{path}: '{name}' is required.");
        }

        return text!.Trim();
    }

    private static float Float(JsonElement element, string name, float fallback) =>
        Property(element, name) is { ValueKind: JsonValueKind.Number } value && value.TryGetDouble(out var number)
            ? (float)number
            : fallback;

    private static float RequiredFloat(JsonElement element, string name, string path)
    {
        if (Property(element, name) is not { ValueKind: JsonValueKind.Number } value || !value.TryGetDouble(out var number))
        {
            throw new FormatException($"{path}: '{name}' must be a number.");
        }

        return (float)number;
    }

    private static int Integer(JsonElement element, string name, int fallback) =>
        Property(element, name) is { ValueKind: JsonValueKind.Number } value && value.TryGetInt32(out var number)
            ? number
            : fallback;

    private static bool Bool(JsonElement element, string name, bool fallback) =>
        Property(element, name)?.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => fallback,
        };
}
