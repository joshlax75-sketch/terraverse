# Architecture

Small project, three ideas. Everything else is ordinary Unity.

```
          ┌──────────────────────────────────┐
          │  Gameplay (player, POIs, world)  │
          └────────────────┬─────────────────┘
                           │
      ┌────────────────────┼────────────────────┐
┌─────▼──────┐     ┌───────▼──────┐     ┌───────▼──────┐
│   Input    │     │     Save     │     │   Settings   │
│  device-   │     │   async,     │     │  PlayerPrefs │
│  correct   │     │   atomic,    │     │              │
│   look     │     │   versioned  │     │              │
└────────────┘     └──────────────┘     └──────────────┘
```

## 1. Input — device-correct look

`ThirdPersonCamera.ApplyLook()` is the one piece of this project worth reading
carefully.

A **mouse reports a delta** — how far it moved since last frame. Already
frame-rate independent. Multiply it by `Time.deltaTime` and the mouse gets
*slower* as your framerate rises, which is backwards.

A **stick reports a position** — how far it's pushed, every frame it's held.
That's a rate. It *must* be multiplied by `Time.deltaTime`, or aiming behaves
differently at 30fps and 60fps.

So the camera asks the action which device produced the value:

```csharp
bool fromGamepad = _lookAction?.activeControl?.device is Gamepad;
```

and scales each correctly. Stick input also gets an exponential response curve,
so small movements stay precise for fine aiming while full deflection still
whips the camera around. Linear stick look is the other reason mouse-tuned
cameras feel bad on a pad.

`InputDeviceTracker` exposes the same question — *is the player holding a
controller right now* — as an event, for UI that needs to swap button glyphs.
Note it answers that, not "what platform is this": a PC player can pick up a pad
mid-session and the prompts should follow them.

## 2. Save — async, atomic, versioned

`SaveSystem` is the only thing that persists anything. Three rules:

**Never block the main thread.** A synchronous write on a slow drive is a
visible hitch.

**Writes are atomic.** We write to a temp file, then swap it into place with
`File.Replace`. A crash or power cut mid-write leaves the previous save intact
instead of a truncated one. Losing hours of progress to a half-written file is
the kind of bug players don't forgive.

**One write at a time.** A request arriving during a write is queued and
coalesced — saving the newest state once is what you want, not a backlog.

`SaveData.version` exists from the first commit. Adding versioning after people
have saves is a migration problem; having it from the start costs nothing.

Note that `JsonUtility` can't serialize `Dictionary` or `HashSet`, which is why
discovered landmarks are a `List<string>` despite being logically a set.

## 3. Settings — PlayerPrefs, deliberately separate from saves

`GameSettings` is a static class over `PlayerPrefs`. These are per-machine
preferences, not progress. Keeping them out of the save file means copying a
save between machines doesn't drag someone else's mouse sensitivity along.

Mouse and gamepad sensitivity are separate values because they're in unrelated
units — one scales a delta, the other scales a turn rate. One shared slider
can't serve both.

## The files

| Path | What it does |
|---|---|
| `Core/GameBootstrap` | Brings services up in a known order, then restores the save. Creates what it needs, so any scene runs standalone. |
| `Player/PlayerCharacter` | CharacterController movement, camera-relative, sprint on stamina, interaction probe at 10Hz rather than every frame. |
| `Player/ThirdPersonCamera` | Orbit camera, device-correct look, collision pull-in. |
| `Input/InputDeviceTracker` | Which device is live, as an event. |
| `Save/SaveData` | The serialized shape, versioned. |
| `Save/SaveSystem` | Async atomic writes, autosave, discovery tracking. |
| `Settings/GameSettings` | PlayerPrefs-backed preferences. |
| `World/IInteractable` | Small interface: prompt, can-interact, interact. |
| `World/PointOfInterest` | Landmarks. Discovery and interaction are separate beats. |

## Conventions

- **Stable IDs are typed by hand, never derived.** `pointOfInterestId` isn't
  taken from the GameObject name, because renaming an object would orphan every
  save's discovery record.
- **Tuning values are `[SerializeField]`** so you change feel in the Inspector
  without recompiling.
- **State changes raise events** rather than having UI poll in `Update`.
- **Periodic work runs on an interval.** The interaction probe is the example —
  10Hz is imperceptible to the player and a tenth of the cost.

## Deliberate omissions

- **No Cinemachine.** It's free, excellent, and what most Unity projects end up
  using for cameras. `ThirdPersonCamera` is dependency-free so the project runs
  the moment you open it. Swapping later is contained.
- **No assembly definition.** An `.asmdef` speeds up compiles on a large
  project, but adds a failure mode now. Worth adding once compile times bite.
- **No platform abstraction.** The Unreal version had one for console
  achievements. PC-only means Steamworks later, if ever — not a seam worth
  building before it has a second implementation.

## Known gaps

- `ThirdPersonCamera` locks the cursor in `OnEnable` and never releases it for a
  menu. Needs addressing when the pause menu lands.
- Only player position, yaw and landmark discovery persist. No inventory, no
  world object state.
- No pause menu, no HUD. Stamina and focus are events waiting for a listener.
