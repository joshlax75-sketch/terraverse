# Architecture

The organising idea: **gameplay code never knows which platform it is running
on.** Every place where PC and console genuinely differ is pushed into a named
seam, and there are only four of them.

```
                        ┌─────────────────────────┐
                        │   Gameplay (character,  │
                        │   POIs, interaction)    │
                        └───────────┬─────────────┘
                                    │ platform-agnostic
        ┌───────────────┬───────────┼───────────────┬────────────────┐
        │               │           │               │                │
 ┌──────▼──────┐ ┌──────▼──────┐ ┌──▼───────────┐ ┌─▼─────────────┐
 │   Input     │ │    Save     │ │   Settings   │ │   Platform    │
 │  seam       │ │   seam      │ │    seam      │ │     seam      │
 └─────────────┘ └─────────────┘ └──────────────┘ └───────────────┘
  device detect   async, no       scalability      achievements /
  + split look    direct file     profile per      trophies, sign-in
  actions         I/O             platform
```

## The four seams

### 1. Input — `Source/Terraverse/Input/`

`UTerraverseInputConfig` is a data asset holding every action, so bindings are
data rather than code.

The important design decision is that **mouse look and stick look are separate
input actions**. They are different kinds of signal: a mouse reports a
per-frame delta that must be consumed raw, a stick reports a sustained position
that must be integrated over `DeltaTime`. Sharing one action makes stick aiming
framerate-dependent, so the camera feels different at 30fps and 60fps. This is
the single most common thing a PC-first project discovers the first time it
boots on a console.

`UTerraverseInputDeviceSubsystem` tracks which device the player last actually
touched and broadcasts changes. UI listens to it for button glyphs. Note the
question it answers is "is the player holding a controller", *not* "is this
Windows" — a PC player can pick up a pad mid-session and expects the prompts to
follow.

### 2. Save — `Source/Terraverse/Save/`

`UTerraverseSaveSubsystem` is the only thing in the project that persists
anything, and it enforces two rules that are cert requirements on console and
easy to violate accidentally on PC:

- **No direct file I/O.** Consoles do not hand you a writable path; saves go
  through a platform storage API. A stray `IFileManager` call works fine on
  Windows and fails cert.
- **Never block the game thread.** Writes are async, only one is in flight at a
  time (a second request is queued and coalesced), and `OnSaveActivityChanged`
  drives the on-screen saving indicator that console guidelines require.

`UTerraverseSaveGame` carries a version number from the very first commit.
Shipping a patch that silently corrupts existing saves is a fast route to
failing recertification.

### 3. Settings — `Source/Terraverse/Settings/`

`UTerraverseGameUserSettings` extends Unreal's own `UGameUserSettings` (wired up
via `GameUserSettingsClassName` in `DefaultEngine.ini`, so
`GetGameUserSettings()` already returns it).

`ApplyPlatformDefaults()` is where the platform split lives: PC runs the engine
hardware benchmark because the hardware is unknown, console applies a fixed
hand-tuned profile because it isn't — benchmarking a console on first boot just
wastes the player's time. It also carries the settings cert tends to ask about:
safe-zone padding for TV overscan, subtitles, and separate mouse/gamepad
sensitivity.

### 4. Platform — `Source/Terraverse/Platform/`

`UTerraversePlatformSubsystem` is the achievements/trophies/sign-in seam.
Gameplay calls `UnlockAchievement("SomeStableId")` and never learns which
service that reached. The moment an `#if XBOX` appears in a gameplay file,
every future platform costs another pass over that file.

The console implementations **cannot live in this repository** — both console
SDKs are distributed under NDA and their headers must never be committed to a
public repo. They belong in `Platforms/<Platform>/`, which `.gitignore`
excludes. See [CONSOLE_PATH.md](CONSOLE_PATH.md).

## Everything else

| Path | What it does |
|---|---|
| `Core/TerraverseGameMode` | Single-player, so `AGameModeBase` — no match state machinery to pay for. Applies first-boot scalability, starts autosave, restores the save outside PIE. |
| `Character/TerraverseCharacter` | Third-person pawn: camera-relative movement, sprint on a stamina budget, camera-origin sphere sweep for interaction at 10Hz rather than every frame. |
| `Character/TerraversePlayerController` | Device detection hook and pause menu ownership, including the Slate focus handoff that makes menus gamepad-navigable. |
| `World/TerraverseInteractable` | Interface. Implemented in C++ and Blueprint, hence `BlueprintNativeEvent` throughout. |
| `World/TerraversePointOfInterest` | Landmarks. Proximity discovery and button-press interaction are deliberately separate beats. Has an editor map-check for missing IDs. |
| `UI/TerraverseMenuWidget` | Base for full-screen menus. Exists to guarantee something is always focused when a menu opens. |

## Conventions worth keeping

- **Stable IDs are authored, never derived.** `PointOfInterestId` is typed in by
  hand rather than taken from the actor name, because renaming an actor would
  orphan every shipped save's discovery record.
- **Tuning values are `UPROPERTY(EditDefaultsOnly)`**, so designers change feel
  without a recompile.
- **State changes broadcast delegates** rather than having UI poll on tick.
- **Periodic work runs on an interval, not every frame.** The interaction scan
  is the example; consoles have a much tighter CPU budget than the machine
  you're developing on.

## Known rough edges

- Device detection hooks `InputKey`, which sees key and button presses but not
  raw mouse *movement* — nudging the mouse alone won't switch prompts back to
  keyboard glyphs, though any click or keypress will. That trade keeps the hook
  off the per-frame axis path.
- `GetSaveUserIndex()` returns 0. That's correct for single-profile
  single-player, but must become the real platform user index before console
  submission, or a second signed-in player's progress lands in the first
  player's storage.
- Only the player transform and POI discovery persist. Actor state, inventory
  and quest progress are not yet in `FTerraverseWorldState`.
