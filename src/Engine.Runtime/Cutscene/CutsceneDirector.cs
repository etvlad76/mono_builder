using Engine.Core.Cutscene;
using Engine.Runtime.Editor;

namespace Engine.Runtime.Cutscene;

/// <summary>
/// Owns the cutscene running in a playtest: loads it by id, ticks it, and keeps the first failure
/// so the scene can put it in the status bar.
/// <para>
/// Everything the runner touches is on <see cref="ICutsceneHost"/>, which the playtest scene
/// implements, so this class is lifecycle only - it knows nothing about tiles, actors or MonoGame.
/// </para>
/// </summary>
public sealed class CutsceneDirector
{
    private readonly ICutsceneHost _host;

    public CutsceneDirector(ICutsceneHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    /// <summary>The runner for the current (or most recent) cutscene, if one was loaded.</summary>
    public CutsceneRunner? Runner { get; private set; }

    /// <summary>Id of the script that was loaded, for status text.</summary>
    public string? CurrentId { get; private set; }

    public bool IsRunning => Runner is { Running: true };

    /// <summary>Why the last <see cref="Play"/> failed, or null when it started.</summary>
    public string? LastError { get; private set; }

    /// <summary>Loads and starts a cutscene by id, replacing whatever was running.</summary>
    public bool Play(string cutsceneId)
    {
        // Starting a second cutscene over a running one must not leave the first ticking.
        Stop();
        LastError = null;

        if (string.IsNullOrWhiteSpace(cutsceneId))
        {
            LastError = "no cutscene id";
            return false;
        }

        CutsceneScript script;

        try
        {
            script = CutsceneJson.Load(EditorSession.ResolveCutscenePath(cutsceneId));
        }
        catch (Exception ex) when (ex is FormatException or IOException or ArgumentException
            or NotSupportedException or UnauthorizedAccessException)
        {
            LastError = $"cutscene '{cutsceneId}' failed: {ex.Message}";
            return false;
        }

        Runner = new CutsceneRunner(script, _host);
        CurrentId = cutsceneId.Trim();
        Runner.Begin();
        return true;
    }

    /// <summary>Advances the running cutscene; a no-op when nothing is playing.</summary>
    public void Tick(double seconds) => Runner?.Tick(seconds);

    /// <summary>Abandons the current cutscene (scene change, editor return).</summary>
    public void Stop()
    {
        Runner?.Cancel();
        Runner = null;
        CurrentId = null;
    }
}
