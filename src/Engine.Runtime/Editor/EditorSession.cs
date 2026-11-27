using System.Text.Json;
using Engine.Core.Actors;
using Engine.Core.Maths;
using Engine.Core.Serialization;
using Engine.Core.World;

namespace Engine.Runtime.Editor;

/// <summary>
/// The level being authored, plus the small amount of state that outlives a scene swap:
/// the camera, the dirty flag, and where the file lives.
/// <para>
/// The editor and the playtest are two views of the same session, so F5 never round-trips
/// through disk and returning from a playtest never loses an edit.
/// </para>
/// </summary>
public sealed class EditorSession
{
    private const string MarkerFile = "MonoBuilder.slnx";

    public EditorSession(Level level, string savePath, Func<string, bool>? skinExists = null)
    {
        Level = level ?? throw new ArgumentNullException(nameof(level));
        SavePath = savePath ?? throw new ArgumentNullException(nameof(savePath));
        SkinExists = skinExists ?? (_ => true);

        // Open looking at the middle of the level rather than at the world origin, which would
        // put the top-left corner of the map in the centre of the screen.
        Camera = new Camera2D(
            new Vec2(level.Map.Width * level.Map.TileSize * 0.5f, level.Map.Height * level.Map.TileSize * 0.5f),
            1f);
    }

    public Level Level { get; }

    /// <summary>Where Ctrl+S writes. Resolved to the repository's <c>levels/</c> directory.</summary>
    public string SavePath { get; }

    /// <summary>Whether a skin id resolves. Supplied by the shell, which owns the texture cache.</summary>
    public Func<string, bool> SkinExists { get; }

    public bool Dirty { get; private set; }

    /// <summary>One line of feedback for the status bar: what was loaded, saved, or rejected.</summary>
    public string Status { get; internal set; } = "ready";

    public Camera2D Camera { get; set; } = Camera2D.Identity;

    /// <summary>Window size, refreshed by the shell each frame. The camera needs it to convert.</summary>
    public Vec2 Viewport { get; set; } = new(960f, 576f);

    /// <summary>Marks the document edited. Called by every mutation the editor performs.</summary>
    public void Touch() => Dirty = true;

    public void Note(string message) => Status = message;

    public bool Save()
    {
        try
        {
            LevelJson.Save(Level, SavePath);
            Dirty = false;
            Status = $"saved {Path.GetFileName(SavePath)} ({Level.Actors.Count} actors)";
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Status = $"save failed: {ex.Message}";
            return false;
        }
    }

    /// <summary>
    /// A deep copy for the playtest. Round-tripping through the serializer is the copy:
    /// it guarantees the thing you play is exactly what Ctrl+S would write.
    /// </summary>
    public Level CloneForPlaytest() => LevelJson.Deserialize(LevelJson.Serialize(Level), Level.Map.Catalog);

    /// <summary>Loads <c>levels/level01.json</c> when it exists, otherwise starts from the demo level.</summary>
    public static EditorSession LoadOrCreate(Func<string, bool>? skinExists = null) =>
        LoadOrCreate(ResolveLevelPath(), skinExists);

    /// <summary>
    /// Loads a specific file. A hand-edited level must never stop the tool from opening, so a
    /// failed load is copied to <c>.bak</c> before the demo level takes over: without that copy
    /// the next Ctrl+S would overwrite the only copy of the unreadable file.
    /// </summary>
    internal static EditorSession LoadOrCreate(string path, Func<string, bool>? skinExists = null)
    {
        if (!File.Exists(path))
        {
            return new EditorSession(DemoLevel.Create(), path, skinExists)
            {
                Status = "new level (nothing saved yet)",
            };
        }

        try
        {
            var level = LevelJson.Load(path, DemoLevel.CreateCatalog());
            return new EditorSession(level, path, skinExists) { Status = $"loaded {Path.GetFileName(path)}" };
        }
        catch (Exception ex) when (ex is FormatException or JsonException or IOException or ArgumentException or InvalidOperationException)
        {
            var session = new EditorSession(DemoLevel.Create(), path, skinExists);
            var backup = TryBackup(path);

            session.Status = backup is null
                ? $"load failed, demo shown: {ex.Message}"
                : $"load failed, demo shown, backup {Path.GetFileName(backup)}: {ex.Message}";
            return session;
        }
    }

    /// <summary>Copies an unreadable level next to itself as <c>.bak</c>. Best effort.</summary>
    private static string? TryBackup(string path)
    {
        var backup = path + ".bak";

        try
        {
            File.Copy(path, backup, overwrite: true);
            return backup;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>
    /// Repository root, found by walking up to the solution marker, so authored files are
    /// resolved next to the source instead of inside bin/.
    /// </summary>
    public static string ProjectRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, MarkerFile)))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? AppContext.BaseDirectory;
    }

    private static string ResolveLevelPath() => Path.Combine(ProjectRoot(), "levels", "level01.json");

    /// <summary>Full path of a dialogue file id, e.g. <c>elder_intro</c> → <c>dialogues/elder_intro.json</c>.</summary>
    public static string ResolveDialoguePath(string? fileId) =>
        Path.Combine(ProjectRoot(), "dialogues", (fileId ?? string.Empty).Trim() + ".json");

    /// <summary>Full path of a cutscene file id, e.g. <c>intro</c> → <c>cutscenes/intro.json</c>.</summary>
    public static string ResolveCutscenePath(string? fileId) =>
        Path.Combine(ProjectRoot(), "cutscenes", (fileId ?? string.Empty).Trim() + ".json");

    /// <summary>
    /// Whether a cutscene id resolves to a file. An empty id means "this actor triggers nothing",
    /// and anything that looks like a path is refused rather than probed - the same rules the
    /// DIALOGUE row follows, so the inspector cannot be used to read arbitrary files.
    /// </summary>
    public static bool CutsceneExists(string? fileId)
    {
        var id = (fileId ?? string.Empty).Trim();

        if (id.Length == 0)
        {
            return true;
        }

        if (id.Contains('/') || id.Contains('\\') || id.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }

        return File.Exists(Path.Combine(ProjectRoot(), "cutscenes", id + ".json"));
    }

    /// <summary>
    /// Whether a dialogue id resolves to a file. An empty id means "this actor says nothing" and
    /// is always valid; anything that looks like a path is refused rather than probed.
    /// </summary>
    public static bool DialogueExists(string? fileId)
    {
        var id = (fileId ?? string.Empty).Trim();

        if (id.Length == 0)
        {
            return true;
        }

        if (id.Contains('/') || id.Contains('\\') || id.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }

        return File.Exists(Path.Combine(ProjectRoot(), "dialogues", id + ".json"));
    }
}
