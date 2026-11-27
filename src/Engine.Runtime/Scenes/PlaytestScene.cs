using Engine.Core.Actors;
using Engine.Core.Animation;
using Engine.Core.Audio;
using Engine.Core.Cutscene;
using Engine.Core.Dialogue;
using Engine.Core.Input;
using Engine.Core.Maths;
using Engine.Core.Serialization;
using Engine.Core.Skin;
using Engine.Core.States;
using Engine.Core.Time;
using Engine.Core.Ui;
using Engine.Runtime.Cutscene;
using Engine.Runtime.Editor;
using Engine.Runtime.Graphics;
using Microsoft.Xna.Framework;

namespace Engine.Runtime.Scenes;

/// <summary>
/// Live gameplay over a copy of the authored level. Pushed by the editor and popped back to it,
/// so the document survives a playtest untouched.
/// <para>
/// The level is cloned through the serializer, which means what you play is exactly what Ctrl+S
/// would write - a level that plays differently from its JSON is a bug the clone cannot hide.
/// </para>
/// <para>
/// Dialogue is an overlay pushed onto the same stack, never a mode switch: the world keeps
/// simulating behind the box, and only input is held back.
/// </para>
/// </summary>
public sealed class PlaytestScene : GameState, IDrawableState, IScreenDrawableState, ICutsceneHost
{
    private const float MoveSpeed = 96f;
    private const float InteractRange = 72f;
    private const float MusicFadeInSeconds = 0.5f;

    private readonly EditorSession _session;
    private readonly StateStack _stack;
    private readonly IInputSource _input;
    private readonly AudioDirector? _audio;
    private readonly Level _level;
    private readonly ActorAnimationSystem _animations = new();
    private readonly GameVars _vars = new();
    private readonly ActorId? _playerId;
    private readonly CutsceneDirector _cutscenes;
    private readonly Actor[] _triggers;
    private readonly TriggerLatch _triggerEntrances;

    private Camera2D _camera;
    private DialogueRunner? _activeDialogue;
    private int _dialogueCompletions;

    public PlaytestScene(EditorSession session, StateStack stack, IInputSource input, AudioDirector? audio = null)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _stack = stack ?? throw new ArgumentNullException(nameof(stack));
        _input = input ?? throw new ArgumentNullException(nameof(input));
        _audio = audio;

        _level = session.CloneForPlaytest();
        _playerId = _level.Actors.ByType("player").FirstOrDefault()?.Id;

        // The level is a private clone that nothing mutates structurally during a playtest, so the
        // trigger list and its zones are read once instead of scanned on every frame.
        _triggers = _level.Actors.Active.Where(actor => actor.Trigger is not null).ToArray();
        _triggerEntrances = new TriggerLatch(_triggers.Length);
        _cutscenes = new CutsceneDirector(this);

        // Frame the middle of the level. Identity would put the world origin at the screen
        // centre, which shifts every level down and to the right by half a viewport.
        _camera = new Camera2D(
            new Vec2(_level.Map.Width * _level.Map.TileSize * 0.5f, _level.Map.Height * _level.Map.TileSize * 0.5f),
            1f);
    }

    public Camera2D Camera => _camera;

    public override bool BlocksDrawBelow => true;

    /// <summary>
    /// The level declares its track; a level that declares none plays nothing. Starting the
    /// track here rather than in the constructor means it begins when gameplay actually begins,
    /// after the state stack has flushed the push.
    /// </summary>
    public override void Enter(in FrameTime time)
    {
        if (_audio is not null && _level.Music is { } music && !_audio.PlayMusic(music, MusicFadeInSeconds))
        {
            _session.Note(_audio.LastError ?? $"music '{music.Id}' failed");
        }
    }

    public override void Update(in FrameTime time)
    {
        // Audio advances with gameplay time, including under the dialogue box, so the beat and
        // the track never diverge. A pause stops both (the overlay pauses the director).
        _audio?.Update(time.DeltaSeconds);

        // A conversation that has finished and left the stack counts as one completion; that count
        // is what a cutscene "say" step waits for, so it never has to poll the box itself.
        if (_activeDialogue is { Finished: true } && _stack.Top is not DialogueOverlay)
        {
            _activeDialogue = null;
            _dialogueCompletions++;
        }

        var input = _input.Current;

        // An overlay (dialogue box) owns input while it sits on top. Gameplay keeps simulating so
        // poses and timers still advance underneath it.
        if (_stack.Top is not PlaytestScene)
        {
            _animations.Update(_level.Actors, time);
            return;
        }

        if (input.WasPressed(InputButton.EditorToggle) || input.WasPressed(InputButton.Playtest))
        {
            _stack.Replace(new EditorScene(_session, _stack, _input, _audio));
            return;
        }

        if (input.WasPressed(InputButton.Pause))
        {
            _stack.Push(new PauseOverlay(_stack, _input, _audio));
            return;
        }

        _cutscenes.Tick(time.DeltaSeconds);

        if (_playerId is { } id && _level.Actors.TryGet(id, out var player))
        {
            // A running cutscene owns the actors and the camera; the player gets input back when
            // it ends, which is the same rule the dialogue box follows for only one of the two.
            if (!_cutscenes.IsRunning)
            {
                UpdatePlayer(player, input, time);
                CheckTriggers(player);
            }
        }

        _animations.Update(_level.Actors, time);
    }

    public void Draw(SpriteRenderer renderer, float alpha)
    {
        for (var layer = 0; layer < _level.Map.Layers.Count; layer++)
        {
            renderer.DrawMap(_level.Map, layer);
        }

        foreach (var actor in ActorDrawOrder.ForDrawing(_level.Actors.Active))
        {
            renderer.DrawActor(actor, alpha);
        }
    }

    public void DrawScreen(SpriteRenderer renderer)
    {
        HudView.Draw(renderer, _vars);
        DrawBeatBar(renderer);
    }

    /// <summary>
    /// Leaving gameplay silences the track at once instead of fading: a fade needs updates to
    /// finish, and the editor does not drive the audio director.
    /// </summary>
    public override void Exit()
    {
        _cutscenes.Stop();
        _audio?.StopMusic();
    }

    /// <summary>
    /// A bar-long progress line plus a square that shrinks on every beat - visible proof that the
    /// music clock is running, and the smallest useful example of a beat-synced pulse.
    /// </summary>
    private void DrawBeatBar(SpriteRenderer renderer)
    {
        if (_audio is not { IsPlayingMusic: true })
        {
            return;
        }

        var clock = _audio.Clock;
        const float width = 220f;
        const float height = 4f;
        const float y = 14f;
        var x = (renderer.ViewWidth - width) * 0.5f;

        renderer.FillRect(new Rect(x, y, width, height), new Color(30, 36, 48));
        renderer.FillRect(new Rect(x, y, width * (float)clock.BarPhase, height), new Color(120, 196, 240));

        var pulse = 4f + (6f * (1f - (float)clock.BeatPhase));
        renderer.FillRect(new Rect(x - 12f - pulse, y - 3f, pulse, pulse), new Color(246, 202, 94));
    }

    /// <summary>
    /// Opens a conversation by file id, which is what an authored dialogue reference stores.
    /// Also the event hook: any system that owns this scene can fire a dialogue this way.
    /// </summary>
    public bool PlayDialogue(string? fileId, string? nodeId = null)
    {
        if (string.IsNullOrWhiteSpace(fileId))
        {
            return false;
        }

        DialogueScript script;

        try
        {
            script = DialogueJson.Load(EditorSession.ResolveDialoguePath(fileId!));
        }
        catch (Exception ex) when (ex is FormatException or IOException or ArgumentException or NotSupportedException)
        {
            _session.Note($"dialogue '{fileId}' failed: {ex.Message}");
            return false;
        }

        var ownerSkin = _playerId is { } id && _level.Actors.TryGet(id, out var player) ? player.SkinId : string.Empty;
        var runner = new DialogueRunner(script, _vars, ownerSkin);

        if (!runner.Begin(nodeId))
        {
            _session.Note($"dialogue '{fileId}' has no node '{nodeId ?? script.Start}'");
            return false;
        }

        _activeDialogue = runner;
        _stack.Push(new DialogueOverlay(runner, _stack, _input));
        return true;
    }

    /// <summary>
    /// The cutscene host contract, implemented by the scene itself: it is the only object that owns
    /// the cloned level, the camera, the audio director and the dialogue stack, so a separate
    /// adapter would only forward every call.
    /// </summary>
    int ICutsceneHost.TileSize => _level.Map.TileSize;

    Vec2 ICutsceneHost.CameraPosition
    {
        get => _camera.Position;
        set => _camera = new Camera2D(value, _camera.Zoom);
    }

    int ICutsceneHost.DialogueCompletions => _dialogueCompletions;

    bool ICutsceneHost.IsDialogueOpen => _stack.Top is DialogueOverlay;

    Actor? ICutsceneHost.FindActor(string name) =>
        _level.Actors.Active.FirstOrDefault(actor => string.Equals(actor.Name, name, StringComparison.Ordinal));

    bool ICutsceneHost.TrySay(string dialogueId, string? nodeId) => PlayDialogue(dialogueId, nodeId);

    bool ICutsceneHost.PlaySound(string id, float volume, float pitch, float pan) =>
        _audio?.PlaySfx(id, volume, pitch, pan) ?? false;

    bool ICutsceneHost.PlayMusic(MusicTrack track, float fadeSeconds) =>
        _audio?.PlayMusic(track, fadeSeconds) ?? false;

    void ICutsceneHost.StopMusic(float fadeSeconds) => _audio?.StopMusic(fadeSeconds);

    void ICutsceneHost.SetFlag(string flag, bool value) => _vars.SetFlag(flag, value);

    /// <summary>
    /// Starts the first zone the player is standing in. One cutscene at a time, and a
    /// <c>once</c> zone is remembered through the same session flags dialogue writes - so a
    /// playtest always starts with its triggers armed.
    /// </summary>
    private void CheckTriggers(Actor player)
    {
        var tileSize = _level.Map.TileSize;

        for (var i = 0; i < _triggers.Length; i++)
        {
            var trigger = _triggers[i];
            var zone = trigger.Trigger!;
            var inside = zone.Bounds(trigger.Position, tileSize).Contains(player.Position);

            // One report per entry: staying inside does not re-fire, leaving arms the zone again.
            if (!_triggerEntrances.Entered(i, inside) || zone.CutsceneId.Length == 0)
            {
                continue;
            }

            if (_cutscenes.Play(zone.CutsceneId))
            {
                // Only a cutscene that actually loaded spends the once-per-playtest flag, so a
                // broken file can be fixed and re-run by walking out of the zone and back in.
                if (zone.Once)
                {
                    _vars.SetFlag(FiredFlag(trigger.Name), true);
                }
            }
            else
            {
                _session.Note(_cutscenes.LastError ?? $"cutscene '{zone.CutsceneId}' failed");
            }

            return;
        }
    }

    private static string FiredFlag(string name) => $"cutscene:{name}";

    private void UpdatePlayer(Actor player, in InputSnapshot input, in FrameTime time)
    {
        if (input.WasPressed(InputButton.Interact) && player.Animation.Clip != SkinClip.Interact)
        {
            StartInteract(player);
        }

        if (player.Animation.Clip == SkinClip.Interact)
        {
            // One-shot: hold the final pose until the action reports completion.
            if (player.Animation.IsComplete)
            {
                player.State = "idle";
                player.Animation.Play(SkinClip.Idle);
            }

            return;
        }

        var axis = input.MoveAxis;
        if (axis.IsZero)
        {
            player.State = "idle";
            if (player.Animation.Clip != SkinClip.Idle)
            {
                player.Animation.Play(SkinClip.Idle);
            }

            return;
        }

        player.Facing = FacingExtensions.FromDelta(axis);
        player.State = "walk";
        if (player.Animation.Clip != SkinClip.Walk)
        {
            player.Animation.Play(SkinClip.Walk);
        }

        TryMove(player, axis.Normalized() * (MoveSpeed * time.Delta));
    }

    private void StartInteract(Actor player)
    {
        player.State = "interact";
        player.Animation.Play(SkinClip.Interact);

        // Anything with an authored dialogue answers first, nearest to the player.
        var speaker = _level.Actors.Active
            .Where(actor => actor.Id != player.Id
                && !string.IsNullOrEmpty(actor.DialogueId)
                && Vec2.Distance(actor.Position, player.Position) <= InteractRange)
            .OrderBy(actor => Vec2.Distance(actor.Position, player.Position))
            .FirstOrDefault();

        if (speaker is not null)
        {
            player.Facing = FacingExtensions.FromDelta(speaker.Position - player.Position);
            PlayDialogue(speaker.DialogueId);
            return;
        }

        // Stateful object demo: the nearest crate within reach opens.
        var target = _level.Actors.Active
            .Where(actor => actor.Id != player.Id && actor.TypeId is "crate" or "chest")
            .OrderBy(actor => Vec2.Distance(actor.Position, player.Position))
            .FirstOrDefault();

        if (target is not null && Vec2.Distance(target.Position, player.Position) <= InteractRange)
        {
            target.State = "open";
            target.Animation.Play(SkinClip.State);

            // The one authored sound in the demo: it exercises the pooled one-shot path.
            _audio?.PlaySfx("proc:thud", 0.6f);
        }
    }

    private void TryMove(Actor actor, Vec2 delta)
    {
        // Axis-separated so the actor slides along a wall instead of sticking to it.
        var horizontal = actor.Position + new Vec2(delta.X, 0f);
        if (!IsBlocked(horizontal))
        {
            actor.Position = horizontal;
        }

        var vertical = actor.Position + new Vec2(0f, delta.Y);
        if (!IsBlocked(vertical))
        {
            actor.Position = vertical;
        }
    }

    /// <summary>Footprint test against solid cells; not a physics solver, just enough to walk.</summary>
    private bool IsBlocked(Vec2 position)
    {
        var half = _level.Map.TileSize * 0.35f;

        return _level.Map.IsSolid(GridPos.FromWorld(new Vec2(position.X - half, position.Y - half), _level.Map.TileSize))
            || _level.Map.IsSolid(GridPos.FromWorld(new Vec2(position.X + half, position.Y - half), _level.Map.TileSize))
            || _level.Map.IsSolid(GridPos.FromWorld(new Vec2(position.X - half, position.Y + half), _level.Map.TileSize))
            || _level.Map.IsSolid(GridPos.FromWorld(new Vec2(position.X + half, position.Y + half), _level.Map.TileSize));
    }
}
