# Project Rules & Architecture Constraints

## Core Philosophy
- We are building a reusable 2D game-creation framework and in-game authoring toolset (similar in spirit to Super Mario Maker) inside MonoGame DesktopGL.
- Keep MonoGame dependencies strictly isolated to a thin platform shell (rendering, input capture, audio playback, windowing). All game rules, state machines, entity logic, dialogue runners, cutscene timelines, and level data MUST live in pure C# classes with zero `Microsoft.Xna.Framework` references.

## 2D Skin-Based Rendering ("2D Minecraft Skin" Model)
- Interactable characters, enemies, NPCs, and stateful world objects must NOT require separate sprite sheets per character.
- Instead, render them using a standardized 2D template skin texture (a single PNG with fixed UV/pixel regions for body parts, facings, and animation states). Swapping a character's appearance must only require pointing the entity to a different skin PNG using the same layout.

## Workflow & Verification Rules
- Always separate design from implementation: when asked for a new system, propose two options with a recommendation and wait for approval before editing files.
- Build one scoped tool or system per session. Do not refactor unrelated systems.
- Verification stops at `dotnet build` with 0 errors (and brief headless smoke tests if applicable). Do not launch game windows unless explicitly asked.
- All authored content (levels, actors, dialogue, cutscenes) must save to human-readable JSON files.