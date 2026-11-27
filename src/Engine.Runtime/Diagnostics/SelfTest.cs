using Engine.Core.Actors;
using Engine.Core.Animation;
using Engine.Core.Assets;
using Engine.Core.Audio;
using Engine.Core.Cutscene;
using Engine.Core.Dialogue;
using Engine.Core.Maths;
using Engine.Core.Serialization;
using Engine.Core.Skin;
using Engine.Core.States;
using Engine.Core.Time;
using Engine.Core.Ui;
using Engine.Core.World;
using Engine.Runtime.Editor;

namespace Engine.Runtime.Diagnostics;

/// <summary>
/// Headless checks for Engine.Core. Runs without creating a window or a graphics device,
/// which is only possible because the core has no MonoGame dependency.
/// </summary>
public static class SelfTest
{
    private static readonly List<string> Failures = new();
    private static int _passed;

    public static int Run()
    {
        Failures.Clear();
        _passed = 0;

        Console.WriteLine("Engine.Core self test");
        Console.WriteLine("---------------------");

        Run("state stack: deferred push, enter, update order", StateStackDeferredPushAndOrder);
        Run("state stack: BlocksUpdateBelow stops lower states", StateStackBlocksUpdate);
        Run("state stack: BlocksInputBelow limits input chain", StateStackBlocksInput);
        Run("state stack: BlocksDrawBelow hides lower states", StateStackBlocksDraw);
        Run("state stack: pop and replace call Exit/Enter", StateStackPopAndReplace);
        Run("fixed clock: step count, alpha, catch-up limit", ClockStepsAndAlpha);
        Run("fixed clock: tick count is frame-rate independent", ClockFrameRateIndependence);
        Run("asset cache: loads once, preloads, evicts, retries failures", AssetCacheBehaviour);
        Run("asset cache: disposable values are released", AssetCacheDisposesValues);
        Run("interpolation: samples between steps", InterpolationSampling);
        Run("facing: delta mapping and skin rows", FacingMapping);
        Run("tile map: solidity, bounds, cell conversion", TileMapBehaviour);
        Run("actor registry: ids, fields, queries, despawn", ActorRegistryBehaviour);
        Run("actors: draw order sorts by layer then Y", ActorDrawOrderBehaviour);
        Run("level json: indented round trip", LevelJsonRoundTrip);
        Run("skin template: frame rects and per-clip clamping", SkinTemplateContract);
        Run("skin assets: png header sizes drive conformance", PngHeaderContract);
        Run("procedural skins: conforming and fully authored", ProceduralSkinsConform);
        Run("palettes: deterministic per seed", PalettesAreDeterministic);
        Run("animation: walk advances by distance", AnimationDistanceDriver);
        Run("animation: interact advances by simulation ticks", AnimationTickDriver);
        Run("animation: teleport is not movement", AnimationIgnoresTeleport);
        Run("camera: screen/world round trip and zoom anchor", CameraBehaviour);
        Run("editor: save and reload a level through disk", EditorSaveRoundTrip);
        Run("editor: palette rows stay inside the panel", PaletteLayoutBehaviour);
        Run("editor: playtest clone is an independent copy", PlaytestCloneIsIndependent);
        Run("editor: failed load falls back and keeps a backup", LoadFailureKeepsBackup);
        Run("editor: inspector refuses empty names and unknown skins", EditorInspectorValidation);
        Run("dialogue json: nodes, speakers, choices and effects", DialogueJsonParses);
        Run("dialogue json: dangling targets are rejected", DialogueJsonRejectsDanglingTargets);
        Run("dialogue runner: typewriter, gates, effects, end", DialogueRunnerPlaysThrough);
        Run("ui layout: anchors, stacking and stretching", UiLayoutAnchorsAndStacks);
        Run("ui layout: rows are selectable", UiRowsAreSelectable);
        Run("text layout: wraps words and reveals characters", TextLayoutWrapsAndReveals);
        Run("level json: actors carry a dialogue id", ActorDialogueRoundTrip);
        Run("level json: a music block round trips and defaults are tolerant", LevelMusicRoundTrip);
        Run("music clock: beats, bars and phase", MusicClockBeatsAndBars);
        Run("music clock: beat events fire in order", MusicClockFiresBeatEvents);
        Run("music clock: loops wrap position but not the beat count", MusicClockLoops);
        Run("music clock: an offset holds beat 0 during the lead-in", MusicClockOffset);
        Run("music: crossfade ramps both voices and retires the old one", MusicCrossfades);
        Run("music: stop fades out and silences the voice", MusicStopFades);
        Run("sfx pool: cooldown and voice stealing", SfxPoolCooldownAndStealing);
        Run("sfx pool: finished voices are reclaimed and reused", SfxPoolReclaimsFinishedVoices);
        Run("audio mix: gains clamp and mutes silence a bus", AudioMixClampsAndMutes);
        Run("procedural audio: wav header and beat grid", ProceduralAudioGrid);
        Run("audio director: beat, bar and scheduled callbacks", AudioDirectorBeatEvents);
        Run("cutscene json: steps, defaults and nesting", CutsceneJsonParses);
        Run("cutscene json: structural mistakes are loud", CutsceneJsonRejectsMistakes);
        Run("cutscene runner: steps run in authored order", CutsceneRunsInOrder);
        Run("cutscene runner: parallel steps overlap and end with the slowest", CutsceneParallelOverlaps);
        Run("cutscene runner: any-mode ends at the first child", CutsceneParallelAnyMode);
        Run("cutscene runner: say blocks until the dialogue closes", CutsceneSayWaitsForDialogue);
        Run("cutscene runner: move walks to the cell centre and faces", CutsceneMoveActorWalks);
        Run("cutscene runner: camera pan lands on the cell", CutsceneCameraPan);
        Run("cutscene runner: a missing actor is reported, not hung", CutsceneMissingActorFails);
        Run("cutscene runner: replaying starts from the first step", CutsceneReplaysFromStart);
        Run("cutscene json: the shipped demo cutscene loads", DemoCutsceneLoads);
        Run("level json: a trigger block round trips", LevelTriggerRoundTrip);
        Run("editor: cutscene ids resolve and refuse paths", EditorCutsceneValidation);
        Run("cutscene triggers: a zone fires once per entry", TriggerZoneFiresOncePerEntry);
        Run("level json: the shipped level carries its trigger", ShippedLevelCarriesTrigger);

        Console.WriteLine("---------------------");
        Console.WriteLine($"{_passed} passed, {Failures.Count} failed");

        if (Failures.Count == 0)
        {
            return 0;
        }

        foreach (var failure in Failures)
        {
            Console.WriteLine($"  failed: {failure}");
        }

        return 1;
    }

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            _passed++;
            Console.WriteLine($"  PASS  {name}");
        }
        catch (Exception ex)
        {
            Failures.Add(name);
            Console.WriteLine($"  FAIL  {name}");
            Console.WriteLine($"        {ex.Message}");
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void StateStackDeferredPushAndOrder()
    {
        var log = new List<string>();
        var stack = new StateStack();

        stack.Push(new LogState("a", log));
        stack.ApplyPending();

        stack.Push(new LogState("b", log));
        Check(stack.Count == 1, "push must not apply before the flush point");

        var updated = stack.Update(FrameTime.Zero);
        Check(updated == 2, $"expected 2 states updated, got {updated}");
        Check(log.SequenceEqual(new[] { "a:enter", "b:enter", "b:update", "a:update" }), $"unexpected order: {string.Join(",", log)}");
        Check(stack.Top is LogState top && top.Name == "b", "top state should be b");
    }

    private static void StateStackBlocksUpdate()
    {
        var log = new List<string>();
        var stack = new StateStack();

        stack.Push(new LogState("gameplay", log));
        stack.Push(new LogState("pause", log, blocksUpdate: true));
        stack.ApplyPending();
        log.Clear();

        var updated = stack.Update(FrameTime.Zero);
        Check(updated == 1, $"expected only the pause layer to update, got {updated}");
        Check(log.Count == 1 && log[0] == "pause:update", $"unexpected updates: {string.Join(",", log)}");
    }

    private static void StateStackBlocksInput()
    {
        var log = new List<string>();
        var stack = new StateStack();

        var gameplay = new LogState("gameplay", log);
        var dialogue = new LogState("dialogue", log, blocksInput: true);

        stack.Push(gameplay);
        stack.Push(dialogue);
        stack.ApplyPending();

        var chain = stack.BuildInputChain();
        Check(chain.Count == 1 && ReferenceEquals(chain[0], dialogue), "a dialogue box must stop input reaching gameplay");

        stack.Pop();
        stack.ApplyPending();
        chain = stack.BuildInputChain();
        Check(chain.Count == 1 && ReferenceEquals(chain[0], gameplay), "gameplay should receive input once the overlay is gone");
    }

    private static void StateStackBlocksDraw()
    {
        var log = new List<string>();
        var stack = new StateStack();

        var gameplay = new LogState("gameplay", log);
        var editor = new LogState("editor", log, blocksDraw: true);

        stack.Push(gameplay);
        stack.ApplyPending();
        Check(stack.BuildDrawChain().Count == 1, "gameplay draws on its own");

        stack.Push(editor);
        stack.ApplyPending();

        var chain = stack.BuildDrawChain();
        Check(chain.Count == 1 && ReferenceEquals(chain[0], editor), "a full-screen editor must hide the layers below it");

        stack.Pop();
        stack.ApplyPending();

        stack.Push(new LogState("dialogue", log));
        stack.ApplyPending();
        chain = stack.BuildDrawChain();
        Check(chain.Count == 2, "a non-blocking overlay draws on top of gameplay");
        Check(ReferenceEquals(chain[0], gameplay), "draw order is bottom-up");
    }

    private static void StateStackPopAndReplace()
    {
        var log = new List<string>();
        var stack = new StateStack();

        stack.Push(new LogState("x", log));
        stack.ApplyPending();
        stack.Replace(new LogState("y", log));
        stack.ApplyPending();

        Check(stack.Count == 1 && stack.Top is LogState top && top.Name == "y", "replace should leave exactly the new state");
        Check(log.SequenceEqual(new[] { "x:enter", "x:exit", "y:enter" }), $"unexpected replace log: {string.Join(",", log)}");

        stack.Pop();
        stack.ApplyPending();
        Check(stack.IsEmpty, "pop should empty the stack");
        Check(log[^1] == "y:exit", "pop should call Exit on the removed state");

        stack.Pop();
        stack.ApplyPending();
        Check(stack.IsEmpty, "popping an empty stack must be a no-op");
    }

    private static void ClockStepsAndAlpha()
    {
        // Room for a full half second in one call, so this measures the accumulator, not the stall clamp.
        var clock = new FixedStepClock(maxStepsPerFrame: 60, maxFrameSeconds: 1d);
        var steps = clock.Advance(0.5d, _ => { });

        Check(steps == 30, $"0.5s at 1/60 should be 30 steps, got {steps}");
        Check(clock.Tick == 30, $"tick should be 30, got {clock.Tick}");
        Check(clock.Alpha >= 0d && clock.Alpha < 1d, $"alpha out of range: {clock.Alpha}");

        var noStep = new FixedStepClock();
        Check(noStep.Advance(0.001d, _ => { }) == 0, "a short frame should run no steps");
        Check(noStep.Alpha > 0d, "alpha should carry the partial step");

        var clamped = new FixedStepClock();
        var ran = clamped.Advance(5.0d, _ => { });
        Check(ran == FixedStepClock.DefaultMaxStepsPerFrame, $"catch-up must clamp to {FixedStepClock.DefaultMaxStepsPerFrame} steps, got {ran}");
        Check(clamped.Alpha < 1d, "alpha must stay below 1 after clamping");

        var timeSensitive = new FixedStepClock();
        var deltas = new List<double>();
        timeSensitive.Advance(0.1d, time => deltas.Add(time.DeltaSeconds));
        Check(deltas.All(delta => Math.Abs(delta - FixedStepClock.DefaultStepSeconds) < 1e-9), "every step must report the fixed delta");
    }

    private static void ClockFrameRateIndependence()
    {
        var fast = new FixedStepClock();
        var slow = new FixedStepClock();

        for (var i = 0; i < 120; i++)
        {
            fast.Advance(1d / 120d, _ => { });
        }

        for (var i = 0; i < 30; i++)
        {
            slow.Advance(1d / 30d, _ => { });
        }

        Check(Math.Abs(fast.Tick - slow.Tick) <= 1, $"120 Hz and 30 Hz should simulate the same time: {fast.Tick} vs {slow.Tick}");
        Check(fast.Tick >= 59, $"one second should be about 60 steps, got {fast.Tick}");
    }

    private static void AssetCacheBehaviour()
    {
        var loads = 0;
        var cache = new AssetCache<string, string>(key =>
        {
            loads++;
            return $"value:{key}";
        });

        var first = cache.Get("a");
        var second = cache.Get("a");
        Check(loads == 1, $"loader should run once, ran {loads} times");
        Check(first == second && first == "value:a", "cached value should be returned unchanged");

        Check(cache.TryGet("a", out var fetched) && fetched == "value:a", "TryGet should read the cached value");
        Check(!cache.Contains("b") && !cache.TryGet("b", out _), "unknown keys are absent");

        cache.Preload(new[] { "b", "a" });
        Check(loads == 2 && cache.Count == 2, "preload should load only the missing key");

        Check(cache.Unload("a"), "unload should report the removal");
        Check(!cache.Unload("a"), "unloading twice should report false");

        var failing = new AssetCache<string, string>(_ => throw new InvalidOperationException("loader failed"));
        var threw = false;
        try
        {
            failing.Get("x");
        }
        catch (InvalidOperationException)
        {
            threw = true;
        }

        Check(threw, "loader exceptions must surface");
        Check(failing.Count == 0, "a failed load must not be cached");
    }

    private static void AssetCacheDisposesValues()
    {
        var disposed = 0;
        using var cache = new DisposableAssetCache<string, TrackedDisposable>(
            _ => new TrackedDisposable(() => disposed++));

        cache.Get("a");
        cache.Unload("a");
        Check(disposed == 1, $"eviction should dispose the value, disposed {disposed}");

        cache.Get("b");
        cache.Dispose();
        Check(disposed == 2, $"disposing the cache should dispose remaining values, disposed {disposed}");
        Check(cache.Count == 0, "disposed cache should be empty");
    }

    private static void InterpolationSampling()
    {
        var interpolated = new Interpolated2(new Vec2(0f, 0f));
        interpolated.Set(new Vec2(10f, 20f));

        var middle = interpolated.Sample(0.5f);
        Check(MathF.Abs(middle.X - 5f) < 0.001f && MathF.Abs(middle.Y - 10f) < 0.001f, $"midpoint wrong: {middle}");
        Check(interpolated.Sample(0f) == new Vec2(0f, 0f), "alpha 0 should be the previous position");
        Check(interpolated.Sample(1f) == new Vec2(10f, 20f), "alpha 1 should be the current position");
        Check(interpolated.Sample(-1f) == new Vec2(0f, 0f), "alpha is clamped at the low end");
        Check(interpolated.Sample(2f) == new Vec2(10f, 20f), "alpha is clamped at the high end");

        interpolated.Snap(new Vec2(3f, 3f));
        Check(interpolated.Previous == interpolated.Current, "snap should collapse the pair");
    }

    private static void FacingMapping()
    {
        Check(FacingExtensions.FromDelta(new Vec2(1f, 0f)) == Facing.Right, "east is right");
        Check(FacingExtensions.FromDelta(new Vec2(-1f, 0.2f)) == Facing.Left, "dominant axis wins");
        Check(FacingExtensions.FromDelta(new Vec2(0f, 1f)) == Facing.Down, "south is down");
        Check(FacingExtensions.FromDelta(Vec2.Zero) == Facing.Down, "zero delta faces down");

        Check(Facing.Down.ToSkinRow() == 0, "down is skin row 0");
        Check(Facing.Up.ToSkinRow() == 3, "up is skin row 3");
        Check(FacingExtensions.FromSkinRow(3) == Facing.Up, "skin row 3 is up");
        Check(Facing.Left.Opposite() == Facing.Right, "left opposes right");
        Check(Facing.Up.Step() == new GridPos(0, -1), "up steps negative Y");
    }

    private static void TileMapBehaviour()
    {
        var catalog = new TileCatalog()
            .Define(1, "floor")
            .Define(2, "wall", solid: true);

        Check(catalog.IsSolid(new TileId(2)), "wall is solid");
        Check(!catalog.IsSolid(new TileId(1)), "floor is walkable");
        Check(!catalog.IsSolid(TileId.Empty), "empty is walkable");
        Check(!catalog.IsSolid(new TileId(99)), "unknown tiles are walkable");

        var map = new TileMap(10, 8, 16, catalog);
        var floor = map.AddLayer("floor");
        var walls = map.AddLayer("walls");
        floor.Fill(new TileId(1));

        Check(!map.IsSolid(3, 3), "floor alone is walkable");
        walls[3, 3] = new TileId(2);
        Check(map.IsSolid(3, 3), "a wall on any layer blocks the cell");

        Check(map.IsSolid(-1, 0) && map.IsSolid(10, 0) && map.IsSolid(0, 8), "out of bounds counts as solid");
        Check(map.FindLayer("WALLS") is not null, "layer lookup is case insensitive");

        var cell = map.CellAt(new Vec2((16 * 2) + 5f, (16 * 3) + 5f));
        Check(cell == new GridPos(2, 3), $"world to cell wrong: {cell}");
        Check(map.CellCenter(new GridPos(2, 3)) == new Vec2(40f, 56f), "cell centre wrong");
        Check(map.CellAt(map.CellCenter(new GridPos(2, 3))) == new GridPos(2, 3), "cell conversion should round trip");

        var layerCopy = walls.ToArray();
        Check(layerCopy.Length == 80 && layerCopy[(3 * 10) + 3] == new TileId(2), "layer copy is row major");
    }

    private static void ActorRegistryBehaviour()
    {
        var actors = new ActorRegistry();
        var hero = actors.Spawn("player", new Vec2(10f, 20f), Facing.Left, "walk", "skins/template.png");
        var npc = actors.Spawn("npc", new Vec2(60f, 20f));

        Check(actors.Count == 2, "both actors spawned");
        Check(!hero.Id.IsNone && hero.Id != npc.Id, "ids must be unique and non-zero");
        Check(hero.Facing == Facing.Left && hero.State == "walk", "spawn should store facing and state");
        Check(hero.SkinId == "skins/template.png" && npc.SkinId == string.Empty, "skin is optional");

        Check(actors.TryGet(hero.Id, out var found) && ReferenceEquals(found, hero), "lookup by id");
        Check(actors.Find(ActorId.None) is null, "unknown ids resolve to null");
        Check(actors.ByType("player").Count() == 1, "type query");
        Check(actors.InRect(new Rect(0f, 0f, 40f, 40f)).Count() == 1, "area query");
        Check(actors.InRadius(new Vec2(12f, 20f), 5f).Count() == 1, "radius query");

        hero.Position = new Vec2(14f, 20f);
        Check(hero.RenderPosition.Previous == new Vec2(10f, 20f), "previous step position is remembered");
        Check(hero.RenderPosition.Current == new Vec2(14f, 20f), "current step position is tracked");
        Check(MathF.Abs(hero.RenderPosition.Sample(0.5f).X - 12f) < 0.001f, "render position interpolates");

        hero.Teleport(new Vec2(0f, 0f));
        Check(hero.RenderPosition.Previous == Vec2.Zero, "teleport collapses interpolation");

        Check(actors.Despawn(npc.Id), "despawn removes the actor");
        Check(!actors.TryGet(npc.Id, out _), "despawned ids stop resolving");

        var reused = actors.Spawn("npc", Vec2.Zero);
        Check(reused.Id.Value > npc.Id.Value, "ids are never reused");

        hero.Active = false;
        Check(actors.ByType("player").Count() == 0, "inactive actors are excluded from queries");
    }

    private static void LevelJsonRoundTrip()
    {
        var catalog = new TileCatalog()
            .Define(1, "floor")
            .Define(2, "wall", solid: true);

        var map = new TileMap(4, 3, 16, catalog);
        var floor = map.AddLayer("floor");
        floor.Fill(new TileId(1));
        floor[1, 1] = new TileId(2);

        var actors = new ActorRegistry();
        actors.Spawn(new ActorSpawn("player", new Vec2(8f, 24f), Facing.Up, "walk", "skins/template.png", 2, "hero_01"));

        var level = new Level("test-level", map, actors);
        var json = LevelJson.Serialize(level);

        Check(json.Contains('\n'), "level json must be indented and readable");
        Check(json.Contains("\"tileSize\": 16"), $"camelCase properties expected, got: {json[..Math.Min(80, json.Length)]}");

        // One map row per line: a 3-row map is 3 lines of tile values, not 12.
        var tiles = json[json.IndexOf("\"tiles\": [", StringComparison.Ordinal)..];
        tiles = tiles[..tiles.IndexOf(']')];
        var tileRows = tiles.Split('\n').Skip(1).Count(line => line.Trim().Length > 0);
        Check(tileRows == 3, $"tiles should be one row per line, got {tileRows} lines for a 3-row map");

        var loaded = LevelJson.Deserialize(json, catalog);
        Check(loaded.Name == "test-level", "name round trip");
        Check(loaded.Map.Width == 4 && loaded.Map.Height == 3 && loaded.Map.TileSize == 16, "dimensions round trip");
        Check(loaded.Map.Layers.Count == 1, "layer count round trip");
        Check(loaded.Map.GetLayer(0)[1, 1] == new TileId(2), "tile values round trip");
        Check(loaded.Map.IsSolid(1, 1), "loaded map keeps solidity");
        Check(loaded.Actors.Count == 1, "actor count round trip");

        var actor = loaded.Actors.All.First();
        Check(actor.TypeId == "player" && actor.State == "walk", "actor type and state round trip");
        Check(actor.Facing == Facing.Up, "facing round trip");
        Check(actor.SkinId == "skins/template.png", "skin round trip");
        Check(actor.Name == "hero_01", $"authored name round trip, got '{actor.Name}'");
        Check(actor.Layer == 2, $"layer round trip, got {actor.Layer}");
        Check(MathF.Abs(actor.Position.X - 8f) < 0.001f && MathF.Abs(actor.Position.Y - 24f) < 0.001f, "position round trip");

        // Levels written by the previous flat-array layout must still open.
        var legacy = """
            { "name": "legacy", "width": 2, "height": 2, "tileSize": 16,
              "layers": [ { "name": "floor", "visible": true, "tiles": [1, 2, 2, 1] } ],
              "actors": [ { "name": "hero", "typeId": "player", "x": 8, "y": 8 } ] }
            """;
        var legacyLevel = LevelJson.Deserialize(legacy, catalog);
        Check(legacyLevel.Map.GetTile(0, 0) == new TileId(1) && legacyLevel.Map.GetTile(1, 0) == new TileId(2), "flat tile arrays still load");
        Check(legacyLevel.Actors.Count == 1 && legacyLevel.Actors.All.First().Name == "hero", "a minimal actor still loads");
    }

    private static void SkinTemplateContract()
    {
        Check(SkinTemplate.Conforms(SkinTemplate.Width, SkinTemplate.Height), "the template must conform to itself");
        Check(!SkinTemplate.Conforms(64, 64), "the old 64x64 sheet must be rejected");
        Check(!SkinTemplate.Conforms(SkinTemplate.Width, SkinTemplate.Height + 1), "height must match exactly");
        Check(SkinTemplate.Width == 256 && SkinTemplate.Height == 64, $"template should be 256x64, got {SkinTemplate.Width}x{SkinTemplate.Height}");

        var idle = SkinTemplate.FrameRect(Facing.Down, SkinClip.Idle, 0);
        Check(idle.X == 0 && idle.Y == 0, $"idle/down frame 0 is the top-left cell, got ({idle.X},{idle.Y})");

        var walk = SkinTemplate.FrameRect(Facing.Up, SkinClip.Walk, 2);
        Check(walk.X == (SkinTemplate.WalkColumn + 2) * SkinTemplate.CellSize, $"walk frame 2 column wrong: {walk.X}");
        Check(walk.Y == 3 * SkinTemplate.CellSize, $"up row wrong: {walk.Y}");
        Check(walk.Width == SkinTemplate.CellSize && walk.Height == SkinTemplate.CellSize, "a frame must be exactly one cell");

        var interact = SkinTemplate.FrameRect(Facing.Left, SkinClip.Interact, 3);
        Check(interact.X == (SkinTemplate.InteractColumn + 3) * SkinTemplate.CellSize, $"interact frame 3 column wrong: {interact.X}");
        Check(interact.Y == 1 * SkinTemplate.CellSize, $"left row wrong: {interact.Y}");

        var state = SkinTemplate.FrameRect(Facing.Right, SkinClip.State, 1);
        Check(state.X == (SkinTemplate.StateColumn + 1) * SkinTemplate.CellSize, $"state frame 1 column wrong: {state.X}");
        Check(state.Y == 2 * SkinTemplate.CellSize, $"right row wrong: {state.Y}");

        // Out-of-range frames clamp inside their own clip, so a bad index never samples the
        // neighbouring clip or a reserved column.
        var walkFrames = AnimationClips.Get(SkinClip.Walk).FrameCount;
        var clamped = SkinTemplate.FrameRect(Facing.Down, SkinClip.Walk, 99);
        Check(
            clamped.X == (SkinTemplate.WalkColumn + walkFrames - 1) * SkinTemplate.CellSize,
            $"a high walk frame must clamp to walk's last column, got column {clamped.X / SkinTemplate.CellSize}");

        var clampedLow = SkinTemplate.FrameRect(Facing.Down, SkinClip.Walk, -4);
        Check(
            clampedLow.X == SkinTemplate.WalkColumn * SkinTemplate.CellSize,
            $"a negative frame must clamp to the clip's first column, got column {clampedLow.X / SkinTemplate.CellSize}");

        foreach (var clip in new[] { SkinClip.Idle, SkinClip.Walk, SkinClip.Interact, SkinClip.State })
        {
            var definition = AnimationClips.Get(clip);
            var start = SkinTemplate.ClipStartColumn(clip);
            var last = SkinTemplate.FrameRect(Facing.Down, clip, 999);

            Check(
                last.X == (start + definition.FrameCount - 1) * SkinTemplate.CellSize,
                $"{clip} must clamp to its own last column {start + definition.FrameCount - 1}, got {last.X / SkinTemplate.CellSize}");
            Check(start + definition.FrameCount - 1 < SkinTemplate.Columns - 1, $"{clip} must end before the reserved columns");
        }

        var threw = false;
        try
        {
            SkinTemplate.RequireConformance(64, 64, "skins/old.png");
        }
        catch (InvalidOperationException)
        {
            threw = true;
        }

        Check(threw, "non-conforming skins must be rejected loudly");
    }

    private static void ProceduralSkinsConform()
    {
        var facings = new[] { Facing.Down, Facing.Left, Facing.Right, Facing.Up };
        var clips = new[] { SkinClip.Idle, SkinClip.Walk, SkinClip.Interact, SkinClip.State };

        foreach (var style in new[] { SkinBodyStyle.Humanoid, SkinBodyStyle.Blob, SkinBodyStyle.Box })
        {
            var image = ProceduralSkinGenerator.Generate(SkinPalette.Default, style);
            Check(SkinTemplate.Conforms(image.Width, image.Height), $"{style} skin is {image.Width}x{image.Height}");

            foreach (var facing in facings)
            {
                foreach (var clip in clips)
                {
                    var frames = AnimationClips.Get(clip).FrameCount;
                    for (var frame = 0; frame < frames; frame++)
                    {
                        var cell = SkinTemplate.FrameRect(facing, clip, frame);
                        Check(image.CountOpaque(cell) > 0, $"{style} {facing} {clip} frame {frame} is empty");
                    }
                }
            }
        }

        Check(ProceduralSkinGenerator.StyleFromName("slime") == SkinBodyStyle.Blob, "slime should draw as a blob");
        Check(ProceduralSkinGenerator.StyleFromName("crate") == SkinBodyStyle.Box, "crate should draw as a box");
        Check(ProceduralSkinGenerator.StyleFromName("trigger") == SkinBodyStyle.Box, "a trigger should draw as a box");
        Check(ProceduralSkinGenerator.StyleFromName("hero") == SkinBodyStyle.Humanoid, "hero should draw as a humanoid");
    }

    private static void PalettesAreDeterministic()
    {
        var first = SkinPalette.FromSeed("slime");
        var second = SkinPalette.FromSeed("slime");
        var other = SkinPalette.FromSeed("crate");

        Check(first.Primary == second.Primary && first.Outline == second.Outline, "the same seed must produce the same palette");
        Check(first.Primary != other.Primary, "different seeds should produce different palettes");
    }

    private static void AnimationDistanceDriver()
    {
        var animator = new ActorAnimator(Vec2.Zero);
        animator.Play(SkinClip.Walk);

        var frames = new List<int>();
        for (var tick = 1; tick <= 4; tick++)
        {
            animator.Tick(new FrameTime(1d / 60d, tick, tick / 60d), new Vec2(tick * 12f, 0f));
            frames.Add(animator.Frame);
        }

        Check(frames.SequenceEqual(new[] { 1, 2, 3, 0 }), $"12 px per tick should step one frame each, got {string.Join(",", frames)}");

        // The same distance covered in smaller steps must land on the same frame.
        var fast = new ActorAnimator(Vec2.Zero);
        fast.Play(SkinClip.Walk);
        fast.Tick(new FrameTime(1d / 60d, 1, 1d / 60d), new Vec2(24f, 0f));
        fast.Tick(new FrameTime(1d / 60d, 2, 2d / 60d), new Vec2(24f, 0f));

        var slow = new ActorAnimator(Vec2.Zero);
        slow.Play(SkinClip.Walk);
        for (var tick = 1; tick <= 4; tick++)
        {
            slow.Tick(new FrameTime(1d / 60d, tick, tick / 60d), new Vec2(tick * 6f, 0f));
        }

        Check(fast.Frame == 2, $"24 px at 12 px per frame is frame 2, got {fast.Frame}");
        Check(fast.Frame == slow.Frame, $"distance must drive frames, not step count: {fast.Frame} vs {slow.Frame}");

        // A stationary actor must not animate, however many ticks pass.
        var still = new ActorAnimator(Vec2.Zero);
        still.Play(SkinClip.Walk);
        for (var tick = 1; tick <= 10; tick++)
        {
            still.Tick(new FrameTime(1d / 60d, tick, tick / 60d), Vec2.Zero);
        }

        Check(still.Frame == 0, $"a stationary actor must not walk, got frame {still.Frame}");
    }

    private static void AnimationTickDriver()
    {
        var animator = new ActorAnimator(Vec2.Zero);
        animator.Play(SkinClip.Interact);

        var frameAfterFive = -1;
        for (var tick = 1; tick <= 20; tick++)
        {
            animator.Tick(new FrameTime(1d / 60d, tick, tick / 60d), Vec2.Zero);
            if (tick == 5)
            {
                frameAfterFive = animator.Frame;
            }

            if (tick < 20)
            {
                Check(!animator.IsComplete, $"interact finished early at tick {tick}");
            }
        }

        Check(frameAfterFive == 1, $"5 ticks should advance one interact frame, got {frameAfterFive}");
        Check(animator.Frame == 3, $"interact should hold its last frame, got {animator.Frame}");
        Check(animator.IsComplete, "interact must report completion after 20 ticks");

        animator.Tick(new FrameTime(1d / 60d, 21, 21d / 60d), Vec2.Zero);
        Check(animator.Frame == 3 && animator.IsComplete, "a finished one-shot must stay finished");

        animator.Play(SkinClip.Idle);
        Check(animator.Frame == 0 && !animator.IsComplete, "Play must reset frame and completion");

        Check(AnimationClips.Get(SkinClip.Walk).FrameCount == 4, "walk has four frames");
        Check(AnimationClips.Get(SkinClip.Walk).Driver == AnimationDriver.Distance, "walk is distance driven");
        Check(AnimationClips.Get(SkinClip.Interact).Driver == AnimationDriver.Ticks, "interact is tick driven");
    }

    private static void AnimationIgnoresTeleport()
    {
        var actors = new ActorRegistry();
        var actor = actors.Spawn("player", Vec2.Zero, Facing.Down, "walk", "proc:hero");
        actor.Animation.Play(SkinClip.Walk);

        actor.Teleport(new Vec2(400f, 300f));
        actor.Animation.Tick(new FrameTime(1d / 60d, 1, 1d / 60d), actor.Position);

        Check(actor.Animation.Frame == 0, "a teleport must not count as walking distance");

        var idle = actors.Spawn("npc", new Vec2(10f, 10f));
        idle.Animation.Play(SkinClip.Walk);
        idle.Active = false;

        var system = new ActorAnimationSystem();
        var updated = system.Update(actors, new FrameTime(1d / 60d, 2, 2d / 60d));
        Check(updated == 1, $"inactive actors must be skipped, advanced {updated}");
    }

    private static void CameraBehaviour()
    {
        var viewport = new Vec2(960f, 576f);
        var camera = new Camera2D(new Vec2(120f, 80f), 2f);
        var screen = new Vec2(400f, 300f);

        var world = camera.ScreenToWorld(screen, viewport);
        Check(Vec2.Distance(camera.WorldToScreen(world, viewport), screen) < 0.01f, "screen/world must round trip");
        Check(Vec2.Distance(camera.ScreenToWorld(viewport * 0.5f, viewport), camera.Position) < 0.01f, "the viewport centre is the camera position");

        // Zooming at the cursor must leave the world point under the cursor exactly where it was.
        var anchor = new Vec2(700f, 100f);
        var before = camera.ScreenToWorld(anchor, viewport);
        var zoomed = camera.ZoomedAt(4f, anchor, viewport);
        var after = zoomed.ScreenToWorld(anchor, viewport);
        Check(Vec2.Distance(before, after) < 0.05f, $"zoom must keep the cursor anchor, drifted {Vec2.Distance(before, after):0.###}");
        Check(MathF.Abs(zoomed.Zoom - 4f) < 0.001f, $"zoom should apply, got {zoomed.Zoom}");

        Check(MathF.Abs(new Camera2D(Vec2.Zero, 99f).Zoom - Camera2D.MaxZoom) < 0.001f, "zoom clamps high");
        Check(MathF.Abs(new Camera2D(Vec2.Zero, 0.01f).Zoom - Camera2D.MinZoom) < 0.001f, "zoom clamps low");

        var moved = camera.Moved(new Vec2(10f, -4f));
        Check(moved.Position == new Vec2(130f, 76f), $"panning moves the camera in world space, got {moved.Position}");
    }

    private static void EditorSaveRoundTrip()
    {
        var path = Path.Combine(Path.GetTempPath(), $"monobuilder-selftest-{Guid.NewGuid():N}.json");

        try
        {
            var session = new EditorSession(DemoLevel.Create(), path, _ => true);
            Check(!session.Dirty, "a fresh session is clean");

            session.Touch();
            Check(session.Dirty, "touch marks the document dirty");

            var actorsBefore = session.Level.Actors.Count;
            Check(session.Save(), $"save should succeed: {session.Status}");
            Check(!session.Dirty, "saving clears the dirty flag");
            Check(File.Exists(path), "save must write the file");

            var text = File.ReadAllText(path);
            Check(text.Contains("\"name\""), "actor names must be written as a named field");
            Check(text.Contains('\n'), "level json stays human readable");

            var reloaded = LevelJson.Load(path, DemoLevel.CreateCatalog());
            Check(reloaded.Actors.Count == actorsBefore, $"every actor round trips, {reloaded.Actors.Count} of {actorsBefore}");
            Check(reloaded.Actors.All.Any(actor => actor.Name == "slime_01"), "authored names survive a save and load");
            Check(reloaded.Map.Width == session.Level.Map.Width && reloaded.Map.IsSolid(0, 0), "the map round trips with solidity");
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private static void PaletteLayoutBehaviour()
    {
        var layout = EditorLayout.For(960, 576);
        var palette = new EditorPalette();
        var rows = palette.LayoutRows(layout.Palette);

        Check(rows.Count(row => row.ItemIndex >= 0) == palette.Items.Count, "every stamp gets exactly one row");
        Check(rows.All(row => row.Bounds.Y >= layout.Palette.Y && row.Bounds.Bottom <= layout.Palette.Bottom), "rows stay inside the palette panel");
        Check(rows.All(row => row.Bounds.X >= layout.Palette.X && row.Bounds.Right <= layout.Palette.Right), "rows stay inside the panel horizontally");

        // The row you can see is the row you can click.
        var target = rows.First(row => row.ItemIndex == 3);
        Check(target.Bounds.Contains(target.Bounds.Center), "a row's centre hits that row");
        Check(!layout.IsWorld(target.Bounds.Center), "palette rows are outside the map area");
        Check(layout.IsWorld(layout.Viewport.Center), "the map area is clickable");
        Check(!layout.IsWorld(new Vec2(950f, 300f)), "the inspector is outside the map area");

        palette.Select(999);
        Check(palette.Selected == palette.Items.Count - 1, "selection clamps to the last stamp");
        palette.Select(-5);
        Check(palette.Selected == 0, "selection clamps to the first stamp");

        Check(palette.Items.Any(item => item.Tool == EditorTool.Actor && item.TypeId == "player"), "the palette can place the player");
    }

    private static void PlaytestCloneIsIndependent()
    {
        var session = new EditorSession(DemoLevel.Create(), "unused.json", _ => true);
        var original = session.Level;
        var clone = session.CloneForPlaytest();

        Check(clone.Actors.Count == original.Actors.Count, "the clone copies every actor");
        Check(!ReferenceEquals(clone.Map, original.Map), "the clone owns its map");

        clone.Map.SetTile(1, 1, new TileId(2), 1);
        Check(original.Map.GetTile(1, 1, 1) == TileId.Empty, "painting the playtest must not touch the document");

        clone.Actors.All.First().Name = "renamed";
        Check(original.Actors.All.First().Name != "renamed", "the clone's actors are separate objects");
        Check(!session.Dirty, "cloning does not dirty the document");
    }

    private static void ActorDrawOrderBehaviour()
    {
        var actors = new ActorRegistry();
        var lowFar = actors.Spawn("crate", new Vec2(0f, 500f), layer: 0);
        var lowNear = actors.Spawn("npc", new Vec2(0f, 300f), layer: 0);
        var high = actors.Spawn("player", new Vec2(0f, 10f), layer: 2);

        var drawing = ActorDrawOrder.ForDrawing(actors.Active).ToArray();
        Check(
            drawing.SequenceEqual(new[] { lowNear, lowFar, high }),
            $"layer 0 must draw before layer 2, then top-down within a layer; got {string.Join(", ", drawing.Select(a => $"{a.TypeId}@{a.Layer}:{a.Position.Y}"))}");

        var picking = ActorDrawOrder.ForPicking(actors.Active).ToArray();
        Check(picking[0] == high, "the highest layer must be picked first");
        Check(picking[1] == lowFar && picking[2] == lowNear, "within a layer the lower actor on screen wins the pick");

        var inactive = actors.Spawn("slime", new Vec2(0f, 600f), layer: 9);
        inactive.Active = false;
        Check(ActorDrawOrder.ForDrawing(actors.Active).Count() == 3, "sorting must not bring inactive actors back");
    }

    private static void PngHeaderContract()
    {
        using var conforming = new MemoryStream(PngHeaderBytes(SkinTemplate.Width, SkinTemplate.Height));
        Check(PngHeader.TryReadSize(conforming, out var width, out var height), "a PNG header must be readable");
        Check(width == 256 && height == 64, $"the template header should read 256x64, got {width}x{height}");
        Check(SkinTemplate.Conforms(width, height), "the template entry point must conform");

        using var wrongSize = new MemoryStream(PngHeaderBytes(64, 64));
        Check(PngHeader.TryReadSize(wrongSize, out width, out height), "a wrong-sized PNG header still reads");
        Check(!SkinTemplate.Conforms(width, height), "64x64 must not conform to the skin template");

        using var notPng = new MemoryStream(new byte[24]);
        Check(!PngHeader.TryReadSize(notPng, out _, out _), "a stream without the PNG signature must be rejected");

        using var truncated = new MemoryStream(PngHeaderBytes(SkinTemplate.Width, SkinTemplate.Height), 0, 20);
        Check(!PngHeader.TryReadSize(truncated, out _, out _), "a truncated header must be rejected");

        using var empty = new MemoryStream();
        Check(!PngHeader.TryReadSize(empty, out _, out _), "an empty stream must be rejected");
    }

    /// <summary>Signature plus a 13-byte IHDR chunk, which is all <see cref="PngHeader"/> reads.</summary>
    private static byte[] PngHeaderBytes(int width, int height)
    {
        var header = new byte[24];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(header, 0);
        header[11] = 13;
        header[12] = (byte)'I';
        header[13] = (byte)'H';
        header[14] = (byte)'D';
        header[15] = (byte)'R';
        WriteInt32BigEndian(header, 16, width);
        WriteInt32BigEndian(header, 20, height);
        return header;
    }

    private static void WriteInt32BigEndian(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)(value >> 24);
        buffer[offset + 1] = (byte)(value >> 16);
        buffer[offset + 2] = (byte)(value >> 8);
        buffer[offset + 3] = (byte)value;
    }

    private static void LoadFailureKeepsBackup()
    {
        var path = Path.Combine(Path.GetTempPath(), $"monobuilder-broken-{Guid.NewGuid():N}.json");
        var backup = path + ".bak";

        const string broken = """
            { "name": "broken", "width": 2, "height": 2, "tileSize": 16,
              "layers": [
                { "name": "floor", "tiles": [0, 0, 0, 0] },
                { "name": "FLOOR", "tiles": [0, 0, 0, 0] } ] }
            """;

        try
        {
            File.WriteAllText(path, broken);

            // A duplicate layer name throws InvalidOperationException out of AddLayer. It used to
            // escape LoadOrCreate and take the whole tool down at startup.
            var session = EditorSession.LoadOrCreate(path, _ => true);

            Check(session.Level.Map.Width == 30 && session.Level.Map.Height == 18, "a failed load must fall back to the demo level");
            Check(session.SavePath == path, "the session must keep pointing at the file the user opened");
            Check(
                session.Status.StartsWith("load failed", StringComparison.Ordinal),
                $"the status bar should explain the fallback, got '{session.Status}'");
            Check(File.Exists(backup), "a failed load must keep a copy of the unreadable file");
            Check(File.ReadAllText(backup) == broken, "the backup must be identical to the source");

            Check(session.Save(), $"the demo level must still save: {session.Status}");
            Check(File.ReadAllText(path).Contains("\"actors\""), "saving after a failed load writes a valid level");
            Check(File.ReadAllText(backup) == broken, "saving must not touch the backup");
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            if (File.Exists(backup))
            {
                File.Delete(backup);
            }
        }
    }

    private static void EditorInspectorValidation()
    {
        var actors = new ActorRegistry();
        var actor = actors.Spawn(new ActorSpawn("player", Vec2.Zero, Facing.Down, "idle", "proc:hero", 0, "hero_01"));
        var inspector = new EditorInspector();

        inspector.Begin(InspectorField.Name, actor.Name);
        Backspace(inspector, actor.Name.Length);
        Check(!inspector.Commit(actor, _ => true), "an empty name must be refused");
        Check(actor.Name == "hero_01", "a refused name must not reach the actor");
        Check(
            inspector.Error is not null && inspector.Error.Contains("name"),
            $"an empty name needs a reason, got '{inspector.Error}'");
        inspector.Cancel();

        inspector.Begin(InspectorField.Name, string.Empty);
        inspector.Type("   ");
        Check(!inspector.Commit(actor, _ => true), "a whitespace-only name must be refused");
        inspector.Cancel();

        inspector.Begin(InspectorField.SkinId, actor.SkinId);
        Backspace(inspector, actor.SkinId.Length);
        inspector.Type("missing.png");
        Check(!inspector.Commit(actor, id => id == "proc:hero"), "an unknown skin must be refused");
        Check(actor.SkinId == "proc:hero", "a refused skin must not reach the actor");
        Check(
            inspector.Error == "unknown skin 'missing.png'",
            $"a skin error should name the id, got '{inspector.Error}'");
        inspector.Cancel();

        inspector.Begin(InspectorField.Name, actor.Name);
        Backspace(inspector, actor.Name.Length);
        inspector.Type("hero_02");
        Check(inspector.Commit(actor, _ => true) && actor.Name == "hero_02", "a valid name commits");
        Check(inspector.Error is null, "a committed field reports no error");
        inspector.Cancel();

        inspector.Begin(InspectorField.State, actor.State);
        Backspace(inspector, actor.State.Length);
        inspector.Type("open");
        Check(inspector.Commit(actor, _ => false) && actor.State == "open", "skin validation must not gate the state field");
        inspector.Cancel();

        inspector.Begin(InspectorField.Dialogue, string.Empty);
        inspector.Type("nope");
        Check(!inspector.Commit(actor, _ => true, id => id == "elder_intro"), "an unknown dialogue id must be refused");
        Check(actor.DialogueId.Length == 0, "a refused dialogue must not reach the actor");
        Check(
            inspector.Error == "unknown dialogue 'nope'",
            $"a dialogue error should name the id, got '{inspector.Error}'");
        inspector.Cancel();

        inspector.Begin(InspectorField.Dialogue, string.Empty);
        inspector.Type("elder_intro");
        Check(
            inspector.Commit(actor, _ => true, id => id == "elder_intro") && actor.DialogueId == "elder_intro",
            "a known dialogue id commits");
        Check(inspector.Error is null, "a committed dialogue reports no error");
        inspector.Cancel();

        // The panel gained a DIALOGUE row: check it still fits above the hint bar.
        var layout = EditorLayout.For(960, 576);
        var rows = inspector.Layout(layout.Inspector, actor);
        Check(rows.All(row => row.Bounds.Bottom <= layout.Inspector.Bottom), "every inspector row must fit in the panel");
        Check(rows.Any(row => row.Label == "DIALOGUE"), "the inspector offers a DIALOGUE row");
    }

    private const string SampleDialogue = """
        {
          "id": "sample",
          "start": "greet",
          "speed": 30,
          "speakers": { "elder": { "name": "ELDER", "skinId": "proc:elder" } },
          "nodes": {
            "greet": { "speaker": "elder", "text": "Hello there.", "next": "offer",
                       "effects": [ { "setFlag": "met" } ] },
            "offer": { "speaker": "elder", "text": "An apple?", "choices": [
                { "text": "Yes", "next": "given" },
                { "text": "No", "next": "declined" },
                { "text": "Another?", "next": "given", "needsFlag": "lucky" } ] },
            "given": { "speaker": "elder", "text": "Here.",
                       "effects": [ { "giveItem": "apple", "amount": 2 } ] },
            "declined": { "speaker": "elder", "text": "Suit yourself." }
          }
        }
        """;

    private static void DialogueJsonParses()
    {
        var script = DialogueJson.Deserialize(SampleDialogue);

        Check(script.Id == "sample", $"id parsed as '{script.Id}'");
        Check(script.Start == "greet", $"start parsed as '{script.Start}'");
        Check(script.Speed == 30, $"script speed parsed as {script.Speed}");
        Check(script.Nodes.Count == 4, $"expected 4 nodes, got {script.Nodes.Count}");
        Check(script.Speaker("ELDER")?.Name == "ELDER", "speaker lookup ignores case");
        Check(script.Speaker("elder")?.SkinId == "proc:elder", "a speaker's portrait is its skin id");
        Check(script.Node("missing") is null, "unknown node ids resolve to null");

        var greet = script.Node("greet");
        Check(greet is not null && greet.Next == "offer", "next parsed");
        Check(
            greet!.Effects.Count == 1
                && greet.Effects[0].Kind == DialogueEffectKind.SetFlag
                && greet.Effects[0].Key == "met",
            "an effect is read from its property name");

        var offer = script.Node("offer");
        Check(offer is not null && offer.Choices.Count == 3, $"expected 3 choices, got {offer?.Choices.Count}");
        Check(offer!.Choices[2].NeedsFlag == "lucky", "a choice gate is parsed");
        Check(offer.Choices[0].Next == "given", "a choice target is parsed");
    }

    private static void DialogueJsonRejectsDanglingTargets()
    {
        ExpectFormatError(
            """{ "id": "broken", "start": "a", "nodes": { "a": { "text": "hi", "next": "nowhere" } } }""",
            "points at");

        ExpectFormatError(
            """{ "id": "broken", "start": "z", "nodes": { "a": { "text": "hi" } } }""",
            "starts at");

        ExpectFormatError(
            """{ "id": "broken", "start": "a", "nodes": { "a": { "text": "hi", "choices": [ { "text": "go", "next": "gone" } ] } } }""",
            "points at");
    }

    private static void ExpectFormatError(string json, string fragment)
    {
        try
        {
            DialogueJson.Deserialize(json);
        }
        catch (FormatException ex)
        {
            Check(
                ex.Message.Contains(fragment, StringComparison.Ordinal),
                $"the error should mention '{fragment}', got '{ex.Message}'");
            return;
        }

        throw new InvalidOperationException($"expected a FormatException mentioning '{fragment}'");
    }

    private static void DialogueRunnerPlaysThrough()
    {
        var vars = new GameVars();
        var script = DialogueJson.Deserialize(SampleDialogue);
        var runner = new DialogueRunner(script, vars, "proc:player");

        Check(runner.SpeakerName.Length == 0, "no speaker before the run starts");
        Check(runner.Begin(), "the start node exists");
        Check(runner.Node?.Id == "greet", $"the runner opens on the start node, got '{runner.Node?.Id}'");
        Check(vars.GetFlag("met"), "entering a node applies its effects");
        Check(runner.SpeakerName == "ELDER", $"speaker name resolved, got '{runner.SpeakerName}'");
        Check(runner.PortraitSkin == "proc:elder", $"portrait falls back to the speaker skin, got '{runner.PortraitSkin}'");
        Check(runner.VisibleChars == 0 && !runner.Revealed, "text starts hidden");

        runner.Tick(0.05);
        Check(runner.VisibleChars >= 1 && !runner.Revealed, $"the typewriter advances gradually, got {runner.VisibleChars}");

        runner.Advance();
        Check(runner.Revealed && runner.Node!.Id == "greet", "the first confirm finishes the reveal without leaving the node");

        runner.Advance();
        Check(runner.Node!.Id == "offer", "the next confirm follows next");
        Check(runner.Choices.Count == 2, $"a needsFlag gate hides one answer, got {runner.Choices.Count}");

        vars.SetFlag("lucky", true);
        runner.Begin();
        runner.Advance();
        runner.Advance();
        Check(runner.Choices.Count == 3, $"the gate opens once its flag is set, got {runner.Choices.Count}");

        runner.Select(0);
        runner.Move(-1);
        Check(runner.Selected == 2, $"moving up from the first answer wraps, got {runner.Selected}");
        runner.Move(1);
        Check(runner.Selected == 0, $"moving down wraps back to the first answer, got {runner.Selected}");

        runner.Choose();
        Check(runner.Node!.Id == "offer", "an answer cannot be picked before its line is revealed");

        runner.Advance();
        Check(runner.Revealed, "confirm reveals the line before it offers answers");
        runner.Choose();
        Check(runner.Node!.Id == "given", $"choosing an answer follows its next, got '{runner.Node.Id}'");
        Check(vars.GetItemCount("apple") == 2, $"giveItem lands on the session vars, got {vars.GetItemCount("apple")}");
        Check(runner.Choices.Count == 0, "a node without choices offers none");

        runner.Advance();
        runner.Advance();
        Check(runner.Finished, "a node with no next and no choices ends the conversation");

        // Effects fire once per run, so a self-loop cannot hand out the same item twice.
        const string loop = """
            { "id": "loop", "start": "a", "nodes": {
                "a": { "text": "again", "effects": [ { "giveItem": "coin" } ], "next": "a" } } }
            """;

        var loopVars = new GameVars();
        var loopRunner = new DialogueRunner(DialogueJson.Deserialize(loop), loopVars);
        loopRunner.Begin();
        loopRunner.Advance();
        loopRunner.Advance();
        Check(loopRunner.Node!.Id == "a", "the loop returns to the same node");
        Check(loopVars.GetItemCount("coin") == 1, $"a revisited node must not repeat its effects, got {loopVars.GetItemCount("coin")}");
    }

    private static void UiLayoutAnchorsAndStacks()
    {
        var viewport = new Vec2(960f, 576f);
        var panel = new UiNode(UiNodeKind.Panel)
        {
            Anchor = UiAnchor.Bottom,
            Pivot = UiAnchor.Bottom,
            Offset = new Vec2(0f, -20f),
            Size = new Vec2(400f, 0f),
            Padding = 10f,
            Spacing = 6f,
        };

        panel.Add(new UiNode(UiNodeKind.Label) { Text = "HELLO", Scale = 2 });
        panel.Add(new UiNode(UiNodeKind.Bar) { Size = new Vec2(0f, 8f), Fill = 0.25f });

        var frames = UiLayout.Solve(panel, viewport);
        Check(frames.Count == 3, $"one frame per node, got {frames.Count}");

        var box = frames[0];
        Check(MathF.Abs(box.Bounds.Center.X - 480f) < 0.01f, $"a bottom anchor centres horizontally, got {box.Bounds.Center.X}");
        Check(MathF.Abs(box.Bounds.Bottom - 556f) < 0.01f, $"a bottom pivot sits above the screen edge, got {box.Bounds.Bottom}");
        Check(box.Bounds.Width == 400f, $"a stated width wins, got {box.Bounds.Width}");
        Check(box.Bounds.Height == 54f, $"height measures the content, got {box.Bounds.Height}");

        var label = frames[1];
        var bar = frames[2];
        Check(label.Bounds.X == box.Bounds.X + 10f, $"children are inset by padding, got {label.Bounds.X}");
        Check(bar.Bounds.Y == label.Bounds.Bottom + 6f, "a column stacks with spacing");
        Check(bar.Bounds.Width == 380f, $"an unsized bar stretches to the column, got {bar.Bounds.Width}");
        Check(bar.Fill == 0.25f, "fill survives the solve");

        var corner = new UiNode(UiNodeKind.Panel)
        {
            Anchor = UiAnchor.TopRight,
            Pivot = UiAnchor.TopRight,
            Offset = new Vec2(-12f, 12f),
            Padding = 8f,
        };

        corner.Add(new UiNode(UiNodeKind.Label) { Text = "RIGHT", Scale = 2 });

        var cornerBox = UiLayout.Solve(corner, viewport)[0];
        Check(MathF.Abs(cornerBox.Bounds.Right - 948f) < 0.01f, $"a top-right anchor pins the right edge, got {cornerBox.Bounds.Right}");
        Check(MathF.Abs(cornerBox.Bounds.Y - 12f) < 0.01f, $"a top-right anchor pins the top edge, got {cornerBox.Bounds.Y}");
        Check(cornerBox.Bounds.Width == TextLayout.MeasureLine("RIGHT", 2) + 16f, "a panel measures around its label");
    }

    private static void UiRowsAreSelectable()
    {
        var list = new UiNode(UiNodeKind.Panel)
        {
            Anchor = UiAnchor.BottomRight,
            Pivot = UiAnchor.BottomRight,
            Offset = new Vec2(-20f, -20f),
            Size = new Vec2(300f, 0f),
            Padding = 8f,
            Spacing = 4f,
        };

        list.Add(new UiNode(UiNodeKind.Row) { Id = "row:0", Text = "FIRST", Padding = 6f, Highlighted = true, Scale = 2 });
        list.Add(new UiNode(UiNodeKind.Row) { Id = "row:1", Text = "SECOND", Padding = 6f, Scale = 2 });

        var frames = UiLayout.Solve(list, new Vec2(960f, 576f));
        var first = frames.First(frame => frame.Id == "row:0");
        var second = frames.First(frame => frame.Id == "row:1");

        Check(first.Highlighted && !second.Highlighted, "highlight survives the solve");
        Check(!first.Bounds.Contains(second.Bounds.Center), "rows must not overlap");
        Check(second.Bounds.Y >= first.Bounds.Bottom, "rows stack downward");

        // The frame a click lands on is the row the player sees.
        var point = second.Bounds.Center;
        var hit = frames.First(frame => frame.Id.StartsWith("row:", StringComparison.Ordinal) && frame.Bounds.Contains(point));
        Check(hit.Id == "row:1", $"clicking the second row selects it, got '{hit.Id}'");
    }

    private static void TextLayoutWrapsAndReveals()
    {
        const string sentence = "THE QUICK BROWN FOX JUMPS OVER THE LAZY DOG";
        var lines = TextLayout.Wrap(sentence, 200f, 2);

        Check(lines.Count > 1, $"a long line must wrap, got {lines.Count} line(s)");
        Check(lines.All(line => TextLayout.MeasureLine(line, 2) <= 200), "no wrapped line may exceed the width");
        Check(string.Join(" ", lines) == sentence, $"wrapping must preserve every word, got '{string.Join(" ", lines)}'");

        var hardSplit = TextLayout.Wrap("AAAAAAAAAAAA", 20f, 2);
        Check(hardSplit.Count > 1 && hardSplit.All(line => line.Length <= 2), "a word longer than the line is hard split");

        var reveal = TextLayout.Reveal(lines, 6);
        Check(reveal.Count == lines.Count, "reveal keeps the line count so text never jumps");
        Check(reveal[0] == lines[0][..6], $"the first line is cut to the revealed count, got '{reveal[0]}'");
        Check(reveal.Skip(1).All(line => line.Length == 0), "later lines stay hidden");
        Check(TextLayout.Reveal(lines, 0).All(line => line.Length == 0), "zero revealed characters hides everything");
        Check(TextLayout.Reveal(lines, 9999).SequenceEqual(lines), "revealing past the end shows the whole text");

        Check(
            TextLayout.Measure("AB\nCD", 2) == new Vec2(TextLayout.MeasureLine("AB", 2), 2 * TextLayout.LineHeight(2)),
            "two lines measure two line heights");
    }

    private static void ActorDialogueRoundTrip()
    {
        var catalog = DemoLevel.CreateCatalog();
        var map = new TileMap(2, 2, 16, catalog);
        map.AddLayer("floor");

        var actors = new ActorRegistry();
        actors.Spawn(new ActorSpawn("npc", new Vec2(8f, 8f), Facing.Down, "idle", "proc:elder", 0, "elder_01", "elder_intro"));
        actors.Spawn(new ActorSpawn("crate", new Vec2(24f, 8f), Facing.Down, "idle", "proc:crate", 0, "crate_01"));

        var json = LevelJson.Serialize(new Level("dialogue", map, actors));
        Check(json.Contains("\"dialogueId\": \"elder_intro\""), "a dialogue id is written on the actor");

        var written = json.Split("\"dialogueId\"").Length - 1;
        Check(written == 1, $"an actor with no dialogue omits the field, wrote it {written} times");

        var loaded = LevelJson.Deserialize(json, catalog);
        var npc = loaded.Actors.All.First(actor => actor.Name == "elder_01");
        var crate = loaded.Actors.All.First(actor => actor.Name == "crate_01");

        Check(npc.DialogueId == "elder_intro", $"dialogue id round trips, got '{npc.DialogueId}'");
        Check(crate.DialogueId.Length == 0, "an actor without a dialogue loads empty");

        Check(EditorSession.DialogueExists(string.Empty), "no dialogue is a valid value");
        Check(EditorSession.DialogueExists("elder_intro"), "the shipped demo dialogue resolves");
        Check(!EditorSession.DialogueExists("no_such_dialogue"), "an unknown dialogue id is refused");
        Check(!EditorSession.DialogueExists("../levels/level01"), "a path is refused instead of probed");

        // The demo content has to parse from where the game looks for it, not just from a literal.
        var shipped = DialogueJson.Load(EditorSession.ResolveDialoguePath("elder_intro"));
        Check(shipped.Nodes.ContainsKey(shipped.Start), "the shipped demo dialogue starts on a real node");
        Check(shipped.Nodes.Values.Any(node => node.Choices.Count > 0), "the shipped demo dialogue offers an answer");
        Check(shipped.Nodes.Values.SelectMany(node => node.Effects).Any(), "the shipped demo dialogue changes state");
    }

    private static void LevelMusicRoundTrip()
    {
        var catalog = DemoLevel.CreateCatalog();
        var map = new TileMap(2, 2, 16, catalog);
        map.AddLayer("floor").Fill(new TileId(1));

        var level = new Level("music-test", map, new ActorRegistry())
        {
            Music = new MusicTrack
            {
                Id = "audio/track.wav",
                Bpm = 128.5d,
                BeatsPerBar = 3,
                OffsetSeconds = 0.25d,
                LoopSeconds = 8d,
                Volume = 0.5f,
                Loop = false,
            },
        };

        var json = LevelJson.Serialize(level);
        Check(json.Contains("\"music\""), "the music block is written");
        Check(json.Contains("\"loopSeconds\": 8"), "a custom loop length survives");

        var loaded = LevelJson.Deserialize(json, catalog);
        Check(loaded.Music is not null, "music is read back");

        var music = loaded.Music!;
        Check(music.Id == "audio/track.wav", $"track id, got '{music.Id}'");
        Check(Math.Abs(music.Bpm - 128.5d) < 0.001d, $"bpm, got {music.Bpm}");
        Check(music.BeatsPerBar == 3, $"beats per bar, got {music.BeatsPerBar}");
        Check(Math.Abs(music.OffsetSeconds - 0.25d) < 0.001d, "offset");
        Check(Math.Abs(music.LoopSeconds - 8d) < 0.001d, "loop length");
        Check(Math.Abs(music.Volume - 0.5d) < 0.001d, "volume");
        Check(!music.Loop, "loop flag");

        // A silent level writes nothing, and a half-written block must never stop a level loading.
        var silent = new Level("silent", new TileMap(1, 1, 16, catalog), new ActorRegistry());
        Check(!LevelJson.Serialize(silent).Contains("\"music\""), "no music block for a silent level");

        const string partial = "{ \"width\": 1, \"height\": 1, \"music\": { \"track\": \"proc:click\" } }";
        var tolerated = LevelJson.Deserialize(partial, catalog);
        Check(tolerated.Music is not null
            && Math.Abs(tolerated.Music!.Bpm - 120d) < 0.001d
            && tolerated.Music.BeatsPerBar == 4
            && tolerated.Music.Loop, "a partial music block gets the defaults");

        const string noTrack = "{ \"width\": 1, \"height\": 1, \"music\": { \"bpm\": 90 } }";
        Check(LevelJson.Deserialize(noTrack, catalog).Music is null, "a music block without a track is silence");
    }

    private static void MusicClockBeatsAndBars()
    {
        var clock = new MusicClock(120d, 4);
        clock.Start();

        clock.Advance(0.75d);
        Check(Math.Abs(clock.ElapsedBeats - 1.5d) < 1e-6d, $"expected 1.5 beats, got {clock.ElapsedBeats}");
        Check(clock.Beat == 1, $"beat should be 1, got {clock.Beat}");
        Check(clock.BeatInBar == 1 && clock.BarIndex == 0, $"beat 1 belongs to bar 0, got bar {clock.BarIndex}");
        Check(Math.Abs(clock.BeatPhase - 0.5d) < 1e-6d, $"half way through the beat, got {clock.BeatPhase}");
        Check(Math.Abs(clock.SecondsToNextBeat - 0.25d) < 1e-6d, $"0.25 s to the next beat, got {clock.SecondsToNextBeat}");

        clock.Advance(1.26d);
        Check(clock.Beat == 4, $"beat 4 after 2.01 s, got {clock.Beat}");
        Check(clock.BeatInBar == 0 && clock.BarIndex == 1, "beat 4 starts bar 1");
        Check(clock.BarPhase is > 0d and < 0.05d, $"just past the downbeat, got {clock.BarPhase}");
    }

    private static void MusicClockFiresBeatEvents()
    {
        var clock = new MusicClock(120d, 4);
        var beats = new List<BeatEvent>();
        clock.Start();

        clock.Advance(0.25d, beats);
        Check(beats.Count == 1 && beats[0].Index == 0, $"beat 0 fires on the first step, got {beats.Count} events");
        Check(beats[0].IsDownbeat, "beat 0 is a downbeat");

        beats.Clear();
        clock.Advance(0.5d, beats);
        Check(beats.Count == 1 && beats[0].Index == 1 && beats[0].BeatInBar == 1, "the next step crosses exactly one beat");

        beats.Clear();
        clock.Advance(1d, beats);
        Check(beats.Count == 2 && beats[0].Index == 2 && beats[1].Index == 3, $"a one-second step crosses two beats, got {beats.Count}");
        Check(Math.Abs(beats[0].SongSeconds - 1d) < 1e-6d, $"the event carries the beat's own time, got {beats[0].SongSeconds}");
    }

    private static void MusicClockLoops()
    {
        // 2 s at 120 BPM = 4 beats = one bar, so the loop point is also a downbeat.
        var clock = new MusicClock(120d, 4, 0d, 2d);
        var beats = new List<BeatEvent>();
        clock.Start();

        clock.Advance(2.25d, beats);
        Check(beats.Count == 5, $"beats 0..4 fire over 2.25 s, got {beats.Count}");

        var last = beats[^1];
        Check(last.Index == 4, $"absolute beat count keeps going, got {last.Index}");
        Check(last.Loop == 1 && last.Bar == 0 && last.BeatInBar == 0, "beat 4 is the second loop's downbeat");
        Check(clock.BeatInLoop == 0 && clock.LoopIndex == 1, "counters wrap at the loop point");
        Check(Math.Abs(clock.LoopPositionSeconds - 0.25d) < 1e-6d, $"0.25 s into the loop, got {clock.LoopPositionSeconds}");
    }

    private static void MusicClockOffset()
    {
        var clock = new MusicClock(120d, 4, 1d);
        var beats = new List<BeatEvent>();
        clock.Start();

        clock.Advance(0.5d, beats);
        Check(beats.Count == 0, "no beat during the lead-in");
        Check(clock.ElapsedBeats < 0d, $"musical time is negative during the lead-in, got {clock.ElapsedBeats}");
        Check(Math.Abs(clock.SecondsToNextBeat - 0.5d) < 1e-6d, $"0.5 s to beat 0, got {clock.SecondsToNextBeat}");

        clock.Advance(0.5d, beats);
        Check(beats.Count == 1 && beats[0].Index == 0, $"beat 0 fires once the grid starts, got {beats.Count} events");
        Check(Math.Abs(beats[0].SongSeconds - 1d) < 1e-6d, "beat 0 sits at the offset");
    }

    private static void MusicCrossfades()
    {
        var backend = new FakeAudioBackend();
        backend.Assets["a"] = 4d;
        backend.Assets["b"] = 4d;

        var channel = new MusicChannel(backend);
        var first = new MusicTrack { Id = "a", Volume = 1f };
        var second = new MusicTrack { Id = "b", Volume = 1f };

        Check(channel.Play(first, 1f), "the first track starts");
        Check(backend.MusicPlaying[0], "track a plays on voice 0");
        channel.Advance(0.1d, 1f);
        Check(Math.Abs(backend.MusicVolume[0] - 1f) < 1e-6f, $"full volume without a fade, got {backend.MusicVolume[0]}");

        Check(channel.Crossfade(second, 1f, 0.5f), "crossfade to b");
        Check(backend.MusicPlaying[1], "track b starts on the other voice");
        Check(channel.IsCrossfading, "a fade is in flight");

        channel.Advance(0.25d, 1f);
        Check(Math.Abs(backend.MusicVolume[0] - 0.5f) < 0.02f, $"old track half faded, got {backend.MusicVolume[0]}");
        Check(Math.Abs(backend.MusicVolume[1] - 0.5f) < 0.02f, $"new track half faded in, got {backend.MusicVolume[1]}");

        channel.Advance(0.3d, 1f);
        Check(!backend.MusicPlaying[0], "the old voice stops when the fade ends");
        Check(Math.Abs(backend.MusicVolume[1] - 1f) < 1e-6f, "the new track reaches full volume");
        Check(!channel.IsCrossfading, "the fade is cleared");
        Check(channel.Track?.Id == "b", "b is the current track");
    }

    private static void MusicStopFades()
    {
        var backend = new FakeAudioBackend();
        backend.Assets["a"] = 4d;

        var channel = new MusicChannel(backend);
        Check(channel.Play(new MusicTrack { Id = "a", Volume = 0.8f }, 1f), "play");
        channel.Advance(0.1d, 1f);

        channel.Stop(0.4f);
        Check(!channel.IsPlaying, "the track is no longer current");
        Check(channel.IsCrossfading, "stop fades the old voice out");

        channel.Advance(0.2d, 1f);
        Check(backend.MusicPlaying[0], "still fading half way through");
        Check(backend.MusicVolume[0] is > 0.2f and < 0.5f, $"half of 0.8, got {backend.MusicVolume[0]}");

        channel.Advance(0.3d, 1f);
        Check(!backend.MusicPlaying[0], "the voice stops at the end of the fade");
        Check(!channel.IsCrossfading, "the fade is cleared");

        // A non-looping stinger must not leave a beat clock counting into silence.
        backend.Assets["stinger"] = 1d;
        var stinger = new MusicChannel(backend);
        Check(stinger.Play(new MusicTrack { Id = "stinger", Loop = false }, 1f), "the stinger plays");
        stinger.Advance(1.1d, 1f);
        Check(!stinger.IsPlaying, "a finished non-looping track clears itself");
    }

    private static void SfxPoolCooldownAndStealing()
    {
        var backend = new FakeAudioBackend();
        backend.Assets["hit"] = 0.1d;

        var pool = new SfxPool(backend) { CooldownSeconds = 0.05d, MaxVoicesPerSound = 2 };

        Check(pool.Play(new AudioClip("hit"), 1f), "the first hit plays");
        Check(!pool.Play(new AudioClip("hit"), 1f), "a retrigger inside the cooldown is dropped");
        Check(pool.Dropped == 1, $"one drop, got {pool.Dropped}");

        pool.Update(0.06d);
        Check(pool.Play(new AudioClip("hit"), 1f), "the cooldown expires");
        pool.Update(0.06d);
        Check(pool.Play(new AudioClip("hit"), 1f), "a second voice for the same sound");
        pool.Update(0.06d);
        Check(pool.Play(new AudioClip("hit"), 1f), "a third hit steals the oldest voice");

        // Four triggers got through: two filled the bank, the third and fourth stole the oldest
        // voice each time, so the cap of two concurrent voices is never exceeded.
        Check(pool.Stolen == 2, $"two steals, got {pool.Stolen}");
        Check(pool.ActiveVoices == 2, $"the per-sound cap holds two voices, got {pool.ActiveVoices}");
    }

    private static void SfxPoolReclaimsFinishedVoices()
    {
        var backend = new FakeAudioBackend();
        for (var i = 0; i < 8; i++)
        {
            backend.Assets[$"s{i}"] = 0.1d;
        }

        var pool = new SfxPool(backend) { CooldownSeconds = 0d, MaxVoicesPerSound = 8 };
        for (var i = 0; i < 8; i++)
        {
            Check(pool.Play(new AudioClip($"s{i}"), 1f), $"fill voice {i}");
        }

        Check(pool.ActiveVoices == 8, "every voice is busy");

        backend.VoicePlaying[2] = false;
        pool.Update(0.01d);
        Check(pool.ActiveVoices == 7, $"the finished voice is reclaimed, got {pool.ActiveVoices}");

        Check(pool.Play(new AudioClip("s0"), 1f), "a freed voice is reused");
        Check(pool.Stolen == 0, "reusing a free voice is not stealing");
        Check(pool.ActiveVoices == 8, "the bank is full again");
    }

    private static void AudioMixClampsAndMutes()
    {
        var mix = new AudioMix { Master = 2f, Music = -1f, Sfx = 4f };
        Check(Math.Abs(mix.Master - 1f) < 1e-6f, "master clamps to 1");
        Check(Math.Abs(mix.Music - 0f) < 1e-6f, "music clamps to 0");
        Check(Math.Abs(mix.Sfx - 1f) < 1e-6f, "sfx clamps to 1");

        mix.Music = 0.75f;
        Check(Math.Abs(mix.MusicGain - 0.75f) < 1e-6f, "the music gain follows the slider");
        mix.MusicMuted = true;
        Check(mix.MusicGain == 0f, "a muted bus is silent");
        Check(Math.Abs(mix.SfxGain - 1f) < 1e-6f, "the other bus is unaffected");
    }

    private static void ProceduralAudioGrid()
    {
        Check(ProceduralAudio.IsProcedural("proc:metronome"), "the proc prefix is recognised");
        Check(!ProceduralAudio.TryCreate("proc:unknown", out _, out _), "an unknown proc name is refused");

        Check(ProceduralAudio.TryCreate("proc:metronome", out var wav, out var duration), "metronome bytes");
        Check(wav.Length > 44, "header plus samples");
        Check(wav[0] == (byte)'R' && wav[1] == (byte)'I' && wav[8] == (byte)'W', "RIFF/WAVE header");
        Check(BitConverter.ToInt16(wav, 22) == 1, "the wav is mono");
        Check(BitConverter.ToInt16(wav, 34) == 16, "16-bit samples");
        Check(BitConverter.ToInt32(wav, 24) == ProceduralAudio.SampleRate, "sample rate in the header");
        Check(Math.Abs(duration - 4d) < 0.001d, $"two bars at 120 BPM is 4 s, got {duration}");
        Check(BitConverter.ToInt32(wav, 40) == wav.Length - 44, "the data chunk size matches the buffer");

        // Clicks, not noise: quiet between beats, and the downbeat is accented.
        var beatPeak = Peak(wav, 0.5d);
        var downbeatPeak = Peak(wav, 2d);
        var gapPeak = Peak(wav, 0.3d);

        Check(gapPeak < beatPeak * 0.5f, $"the gap between clicks is quiet: {gapPeak} vs {beatPeak}");
        Check(downbeatPeak > beatPeak, $"the downbeat is accented: {downbeatPeak} vs {beatPeak}");
    }

    private static void AudioDirectorBeatEvents()
    {
        var backend = new FakeAudioBackend();
        backend.Assets["track"] = 4d;

        var director = new AudioDirector(backend);
        Check(director.PlayMusic(new MusicTrack { Id = "track", Bpm = 120d, Volume = 1f }), "the track starts");
        Check(!director.PlayMusic(new MusicTrack { Id = "missing" }), "a missing track fails instead of throwing");
        Check(director.LastError is not null, "the failure is explained");

        var scheduled = new List<long>();
        director.ScheduleOnBeat(beat => scheduled.Add(beat.Index));

        var beats = 0;
        var bars = 0;
        director.Beat += _ => beats++;
        director.Bar += _ => bars++;

        director.Update(0.25d); // 0.5 beats: beat 0 fires
        Check(beats == 1 && bars == 1, $"beat 0 is a downbeat, got {beats} beats and {bars} bars");
        Check(scheduled.Count == 1 && scheduled[0] == 0, "the scheduled callback ran once, on beat 0");

        director.Update(0.5d); // beat 1
        Check(beats == 2 && bars == 1, $"beat 1 is not a downbeat, got {beats} beats and {bars} bars");
        Check(scheduled.Count == 1, "a scheduled callback is one-shot");

        director.Mix.Master = 0.5f;
        director.Update(0.01d);
        Check(Math.Abs(backend.MasterVolume - 0.5f) < 1e-6f, $"master volume reaches the backend, got {backend.MasterVolume}");
    }

    /// <summary>Peak amplitude in the 30 ms after <paramref name="atSeconds" /> in a WAV buffer.</summary>
    private static int Peak(byte[] wav, double atSeconds)
    {
        var start = 44 + (int)(atSeconds * ProceduralAudio.SampleRate) * 2;
        var end = Math.Min(wav.Length, start + (int)(0.03d * ProceduralAudio.SampleRate) * 2);
        var peak = 0;

        for (var i = start; i + 1 < end; i += 2)
        {
            peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(wav, i)));
        }

        return peak;
    }

    private static void Backspace(EditorInspector inspector, int characters)
    {
        for (var i = 0; i < characters; i++)
        {
            inspector.Backspace();
        }
    }

    private static void CutsceneJsonParses()
    {
        const string json = """
        {
          // Hand-written files keep comments and trailing commas.
          "id": "intro",
          "steps": [
            { "type": "say", "dialogue": "intro_line" },
            { "type": "moveActor", "actor": "player", "to": [10, 8] },
            {
              "type": "parallel",
              "steps": [
                { "type": "faceActor", "actor": "elder", "facing": "left" },
                {
                  "type": "sequence",
                  "steps": [
                    { "type": "wait", "seconds": 0.5 },
                    { "type": "setFlag", "flag": "met_elder" },
                  ]
                }
              ]
            },
            { "type": "cameraPan", "to": [12, 8] },
          ]
        }
        """;

        var script = CutsceneJson.Deserialize(json);

        Check(script.Id == "intro", $"id should round trip, got '{script.Id}'");
        Check(script.Steps.Count == 4, $"expected 4 top-level steps, got {script.Steps.Count}");
        Check(script.Steps[0] is SayStep { Dialogue: "intro_line", Node: null }, "say should parse without a node");
        Check(
            script.Steps[1] is MoveActorStep { Actor: "player" } move
            && move.To == new GridPos(10, 8)
            && Math.Abs(move.Speed - CutsceneDefaults.MoveSpeed) < 0.001f,
            "moveActor should carry its cell and default its speed");

        var parallel = script.Steps[2] as ParallelStep;
        Check(
            parallel is { Mode: ParallelMode.All } && parallel.Steps.Count == 2,
            "parallel should keep both children and default to all");
        Check(
            parallel!.Steps[1] is SequenceStep { Steps.Count: 2 },
            "a sequence nested inside a parallel group should keep its steps");
        Check(
            script.Steps[3] is CameraPanStep pan
            && pan.To == new GridPos(12, 8)
            && Math.Abs(pan.Seconds - CutsceneDefaults.CameraPanSeconds) < 0.001f,
            "cameraPan should default its duration");
    }

    private static void CutsceneJsonRejectsMistakes()
    {
        RejectFormat("""{ "steps": [ [ { "type": "wait", "seconds": 1 } ] ] }""", "an array step should be refused");
        RejectFormat("""{ "steps": [ { "type": "dance" } ] }""", "an unknown step type should be refused");
        RejectFormat("""{ "steps": [ { "type": "moveActor", "to": [1, 2] } ] }""", "a moveActor without an actor should be refused");
        RejectFormat("""{ "steps": [ { "type": "moveActor", "actor": "a", "to": [1] } ] }""", "a half cell pair should be refused");
        RejectFormat("""{ "steps": [ { "type": "faceActor", "actor": "a", "facing": "sideways" } ] }""", "an unknown facing should be refused");
        RejectFormat("""{ "steps": [ { "type": "wait" } ] }""", "a wait without seconds should be refused");
        RejectFormat("""{ "steps": [] }""", "an empty cutscene should be refused");
        RejectFormat("""{ "id": "x" }""", "a cutscene without steps should be refused");
        RejectFormat("""[ { "type": "wait", "seconds": 1 } ]""", "a non-object root should be refused");

        var message = FormatMessage(
            """{ "steps": [ { "type": "wait", "seconds": 1 }, { "type": "moveActor", "to": [1, 2] } ] }""");

        Check(message.Contains("steps[1]"), $"the error should name the step path, got: {message}");
    }

    private static void CutsceneRunsInOrder()
    {
        var host = new FakeCutsceneHost();
        var runner = new CutsceneRunner(
            CutsceneJson.Deserialize("""
            { "steps": [
                { "type": "setFlag", "flag": "a" },
                { "type": "wait", "seconds": 0.5 },
                { "type": "setFlag", "flag": "b" }
            ]}
            """),
            host);

        runner.Begin();
        Check(runner.Running && !runner.Finished, "a cutscene runs after begin");

        runner.Tick(0.25);
        Check(host.Vars.GetFlag("a"), "the first step should have landed on the first tick");
        Check(!host.Vars.GetFlag("b") && runner.Running, "the last step must wait for the wait step");

        runner.Tick(0.25);
        Check(host.Vars.GetFlag("b") && runner.Finished, "the rest of the half second should run the last step");
        Check(runner.Error is null, $"a clean run reports no error, got '{runner.Error}'");
        Check(Math.Abs(runner.Elapsed - 0.5) < 0.001, $"elapsed should count simulated time, got {runner.Elapsed}");
    }

    private static void CutsceneParallelOverlaps()
    {
        var host = new FakeCutsceneHost();
        var player = SpawnNamed(host.Actors, "player", Vec2.Zero);
        var elder = SpawnNamed(host.Actors, "elder", Vec2.Zero);

        var runner = new CutsceneRunner(
            CutsceneJson.Deserialize("""
            { "steps": [
                { "type": "parallel", "steps": [
                    { "type": "moveActor", "actor": "player", "to": [4, 0], "speed": 64 },
                    { "type": "moveActor", "actor": "elder", "to": [0, 2], "speed": 128 },
                    { "type": "wait", "seconds": 0.5 }
                ]}
            ]}
            """),
            host);

        runner.Begin();
        runner.Tick(0.25);

        Check(player.Position.X > 0f, "the player should walk during the group, not after it");
        Check(elder.Position.Y > 0f, "the elder should walk at the same time as the player");
        Check(runner.Running, "the group lasts as long as its slowest child");

        // The player covers ~144.9 px at 64 px/s, so the group ends just after 2.26 s.
        runner.Tick(2.0);
        Check(runner.Running, "the slowest walker should still be going at 2.25 s");

        runner.Tick(0.1);
        Check(runner.Finished, "the group should finish once the slowest child arrives");
        Check(player.Position == new GridPos(4, 0).ToWorldCenter(host.TileSize), $"player should end on the cell centre, got {player.Position}");
        Check(elder.Position == new GridPos(0, 2).ToWorldCenter(host.TileSize), $"elder should end on the cell centre, got {elder.Position}");
        Check(elder.State == "idle", "a finished walk should settle back to idle");
    }

    private static void CutsceneParallelAnyMode()
    {
        var host = new FakeCutsceneHost();
        var runner = new CutsceneRunner(
            CutsceneJson.Deserialize("""
            { "steps": [
                { "type": "parallel", "mode": "any", "steps": [
                    { "type": "wait", "seconds": 0.25 },
                    { "type": "wait", "seconds": 5 },
                    { "type": "wait", "seconds": 9 }
                ]}
            ]}
            """),
            host);

        runner.Begin();
        runner.Tick(0.3);

        Check(runner.Finished, "any-mode should end at the first completed child");
        Check(Math.Abs(runner.Elapsed - 0.3) < 0.001, "the abandoned children must not extend the run");
    }

    private static void CutsceneSayWaitsForDialogue()
    {
        var host = new FakeCutsceneHost();
        var runner = new CutsceneRunner(
            CutsceneJson.Deserialize("""
            { "steps": [
                { "type": "say", "dialogue": "intro_line" },
                { "type": "setFlag", "flag": "after_line" }
            ]}
            """),
            host);

        runner.Begin();
        runner.Tick(0.016);

        Check(host.DialogueOpen, "the say step should have asked the host to open the dialogue");
        Check(host.Log.Contains("say:intro_line:-"), $"unexpected host log: {string.Join(",", host.Log)}");
        Check(runner.Running && !host.Vars.GetFlag("after_line"), "the cutscene must wait for the box");

        host.DismissDialogue();
        runner.Tick(0.016);

        Check(runner.Finished && host.Vars.GetFlag("after_line"), "closing the box should resume the cutscene");

        var unopenable = new FakeCutsceneHost { SaySucceeds = false };
        var brokenRunner = new CutsceneRunner(
            CutsceneJson.Deserialize("""{ "steps": [ { "type": "say", "dialogue": "missing_line" } ] }"""),
            unopenable);

        brokenRunner.Begin();
        brokenRunner.Tick(0.016);

        Check(
            brokenRunner.Finished && brokenRunner.Error is not null && brokenRunner.Error!.Contains("missing_line"),
            "a dialogue that will not open should be reported, not waited on");

        // A host that accepts the request and never shows the box must not hang the cutscene either.
        var silent = new FakeCutsceneHost { OpensDialogue = false };
        var silentRunner = new CutsceneRunner(
            CutsceneJson.Deserialize("""{ "steps": [ { "type": "say", "dialogue": "quiet_line" } ] }"""),
            silent);

        silentRunner.Begin();

        // The grace clock starts on the tick after the request, so 0.1 s cannot expire it yet.
        silentRunner.Tick(0.1);
        Check(silentRunner.Running, "the box may still arrive on a later tick");

        silentRunner.Tick(0.3);
        Check(silentRunner.Finished, "a box that never appears should be given up on");
        Check(silentRunner.Error is null, "giving up on an unshown box is not a load error");
    }

    private static void CutsceneMoveActorWalks()
    {
        var host = new FakeCutsceneHost();
        var player = SpawnNamed(host.Actors, "player", Vec2.Zero);

        var runner = new CutsceneRunner(
            CutsceneJson.Deserialize(
                """{ "steps": [ { "type": "moveActor", "actor": "player", "to": [3, 2], "speed": 96 } ] }"""),
            host);

        runner.Begin();
        runner.Tick(0.25);

        Check(player.Position.X > 0f && player.Position.Y > 0f, $"the walk should be under way, got {player.Position}");
        Check(player.State == "walk", $"a walking actor should say so, got '{player.State}'");
        Check(player.Facing == Facing.Right, $"the dominant axis is horizontal, so it should face right, got {player.Facing}");
        Check(player.Position != new GridPos(3, 2).ToWorldCenter(host.TileSize), "a quarter second should not arrive yet");

        runner.Tick(2.0);

        Check(runner.Finished, "the walk should finish");
        Check(
            player.Position == new GridPos(3, 2).ToWorldCenter(host.TileSize),
            $"the walk should land exactly on the cell centre, got {player.Position}");
        Check(player.State == "idle", "arriving should return the actor to idle");
    }

    private static void CutsceneCameraPan()
    {
        var host = new FakeCutsceneHost { CameraPosition = Vec2.Zero };
        var runner = new CutsceneRunner(
            CutsceneJson.Deserialize("""{ "steps": [ { "type": "cameraPan", "to": [10, 10], "seconds": 1.0 } ] }"""),
            host);

        var target = new GridPos(10, 10).ToWorldCenter(host.TileSize);

        runner.Begin();
        runner.Tick(0.5);

        Check(runner.Running, "a one second pan is not done at half a second");
        Check(Math.Abs(host.CameraPosition.X - (target.X * 0.5f)) < 1f, $"the pan should be half way, got {host.CameraPosition}");

        runner.Tick(0.5);

        Check(runner.Finished, "the pan should finish after its duration");
        Check(host.CameraPosition == target, $"the pan should land on the cell centre, got {host.CameraPosition}");
    }

    private static void CutsceneMissingActorFails()
    {
        var host = new FakeCutsceneHost();
        var runner = new CutsceneRunner(
            CutsceneJson.Deserialize(
                """{ "steps": [ { "type": "moveActor", "actor": "ghost", "to": [1, 1] }, { "type": "setFlag", "flag": "unreached" } ] }"""),
            host);

        runner.Begin();
        runner.Tick(0.1);

        Check(runner.Finished, "a missing actor must not leave the cutscene running");
        Check(runner.Error is not null && runner.Error!.Contains("ghost"), $"the error should name the actor, got '{runner.Error}'");
        Check(!host.Vars.GetFlag("unreached"), "a failed step ends the cutscene instead of skipping ahead");
    }

    private static void CutsceneReplaysFromStart()
    {
        var host = new FakeCutsceneHost();
        var runner = new CutsceneRunner(
            CutsceneJson.Deserialize("""{ "steps": [ { "type": "setFlag", "flag": "a" } ] }"""),
            host);

        runner.Begin();
        runner.Tick(0.016);
        Check(runner.Finished, "a single instant step finishes on its first tick");

        runner.Begin();
        Check(!runner.Finished && runner.Error is null, "begin should rewind the finished and error state");

        runner.Tick(0.016);
        Check(host.Log.Count(line => line == "flag:a=True") == 2, $"each run applies its steps once, log: {string.Join(",", host.Log)}");
    }

    private static void TriggerZoneFiresOncePerEntry()
    {
        var latch = new TriggerLatch(2);

        Check(!latch.Entered(0, inside: false), "standing on empty floor fires nothing");
        Check(latch.Entered(0, inside: true), "walking into a zone fires it");
        Check(!latch.Entered(0, inside: true), "staying inside must not fire again");

        Check(latch.Entered(1, inside: true), "a second zone latches on its own");
        Check(!latch.Entered(0, inside: true) && !latch.Entered(1, inside: true), "neither zone re-fires while occupied");

        Check(!latch.Entered(0, inside: false), "leaving does not fire");
        Check(latch.Entered(0, inside: true), "re-entering a zone fires it again");
        Check(!latch.Entered(1, inside: true), "the other zone is unaffected by the first");

        Check(!latch.Entered(7, inside: true), "an out-of-range index is ignored");
        Check(!latch.Entered(-1, inside: true), "a negative index is ignored");
    }

    private static void ShippedLevelCarriesTrigger()
    {
        // level01.json is hand-edited authoring content; a typo in it must fail here rather than
        // as a silent fall back to the demo level when the game opens.
        var path = Path.Combine(EditorSession.ProjectRoot(), "levels", "level01.json");
        var level = LevelJson.Load(path, DemoLevel.CreateCatalog());
        var trigger = level.Actors.All.FirstOrDefault(candidate => candidate.Name == "intro_trigger");

        Check(trigger?.Trigger is { CutsceneId: "intro" }, "the shipped level should carry the intro trigger");
        Check(trigger!.Trigger!.Once, "the shipped trigger should fire once");
        Check(trigger.Trigger.Width == 1 && trigger.Trigger.Height == 1, "the shipped trigger should be one cell");
    }

    private static void DemoCutsceneLoads()
    {
        var script = CutsceneJson.Load(EditorSession.ResolveCutscenePath("intro"));

        Check(script.Id == "intro", $"the demo cutscene should keep its id, got '{script.Id}'");
        Check(script.Steps.Count == 5, $"expected 5 top-level steps in the demo, got {script.Steps.Count}");
        Check(
            script.Steps[1] is ParallelStep { Steps.Count: 2 },
            "the demo should walk an actor and turn another at the same time");
    }

    private static void LevelTriggerRoundTrip()
    {
        var map = new TileMap(4, 3, 32);
        map.AddLayer("floor");

        var level = new Level("trig", map, new ActorRegistry());
        level.Actors.Spawn(new ActorSpawn(
            "trigger",
            new Vec2(48f, 48f),
            Facing.Down,
            "idle",
            "proc:trigger",
            0,
            "zone",
            string.Empty,
            new TriggerZone("intro", 2, 1, Once: false)));

        var json = LevelJson.Serialize(level);
        Check(json.Contains("\"trigger\""), "the writer should emit a trigger block");

        var loaded = LevelJson.Deserialize(json, new TileCatalog());
        var actor = loaded.Actors.All.FirstOrDefault(candidate => candidate.Name == "zone");

        Check(actor?.Trigger is not null, "the trigger should survive the round trip");
        Check(actor!.Trigger!.CutsceneId == "intro", $"the cutscene id should round trip, got '{actor.Trigger.CutsceneId}'");
        Check(actor.Trigger.Width == 2 && actor.Trigger.Height == 1, "the zone size should round trip");
        Check(!actor.Trigger.Once, "the repeat policy should round trip");
        var bounds = actor.Trigger.Bounds(actor.Position, 32);

        Check(
            MathF.Abs(bounds.Width - 64f) < 0.001f
            && MathF.Abs(bounds.Height - 32f) < 0.001f
            && MathF.Abs(bounds.Center.X - actor.Position.X) < 0.001f
            && MathF.Abs(bounds.Center.Y - actor.Position.Y) < 0.001f,
            $"a zone should be centred on its actor and measured in cells, got {bounds}");
    }

    private static void EditorCutsceneValidation()
    {
        Check(EditorSession.CutsceneExists(string.Empty), "an empty id means the actor triggers nothing");
        Check(EditorSession.CutsceneExists("intro"), "the shipped demo cutscene should resolve");
        Check(!EditorSession.CutsceneExists("no_such_cutscene"), "a missing file should be refused");
        Check(!EditorSession.CutsceneExists("../levels/level01"), "a path should be refused instead of probed");
    }

    private static void RejectFormat(string json, string because)
    {
        try
        {
            CutsceneJson.Deserialize(json);
        }
        catch (FormatException)
        {
            return;
        }

        throw new InvalidOperationException($"expected a FormatException: {because}");
    }

    private static string FormatMessage(string json)
    {
        try
        {
            CutsceneJson.Deserialize(json);
        }
        catch (FormatException ex)
        {
            return ex.Message;
        }

        throw new InvalidOperationException("expected a FormatException");
    }

    private static Actor SpawnNamed(ActorRegistry registry, string name, Vec2 position) =>
        registry.Spawn(new ActorSpawn("npc", position, Facing.Down, "idle", "proc:slime", 0, name));

    /// <summary>A host that records what the runner asked for, so a cutscene can be driven headlessly.</summary>
    private sealed class FakeCutsceneHost : ICutsceneHost
    {
        public List<string> Log { get; } = new();

        public GameVars Vars { get; } = new();

        public ActorRegistry Actors { get; } = new();

        /// <summary>Conversations dismissed so far; a say step waits for this to move.</summary>
        public int DialogueCompletions { get; private set; }

        /// <summary>Set by the test to close the box, which is what resumes a say step.</summary>
        public bool DialogueOpen { get; set; }

        /// <summary>Closes the box the way a finished conversation does.</summary>
        public void DismissDialogue()
        {
            DialogueOpen = false;
            DialogueCompletions++;
        }

        public bool SaySucceeds { get; set; } = true;

        public bool OpensDialogue { get; set; } = true;

        public string? LastMusic { get; private set; }

        public int TileSize => 32;

        public Vec2 CameraPosition { get; set; }

        public Actor? FindActor(string name) =>
            Actors.FirstOrDefault(actor => string.Equals(actor.Name, name, StringComparison.Ordinal));

        public bool TrySay(string dialogueId, string? nodeId)
        {
            Log.Add($"say:{dialogueId}:{nodeId ?? "-"}");

            if (!SaySucceeds)
            {
                return false;
            }

            DialogueOpen = OpensDialogue;
            return true;
        }

        public bool IsDialogueOpen => DialogueOpen;

        public bool PlaySound(string id, float volume, float pitch, float pan)
        {
            Log.Add($"sfx:{id}");
            return true;
        }

        public bool PlayMusic(MusicTrack track, float fadeSeconds)
        {
            LastMusic = track.Id;
            Log.Add($"music:{track.Id}");
            return true;
        }

        public void StopMusic(float fadeSeconds) => Log.Add("music:stop");

        public void SetFlag(string flag, bool value)
        {
            Vars.SetFlag(flag, value);
            Log.Add($"flag:{flag}={value}");
        }
    }

    private sealed class LogState : GameState
    {
        private readonly List<string> _log;

        public LogState(string name, List<string> log, bool blocksUpdate = false, bool blocksInput = false, bool blocksDraw = false)
        {
            Name = name;
            _log = log;
            BlocksUpdate = blocksUpdate;
            BlocksInput = blocksInput;
            BlocksDraw = blocksDraw;
        }

        public string Name { get; }

        public bool BlocksUpdate { get; }

        public bool BlocksInput { get; }

        public bool BlocksDraw { get; }

        public override bool BlocksUpdateBelow => BlocksUpdate;

        public override bool BlocksInputBelow => BlocksInput;

        public override bool BlocksDrawBelow => BlocksDraw;

        public override void Enter(in FrameTime time) => _log.Add($"{Name}:enter");

        public override void Exit() => _log.Add($"{Name}:exit");

        public override void Update(in FrameTime time) => _log.Add($"{Name}:update");
    }

    private sealed class FakeAudioBackend : IAudioBackend
    {
        public Dictionary<string, double> Assets { get; } = new(StringComparer.Ordinal);

        public bool[] MusicPlaying { get; } = new bool[2];

        public bool[] MusicPaused { get; } = new bool[2];

        public float[] MusicVolume { get; } = new float[2];

        public bool[] VoicePlaying { get; } = new bool[8];

        public float MasterVolume { get; private set; } = 1f;

        public int MusicVoiceCount => 2;

        public int SfxVoiceCount => 8;

        public AudioAsset? TryLoad(string id) =>
            Assets.TryGetValue(id, out var duration) ? new AudioAsset(id, duration) : null;

        public void StartMusic(int voice, AudioAsset asset, float volume, bool loop)
        {
            MusicPlaying[voice] = true;
            MusicPaused[voice] = false;
            MusicVolume[voice] = volume;
        }

        public void SetMusicVolume(int voice, float volume) => MusicVolume[voice] = volume;

        public void SetMusicPaused(int voice, bool paused) => MusicPaused[voice] = paused;

        public void StopMusic(int voice)
        {
            MusicPlaying[voice] = false;
            MusicVolume[voice] = 0f;
        }

        public void StartVoice(int voice, AudioAsset asset, float volume, float pitch, float pan)
        {
            VoicePlaying[voice] = true;
        }

        public void StopVoice(int voice) => VoicePlaying[voice] = false;

        public bool IsVoiceActive(int voice) => voice >= 0 && voice < VoicePlaying.Length && VoicePlaying[voice];

        public void SetMasterVolume(float volume) => MasterVolume = volume;
    }

    private sealed class TrackedDisposable : IDisposable
    {
        private readonly Action _onDispose;

        public TrackedDisposable(Action onDispose) => _onDispose = onDispose;

        public void Dispose() => _onDispose();
    }
}
