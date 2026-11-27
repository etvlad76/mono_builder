# MonoBuilder — handoff for the next agent

Written 2026-11-24, at the end of the session that built the in-game level editor, reviewed
2026-11-25 after the dialogue/UI pass, and extended the same day with the audio service and beat
clock (`DEV.md` §13). `HANDOFF.md` (this file) is project state;
`DEV.md` is the API reference and recipe book for the UI primitives and the dialogue system.
The source tree is still the source of truth.

---

## 1. What this project is

A reusable 2D game-creation framework and in-game authoring toolset (Super Mario Maker in
spirit) on **MonoGame DesktopGL / .NET 8**. Two projects:

| Project | Target | Contains |
|---|---|---|
| `src/Engine.Core` | `net8.0` | All rules, state, data. **Zero `Microsoft.Xna.Framework` references** — enforced by not referencing MonoGame at all. |
| `src/Engine.Runtime` | `net8.0` (DesktopGL) | Thin platform shell: window, `SpriteBatch`, textures, input capture, and the editor/gameplay scenes. |

Hard rules from `AGENTS.md` (read it; it is short):

- MonoGame stays in the shell. Game rules, entity logic, level data and serialization live in
  `Engine.Core` as plain C#.
- Characters/enemies/NPCs/objects share **one skin layout**; swapping appearance = pointing at a
  different PNG (or a `proc:` name). Never add a per-character sprite sheet.
- All authored content saves to human-readable JSON.
- Propose two options and wait for approval before implementing a new system; one system per
  session; verification stops at `dotnet build` (0 errors) plus headless smoke tests.

---

## 2. Build, run, verify

```bash
dotnet build MonoBuilder.slnx                 # expect 0 errors, 0 warnings

# Headless self test (no window, no graphics device):
dotnet run --project src/Engine.Runtime/Engine.Runtime.csproj --no-build -- --selftest
# -> "62 passed, 0 failed"

# Regenerate the procedural placeholder skins and exit:
src/Engine.Runtime/bin/Debug/net8.0/Engine.Runtime.exe --dump-skins <absolute dir>

# Play - easiest for a developer on this machine: double-click MonoBuilder.cmd in the repo root.
#   Dev convenience only: it cd's to the repo root and runs `dotnet run` on the current source,
#   passes arguments through (`MonoBuilder.cmd --selftest`), and pauses on failure so a compile
#   error stays readable. Not a build artifact and not shipped - see DEV.md section 17.
dotnet run --project src/Engine.Runtime/Engine.Runtime.csproj      # the same thing from a shell

# Play the already-built output directly (skips the SDK build step):
powershell.exe -NoProfile -Command "Start-Process -FilePath 'src/Engine.Runtime/bin/Debug/net8.0/Engine.Runtime.exe' -WorkingDirectory (Get-Location).Path"
```

**Close the game window before building.** The running process locks
`src/Engine.Runtime/bin/Debug/net8.0/Engine.Core.dll` and the build fails with MSB3027/MSB3021
after ~10 retries. Kill the specific PID (`Stop-Process -Id <pid> -Force`), not by name.

The window is 960x576 client pixels. `levels/level01.json` is the live demo level; the editor
loads it at startup and Ctrl+S overwrites it.

---

## 3. File map

### Engine.Core

| File | Role |
|---|---|
| `Maths/Vec2.cs`, `Rect.cs`, `GridPos.cs`, `Facing.cs` | Value types. `FacingExtensions` maps deltas to facings and facings to skin rows. |
| `Maths/Interpolated2.cs` | Previous/current pair for render interpolation. |
| `Maths/Camera2D.cs` | `Position` = world point at the **viewport centre**; `Zoom` clamped 0.5–4; `ScreenToWorld`, `WorldToScreen`, `Moved`, `ZoomedAt` (cursor-anchored). `Identity` puts the world origin at the screen centre. |
| `Input/InputSnapshot.cs` | Immutable per-step input: `Held`/`Pressed`/`Released` flags, `MoveAxis`, `Pointer`, `TypedText`. `InputButton` carries gameplay buttons plus authoring ones (`EditorToggle`, `Playtest`, `Save`, `Cycle`, `Backspace`, `Submit`, `Escape`). |
| `Input/PointerState.cs` | Mouse position (window pixels, Y down), L/R/M held, `LeftPressed`, `WheelDelta` in notches. |
| `World/TileMap.cs`, `TileLayer.cs`, `TileCatalog.cs`, `TileId.cs` | Grid, named layers, per-tile solidity. Out-of-bounds counts as solid. |
| `Actors/Actor.cs`, `ActorRegistry.cs`, `ActorSpawn.cs`, `ActorId.cs` | Actors with `TypeId`, `SkinId`, `DialogueId`, `Name`, `Layer`, `Facing`, `State`, `Animation`, `RenderPosition`. Ids are never reused. |
| `Ui/UiNode.cs`, `UiLayout.cs`, `UiFrame.cs`, `UiAnchor.cs`, `TextLayout.cs`, `GameVars.cs` | Anchored UI tree and solver (anchor + pivot + offset, column/row stacking, stretch), 5x7 text wrap/reveal metrics, and the session flag/item store. Zero MonoGame. |
| `Dialogue/DialogueScript.cs`, `DialogueJson.cs`, `DialogueRunner.cs` | Dialogue model (speakers, nodes, choices, effects), tolerant JSON reader that rejects dangling targets, and the typewriter/gate/effect runner. |
| `Animation/*` | Clips (idle/walk/interact/state); walk is distance-driven, interact is tick-driven. |
| `Skin/*` | `SkinTemplate` (the layout contract), `ProceduralSkinGenerator`, `SkinPalette`, `SkinImage`. |
| `Serialization/Level.cs` | Level = name + `TileMap` + `ActorRegistry`. |
| `Serialization/LevelJson.cs` | Hand-written JSON writer/reader. See section 6. |
| `States/StateStack.cs`, `IGameState.cs` | Deferred push/pop/replace; `BlocksUpdateBelow`, `BlocksInputBelow`, `BlocksDrawBelow`. |
| `Time/FixedStepClock.cs`, `FrameTime.cs` | 60 Hz simulation with interpolation alpha and a catch-up clamp. |
| `Assets/AssetCache.cs`, `DisposableAssetCache.cs` | Load-once caches with eviction. |
| `Audio/IAudioBackend.cs` | The audio seam: load, music voices, one-shot voices, volume, pause, master. No MonoGame types. |
| `Audio/AudioDirector.cs`, `AudioMix.cs`, `MusicChannel.cs` | Policy: scene-facing API, master/music/sfx buses, track with loop, fades and crossfade. |
| `Audio/MusicClock.cs`, `BeatEvent.cs` | Beat/bar/loop timeline advanced by the fixed step, plus the crossing event it emits. |
| `Audio/SfxPool.cs` | Pooled one-shots: retrigger cooldown, per-sound cap, oldest-voice stealing. |
| `Audio/MusicTrack.cs`, `AudioClip.cs`, `AudioAsset.cs` | Authored `music` block, a one-shot request, a loaded asset. |
| `Audio/ProceduralAudio.cs` | `proc:` WAV synthesis (metronome + click/thud/chime). The audio twin of `proc:` skins. |

### Engine.Runtime

| File | Role |
|---|---|
| `EngineGame.cs` | Window, `SpriteBatch`, `TextureCache`, `SkinLibrary`, input source, fixed-step loop. Draws in two passes: world through the active state's camera, then screen-space UI with no transform. Hooks `Window.TextInput` → `KeyboardInputSource.PushText`. |
| `Editor/EditorSession.cs` | Owns the `Level`, `SavePath`, `Dirty`, `Status`, `Camera`, `Viewport`, `SkinExists`. `Save()`, `CloneForPlaytest()`, `LoadOrCreate()`, `ResolveLevelPath()`. |
| `Editor/EditorScene.cs` | The editor itself: tool/selection/drag state, camera, painting, actor placement, inspector commit, keyboard routing. |
| `Editor/EditorLayout.cs` | Panel rects, computed once per frame and shared by draw **and** hit-test. |
| `Editor/EditorPalette.cs` | 9 stamps (select, floor, empty floor, wall, empty wall, player, slime, crate, npc) + `LayoutRows`. |
| `Editor/EditorInspector.cs` | Field focus + text buffer + `Layout` rows + `Commit`. |
| `Editor/EditorOverlay.cs` | Draws status bar, hint bar, palette, inspector. |
| `Editor/BitmapFont.cs` | Procedural 5x7 font (no content pipeline). Uppercase; unknown chars advance blank. |
| `Editor/DemoLevel.cs` | The fallback level (30x18, tile size 32) and the tile catalog (1 floor, 2 wall solid). |
| `Scenes/PlaytestScene.cs` | Plays a serialized clone of the level; F1/F5 return to the editor; Esc/P pushes `PauseOverlay`. |
| `Scenes/IDrawableState.cs` | `IDrawableState` (world pass, exposes `Camera`) and `IScreenDrawableState.DrawScreen`. |
| `Scenes/PauseOverlay.cs` | Dimmed overlay, blocks update/input but not draw. |
| `Scenes/DialogueOverlay.cs` | The dialogue box as a non-blocking overlay: blocks input only, so the world keeps simulating behind it. Solves once per draw and keeps those frames for hit-testing, so a click lands on the row that was actually on screen. |
| `Scenes/HudView.cs` | Playtest HUD built from `GameVars`: one bar per held item (`count/high-water`), plus a line of set flags. Knows no key names. |
| `Ui/UiRenderer.cs` | Draws solved `UiFrame`s: panels, selectable rows, labels, bars, skin-cropped portraits. The only place UI becomes pixels. |
| `Graphics/SpriteRenderer.cs` | Tiles, actors, outlines, arbitrary skin frames; `WorldTransform` matrix from `Camera`. |
| `Graphics/SkinLibrary.cs`, `TextureCache.cs` | `proc:name` textures generated on demand; other ids are PNG paths under `Assets/`. `Exists()` validates, `TryGet()` never throws. |
| `Input/KeyboardInputSource.cs` | Polls keyboard + mouse into one `InputSnapshot`; typed characters arrive via the window's text-input event and are queued until the next poll. |
| `Audio/MonoGameAudioBackend.cs` | WAV/`proc:` decoding to `SoundEffect`, two music instances, 24 pooled one-shot instances with per-sound reuse, and a silent fallback if the device fails. |
| `Diagnostics/SelfTest.cs` | 47 headless cases covering the stack, clock, cache, interpolation, facing, tile map, actors, draw order, JSON, skins (including PNG header conformance), animation, camera, editor, dialogue (JSON, gates, effects, runner), UI layout/text and audio (music block, beat clock, crossfade, SFX policy, mix, procedural WAV). |

---

## 4. Editor (what exists today)

Startup: `EditorSession.LoadOrCreate()` reads `levels/level01.json` if present (status
`LOADED LEVEL01.JSON`), otherwise builds `DemoLevel` (status `NEW LEVEL (NOTHING SAVED YET)`).
A file that cannot be read falls back to the demo with the error in the status bar, and the
unreadable file is first copied to `<name>.bak` so the next Ctrl+S cannot destroy the only copy.
The tool always opens.

### Layout (960x576)

```
+--------------------------------------------------+
| status bar, 24 px                                 |
+--------+--------------------------------+--------+
| palette| world viewport                 |inspector|
| 200 px | 520 px                         | 240 px |
+--------+--------------------------------+--------+
| hint bar, 24 px                                   |
+--------------------------------------------------+
```

At the default camera the map (30x18 @32 px = 960x576) is centred and 1:1, so **screen
coordinates equal world coordinates**. Handy targets:

- crate cell (17,9) → client `(560,304)`
- palette rows: x 8..192, first header y 32, rows 26 px tall
- inspector rows: x 732..948; NAME y 58, TYPE 96, SKIN 134, DIALOGUE 172, CUTSCENE 210,
  TRIGGER 248 (only when the actor is a trigger), FACING 286, STATE 324, LAYER 362, DELETE 400
  (each 38 px tall, 438 px total inside the 528 px panel; without the TRIGGER row every later
  row moves up by one)

### Controls

| Input | Action |
|---|---|
| F1 / F5 | Swap to playtest (same session, no disk round trip); F1/F5 returns |
| Ctrl+S | Save to `<repo>/levels/level01.json` (the chord does not also count as the S pan key) |
| MMB drag | Pan camera (world units, scaled by zoom) |
| Wheel | Zoom through 0.5 / 1 / 2 / 3 / 4, anchored at the cursor |
| WASD / arrows | Pan — **suppressed while a text field has focus** |
| LMB | Paint the selected stamp, place an actor, or select/drag an actor |
| RMB | Erase the selected layer's tile, or delete the actor under the cursor |
| Palette click | Choose a stamp |
| Inspector NAME / SKIN / DIALOGUE / STATE click | Begin editing that field |
| Typed characters, Backspace | Edit the focused field |
| Enter / Tab | Commit the field |
| Esc | Cancel the field |
| FACING row click | Cycle down → left → right → up |
| LAYER row click | Cycle 0..3 |
| CUTSCENE row click | Type a cutscene id: the actor becomes a trigger zone (empty clears it) |
| TRIGGER row click | Toggle the zone between once and every time |
| DELETE ACTOR row click | Despawn the selected actor |

Editor commits validate both text rules the same way (`EditorInspector.Commit` sets `Error` and
returns false, the scene shows it in the status bar and discards the buffer):

- `NAME` cannot be empty or whitespace — every actor is addressed by name in JSON and gameplay.
- `SKIN` is checked through `EditorSession.SkinExists`: a `proc:` name passes, a file must exist
  **and** its PNG header must be exactly 256x64. Anything else is rejected with `unknown skin '...'`.
- `DIALOGUE` is checked through `EditorSession.DialogueExists`: empty clears it, anything with a
  path separator is refused, otherwise `<repo>/dialogues/<id>.json` must exist (`unknown dialogue '...'`).

`levels/level01.json` path is resolved by walking up from `AppContext.BaseDirectory` to the
`MonoBuilder.slnx` marker, so saves land in the repo, not in `bin/`.

---

## 5. Skins (the layout contract)

`SkinTemplate`: **256x64 PNG, 16x16 cells, 16 columns x 4 facing rows** (row 0 = down, 1 = left,
2 = right, 3 = up). Columns: idle 0–1, walk 2–5, interact 6–9, state 10–13; columns 14–15 are
reserved and unused. A frame outside its clip clamps to that clip's first or last column, so a
bad index never samples the next clip or a reserved cell. `RequireConformance` rejects any other
size loudly, and `SkinLibrary.Exists` reads the PNG header (`PngHeader`) so a wrong-sized sheet
is refused when it is typed into the inspector rather than when it is first drawn.

- `proc:name` → generated from a deterministic palette (`SkinPalette.FromSeed`), style picked
  from the name (`slime` = blob, `crate` = box, anything else = humanoid). Cached per id.
- anything else → PNG path under `Assets/`, loaded once and validated.
- `--dump-skins <dir>` writes `template.png`, `slime.png`, `crate.png` for hand editing.

---

## 6. Level JSON format

Written by hand in `LevelJson.Serialize` (not `JsonSerializer`) so tile arrays are **one map row
per line**. `levels/level01.json` is 88 lines today, down from 1131.

```json
{
  "name": "level01",
  "width": 30,
  "height": 18,
  "tileSize": 32,
  "music": {
    "track": "proc:metronome",
    "bpm": 120,
    "beatsPerBar": 4,
    "offset": 0,
    "volume": 0.6,
    "loop": true
  },
  "layers": [
    {
      "name": "floor",
      "visible": true,
      "tiles": [
        1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1,
        ...
      ]
    }
  ],
  "actors": [
    {
      "name": "crate_01",
      "typeId": "crate",
      "skinId": "proc:crate",
      "dialogueId": "elder_intro",
      "x": 560,
      "y": 304,
      "facing": "Down",
      "state": "idle",
      "layer": 0
    }
  ]
}
```

Reader rules (`LevelJson.Deserialize`):

- Accepts the row layout **and** the old flat `[1, 2, 2, 1]` array (verified against the file
  written by the previous build), plus nested rows.
- Property lookup is case-insensitive; comments and trailing commas are tolerated.
- `skinId` and `dialogueId` are omitted when empty; `tileSize` defaults to 16; missing
  `width`/`height` is a `FormatException`; `facing` falls back to `Down`, `state` to `idle`.
- If you add a field, update **both** the writer (`AppendActor` / `AppendLayer` / `AppendMusic`) and
  the readers.
- `trigger` is an optional nested block (`cutscene`, `size`, `once`), read by `ReadTrigger`. It is
  written only when the block names a cutscene, and a block without one reads back as no trigger.
  See section 12.
- `music` is read by `ReadMusic`: `track` is the only required field, a block without one is
  silence, and missing values fall back to 120 BPM, 4 beats per bar, volume 0.7 and looping on.

### Music block (`music`)

```json
"music": { "track": "proc:metronome", "bpm": 120, "beatsPerBar": 4,
           "offset": 0, "volume": 0.6, "loop": true }
```

| Field | Default | Meaning |
|---|---|---|
| `track` | required | `proc:` name or a WAV path under `Assets/`, e.g. `audio/boss.wav`. |
| `bpm` | 120 | Tempo of the beat grid. |
| `beatsPerBar` | 4 | Meter; drives `BeatInBar`/`BarIndex`/`BarPhase`. |
| `offset` | 0 | Seconds before beat 0 (lead-in silence); the clock holds the grid until then. |
| `loopSeconds` | 0 | Musical loop length when the loop point is not the file end. Omitted when 0. |
| `volume` | 0.7 | Per-track gain before the music bus. |
| `loop` | true | `false` makes it a stinger that clears itself at the asset duration. |

The loop point must be a whole number of bars, or bar numbers shift by the remainder on every
repeat. `EditorSession.CloneForPlaytest()` round-trips the block with the rest of the level.

`EditorSession.CloneForPlaytest()` is serialize→deserialize, so the playtest always exercises the
same code path the file does.

### Dialogue files — `dialogues/<id>.json`

One file per conversation, addressed by the `dialogueId` on an actor (the editor's DIALOGUE row).

```json
{
  "id": "elder_intro",
  "start": "greet",
  "speed": 45,
  "speakers": { "elder": { "name": "ELDER WYNN", "skinId": "proc:elder" } },
  "nodes": {
    "greet": { "speaker": "elder", "text": "...", "effects": [ { "setFlag": "met_elder" } ], "next": "offer" },
    "offer": { "speaker": "elder", "text": "...", "choices": [
        { "text": "Thank you.", "next": "given" },
        { "text": "Another?", "next": "more", "needsItem": "apple" } ] },
    "given": { "speaker": "elder", "text": "...", "effects": [ { "giveItem": "apple", "amount": 3 } ] }
  }
}
```

- Node ids are the object keys; `speed` is characters per second and 0 inherits the script value.
- Effects are one-key objects: `setFlag`, `clearFlag`, `giveItem`, `takeItem` (+ optional `amount`).
  They compile into `GameVars`, which is session-only and never written to the level file.
- `needsFlag` / `needsItem` hide a choice from the list instead of greying it out.
- No `next` and no choices ends the conversation. A `next` naming a missing node is a
  `FormatException` at load, as is a `start` that does not exist.
- Effects fire once per run per node, so a loop cannot hand out the same apple twice. A new
  conversation (new runner) applies them again.
- The portrait is `portrait` → speaker `skinId` → the talking actor's skin, cropped from the
  16x16 idle cell and drawn into a 96x96 box. No per-character portrait art exists or is needed.

### UI primitives

Full property reference, anchoring rules, renderer palette and copy-paste recipes are in
`DEV.md` §2–§7; this is the short version.

`UiNode` tree → `UiLayout.Solve(root, viewport)` → flat `UiFrame`s, which both `UiRenderer` and
the hit-test read. A node states a `Size` or measures its content; a zero axis across a column
stretches to the parent's content width. Anchors and pivots apply to the **root** of a solve;
inside a parent, its `Flow` decides. Text metrics live in `TextLayout`, which mirrors
`BitmapFont`'s advance so wrapped text measures and draws identically.

### Playtest controls

| Input | Action |
|---|---|
| WASD / arrows | Move |
| E | Interact: nearest actor with a `dialogueId` talks, else the nearest crate opens |
| Space / Enter / LMB | Advance the dialogue, or pick the highlighted answer |
| Up / Down | Move the answer highlight |
| Esc / P | Pause overlay |
| F1 / F5 | Back to the editor |

---

## 7. Audio — music, SFX and the beat clock

`Engine.Core/Audio` holds the policy; `Engine.Runtime/Audio/MonoGameAudioBackend.cs` is the driver.

```
levels/*.json "music" ─► MusicTrack ─► AudioDirector ─► IAudioBackend ─► SoundEffectInstance banks
                                       MusicChannel (loop, fades, crossfade)
                                       MusicClock (beat/bar, crossing events)
                                       SfxPool (cooldown, cap, steal)
                                       AudioMix (master/music/sfx)
```

- **Why a core clock.** Music plays as `SoundEffectInstance`s because that is the only MonoGame
  path with per-track volume and two overlapping tracks (a real crossfade). It reports no
  playback position - `Song`/`MediaPlayer` does, but with one global volume and no overlap - so
  `MusicClock` advances by the fixed step and gameplay reads it. Deterministic and testable; the
  accepted cost is drift if the device stalls (§9).
- **Music.** `Play(track, fadeIn)`, `Crossfade(track, seconds)`, `Stop(fadeSeconds)`. Two backend
  voices; fades step per `Update`, so the old voice ramps down while the new one ramps up. A
  non-looping track clears itself at the asset duration. An immediate `Stop` is used on scene
  exit because a fade needs updates that the editor does not produce.
- **Beat clock.** `MusicClock` exposes `SongSeconds`, `MusicSeconds`, `ElapsedBeats`, `Beat`,
  `BeatInLoop`, `BeatInBar`, `BarIndex`, `LoopIndex`, `BeatPhase`, `BarPhase`, `LoopPositionSeconds`
  and `SecondsToNextBeat`. `Advance(dt, list)` appends a `BeatEvent` per boundary crossed. Absolute
  beats keep counting across loops; bar/loop counters wrap. `OffsetSeconds` holds the grid during
  a lead-in; beat 0 fires on the first step at or after the downbeat.
- **Triggers.** `AudioDirector.Beat` and `Bar` events, or `ScheduleOnBeat(callback)` for a one-shot
  on the next boundary. They run inside `AudioDirector.Update`, on the simulation thread, so a
  handler may mutate gameplay state directly.
- **SFX.** `SfxPool`: 24 voices, 40 ms default per-sound cooldown, 4 voices per sound, oldest-voice
  stealing when the bank is full, and slots reclaimed from `IAudioBackend.IsVoiceActive` instead of
  counted down. `Configure(id, cooldown, maxVoices)` overrides per sound; `Dropped`/`Stolen` are
  counters for tuning, not logs.
- **Mix.** `AudioMix.Master` is published to `SoundEffect.MasterVolume` (device-wide, affects
  playing voices); `Music`/`Sfx` are bus gains applied per voice on start/update, plus mutes.
- **Pause.** `AudioDirector.SetPaused` pauses the music instances *and* the clock and cuts in-flight
  one-shots. `PauseOverlay.Enter/Exit` calls it, so resuming never leaves the beat behind the track.
- **Demo content.** `proc:metronome` is two bars of 120 BPM 4/4 clicks (4.000 s, accented
  downbeat), plus `proc:click`, `proc:thud`, `proc:chime`; all are synthesised as 16-bit PCM WAV by
  `ProceduralAudio`. `levels/level01.json` and `DemoLevel` declare the metronome. During playtest a
  bar-length progress line and a shrinking beat square draw at the top of the screen, and opening a
  crate plays `proc:thud` - the one authored SFX, which exercises the pooled path.

## 8. State at handoff — what was actually verified

- `dotnet build MonoBuilder.slnx`: **0 errors, 0 warnings**.
- `--selftest`: **47/47**. The JSON case also asserts one row per line for a 3-row map and that a
  hand-written flat-array document still loads. Seven dialogue/UI cases and twelve audio cases were
  added on 2026-11-25; none of them open a window, because the solver, runner, clock and audio
  policy are pure core code (the audio cases use `FakeAudioBackend`).
- Live, with injected input (see `.captures/`): the editor loads the saved level, paints, drags
  actors, saves with Ctrl+S, survives F5 → playtest → F5, and reloads the saved file on restart.
- Live on 2026-11-25, real window: F1 → playtest, E beside the elder opens the box, the greet line
  types out behind the live map, confirm walks greet → offer → (answer) `given` → `done` → close,
  the apple effect lands as `APPLE 3/3` with a full HUD bar, and a second conversation lists the
  `needsItem` answer because three apples are held. This was the first time the box was *seen*;
  before it had only been solved headlessly — and it draws correctly as built.
- Text fields were driven with real keystrokes end to end: click NAME → 8 backspaces →
  `crate_boss` → Enter → `*` dirty; click SKIN → 10 backspaces → `proc:slime` → Enter → the
  actor redrew as a slime; Ctrl+S wrote both; restart reloaded them; both were then restored to
  `crate_01` / `proc:crate` and saved again.
- Audio, 2026-11-25: F1 entered playtest with the beat bar drawing and advancing at the top of the
  screen, F1 returned to the editor, and a second F1 started the track again. Captures:
  `audio-01-playtest.png`, `audio-02-editor-return.png`, `audio-03-playtest-again.png`.
  **Audibility was not checked** - the bar proves the clock and the track are live, not that the
  speakers mix correctly.

Screenshots live in `.captures/` (git-ignored territory, safe to delete):
`text-01-loaded.png` (old flat file loaded), `text-03-name-focus.png` (field focused, seeded
buffer), `text-04-name-committed.png` (rename landed, dirty), `text-06-skin-committed.png`
(skin landed, actor redrawn), `text-12-final.png` (restored, `SAVED LEVEL01.JSON (3 ACTORS)`),
plus older `editor-final.png`, `playtest-final.png`, `paint-final.png`.

Dialogue captures from the 2026-11-25 run: `dialogue-01-typing.png` (greet line revealed, portrait
cropped from `proc:elder`, HUD flag line), `dialogue-02-offer.png` (the `given` node after answering,
HUD apple bar at 3/3), `dialogue-03-choices.png` (offer node: wrapped text, four answers with the
first highlighted, apple bar and flag line above).

### Fixes applied 2026-11-25 (review session)

1. Duplicate layer names threw `InvalidOperationException` out of `LoadOrCreate` and crashed
   startup. The fallback catch now includes it, and every failed load copies the file to `.bak`
   first (previously Ctrl+S then overwrote the unreadable file).
2. Ctrl+S also fed the S pan axis. `KeyboardInputSource` now treats the chord as Save only, so
   holding it no longer drifts the camera (measured before: 175 px over 30 held steps).
3. `Actor.Layer` was written, serialized and editable but never read. `ActorDrawOrder` (core)
   now sorts both scenes by layer then Y, and editor picking uses the inverse order.
4. Empty actor names were accepted. `EditorInspector.Commit` refuses blank/whitespace names.
5. `SkinLibrary.Exists` only checked that a file existed. It now reads the PNG IHDR header
   (`Engine.Core/Assets/PngHeader.cs`) and requires exactly 256x64.
6. `SkinTemplate.FrameRect` clamped to the last sheet column. It now clamps inside the clip, and
   the dead `definition` local is gone.
7. Painting onto a layer the palette names but the map lacks now reports
   `paint layer N does not exist` instead of silently doing nothing.

### Review pass 2026-11-25 — dialogue and UI

A fresh-eyes cut of the dialogue/UI surface. Everything removed was provably unused:

- `UiNodeKind.Spacer` — no caller ever built one; rhythm comes from panel `Spacing`.
- `UiTone.Panel` — tones are only ever applied to text; the renderer's default covers panels.
- `UiNode.Facing` / `UiFrame.Facing` — nothing set it, so the portrait always drew the idle
  down-facing cell. The renderer now passes `Facing.Down` itself. Add the field back the day a
  real caller needs a different row.
- `TextLayout.Length` — dead helper.
- `GameVars.TakeItemInternal` — `TakeItem` now clamps directly (it returned a count nobody read).
- `PlaytestScene.Vars` and `DialogueOverlay.Runner` — public accessors nothing read.
- `DialogueOverlay` solved its tree twice per frame (draw, then hit-test). It now keeps the frames
  from the draw and hit-tests those — fewer solves, and the row you click is the row you saw.

Kept on purpose: `UiLayout`'s default portrait/bar sizes (the primitives' contract), the HUD's flag
line (the only visible proof that `setFlag` did something), and the crate-open fallback in
`PlaytestScene` (a stateful-object demo that predates dialogue).

### Defects found and fixed this session

1. Typing in a field panned the map, because W/A/S/D are also pan keys. `UpdateCamera` now takes
   `allowKeyboardPan` and the editor passes `_inspector.Focus == InspectorField.None`.
2. `_` rendered as a blank space (the font had aliased `_` as its space glyph), so `crate_01`
   read as `CRATE 01`. `_` is a real glyph now and space gets an empty glyph.

### Dead surface removed this session

- `InputButton.Delete` and the `Keys.Delete` mapping (nothing read it; RMB erases).
- `PointerState.RightPressed` and its constructor parameter (right-*held* is what erasing uses).
- `InputSnapshot.Modifiers`, `IsHeld(InputModifiers)` and the constructor parameter (the Ctrl+S
  chord is detected inside `KeyboardInputSource`; nothing read modifiers off the snapshot).
  `InputModifiers` itself remains, used for chord detection.

---

### Audio pass 2026-11-25

Built §7 end to end: core service, MonoGame backend, level `music` block, twelve headless cases
(47/47 total). Fresh-eyes review caught two defects before handoff:

1. `PlaytestScene` rebuilt `EditorScene` and `PauseOverlay` **without** the `AudioDirector`, so
   music and pausing would have died after one F1 round trip. Fixed, and confirmed live by the
   second playtest capture.
2. A non-looping track left the beat clock counting after the asset ended. `MusicChannel` now
   clears itself when `Clock.MusicSeconds` reaches the asset duration.

Also from that pass: a failed audio id is remembered, so a missing sound logs once instead of on
every trigger; and `MusicChannel` keeps the beat events from the step that ended a stinger rather
than swallowing the last beat.

## 9. Known limitations / not built

- No undo/redo, no multi-select, no marquee, no map resize, no layer add/remove/visibility UI.
- Palette is a fixed 9-stamp list with no scrolling; it fits exactly in 576 px today.
- The text buffer has no caret movement, Home/End or selection; it seeds with the current value
  and appends, so replacing a value means backspacing it out.
- Selection (`_selected`) lives in `EditorScene`, which is recreated on return from playtest, so
  the inspector is empty after F5.
- Painting only targets the two demo layers (floor = 0, walls = 1).

- The dialogue box measures its content and is bottom-anchored, with no scrolling or paging: a
  very long line plus many answers can push its top edge off-screen.
- Dialogue has no camera move, voice, per-emotion portrait or resumed-conversation state, and no
  writer — files are hand-authored, which is the intended authoring workflow.
- No actor property bag beyond name/type/skin/facing/state/layer; no spawn-point concept.
- `levels/level01.json` is the only level; there is no level list or new/open UI.
- Playtest camera is fixed on the map centre (no follow).

- **Audio.** WAV only (the shell decodes bytes with `SoundEffect.FromStream`; MP3/OGG need the
  content pipeline), no positional/3D audio, no filters or reverb, no SFX fade-out, no per-level
  cue sheet, and no editor music picker - the `music` block is hand-authored like everything else.
- **Beat drift.** The clock is simulation time, not the decoder's position: a device stall or a
  file whose real tempo differs from the authored BPM drifts the beat from the audible click until
  the track restarts. Loops must be a whole number of bars or bar numbers shift every repeat.

---

## 10. Gotchas worth knowing before you touch anything

- **DLL lock.** Close the game before `dotnet build`; kill by PID, never by process-name pattern.
- **`Camera2D.Identity` centres the world origin.** Any new scene must set an explicit camera or
  content shifts by half a viewport. The editor and playtest both centre on the map.
- **Two draw passes.** World content implements `IDrawableState` (camera matrix); UI implements
  `IScreenDrawableState` and is drawn untransformed. Editor chrome must never be in the world pass.
- **`BitmapFont` is 5x7 and uppercase-only**; unsupported characters advance blank, so a status
  string with a new symbol can silently lose it. Check the glyph table in `BitmapFont.Source`.
- **`Engine.Core` must stay MonoGame-free.** Adding a `using Microsoft.Xna.Framework` there breaks
  the core/shell split that the whole design rests on.
- **Input edges are per fixed step**, not per render frame; injected keys need ~40 ms holds so a
  60 Hz poll sees the down and up separately.
- **Injecting gameplay keys:** `.captures/press.ps1 -Key e|space|enter|up|down|esc|left|right`
  sends a single gameplay key; `.captures/keys.ps1` handles `ctrl+s` / `f1` / `f5` / `tab`. The
  window can take several seconds to appear after `Start-Process`, and both scripts answer
  `no window` (exit 1) when it is not up yet — wait and retry instead of assuming the key landed
  (a whole first run of the dialogue capture went to the editor this way).
- `.captures/type.ps1` injects text (`-Text`, `-Backspaces`, `-Enter`) and refuses to type unless
  the game window is actually foreground. `.captures/shot.ps1` screenshots and can click
  (`-ClickX/-ClickY`); `.captures/keys.ps1` sends chords (`ctrl+s`, `f1`, `f5`, `tab`);
  `.captures/paint.ps1` clicks a palette stamp and drags across the map. Blind key injection has
  previously typed into the user's chat prompt — always check foreground first.
- **Version control:** the git repo is the *parent* directory (`my_stuff`), it has **no commits at
  all**, and `mono_builder/` is untracked. Do not assume any history exists to diff against.
- **`Engine.Core` is audio-agnostic too.** `IAudioBackend` is the seam; a `SoundEffect` or
  `MediaPlayer` type in the core breaks the same boundary the renderer respects.
- **Music only advances inside `AudioDirector.Update`**, which `PlaytestScene` calls every step,
  including under the dialogue box. Leaving playtest stops music immediately; a fade would never
  finish because the editor does not drive audio.
- **`SoundEffect.MasterVolume` is process-global.** The backend owns it and resets it to 1 on
  dispose; never set it from gameplay.
- **Pause freezes the beat and the track together** because `PauseOverlay` blocks the playtest
  update. Do not "fix" the beat by advancing audio from the shell: that is how the two drift apart.
- **A new level field needs both sides**, `music` included: `Serialize`/`AppendMusic` and
  `Deserialize`/`ReadMusic`.

---

## 11. Sensible next steps

1. Undo/redo (command list over `Level` mutations, or serialize snapshots per edit).
2. Persist selection across playtest, and remember palette/camera per session.
3. Palette scrolling and layer visibility toggles once the stamp list outgrows the panel.
4. Per-actor property bag in JSON (typed key/value) instead of fixed columns.
5. Map resize and a level list (`levels/*.json`) with new/open/save-as.
6. Camera follow in playtest, so authored levels can be larger than one screen.
7. Authored SFX/cue tables (`"sfx": [ { "id": …, "atBeat": 16 } ]`) on top of the beat clock.
8. An editor row or catalog so a level's track is picked rather than hand-typed.
9. A position-following audio backend (`Song`/`MediaPlayer` or a decoder that reports position)
   behind `IAudioBackend` if beat drift ever matters in practice.

---

## 12. Cutscenes and trigger zones

A cutscene is a step list in `cutscenes/<id>.json`; a trigger zone is an **actor with a `trigger`
block**, and walking the player into it starts the cutscene. Full authoring reference is `DEV.md`
section 18; this is the state of it.

| Piece | Where |
|---|---|
| Step model, reader, runner, host seam | `Engine.Core/Cutscene/` (pure C#, headless-testable) |
| Load / tick / failure reporting | `Engine.Runtime/Cutscene/CutsceneDirector.cs` |
| Host implementation | `PlaytestScene` (`ICutsceneHost`, explicit implementation) |
| Content | `cutscenes/intro.json`, plus `intro_trigger` in `levels/level01.json` |
| Editor surface | palette row `trigger`; inspector rows `CUTSCENE` and `TRIGGER` |

Behaviour worth knowing before changing it:

- **One rule for the format:** every node is an object with a `type`; containers carry `steps`; the
  top level is an implicit sequence. `parallel` defaults to `mode: "all"`, and `mode: "any"` ends
  the group at the first child.
- **`say` waits on a counter, not on the box.** `ICutsceneHost.DialogueCompletions` is bumped by
  `PlaytestScene` when a finished `DialogueOverlay` leaves the stack, so a line answered inside one
  frame cannot be missed. A box that is accepted but never appears is abandoned after 0.25 s.
- **Failures abort the run** and land in the status bar: an unknown actor name or an unloadable
  dialogue sets `CutsceneRunner.Error` and ends the scene rather than skipping ahead.
- **`moveActor` is a straight-line tween.** No pathfinding, no tile solidity - cutscenes place
  actors, they do not navigate. Actors still animate, because `ActorAnimationSystem` keeps running
  on positions the runner writes.
- **Triggers fire one at a time,** only while no cutscene is running, and `once` is remembered as
  the session flag `cutscene:<actor name>`, so a playtest always starts armed.
- **The player loses input, not simulation,** while a cutscene runs - the same split the dialogue
  box uses.

### What was exercised on 2026-11-27

Driven against the real window through `.captures` (F5, held keys, client-area captures):

- The editor opens `level01.json` clean; the palette shows `TRIGGER`, and cell (19,9) carries an
  amber one-cell zone outline that stays visible when nothing is selected.
- Typing `intro` into an actor's CUTSCENE row turned `slime_01` into a trigger (outline and TRIGGER
  row appeared); clearing the row removed both. Nothing was saved, so the shipped level is intact.
- F5, then walking right into cell (19,9), played the whole scene: opening camera pan, the elder's
  parallel walk and the player's turn, the dialogue box blocking the run, then the trailing
  `setFlag` and closing pan. HUD flags ended `CUTSCENE:INTRO_TRIGGER MET_ELDER SAW_INTRO`, and the
  conversation's own effect reached `APPLE 3/3`.
- Standing inside the zone, and leaving then returning, did not retrigger it (`once`).
- The TRIGGER row toggled `ONCE` -> `REPEAT` -> `ONCE`. The wording is `REPEAT  (CLICK)` because
  `EVERY TIME  (CLICK)` overflowed the 216 px panel and was being truncated to `EVERY TIME (CLI..`.

Screenshots of each step are under `.captures/cs-*.png` (gitignored).
