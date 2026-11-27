using Engine.Core.Actors;
using Engine.Core.Maths;

namespace Engine.Core.Cutscene;

/// <summary>
/// Plays a <see cref="CutsceneScript"/> against an <see cref="ICutsceneHost"/>.
/// <para>
/// No rendering, no input polling, no timers of its own: the owner calls <see cref="Tick"/> once
/// per fixed step, which is what lets a headless test drive a whole cutscene. Progress lives in
/// <see cref="Cursor"/> objects created on <see cref="Begin"/>, never in the step tree, so one
/// loaded script can be replayed and two runs cannot corrupt each other.
/// </para>
/// <para>
/// Runtime trouble - an actor name that is not in the level, a dialogue file that will not load -
/// is reported through <see cref="Error"/> and ends the step rather than throwing or hanging: a
/// cutscene that half-runs in a shipped level must not take the game down with it. Structural
/// mistakes are already refused by <see cref="CutsceneJson"/> at load time.
/// </para>
/// </summary>
public sealed class CutsceneRunner
{
    /// <summary>
    /// How long a <c>say</c> step waits for the dialogue box to appear before giving up on it. The
    /// box is pushed through a deferred state stack, so it is not visible on the tick the request
    /// is made; this only fires when a host accepts the request and then never shows the box.
    /// </summary>
    private const double SayGraceSeconds = 0.25;

    private readonly ICutsceneHost _host;

    private Cursor? _root;

    public CutsceneRunner(CutsceneScript script, ICutsceneHost host)
    {
        Script = script ?? throw new ArgumentNullException(nameof(script));
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    public CutsceneScript Script { get; }

    /// <summary>True between <see cref="Begin"/> and the tick that completes the last step.</summary>
    public bool Running { get; private set; }

    /// <summary>True once every step has finished (or the run was cancelled).</summary>
    public bool Finished { get; private set; }

    /// <summary>First runtime problem, or null when the run was clean.</summary>
    public string? Error { get; private set; }

    /// <summary>Seconds of simulated time consumed so far.</summary>
    public double Elapsed { get; private set; }

    internal ICutsceneHost Host => _host;

    /// <summary>Rewinds and starts the script. Safe to call on an already-finished script.</summary>
    public void Begin()
    {
        Error = null;
        Elapsed = 0d;
        Finished = false;
        _root = new SequenceCursor(Script.Steps);
        Running = true;
    }

    /// <summary>Advances the running cutscene by one step's worth of seconds.</summary>
    public void Tick(double seconds)
    {
        if (!Running || _root is null)
        {
            return;
        }

        var delta = Math.Max(0d, seconds);
        Elapsed += delta;

        var done = _root.Tick(this, delta);

        // A runtime failure ends the run: continuing past the broken step would play the rest of
        // the scene against a world that no longer matches what was authored.
        if (!done && Error is null)
        {
            return;
        }

        Running = false;
        Finished = true;
    }

    /// <summary>Abandons the run, keeping any <see cref="Error"/> already reported.</summary>
    public void Cancel()
    {
        if (!Running)
        {
            return;
        }

        Running = false;
        Finished = true;
        _root = null;
    }

    /// <summary>Records the first runtime problem of a run. Later problems do not overwrite it.</summary>
    internal void Fail(string message) => Error ??= message;

    internal Cursor CreateCursor(CutsceneStep step) => step switch
    {
        SequenceStep sequence => new SequenceCursor(sequence.Steps),
        ParallelStep parallel => new ParallelCursor(this, parallel.Steps, parallel.Mode),
        MoveActorStep move => new MoveActorCursor(move),
        FaceActorStep face => new ActionCursor(runner => Face(runner, face)),
        PlayAnimationStep animation => new PlayAnimationCursor(animation),
        SayStep say => new SayCursor(say),
        WaitStep wait => new WaitCursor(wait.Seconds),
        CameraPanStep pan => new CameraPanCursor(pan),
        PlaySoundStep sound => new ActionCursor(runner =>
            runner.Host.PlaySound(sound.Sound, sound.Volume, sound.Pitch, sound.Pan)),
        PlayMusicStep music => new ActionCursor(runner =>
        {
            if (!runner.Host.PlayMusic(music.Track, music.FadeSeconds))
            {
                runner.Fail($"music '{music.Track.Id}' could not be played");
            }
        }),
        StopMusicStep stop => new ActionCursor(runner => runner.Host.StopMusic(stop.FadeSeconds)),
        SetFlagStep flag => new ActionCursor(runner => runner.Host.SetFlag(flag.Flag, flag.Value)),
        _ => throw new InvalidOperationException($"Unknown cutscene step {step.GetType().Name}."),
    };

    private static void Face(CutsceneRunner runner, FaceActorStep step)
    {
        var actor = runner.Host.FindActor(step.Actor);

        if (actor is null)
        {
            runner.Fail($"cutscene actor '{step.Actor}' was not found");
            return;
        }

        actor.Facing = step.Facing;
    }

    /// <summary>A running node of the tree. <see cref="Tick"/> returns true when it is finished.</summary>
    internal abstract class Cursor
    {
        public abstract bool Tick(CutsceneRunner runner, double seconds);
    }

    /// <summary>Walks a step list in order. A step that finishes instantly does not consume time.</summary>
    private sealed class SequenceCursor : Cursor
    {
        private readonly IReadOnlyList<CutsceneStep> _steps;

        private Cursor? _current;
        private int _index;

        public SequenceCursor(IReadOnlyList<CutsceneStep> steps) => _steps = steps;

        public override bool Tick(CutsceneRunner runner, double seconds)
        {
            while (_index < _steps.Count && runner.Error is null)
            {
                _current ??= runner.CreateCursor(_steps[_index]);

                if (!_current.Tick(runner, seconds))
                {
                    return false;
                }

                _current = null;
                _index++;
            }

            if (runner.Error is not null)
            {
                return true;
            }

            return true;
        }
    }

    /// <summary>
    /// Starts every child on the same tick and gives each the same delta, which is what makes two
    /// walkers and a camera pan share one span of time.
    /// </summary>
    private sealed class ParallelCursor : Cursor
    {
        private readonly ParallelMode _mode;
        private readonly List<Cursor> _running = new();

        public ParallelCursor(CutsceneRunner runner, IReadOnlyList<CutsceneStep> steps, ParallelMode mode)
        {
            _mode = mode;

            foreach (var step in steps)
            {
                _running.Add(runner.CreateCursor(step));
            }
        }

        public override bool Tick(CutsceneRunner runner, double seconds)
        {
            // Backwards so finishing children can be removed during the same pass.
            for (var i = _running.Count - 1; i >= 0; i--)
            {
                if (!_running[i].Tick(runner, seconds))
                {
                    continue;
                }

                _running.RemoveAt(i);

                if (_mode == ParallelMode.Any)
                {
                    _running.Clear();
                    return true;
                }
            }

            return _running.Count == 0 || runner.Error is not null;
        }
    }

    /// <summary>A step whose whole effect is one instant call.</summary>
    private sealed class ActionCursor : Cursor
    {
        private readonly Action<CutsceneRunner> _action;
        private bool _done;

        public ActionCursor(Action<CutsceneRunner> action) => _action = action;

        public override bool Tick(CutsceneRunner runner, double seconds)
        {
            if (!_done)
            {
                _done = true;
                _action(runner);
            }

            return true;
        }
    }

    private sealed class WaitCursor : Cursor
    {
        private readonly double _seconds;

        private double _elapsed;

        public WaitCursor(double seconds) => _seconds = Math.Max(0d, seconds);

        public override bool Tick(CutsceneRunner runner, double seconds)
        {
            _elapsed += Math.Max(0d, seconds);
            return _elapsed >= _seconds;
        }
    }

    /// <summary>Straight-line walk to the centre of a cell, facing the way it travels.</summary>
    private sealed class MoveActorCursor : Cursor
    {
        private readonly MoveActorStep _step;

        private Actor? _actor;
        private Vec2 _start;
        private Vec2 _target;
        private double _duration;
        private double _elapsed;
        private bool _started;

        public MoveActorCursor(MoveActorStep step) => _step = step;

        public override bool Tick(CutsceneRunner runner, double seconds)
        {
            if (!_started)
            {
                _started = true;

                _actor = runner.Host.FindActor(_step.Actor);

                if (_actor is null)
                {
                    runner.Fail($"cutscene actor '{_step.Actor}' was not found");
                    return true;
                }

                _target = _step.To.ToWorldCenter(runner.Host.TileSize);
                _start = _actor.Position;

                var speed = _step.Speed <= 0f ? CutsceneDefaults.MoveSpeed : _step.Speed;
                var distance = (_target - _start).Length;
                _duration = distance / speed;

                if (_duration <= 0d)
                {
                    _actor.Position = _target;
                    _actor.State = "idle";
                    return true;
                }

                _actor.State = "walk";
                _actor.Facing = FacingExtensions.FromDelta(_target - _start);
            }

            _elapsed += Math.Max(0d, seconds);

            var t = (float)Math.Min(1d, _elapsed / _duration);
            _actor!.Position = Vec2.Lerp(_start, _target, t);

            if (t < 1f)
            {
                return false;
            }

            _actor.Position = _target;
            _actor.State = "idle";
            return true;
        }
    }

    private sealed class PlayAnimationCursor : Cursor
    {
        private readonly PlayAnimationStep _step;

        private Actor? _actor;
        private string _previous = "idle";
        private double _elapsed;
        private bool _started;

        public PlayAnimationCursor(PlayAnimationStep step) => _step = step;

        public override bool Tick(CutsceneRunner runner, double seconds)
        {
            if (!_started)
            {
                _started = true;

                _actor = runner.Host.FindActor(_step.Actor);

                if (_actor is null)
                {
                    runner.Fail($"cutscene actor '{_step.Actor}' was not found");
                    return true;
                }

                _previous = _actor.State;
                _actor.State = _step.State;

                if (_step.Seconds <= 0f)
                {
                    return true;
                }
            }

            _elapsed += Math.Max(0d, seconds);

            if (_elapsed < _step.Seconds)
            {
                return false;
            }

            _actor!.State = _previous;
            return true;
        }
    }

    /// <summary>Opens the dialogue box, then holds the cutscene until that box is dismissed.</summary>
    private sealed class SayCursor : Cursor
    {
        private readonly SayStep _step;

        private int _baseline;
        private bool _requested;
        private bool _seenOpen;
        private double _grace;

        public SayCursor(SayStep step) => _step = step;

        public override bool Tick(CutsceneRunner runner, double seconds)
        {
            if (!_requested)
            {
                _requested = true;
                _baseline = runner.Host.DialogueCompletions;

                if (!runner.Host.TrySay(_step.Dialogue, _step.Node))
                {
                    runner.Fail($"dialogue '{_step.Dialogue}' could not be opened");
                    return true;
                }

                // The box arrives through a deferred push, so the earliest honest completion check
                // is the next tick - which is also why a quick dismissal cannot be missed.
                return false;
            }

            if (runner.Host.DialogueCompletions > _baseline)
            {
                return true;
            }

            if (runner.Host.IsDialogueOpen)
            {
                _seenOpen = true;
                return false;
            }

            // Open a moment ago and now gone: the line was answered even if the host did not count it.
            if (_seenOpen)
            {
                return true;
            }

            // Accepted but never shown: give up rather than hold the whole cutscene hostage. The
            // clock starts on the tick after the request, so the push has had one flush to land.
            _grace += Math.Max(0d, seconds);
            return _grace >= SayGraceSeconds;
        }
    }

    private sealed class CameraPanCursor : Cursor
    {
        private readonly CameraPanStep _step;

        private Vec2 _start;
        private Vec2 _target;
        private double _duration;
        private double _elapsed;
        private bool _started;

        public CameraPanCursor(CameraPanStep step) => _step = step;

        public override bool Tick(CutsceneRunner runner, double seconds)
        {
            if (!_started)
            {
                _started = true;
                _start = runner.Host.CameraPosition;
                _target = _step.To.ToWorldCenter(runner.Host.TileSize);
                _duration = Math.Max(0d, _step.Seconds);
            }

            _elapsed += Math.Max(0d, seconds);

            var t = _duration <= 0d ? 1f : (float)Math.Min(1d, _elapsed / _duration);
            runner.Host.CameraPosition = Vec2.Lerp(_start, _target, t);
            return t >= 1f;
        }
    }
}
