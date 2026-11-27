# MonoBuilder — developer API: UI primitives and dialogue

A reference and recipe book for the dialogue, UI and audio systems added on 2026-11-25. Read
`HANDOFF.md` first for project state, build commands, editor layout and the file map; this file is
the *how do I use and extend it* document, aimed at a human developer or an agent picking the
codebase up cold.

Everything below was true of the tree at the time of writing; the source is still the source of
truth. Paths are relative to the repo root.

---

## 1. The one rule

```
authored JSON  ──►  Engine.Core (no MonoGame)  ──►  Engine.Runtime (MonoGame shell)
dialogues/*.json    UiNode / UiLayout /             UiRenderer (pixels)
levels/*.json       TextLayout / GameVars           DialogueOverlay (state-stack overlay)
                    DialogueScript/Json/Runner      HudView (binds GameVars → tree)
```

- **Geometry, text and identity live in `Engine.Core`.** A `UiNode` knows its size, its children and
  an id; it never knows a colour, a texture, or the mouse.
- **Pixels live in `Engine.Runtime`.** `UiRenderer` is the only place a `UiFrame` becomes quads.
- **Game state lives in `GameVars`** (flags + item counts), which is session-only. It is never
  written to a level file.

If you find yourself wanting `using Microsoft.Xna.Framework` inside `Engine.Core`, the thing you
are writing belongs in the shell instead.

---

## 2. Coordinate and anchoring model

`UiLayout.Solve(root, viewport)` takes a viewport in pixels (960x576 in this project) and returns
`UiFrame`s in **screen pixels, Y down, origin top-left, untransformed** — the second draw pass
(`IScreenDrawableState.DrawScreen`), never the camera-transformed world pass.

```
viewport (0,0)-(960,576)
┌──────────────────────────────────────────────┐
│ anchor=TopLeft   offset=(12,12)    HUD panel │
│  ┌────────────┐                              │
│  │ APPLE 3/3  │                              │
│  └────────────┘                              │
│                                              │
│                        ┌───────────────────┐ │
│                        │ dialogue box      │ │  anchor=Bottom, pivot=Bottom,
│                        │ 720 wide          │ │  offset=(0,-24) → its bottom edge
│                        └───────────────────┘ │  sits 24 px above the screen edge
└──────────────────────────────────────────────┘
```

- `Anchor` = which point of the **viewport** to aim at.
- `Pivot` = which point of **this node** lands there. `Bottom`/`Bottom` with a negative Y offset
  means "centred horizontally, hugging the bottom".
- `Offset` is added after anchoring, so a negative Y always means *up* on screen regardless of pivot.
- Both are read **only for the root** of a solve. Inside a parent, the parent's `Flow` decides where
  children go. This is deliberate: nested anchors would make the solver ambiguous.

---

## 3. `UiNode` — the tree

`src/Engine.Core/Ui/UiNode.cs`

| Member | Default | Meaning |
|---|---|---|
| `Kind` | ctor | `Panel`, `Row`, `Label`, `Bar`, `Portrait`. |
| `Id` | `""` | Action/identity string, e.g. `choice:1`. Hit-testing matches on this. |
| `Text` | `""` | Label/Row text; `\n` starts a new line. |
| `SkinId` | `""` | Portrait only; a `proc:` name or a PNG path. |
| `Anchor` / `Pivot` / `Offset` | TopLeft / TopLeft / Zero | Root placement only. |
| `Size` | `(0,0)` | Stated size. **A zero axis means "measure the content".** |
| `Padding` | `0` | Inset for `Panel` and `Row`; labels and bars are not padded. |
| `Spacing` | `0` | Gap between children of a `Panel`. |
| `Flow` | `Column` | `Column` stacks down, `Row` stacks across. |
| `Tone` | `Text` | `Text`, `Dim`, `Accent` — emphasis, not colour. |
| `Scale` | `2` | Pixels per font pixel. |
| `Fill` | `0` | Bar fill, 0..1. |
| `Highlighted` | `false` | Rows only: draws the selection background and accent bar. |
| `Children` | empty | `Add(child)` returns the parent, so trees read as a chain. |

### Kinds

| Kind | Measures as | Draws |
|---|---|---|
| `Panel` | children + padding, stacked by `Flow` | filled box + outline |
| `Row` | its one line of text + padding | optional highlight, then text |
| `Label` | the text block (`TextLayout.Measure`) | text lines, tinted by `Tone` |
| `Bar` | size, or 120x10 | back, fill, outline |
| `Portrait` | size, or 64x64 | skin cell cropped from a 2D template skin |

`Row` is a **leaf, single line**; wrapping is the caller's job (`TextLayout.Wrap`) because only the
caller knows the width it wants. A row that overflows is truncated with `..` by the renderer.

---

## 4. `UiLayout` — measure, then place

`src/Engine.Core/Ui/UiLayout.cs`

1. **Measure** bottom-up. `Size` wins on each axis it states; otherwise the content decides.
2. **Place** top-down. The root lands on its anchor/pivot/offset; children are laid out inside the
   parent's `Padding`, separated by `Spacing`.

Stretch rules (the part people get wrong):

| Parent flow | Child `Size.X == 0` | Child `Size.Y == 0` |
|---|---|---|
| `Column` | stretches to the parent's content width | measures its content |
| `Row` | measures its content | stretches to the parent's content height |

So inside a column, "leave X at 0 and it fills the width"; inside a row, "leave Y at 0 and it fills
the height". The stacking axis always uses the measured size — a zero there is content, never
stretch.

Public helpers: `Solve(root, viewport)`, `Measure(node)`, and the default constants
`PortraitSize`, `BarWidth`, `BarHeight`.

---

## 5. `TextLayout` — metrics, wrap, reveal

`src/Engine.Core/Ui/TextLayout.cs`. These metrics **mirror `BitmapFont` exactly**, which is what
makes solved geometry and drawn glyphs agree.

| Function | Result |
|---|---|
| `Advance(scale)` | `6 * scale` px per character |
| `LineHeight(scale)` | `10 * scale` px baseline to baseline |
| `MeasureLine(text, scale)` | `len * Advance - scale` (the last glyph costs one less) |
| `Measure(text, scale)` | block size, honouring `\n` |
| `Wrap(text, maxWidth, scale)` | greedy word wrap; over-long words are hard split; blank lines survive |
| `Reveal(lines, visible)` | cuts to the first *visible* characters, keeping later lines as `""` so text never jumps upward |

Two consequences worth knowing:

- **The font is 5x7 and uppercase-only.** `BitmapFont.Draw` upper-cases as it draws, and
  characters missing from the glyph table advance a blank cell. There is **no apostrophe, quote or
  semicolon glyph**, so authored dialogue must avoid them (they silently vanish). Periods, commas,
  `!`, `?`, `-`, `:`, `/`, parentheses and `...` all render.
- Reveal counts characters *across lines*, with newlines free. That is why `Reveal` takes the whole
  wrapped block rather than a single string.

---

## 6. `UiFrame` and drawing

`UiFrame` is the solved node: `Kind, Id, Bounds, Text, Fill, Tone, Scale, Highlighted, SkinId`.
Both `UiRenderer.Draw` and any hit-test read the same list.

**Draw once, hit-test what you drew.** `DialogueOverlay` solves in `DrawScreen`, keeps the frames,
and tests clicks against those, so the row under the cursor is the row that was on screen. Do not
call `Solve` a second time to hit-test — geometry can change between the two calls.

Renderer palette (`src/Engine.Runtime/Ui/UiRenderer.cs`), in case you need to match it:

| Role | Colour |
|---|---|
| panel | `(16,20,28)` at 92% alpha |
| edge / outline | `(74,86,110)` |
| text | `(226,232,244)` |
| dim | `(140,152,176)` |
| accent (speaker, highlight) | `(246,202,94)` |
| row highlight | `(44,56,80)` |
| bar back / fill | `(30,36,48)` / `(120,196,240)` |

---

## 7. Recipes

### 7.1 A panel with a label and a bar

```csharp
var panel = new UiNode(UiNodeKind.Panel)
{
    Anchor = UiAnchor.TopLeft, Pivot = UiAnchor.TopLeft,
    Offset = new Vec2(12f, 12f),
    Padding = 10f, Spacing = 6f, Flow = UiFlow.Column,
};

panel.Add(new UiNode(UiNodeKind.Label) { Text = "APPLE 3/3", Scale = 2 });
panel.Add(new UiNode(UiNodeKind.Bar) { Fill = 1f, Size = new Vec2(140f, 8f) });

var frames = UiLayout.Solve(panel, new Vec2(renderer.ViewWidth, renderer.ViewHeight));
UiRenderer.Draw(renderer, frames);
```

### 7.2 A clickable list

```csharp
var list = new UiNode(UiNodeKind.Panel) { Size = new Vec2(300f, 0f), Padding = 8f, Spacing = 4f };
for (var i = 0; i < answers.Count; i++)
{
    list.Add(new UiNode(UiNodeKind.Row)
    {
        Id = $"answer:{i}",
        Text = answers[i],
        Padding = 6f,
        Highlighted = i == selected,
    });
}

var frames = UiLayout.Solve(list, viewport);

// Later, with a pointer point:
var hit = frames.FirstOrDefault(f => f.Id.StartsWith("answer:") && f.Bounds.Contains(point));
```

`Row` ids are free-form; parse the index out of whatever prefix you chose.

### 7.3 A portrait straight from a skin

```csharp
new UiNode(UiNodeKind.Portrait) { SkinId = "proc:elder", Size = new Vec2(96f, 96f) }
```

The renderer crops the idle, down-facing 16x16 cell of that skin. No portrait art exists per
character — swapping `SkinId` swaps the face.

### 7.4 Firing a dialogue from any event

```csharp
// Inside PlaytestScene, or anything that owns it:
if (_stack.Top is PlaytestScene playtest)
{
    playtest.PlayDialogue("elder_intro");          // start node from the file
    playtest.PlayDialogue("elder_intro", "more");  // a specific node
}
```

`PlayDialogue` returns false and writes `dialogue '<id>' failed: …` to the editor status bar on a
missing file, malformed JSON or an unknown node. It pushes a `DialogueOverlay`; it does not block
the world, only input.

### 7.5 Adding a UI node kind

1. Add the value to `UiNodeKind` (`Engine.Core/Ui/UiNode.cs`).
2. Give it a case in `UiLayout.ContentSize` (or let it fall through to `ChildrenSize` if it holds
   children).
3. Add a case to `UiRenderer.Draw` for pixels.
4. If it is interactive, give it an `Id` prefix and hit-test frames by that prefix.

Nothing else changes: `Solve` already emits one `UiFrame` per node.

### 7.6 Adding a dialogue effect

1. Add the kind to `DialogueEffectKind` and a branch in `DialogueEffect.Apply`
   (`Engine.Core/Dialogue/DialogueScript.cs`).
2. Map its authoring name in `DialogueJson.ReadEffects` (`"yourname" => DialogueEffectKind.YourName`).
3. Document it in `HANDOFF.md` §6 and here.

Effects apply **once per node per run**: `DialogueRunner` keeps a set of entered node ids, so a
`next` loop cannot hand out the same item twice. A new conversation is a new runner and re-applies.

---

## 8. Dialogue format

One file per conversation: `dialogues/<id>.json`, addressed by `Actor.DialogueId`.

```json
{
  "id": "elder_intro",
  "start": "greet",
  "speed": 45,
  "speakers": { "elder": { "name": "ELDER WYNN", "skinId": "proc:elder" } },
  "nodes": {
    "greet": {
      "speaker": "elder",
      "text": "Traveller! A fine night to be out walking.",
      "effects": [ { "setFlag": "met_elder" } ],
      "next": "offer"
    },
    "offer": {
      "speaker": "elder",
      "text": "Take an apple for the road.",
      "choices": [
        { "text": "Thank you.", "next": "given" },
        { "text": "Another?", "next": "more", "needsItem": "apple" }
      ]
    },
    "given": {
      "speaker": "elder",
      "text": "Three of them.",
      "effects": [ { "giveItem": "apple", "amount": 3 } ]
    }
  }
}
```

### Root fields

| Field | Required | Notes |
|---|---|---|
| `id` | no | Defaults to `dialogue`. Used in error messages. |
| `start` | no | Defaults to the first node key. Must exist. |
| `speed` | no | Characters per second, default 40. `0` or missing → default. |
| `speakers` | no | `{ key: { name, skinId } }`; lookup is case-insensitive. |
| `nodes` | **yes** | Object keyed by node id. Empty or missing → `FormatException`. |

### Node fields

| Field | Notes |
|---|---|
| `speaker` | Key into `speakers`; empty for narration. |
| `portrait` | Overrides the speaker's `skinId` for this line. |
| `text` | Wrapped to the box at 2x; `\n` forces a line break. |
| `speed` | Per-line characters per second; `0` inherits the script speed. |
| `next` | Node to continue to. Empty + no choices → the conversation ends. |
| `choices` | Answers, in authored order. `text` is required; empty answers are skipped. |
| `effects` | One-key objects, applied on entering the node (once per run). |

Choice gates: `needsFlag` (must be set) and `needsItem` (count > 0). A gated choice is **not
listed**; it is not greyed out. Gates are re-checked after the node's effects land, so a node can
set a flag that unlocks its own answers.

Effect names: `setFlag`, `clearFlag`, `giveItem`, `takeItem`; `amount` defaults to 1.

Reader tolerance (`DialogueJson`): property names are case-insensitive, comments and trailing
commas are allowed, unknown fields are ignored. Structural mistakes are loud: a `next` or
choice `next` naming a missing node, or a `start` that does not exist, throws `FormatException` at
load time. A conversation that silently stops halfway is harder to notice than a file that refuses
to open.

---

## 9. `DialogueRunner` — the state machine

`src/Engine.Core/Dialogue/DialogueRunner.cs`. No rendering, no input polling, no timers of its own;
the owner ticks it, which is what lets a headless test play a whole conversation.

| Call | Effect |
|---|---|
| `Begin(nodeId = null)` | Clears the once-per-run effect set, enters `start` (or `nodeId`). Returns false if that node does not exist. |
| `Tick(seconds)` | Advances the typewriter by `seconds * Speed`. A no-op once the line is fully revealed. |
| `Advance()` | If still revealing: reveal the whole line. Else: take the only path forward — chosen answer, `next`, or finish. |
| `Choose()` | Commits the highlighted answer. **Does nothing while the line is still revealing.** |
| `Move(delta)` | Moves the highlight, wrapping at both ends. |
| `Select(index)` | Points the highlight at an index (used by mouse hover), clamped. |

Read-only state: `Node`, `Finished`, `Choices` (available only, in authored order), `HasChoices`,
`Selected`, `VisibleChars`, `Revealed`, `Speed`, `SpeakerName`, `PortraitSkin`.

Portrait resolution order: node `portrait` → speaker `skinId` → the fallback skin passed to the
constructor (the actor that opened the conversation).

---

## 10. `GameVars` — flags and items

`src/Engine.Core/Ui/GameVars.cs`. Session-only, case-insensitive keys.

```csharp
vars.SetFlag("met_elder", true);
vars.GetFlag("MET_ELDER");        // true
vars.GiveItem("apple", 3);
vars.GetItemCount("apple");       // 3
vars.GetItemLimit("apple");       // 3  — highest count ever held (a HUD bar's denominator)
vars.TakeItem("apple", 1);        // clamps at zero
vars.Clear();                     // a fresh playtest
```

`GetItemLimit` is the high-water mark rather than an authored maximum, so a HUD bar has an honest
denominator without the UI hardcoding any item name. `HudView` builds one label + bar per held item
and one line listing set flags, sorted for stable output.

---

## 11. The dialogue overlay (runtime)

`src/Engine.Runtime/Scenes/DialogueOverlay.cs` is a `GameState` + `IScreenDrawableState`:

- `BlocksInputBelow = true`, `BlocksUpdateBelow = false`, `BlocksDrawBelow = false` → the world keeps
  simulating and drawing behind the box; only input is taken.
- Because `PlaytestScene` reads input directly, it also guards with `if (_stack.Top is not
  PlaytestScene) return;` — `BlocksInputBelow` alone does not stop a scene that polls the raw
  snapshot.
- Geometry: 720 wide, bottom-anchored with a 24 px margin, 16 px padding, 96 px portrait, 16 px gap
  between portrait and text, 10 px between header and answers, 4 px between answers, 6 px row
  padding, text scale 2.
- Input: `Confirm`, `Submit` or `Interact` advance; `Up`/`Down` move the highlight; mouse hover
  selects, left click on a row commits it (only once the line is revealed).

---

## 12. Editor hook

An authored dialogue reference is one field on the actor:

- `Actor.DialogueId` / `ActorSpawn`'s 8th parameter (`""` by default).
- `LevelJson` writes `"dialogueId"` and omits it when empty, so ids without dialogue stay clean.
- The inspector's `DIALOGUE` row sits after `SKIN`; `EditorInspector.Commit(actor, skinExists,
  dialogueExists)` validates it through `EditorSession.DialogueExists`: empty clears it, anything
  with a path separator is refused, otherwise `<repo>/dialogues/<id>.json` must exist.
- `EditorSession.ProjectRoot()` walks up to the `MonoBuilder.slnx` marker, and
  `ResolveDialoguePath(id)` is what both the validator and `PlayDialogue` use — so the game and the
  editor always agree on where a dialogue lives.

---

## 13. Audio — service, beat clock and recipes

```
levels/*.json  ──►  MusicTrack (Core)  ──►  AudioDirector  ──►  IAudioBackend
"music": {…}        BPM, meter, loop        MusicChannel        MonoGameAudioBackend
                                            MusicClock         2 music voices
                                            SfxPool            24 one-shot voices
                                            AudioMix
```

`AudioDirector` is the only audio object a scene holds. `EngineGame` builds one
`MonoGameAudioBackend` and one director for the app and passes the director to the editor and
playtest scenes.

### 13.1 Why a core clock instead of the device's position

Music plays as `SoundEffectInstance`s, which give per-track volume and a real two-track crossfade
but expose no playback position. `Song`/`MediaPlayer` is the API that reports a position, at the
price of one global volume and no overlap. So the beat is derived from simulation time and the
shell only plays samples. That is what keeps timing deterministic and covered by `--selftest`.
The accepted cost is drift if the audio device stalls; `MusicClock` is plain data, so a
position-following backend can be added later without moving logic out of the core.

### 13.2 The type map

| Type | File | Role |
|---|---|---|
| `IAudioBackend` | `Engine.Core/Audio/IAudioBackend.cs` | Load, start/stop voices, volume, pause, master. No MonoGame types. |
| `AudioDirector` | `…/AudioDirector.cs` | Scene-facing API, beat/bar events, scheduled callbacks, master publishing. |
| `MusicChannel` | `…/MusicChannel.cs` | Track, loop, fade in/out, crossfade, pause; owns `Clock`. |
| `MusicClock` | `…/MusicClock.cs` | Beat/bar/loop position, phase, next-beat time, crossing events. |
| `SfxPool` | `…/SfxPool.cs` | Cooldown, per-sound cap, voice stealing, reclaiming. |
| `AudioMix` | `…/AudioMix.cs` | Master/music/sfx gains and mutes. |
| `MusicTrack` | `…/MusicTrack.cs` | The authored `music` block. |
| `AudioClip` | `…/AudioClip.cs` | One-shot request: id, volume, pitch, pan. |
| `ProceduralAudio` | `…/ProceduralAudio.cs` | `proc:` WAV synthesis. |

### 13.3 Recipes

Music (already wired in `PlaytestScene.Enter` from `Level.Music`):

```csharp
_audio.PlayMusic(track, fadeSeconds: 0.5f);
_audio.CrossfadeTo(new MusicTrack { Id = "audio/boss.wav", Bpm = 150, BeatsPerBar = 4 }, 1.5f);
_audio.StopMusic(0.75f);   // a fade needs Update calls to finish
```

Sync to the beat, three ways with different needs:

```csharp
// 1. Poll — drawing a pulse or a bar, no event bookkeeping
var clock = _audio.Clock;
float pulse = 1f - (float)clock.BeatPhase;   // 1 on the beat, 0 just before the next
float bar   = (float)clock.BarPhase;         // 0..1 through the bar

// 2. Subscribe — gameplay already has an Update
_audio.Beat += beat => { if (beat.IsDownbeat) SpawnWave(); };

// 3. One-shot — exactly on the next boundary
_audio.ScheduleOnBeat(_ => _boss.Telegraph());
```

`BeatEvent` carries `Index` (monotonic across loops), `BeatInBar`, `Bar`, `Loop`, `SongSeconds`,
`IsDownbeat`. `Beat` fires every beat; `Bar` only on downbeats.

Sound effects:

```csharp
_audio.PlaySfx("proc:thud", volume: 0.6f);
_audio.PlaySfx(new AudioClip("audio/hit.wav", 0.9f, pitch: 0.1f, pan: -0.3f));
_audio.Sfx.Configure("audio/step.wav", cooldownSeconds: 0.12, maxVoices: 2);
_audio.Sfx.Dropped;   // triggers the policy absorbed, for tuning
```

Mix and pause:

```csharp
_audio.Mix.Music = 0.6f;  _audio.Mix.Sfx = 1f;  _audio.Mix.MusicMuted = true;
_audio.Mix.Master = 0.8f;                     // device-wide; applies to playing voices
_audio.SetPaused(true);                       // clock + track freeze, one-shots cut
```

`PauseOverlay.Enter/Exit` already calls `SetPaused`, which is why a pause never leaves the beat
behind the music.

### 13.4 Authoring

In `levels/*.json`:

```json
"music": {
  "track": "proc:metronome",
  "bpm": 120,
  "beatsPerBar": 4,
  "offset": 0,
  "volume": 0.6,
  "loop": true
}
```

- `track` is required; `proc:` names are synthesised (`metronome`, `click`, `thud`, `chime`),
  anything else is a WAV under `src/Engine.Runtime/Assets/` addressed as `audio/name.wav`.
- `offset` delays beat 0 (lead-in silence in the file).
- `loopSeconds` is optional: the musical loop length when the loop point is not the file end. The
  loop point must land on a bar or bar numbers shift by the remainder every repeat.
- No block, or a block without `track` → the level is silent.

### 13.5 Adding a sound

1. 16-bit PCM WAV under `src/Engine.Runtime/Assets/audio/`, or a new `proc:` name in
   `ProceduralAudio.TryCreate`.
2. Reference it from the level (`music.track`) or gameplay (`PlaySfx`).
3. Nothing else: decoding, caching, instance reuse and pooling are already handled.

---

## 14. Testing without a window

`dotnet run --project src/Engine.Runtime/Engine.Runtime.csproj -- --selftest` runs
`Engine.Runtime/Diagnostics/SelfTest.cs` (62 cases). Add one by writing a method and registering it:

```csharp
Run("ui layout: my case", MyCase);

private static void MyCase()
{
    var frames = UiLayout.Solve(/* … */, new Vec2(960f, 576f));
    Check(frames.Count == 2, $"expected 2 frames, got {frames.Count}");
}
```

`Check(condition, message)` throws; `Run` catches, prints `FAIL` with the message, and the process
exits non-zero. This works headlessly only because the core has no MonoGame dependency — keep it
that way. The dialogue/UI cases drive the runner and solver directly; the audio cases drive
`MusicChannel`, `SfxPool`, `MusicClock` and `AudioDirector` through `FakeAudioBackend` in the same
file, so timing, fades and voice policy are testable without a sound card. None open a window.

---

## 15. Gotchas

- **`Engine.Core` stays audio-agnostic too.** `IAudioBackend` is the seam; a `SoundEffect` or
  `MediaPlayer` type in the core breaks the same boundary the renderer respects.
- **Music only advances inside `AudioDirector.Update`.** `PlaytestScene` calls it every step
  (including under the dialogue box). `PlaytestScene.Exit` stops music immediately because a fade
  would never finish once the editor stops driving audio.
- **`SoundEffect.MasterVolume` is process-global.** The backend owns it and resets it to 1 on
  dispose; do not set it from gameplay.
- **A paused director freezes the beat**, because `PauseOverlay` blocks the playtest update.
  Intentional: pausing audio and clock together keeps them in sync.
- **No apostrophes or quotes in dialogue text** — the 5x7 font has no glyph, so they advance blank.
- **`UiRenderer` truncates** an over-long single line with `..`; `Label` wraps only where the caller
  inserted `\n`. Wrap first (`TextLayout.Wrap`) if you need real multi-line text.
- **The dialogue box measures its content and is bottom-anchored.** A very long line plus many
  answers can push its top edge off-screen. There is no scrolling or paging yet.
- **Anchors and pivots are root-only.** Setting them on a child does nothing.
- **A zero size axis means "content"**, never "zero pixels".
- **`BlocksInputBelow` is not enough** for a scene that polls `IInputSource` itself; check the stack
  top as `PlaytestScene` does.
- **`GameVars` is not saved.** If progress must persist, that is a new system, not a field to bolt
  onto the level JSON.
- **Close the game before `dotnet build`** — the running process locks `Engine.Core.dll`.
- **Key injection** for a live check: `.captures/press.ps1 -Key e|space|enter|up|down|esc` for one
  gameplay key, `.captures/hold.ps1 -Key d -Milliseconds 1200` to hold a key long enough to walk,
  `.captures/keys.ps1 -Keys f1|f5|ctrl+s|tab` for chords, `.captures/type.ps1 -Text intro -Enter`
  for text fields, `.captures/shot.ps1 -Out .captures/x.png [-ClickX n -ClickY n]` to click and
  capture the client area, and `.captures/zoom.ps1 -In x.png -X n -Y n -Out y.png` to magnify a
  region for inspection. The window can take a few seconds to appear; the key scripts answer
  `no window` (exit 1) if it is not up yet.
- **Arrow keys are extended keys.** Synthetic input has to press them with
  `KEYEVENTF_EXTENDEDKEY` (`0x0001`); without it SDL sees a numpad key and the game ignores it.
  `.captures/hold.ps1` does this, so `-Key right` works while `press.ps1 -Key right` may not.

---

## 16. Deliberately absent

Not bugs, not scaffolding — decisions. Add them only when a real caller needs them:

- No style sheets, themes or nine-slice panels; the renderer's palette is the style.
- No scrolling, paging, tooltips, layout animation or focus rings on generic widgets.
- No `UiNode` event handlers: interaction is "solve, then hit-test frames by `Id`".
- No dialogue camera, voice, portraits per emotion, or save/load of conversation position.
- No dialogue writer/serializer: files are hand-authored, and that is the authoring workflow.
- No MP3/OGG decoding (WAV only), positional audio, filters/reverb, SFX fade-out, per-level cue
  sheet, or editor music picker. Add them when a real caller needs them, not before.

---

## 17. Running the app: `MonoBuilder.cmd`

`MonoBuilder.cmd` in the repo root is there purely for the developer's convenience: double-click it
and the game starts, without remembering the `dotnet run` spelling or the `bin/Debug/net8.0` path.

```bat
@echo off
cd /d "%~dp0"
dotnet run --project "src\Engine.Runtime\Engine.Runtime.csproj" -c Debug -- %*
if errorlevel 1 pause
```

- It changes to the repo root first. That is what lets `EditorSession.ProjectRoot()` find
  `MonoBuilder.slnx` and therefore `levels/` and `dialogues/` - launching the exe from an unrelated
  folder silently falls back to the demo level with no dialogue files.
- It runs the **current source** through the SDK on every click, so there is never a stale binary
  to launch and nothing to rebuild by hand after pulling or editing.
- Arguments pass through: `MonoBuilder.cmd --selftest` runs the 62 headless cases from section 14.
- A non-zero exit pauses, so compile errors and crash messages stay on screen instead of vanishing
  with the console window.
- It is a wrapper, not a build output: it produces no executable of its own, adds nothing to the
  shipped game, and needs no `bin/` cleanup. If the game will not launch, the cause is in the code
  or the SDK - run `dotnet build MonoBuilder.slnx` first, and remember the running game locks
  `Engine.Core.dll` (closing it is required before the next build).

---

## 18. Cutscenes and trigger zones

A cutscene is a JSON step list in `cutscenes/<id>.json`. A **trigger zone** is an actor carrying a
`trigger` block; walking the player into it starts the cutscene. The runner lives in
`Engine.Core/Cutscene/`, so every case below plays headlessly in the self test.

### 18.1 Step format

One recursive rule: **every node is an object with a `type`**, and containers carry `steps`. The
top level is an implicit sequence.

```json
{
  "id": "intro",
  "steps": [
    { "type": "cameraPan", "to": [17, 9], "seconds": 0.8 },
    { "type": "parallel", "steps": [
        { "type": "moveActor", "actor": "elder_01", "to": [14, 9], "speed": 64 },
        { "type": "faceActor", "actor": "player", "facing": "left" }
    ]},
    { "type": "say", "dialogue": "elder_intro" },
    { "type": "setFlag", "flag": "saw_intro" }
  ]
}
```

| Type | Fields | Waits for |
|---|---|---|
| `sequence` | `steps` | every child, in order |
| `parallel` | `steps`, `mode` (`all` default, `any`) | the slowest child, or the first in `any` |
| `moveActor` | `actor`, `to` `[x,y]`, `speed` (px/s, default 96) | arrival at the cell centre |
| `faceActor` | `actor`, `facing` | nothing |
| `playAnimation` | `actor`, `state`, `seconds` (0 holds) | the duration, then restores the state |
| `say` | `dialogue`, `node` (optional) | the dialogue box being dismissed |
| `wait` | `seconds` | the duration |
| `cameraPan` | `to` `[x,y]`, `seconds` | arrival |
| `playSound` | `sound`, `volume`, `pitch`, `pan` | nothing (a dropped voice is normal) |
| `playMusic` | `track`, `bpm`, `beatsPerBar`, `offset`, `loopSeconds`, `volume`, `loop`, `fade` | nothing |
| `stopMusic` | `fade` | nothing |
| `setFlag` / `clearFlag` | `flag`, `value` | nothing |

`moveActor` is a straight-line tween: cutscenes place characters, they do not solve navigation, so
tile solidity is not consulted. A bare array where a step belongs is refused with the parallel
spelling, because "an array means together" is invisible in review.

### 18.2 Trigger zones

```json
{
  "name": "intro_trigger",
  "typeId": "trigger",
  "skinId": "proc:trigger",
  "x": 624,
  "y": 304,
  "facing": "Down",
  "state": "idle",
  "layer": 0,
  "trigger": { "cutscene": "intro", "size": [1, 1], "once": true }
}
```

- The zone is a rectangle centred on the actor, `size` cells across, so it stays grid-aligned.
- `once` records firing in `GameVars` as `cutscene:<actor name>`; playtests start armed again.
- A zone fires on **entry**. Walking out re-arms an `every time` zone; a `once` zone stays spent
  for the rest of the playtest, so standing inside a zone never loops a cutscene.
- In the editor the CUTSCENE row both assigns and clears the trigger: type an id and the actor
  becomes a zone, clear it and it becomes a plain actor. No separate "is trigger" flag exists.
  The TRIGGER row toggles `ONCE` / `REPEAT` (meaning per entry) and only appears on a zone; the
  wording avoids `EVERY TIME`, which overflowed the panel and truncated.
- Zones are outlined in the editor and invisible in play. One cutscene runs at a time; the player
  loses input, not simulation, while it plays.

### 18.3 The seam

`ICutsceneHost` is implemented by `PlaytestScene` itself (tile size, camera, actor lookup, `TrySay`,
`DialogueCompletions`, audio, flags), and `CutsceneDirector` handles load/tick/failure. A cutscene
`say` waits on a **completion count**, not on "is the box open now", so a line dismissed inside one
frame still ends the step. Runtime failures (missing actor, unopenable dialogue) set
`CutsceneRunner.Error`, abort the run, and land in the status bar.
