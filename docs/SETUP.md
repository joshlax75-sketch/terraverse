# Getting Terraverse running

This repository contains the **C++ layer** of the project: gameplay classes,
subsystems, build configuration and project settings. It does **not** contain
Unreal's binary content assets (`.uasset` / `.umap`), because those are binary
files that have to be authored inside the editor.

So the honest state of things: **this project compiles, but it will not play
until you create the handful of content assets listed below.** That's a
30-45 minute pass in the editor, and it's laid out step by step here.

---

## 1. Prerequisites

| What | Version | Notes |
|---|---|---|
| Unreal Engine | 5.4 or newer | Install via the Epic Games Launcher |
| Visual Studio | 2022 | Windows only. Needs the **Game development with C++** workload, plus **.NET desktop development** and the **Windows 10/11 SDK** |
| Xcode | 15+ | macOS only |
| Git LFS | any | `git lfs install` — run this *before* you add any art, or binaries land in git history and are painful to remove |

The engine version is pinned in `Terraverse.uproject` (`EngineAssociation`).
If you install a different 5.x, change that field to match.

## 2. First build

```bash
git clone <this repo>
cd terraverse
git lfs install
```

**Windows:** right-click `Terraverse.uproject` → *Generate Visual Studio project
files*, open `Terraverse.sln`, set the configuration to **Development Editor**,
and build. Then launch from Visual Studio (F5) or double-click the `.uproject`.

**macOS / Linux:** run the engine's `GenerateProjectFiles` script against the
`.uproject`, then build the `TerraverseEditor` target.

The editor will warn that the startup map is missing. That's expected — you
create it in the next step.

## 3. Create the content assets

Everything below lives under `Content/Terraverse/`. The C++ classes are written
so that all of this is assignment, not code.

### 3.1 Input assets

Create these in `Content/Terraverse/Input/`:

**Input Actions** (right-click → Input → Input Action):

| Asset | Value Type | Notes |
|---|---|---|
| `IA_Move` | Axis2D (Vector2D) | |
| `IA_LookMouse` | Axis2D (Vector2D) | Mouse only |
| `IA_LookStick` | Axis2D (Vector2D) | Right stick only |
| `IA_Jump` | Digital (bool) | |
| `IA_Sprint` | Digital (bool) | |
| `IA_Interact` | Digital (bool) | |
| `IA_Pause` | Digital (bool) | |

**Input Mapping Context** `IMC_Gameplay`, with these mappings:

- `IA_Move` → `W/A/S/D` (with Negate + Swizzle modifiers as per the standard
  Unreal setup) and → `Gamepad Left Thumbstick 2D-Axis`
- `IA_LookMouse` → `Mouse XY 2D-Axis`, with a **Negate (Y)** modifier
- `IA_LookStick` → `Gamepad Right Thumbstick 2D-Axis`, with **Negate (Y)** and a
  **Dead Zone** modifier (lower threshold ~0.20)
- `IA_Jump` → `Space Bar`, `Gamepad Face Button Bottom`
- `IA_Sprint` → `Left Shift`, `Gamepad Left Shoulder`
- `IA_Interact` → `E`, `Gamepad Face Button Right`
- `IA_Pause` → `Escape`, `Gamepad Special Right` (Menu / Options)

> **Do not** map both mouse and stick to a single look action. The two are
> different units — a mouse reports a delta, a stick reports a held position —
> and `TerraverseCharacter` deliberately handles them on separate code paths.
> See `Source/Terraverse/Input/TerraverseInputConfig.h`.

**Input Config**: right-click → Miscellaneous → Data Asset → pick
`TerraverseInputConfig`. Name it `DA_TerraverseInput` and assign every action
plus `IMC_Gameplay` as the Gameplay Context.

### 3.2 Blueprint subclasses

In `Content/Terraverse/Core/`:

- `BP_TerraverseCharacter` (parent: `TerraverseCharacter`)
  - Assign a skeletal mesh and animation blueprint. The Unreal starter
    mannequin is fine to begin with.
  - **Assign `DA_TerraverseInput` to the Input Config property.** Without this
    the character cannot move, and the log will say so explicitly.
- `BP_TerraversePlayerController` (parent: `TerraversePlayerController`)
  - Assign `WBP_PauseMenu` and `WBP_HUD` once they exist.
- `BP_TerraverseGameMode` (parent: `TerraverseGameMode`)
  - Set Default Pawn Class and Player Controller Class to the two above.

Then point **Project Settings → Maps & Modes → Default GameMode** at
`BP_TerraverseGameMode` (this overrides the C++ default in `DefaultEngine.ini`).

### 3.3 UI

In `Content/Terraverse/UI/`:

- `WBP_PauseMenu`, parent class `TerraverseMenuWidget`. Add buttons (Resume,
  Settings, Quit). Name your first button `InitialFocusWidget` — the
  `BindWidgetOptional` on the C++ base picks it up by name and focuses it on
  open, which is what makes the menu navigable with a d-pad.
- `WBP_HUD`, a plain User Widget. Bind it to the character's
  `OnStaminaChanged` and `OnFocusedInteractableChanged` delegates to draw the
  stamina bar and interaction prompt.

### 3.4 The world

Create `Content/Terraverse/Maps/L_Terraverse_Overworld` as an **Open World**
map (File → New Level → Open World). That template comes with World Partition
enabled, which is what streams the world in and out around the player.

Then:

1. Sculpt or import a landscape. Start small — a 2x2 km region is plenty for a
   vertical slice and will iterate far faster than an 8x8 km one.
2. Drop a few `TerraversePointOfInterest` actors around it. **Give each one a
   unique `PointOfInterestId`** — the map check will warn you if you forget,
   because an empty ID means that discovery never persists to the save file.
3. Place a Player Start.

The map path in `Config/DefaultEngine.ini` already expects this exact name.

## 4. Verify it works

Press Play. You should be able to:

- Move and look with either keyboard+mouse or a controller
- Sprint until the stamina bar empties, then have it refill after a beat
- Walk near a point of interest and see it logged as discovered
- Press Interact at one to trigger a save
- Press Escape / Menu to pause, and navigate that menu with the d-pad alone

Useful console commands while testing:

```
Log LogTerraverse Verbose     # this project's own logging
wp.Runtime.ToggleDrawRuntimeHash2D   # visualise World Partition streaming cells
stat unit                     # frame time breakdown - watch this constantly
stat streaming                # streaming cost
```

## 5. Test with a controller from day one

Plug in a gamepad and play a full session with it before you build any more
features. Every cross-platform problem this project is structured to avoid —
camera feel, menu focus, prompt glyphs, safe-area margins — is invisible on a
mouse and obvious with a pad in your hands.
