# Terraverse

Solo open-world action-adventure. **Unity 6, URP, PC only.** Console scope was
dropped deliberately — don't reintroduce it.

The world is an **infinite streamed procedural world** (`ProceduralWorld`,
under `Assets/Scripts/WorldGen/`). This replaced the bounded 500m terrain by a
deliberate decision — don't reintroduce `TerrainBuilder` or a Unity `Terrain`.

Scope discipline still matters. `docs/ROADMAP.md` has the milestone order;
prefer finishing a milestone over starting the next one.

The developer is new to game development and learning as they go. **Explain
decisions rather than just making them** — especially Unity-specific ones,
where the reason is usually non-obvious.

## Layout

```
Assets/Terraverse/Scripts/   Runtime code, namespaced Terraverse.*
Assets/Terraverse/Editor/    Editor-only tools
Assets/Terraverse/Input/     Terraverse.inputactions
Assets/Scripts/WorldGen/     World generation, namespaced ProceduralWorld.*
docs/                        SETUP, ARCHITECTURE, ROADMAP, GIT_AND_UNITY

There are no .asmdef files. Everything runtime compiles into Assembly-CSharp
and both `Editor/` folders into Assembly-CSharp-Editor, which is why
`SceneBuilder` can reference `ProceduralWorld` types directly. Adding an asmdef
to one and not the other would break that, since an asmdef assembly cannot
reference a predefined one.
```

Namespaces mirror folders: `Terraverse.Core`, `.Player`, `.World`, `.Save`,
`.Settings`, `.InputLayer` (not `.Input` — that collides with `UnityEngine.Input`).

## What Claude can and cannot do here

**Can:** write and refactor C#; compile; read the Editor log; build scenes via
Editor scripts; everything git.

**Cannot:** click in the Unity Editor. There is no GUI access. So anything that
sounds like "drag this onto that field" must instead be written as an Editor
script using `SerializedObject` / `SerializedProperty` — see
`Assets/Terraverse/Editor/SceneBuilder.cs` for the established pattern.

Prefer generating scenes in code over hand-authoring `.unity` YAML. It is
reproducible, reviewable, and survives a scene being deleted.

## Verifying a change

Unity recompiles when the Editor regains focus; the Console is the fast path.

Headless compile (**only when the Editor does not have the project open — Unity
holds a lock**):

```
Unity.exe -batchmode -quit -projectPath . -logFile -
```

Rebuild the playground scene: menu **Terraverse > Build Playground Scene**, or

```
Unity.exe -batchmode -quit -projectPath . -executeMethod Terraverse.EditorTools.SceneBuilder.BuildPlaygroundScene
```

Unity lives at `C:\Program Files\Unity\Hub\Editor\<version>\Editor\Unity.exe`;
the log at `%LOCALAPPDATA%\Unity\Editor\Editor.log`.

**Whether something feels right in Play mode is the developer's call, not
Claude's.** Don't claim a camera or control change is verified from a compile.

## Conventions that have already bitten

- **Physics probes must skip the player's own colliders.** The camera orbits
  behind the player and its pivot sits inside the CharacterController capsule,
  so an `Everything`-masked cast finds the player first. `PlayerCharacter` and
  `ThirdPersonCamera` both use `SphereCastNonAlloc` with preallocated buffers
  and an `IsChildOf` check. Keep that shape; results are unsorted, so pick the
  nearest valid hit yourself.
- **The interaction probe measures from the player, not the camera.** Casting
  from the camera looks reasonable and is wrong: the camera orbits `distance`
  units back, so the range is spent before the cast reaches the world in front
  of the player. Keep the origin on the player and the direction on the camera.
- **The save loads asynchronously.** `GameBootstrap.Start` awaits it, so it has
  NOT finished during other components' `Start`. Anything restoring state from
  a save must also subscribe to `SaveSystem.LoadCompleted` — see
  `PointOfInterest`.
- **Mouse delta vs stick position.** A mouse reports a per-frame delta (already
  frame-rate independent — do NOT multiply by `deltaTime`); a stick reports a
  sustained position (a rate — you MUST). `ThirdPersonCamera.ApplyLook` keeps
  these on separate paths deliberately. Don't unify them.
- **`JsonUtility` has no `Dictionary` or `HashSet`.** Use `List`. Only public or
  `[SerializeField]` fields serialize.
- **There are two `.inputactions` assets in the project.** Unity 6's template
  generates `Assets/InputSystem_Actions.inputactions`; ours is
  `Assets/Terraverse/Input/Terraverse.inputactions`. Always assign ours. The
  template's also has a `Player` map with similarly-named actions, so assigning
  the wrong one half-works — some actions resolve, others come back null and
  silently do nothing, and edits to our asset have no effect. `SceneBuilder`
  loads ours by explicit path and is immune; Inspector drag-and-drop is not.
- **The Input Actions editor does not auto-save** (`autoSaveInputActionAssets`
  is off by default). Edits need **Save Asset**, or the Auto-Save toggle. Since
  `.inputactions` is text under version control, `git status` is the reliable
  check for whether a binding change was actually written. Claude can also edit
  the JSON directly, which sidesteps the editor entirely.
- **Active Input Handling** (Player settings) must be *Input System Package
  (New)* or *Both*. If it is *Old*, everything compiles and no input arrives —
  check this before debugging input code.
- **Keep API Compatibility Level at .NET Standard 2.1.** `SaveSystem` uses
  `File.WriteAllTextAsync`, which needs it.
- **A saved position outlives the ground it was written on.** Raising the world
  (plane → terrain, or sculpting) leaves old saves underneath it; the controller
  ejects the player or they fall through, silently. `PlayerCharacter.Teleport`
  lifts a position to the surface rather than invalidating the save — the save
  is still good, it is the world that moved. It only ever raises, never lowers.
- **Ground probes must ignore triggers.** A point of interest's discovery sphere
  is 15m across, and `Physics.queriesHitTriggers` defaults to true, so a plain
  cast strands the player in mid-air above a landmark.
- **Save IDs are permanent.** `PointOfInterest.pointOfInterestId` and anything
  else written to the save file must never change once a save exists.
- Bump `SaveData.CurrentVersion` whenever the save shape changes incompatibly.
## World generation (`ProceduralWorld`)

- **Nothing from `UnityEngine` may touch a worker thread.** Mesh building runs
  on `Task.Run`. Biome `ScriptableObject`s are flattened into
  `BiomeSelector.Snapshot` structs on the main thread first — even reading a
  field of a Unity object off-thread is unreliable, and `== null` on one is an
  overloaded operator that calls into the engine. This is the easiest rule here
  to break by accident and the worst to debug.
- **Mesh uploads are bounded per frame** (`maxUploadsPerFrame`). `Mesh.vertices`
  is a main-thread native upload; twenty in one frame undoes the whole point of
  building them off-thread.
- **Raw fBm clusters hard around 0.5** — measured sd ≈ 0.05, never outside
  0.34–0.67, because it is normalised by the sum of octave amplitudes, a maximum
  gradient noise never reaches. Every field is widened through
  `NoiseGenerator.Expand`. Without it, any biome asking for a value past 0.70 or
  below 0.30 never appears, and nothing says so.
- **The island mask is a threshold, not a ridge.** `1-|2c-1|` peaks at c=0.5,
  the most common value, so a ridged mask sits near 1 everywhere and carves no
  ocean at all (92% land, measured). It is a smoothstepped threshold on the
  warped low-frequency field.
- **Flat shading needs unshared vertices.** Six per quad, then
  `RecalculateNormals`. Sharing vertices and hoping for facets cannot work — a
  shared vertex has one averaged normal. `resolution` is capped at 96 so
  96×96×6 stays under the 65535 limit of a 16-bit index buffer.
- **Emission rides in UV0.x**, per vertex, so one mesh holds both dull basalt
  and glowing lava without submeshes or a second draw call. Values above 1 are
  deliberate: that is what Bloom finds.
- **Chunks under the player are primed synchronously on Start.** Streaming is
  async, so without it the player spends the first second falling through an
  empty world.
- **Scatter is hashed, never `UnityEngine.Random`.** Random carries global
  state, so what it returns depends on what else called it first — meaning chunk
  load order would change where the trees are. Walk away, come back, and the
  forest has moved.
- **Not `Mathf.PerlinNoise`.** It is a native binding with no guarantee of
  staying identical across editor versions, which would make a seed produce a
  different world after an upgrade. `NoiseGenerator` carries its own gradient
  noise.
- **Bloom needs three things, and missing any one fails silently.** A Volume
  with a Bloom override in the scene; post-processing enabled on the *camera*
  (a Volume alone does nothing — this is the step people miss); and HDR on the
  pipeline asset so emission above 1 survives. `Tools > WorldGen > Enable Bloom
  in Open Scene` does all three. Both scene builders call it.
- **Volume parameters need `overrideState = true`.** A value written without it
  is stored and then ignored — the most confusing thing about the Volume system.
- **Two scenes, two purposes.** `Terraverse > Build Playground Scene` is the
  game. `Tools > WorldGen > Build Explorer Scene` is a bare sandbox — flying
  camera and world only, no save system writing files during a terrain test.
- **Reseeding is free; the world is never saved.** Nothing world-shaped goes
  into the scene file. Clear generated chunks before saving a scene.

## UI

UI is **UI Toolkit (UXML + USS)**, not uGUI. The deciding reason is that layout
and styling are text files — reviewable in a diff, and authorable without the
editor, which uGUI's scene-object hierarchy is not.

- `Assets/Terraverse/UI/HUD.uxml` / `.uss` — layout and styling
- `Assets/Terraverse/Scripts/UI/HeadsUpDisplay.cs` — controller
- `SceneBuilder` creates the `PanelSettings` and the runtime theme if absent

Rules that matter:

- **The HUD only listens.** Everything it shows arrives via an existing event
  (`StaminaChanged`, `FocusChanged`, `SaveActivityChanged`). It never polls and
  never reaches into gameplay. Gameplay must not know the HUD exists.
- **Set `pickingMode = Ignore` on every HUD element.** A pickable overlay
  swallows pointer events, and the camera reads raw mouse delta — look control
  stops working, with no error.
- **Seed from current state when subscribing.** Events only fire on change, so
  a HUD enabled mid-game shows nothing until something happens.
- A `PanelSettings` without a `themeStyleSheet` renders text with no font. The
  theme is a one-line text file; `SceneBuilder.GetOrCreateRuntimeTheme` writes
  it the same way Unity's own `PanelSettingsCreator` does.
- **Closed panels use `display: none`, not `opacity: 0`.** An invisible but
  present panel still takes focus and still swallows clicks.
- **`UIDocument.rootVisualElement` is not the UXML's own root element.** The
  authored root (e.g. `pause-root`) is a child of it. Toggling a class on the
  document root leaves the authored element's own `is-closed` untouched, and
  the panel opens perfectly while showing nothing. Query the named element and
  toggle that. Every element authored with a hide class must be queried by its
  controller, or it can never be shown.
- **Gamepad UI navigation needs an `EventSystem` + `InputSystemUIInputModule`.**
  `SceneBuilder` creates one and calls `AssignDefaultActions()`, which uses the
  Input System's built-in UI bindings — so `Terraverse.inputactions` stays
  gameplay-only and never grows a UI map.
- **Focus something when a menu opens.** A gamepad has no pointer; a menu with
  nothing focused cannot be navigated at all. Style `:focus`, not just `:hover`.
- **Pausing disables `PlayerCharacter` and `ThirdPersonCamera`**, not just
  `Time.timeScale`. Zero timescale stops movement, but the camera reads raw
  mouse delta and would keep turning behind the menu. Disabling the camera also
  releases and re-locks the cursor through its own OnEnable/OnDisable.
- Components reading `UIDocument.rootVisualElement` need a positive
  `[DefaultExecutionOrder]`; `UIDocument` has none, so the root is not built
  until its own `OnEnable` has run.

## Git

- Unity-tuned `.gitignore` — `Library/` must never be committed.
- Force Text serialization and Visible Meta Files are on; **always commit
  `.meta` files**. Scenes and prefabs reference scripts by the GUID stored
  there, so a missing `.meta` silently breaks references.
- Git LFS is configured for binary assets.
- Don't create pull requests unless asked.
