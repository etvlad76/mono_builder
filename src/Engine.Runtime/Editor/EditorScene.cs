using Engine.Core.Actors;
using Engine.Core.Audio;
using Engine.Core.Input;
using Engine.Core.Maths;
using Engine.Core.Skin;
using Engine.Core.States;
using Engine.Core.Time;
using Engine.Core.World;
using Engine.Runtime.Graphics;
using Engine.Runtime.Scenes;
using Microsoft.Xna.Framework;

namespace Engine.Runtime.Editor;

/// <summary>
/// Editor Mode: a frozen world with a palette, an inspector, and a camera you can pan and zoom.
/// <para>
/// The level itself lives in <see cref="EditorSession"/>, so this scene is disposable - F5 swaps
/// it for a playtest and swaps it back with the document untouched.
/// </para>
/// <para>
/// All UI is immediate mode: the layout rects are computed once per frame and used for both
/// drawing and hit-testing, so there are no widget objects and no focus bookkeeping beyond the
/// one inspector field being edited.
/// </para>
/// </summary>
public sealed class EditorScene : GameState, IDrawableState, IScreenDrawableState
{
    private const float PanSpeed = 340f;
    private const string Hints = "F1 PLAY  F5 PLAY  CTRL+S SAVE  MMB PAN  WHEEL ZOOM  LMB PAINT  RMB ERASE";

    private static readonly float[] ZoomSteps = { 0.5f, 1f, 2f, 3f, 4f };

    private readonly EditorSession _session;
    private readonly StateStack _stack;
    private readonly IInputSource _input;
    private readonly AudioDirector? _audio;
    private readonly EditorPalette _palette = new();
    private readonly EditorInspector _inspector = new();

    private ActorId? _selected;
    private GridPos? _hover;
    private Vec2 _lastPointer;
    private bool _hasPointer;
    private bool _draggingActor;

    public EditorScene(EditorSession session, StateStack stack, IInputSource input, AudioDirector? audio = null)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _stack = stack ?? throw new ArgumentNullException(nameof(stack));
        _input = input ?? throw new ArgumentNullException(nameof(input));
        _audio = audio;
    }

    public Camera2D Camera => _session.Camera;

    public override bool BlocksUpdateBelow => true;

    public override bool BlocksInputBelow => true;

    public Actor? SelectedActor =>
        _selected is { } id && _session.Level.Actors.TryGet(id, out var actor) ? actor : null;

    public override void Update(in FrameTime time)
    {
        var input = _input.Current;
        var viewport = _session.Viewport;
        var layout = EditorLayout.For((int)viewport.X, (int)viewport.Y);
        var pointer = input.Pointer;

        if (_selected is { } stale && !_session.Level.Actors.TryGet(stale, out _))
        {
            _selected = null;
        }

        // A focused text field owns the keyboard, so typing never leaks into the world.
        if (_inspector.Focus != InspectorField.None)
        {
            if (input.TypedText.Length > 0)
            {
                _inspector.Type(input.TypedText);
            }

            if (input.WasPressed(InputButton.Backspace))
            {
                _inspector.Backspace();
            }

            if (input.WasPressed(InputButton.Submit) || input.WasPressed(InputButton.Cycle))
            {
                CommitField();
            }
            else if (input.WasPressed(InputButton.Escape))
            {
                _inspector.Cancel();
            }
        }

        // F1 and F5 both hand the session to the playtest; the playtest hands it back.
        if (input.WasPressed(InputButton.EditorToggle) || input.WasPressed(InputButton.Playtest))
        {
            _stack.Replace(new PlaytestScene(_session, _stack, _input, _audio));
            return;
        }

        if (input.WasPressed(InputButton.Save))
        {
            _session.Save();
        }

        // In a focused text field W/A/S/D are letters, so the map must not pan while typing.
        UpdateCamera(input, pointer, viewport, time, _inspector.Focus == InspectorField.None);

        _hover = layout.IsWorld(pointer.Position)
            ? _session.Level.Map.CellAt(_session.Camera.ScreenToWorld(pointer.Position, viewport))
            : null;

        var wasEditing = _inspector.Focus != InspectorField.None;

        if (pointer.LeftPressed && !TryChromeClick(layout, pointer.Position) && wasEditing)
        {
            // Clicking away from an open field keeps the edit instead of discarding it.
            CommitField();
        }

        if (_hover is { } cell && !(wasEditing && pointer.LeftPressed))
        {
            Interact(cell, input);
        }
    }

    public void Draw(SpriteRenderer renderer, float alpha)
    {
        var map = _session.Level.Map;

        for (var layer = 0; layer < map.Layers.Count; layer++)
        {
            renderer.DrawMap(map, layer);
        }

        foreach (var actor in ActorDrawOrder.ForDrawing(_session.Level.Actors.Active))
        {
            renderer.DrawActor(actor, alpha);
        }

        if (_hover is { } hover)
        {
            renderer.DrawOutline(CellRect(hover, map), new Color(246, 202, 94, 220));
        }

        if (SelectedActor is { } selected)
        {
            renderer.DrawOutline(CellRect(map.CellAt(selected.Position), map), new Color(120, 220, 255));
        }

        // Trigger zones are invisible in play, so they are outlined here: an authored zone must
        // never be a thing you cannot see while authoring it.
        foreach (var actor in _session.Level.Actors.Active)
        {
            if (actor.Trigger is { } zone && !string.IsNullOrEmpty(zone.CutsceneId))
            {
                renderer.DrawOutline(zone.Bounds(actor.Position, map.TileSize), new Color(246, 202, 94, 130));
            }
        }
    }

    public void DrawScreen(SpriteRenderer renderer)
    {
        var layout = EditorLayout.For(renderer.ViewWidth, renderer.ViewHeight);
        var status = BuildStatus();

        EditorOverlay.DrawChrome(renderer, layout, status, Hints);
        EditorOverlay.DrawPalette(renderer, layout, _palette);
        EditorOverlay.DrawInspector(renderer, layout, _inspector, SelectedActor);
    }

    private string BuildStatus()
    {
        var map = _session.Level.Map;
        var dirty = _session.Dirty ? " *" : string.Empty;
        var cell = _hover is { } hover ? hover.ToString() : "--";

        return $"{_palette.Current.Label.ToUpperInvariant()}  CELL {cell}  Z{_session.Camera.Zoom:0.##}  " +
               $"{_session.Level.Actors.Count}A  {map.Width}X{map.Height}{dirty}  |  {_session.Status}";
    }

    private void UpdateCamera(in InputSnapshot input, PointerState pointer, Vec2 viewport, in FrameTime time, bool allowKeyboardPan)
    {
        if (pointer.MiddleHeld && _hasPointer)
        {
            var delta = pointer.Position - _lastPointer;
            _session.Camera = _session.Camera.Moved(-delta / _session.Camera.Zoom);
        }

        if (pointer.WheelDelta != 0f)
        {
            var zoom = NextZoom(_session.Camera.Zoom, pointer.WheelDelta > 0f ? 1 : -1);
            _session.Camera = _session.Camera.ZoomedAt(zoom, pointer.Position, viewport);
        }

        if (allowKeyboardPan && !input.MoveAxis.IsZero)
        {
            _session.Camera = _session.Camera.Moved(input.MoveAxis * (PanSpeed * time.Delta));
        }

        _lastPointer = pointer.Position;
        _hasPointer = true;
    }

    /// <summary>Steps through the zoom ladder so tiles stay pixel-aligned.</summary>
    private static float NextZoom(float current, int direction)
    {
        var nearest = 0;
        var best = float.MaxValue;

        for (var i = 0; i < ZoomSteps.Length; i++)
        {
            var distance = MathF.Abs(ZoomSteps[i] - current);
            if (distance < best)
            {
                best = distance;
                nearest = i;
            }
        }

        return ZoomSteps[Math.Clamp(nearest + direction, 0, ZoomSteps.Length - 1)];
    }

    /// <summary>Palette and inspector clicks. Returns true when the click landed on chrome.</summary>
    private bool TryChromeClick(EditorLayout layout, Vec2 point)
    {
        foreach (var row in _palette.LayoutRows(layout.Palette))
        {
            if (row.ItemIndex >= 0 && row.Bounds.Contains(point))
            {
                _palette.Select(row.ItemIndex);
                return true;
            }
        }

        if (SelectedActor is not { } actor)
        {
            return layout.Inspector.Contains(point) || layout.Palette.Contains(point);
        }

        foreach (var row in _inspector.Layout(layout.Inspector, actor))
        {
            if (!row.Bounds.Contains(point))
            {
                continue;
            }

            switch (row.Field)
            {
                case InspectorField.Delete:
                    _session.Level.Actors.Despawn(actor.Id);
                    _selected = null;
                    _session.Touch();
                    break;

                case InspectorField.Facing:
                    actor.Facing = FacingExtensions.FromSkinRow((actor.Facing.ToSkinRow() + 1) % 4);
                    _session.Touch();
                    break;

                case InspectorField.Layer:
                    actor.Layer = (actor.Layer + 1) % 4;
                    _session.Touch();
                    break;

                case InspectorField.Once:
                    if (actor.Trigger is { } zone)
                    {
                        actor.Trigger = zone with { Once = !zone.Once };
                        _session.Touch();
                    }

                    break;

                case InspectorField.TypeId:
                case InspectorField.None:
                    break;

                default:
                    _inspector.Begin(row.Field, Value(actor, row.Field));
                    break;
            }

            return true;
        }

        return layout.Inspector.Contains(point) || layout.Palette.Contains(point);
    }

    private void Interact(GridPos cell, in InputSnapshot input)
    {
        var pointer = input.Pointer;
        var item = _palette.Current;

        if (pointer.LeftHeld)
        {
            switch (item.Tool)
            {
                case EditorTool.Paint:
                    Paint(cell, item.Layer, item.Tile);
                    break;

                case EditorTool.Actor:
                    if (pointer.LeftPressed)
                    {
                        PlaceActor(cell, item);
                    }

                    break;

                case EditorTool.Select:
                    if (pointer.LeftPressed)
                    {
                        _selected = ActorAt(cell)?.Id;
                        _draggingActor = _selected is not null;
                    }
                    else if (_draggingActor)
                    {
                        DragTo(cell);
                    }

                    break;
            }
        }

        if (pointer.RightHeld)
        {
            if (item.Tool == EditorTool.Paint)
            {
                Paint(cell, item.Layer, TileId.Empty);
            }
            else
            {
                DeleteActorAt(cell);
            }
        }
    }

    private void Paint(GridPos cell, int layer, TileId tile)
    {
        var map = _session.Level.Map;

        if (!map.InBounds(cell))
        {
            return;
        }

        if (layer < 0 || layer >= map.Layers.Count)
        {
            // A stamp can outlive the layers of a hand-edited level; say so rather than
            // swallowing the click.
            _session.Note($"paint layer {layer} does not exist");
            return;
        }

        if (map.GetTile(cell, layer) == tile)
        {
            return;
        }

        map.SetTile(cell.X, cell.Y, tile, layer);
        _session.Touch();
    }

    private void PlaceActor(GridPos cell, PaletteItem item)
    {
        var map = _session.Level.Map;

        if (!map.InBounds(cell))
        {
            return;
        }

        var actor = _session.Level.Actors.Spawn(
            new ActorSpawn(item.TypeId, map.CellCenter(cell), Facing.Down, "idle", item.SkinId, 0, NextName(item.TypeId)));

        _selected = actor.Id;
        _session.Touch();
    }

    /// <summary>First free <c>type_NN</c>, so every actor gets an addressable name on placement.</summary>
    private string NextName(string typeId)
    {
        var taken = _session.Level.Actors.All.Select(actor => actor.Name).ToHashSet(StringComparer.Ordinal);
        var index = 1;

        while (true)
        {
            var candidate = $"{typeId}_{index++:00}";
            if (taken.Add(candidate))
            {
                return candidate;
            }
        }
    }

    private Actor? ActorAt(GridPos cell)
    {
        var map = _session.Level.Map;

        return ActorDrawOrder.ForPicking(_session.Level.Actors.Active)
            .FirstOrDefault(actor => map.CellAt(actor.Position) == cell);
    }

    private void DragTo(GridPos cell)
    {
        if (_selected is not { } id || !_session.Level.Actors.TryGet(id, out var actor))
        {
            _draggingActor = false;
            return;
        }

        var target = _session.Level.Map.CellCenter(cell);
        if (actor.Position != target)
        {
            actor.Teleport(target);
            _session.Touch();
        }
    }

    private void DeleteActorAt(GridPos cell)
    {
        if (ActorAt(cell) is not { } actor)
        {
            return;
        }

        _session.Level.Actors.Despawn(actor.Id);
        if (_selected == actor.Id)
        {
            _selected = null;
        }

        _session.Touch();
    }

    private void CommitField()
    {
        if (SelectedActor is not { } actor)
        {
            _inspector.Cancel();
            return;
        }

        if (_inspector.Commit(actor, _session.SkinExists, EditorSession.DialogueExists, EditorSession.CutsceneExists))
        {
            _session.Touch();
        }
        else if (_inspector.Error is { } error)
        {
            _session.Note(error);
        }

        _inspector.Cancel();
    }

    private static string Value(Actor actor, InspectorField field) => field switch
    {
        InspectorField.Name => actor.Name,
        InspectorField.SkinId => actor.SkinId,
        InspectorField.Dialogue => actor.DialogueId,
        InspectorField.Cutscene => actor.Trigger?.CutsceneId ?? string.Empty,
        InspectorField.State => actor.State,
        _ => string.Empty,
    };

    private static Rect CellRect(GridPos cell, TileMap map) =>
        new(cell.X * map.TileSize, cell.Y * map.TileSize, map.TileSize, map.TileSize);
}
