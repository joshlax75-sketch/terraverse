# Setup

Getting from a fresh Unity project to walking around.

---

## 1. Connect your Unity project to this repo

You created `Terraverse` with Unity Hub. It isn't a git repository yet. In a
terminal, from inside the project folder:

```bash
cd C:\Users\joshl\Terraverse     # wherever Unity put it
git init
git remote add origin https://github.com/joshlax75-sketch/terraverse.git
git fetch origin
git checkout -t origin/claude/open-world-pc-console-z3fgcq
```

This pulls in `.gitignore`, `.gitattributes`, the scripts and these docs
alongside the files Unity generated. Nothing collides — everything here lives
under `Assets/Terraverse/`, which Unity didn't create.

Then, **before your first commit**:

```bash
git lfs install
```

> **Why the order matters.** `Library/` is Unity's import cache and runs to
> several gigabytes. The `.gitignore` has to exist before you commit, or it
> lands in history permanently and getting it out means rewriting history.

## 2. Check the Input System is installed

Window → Package Manager → In Project. Look for **Input System**.

Unity 6's URP template normally includes it. If it's missing: Package Manager →
Unity Registry → search "Input System" → Install. Unity will ask to restart and
enable the new backend — say yes.

Nothing here will compile without it.

> **Then check the backend is actually switched on.** Project Settings →
> Player → Other Settings → **Active Input Handling** must be
> *Input System Package (New)* or *Both* — not *Input Manager (Old)*.
>
> This one is nasty because it isn't a compile error. The package is present,
> everything builds clean, and the game simply ignores every key you press.
> Unity normally offers to set this when the package installs and restarts the
> editor; if you clicked past that prompt, this is where it lives.

## 3. Two editor settings

**Edit → Project Settings → Editor:**

- **Asset Serialization → Mode: Force Text**
- **Version Control → Mode: Visible Meta Files**

Do this now, before making content. Force Text is what makes scenes and prefabs
YAML instead of binary — diffable, mergeable, and authorable outside the editor.
Converting later works but rewrites every asset file at once.

> **On compile errors.** The scripts were originally written without Unity
> available, so they were never compiled. They have since been built against
> the Unity 6 API surface (API Compatibility Level **.NET Standard 2.1**,
> language version **C# 9**) and come up clean — no errors, no warnings. Leave
> the API Compatibility Level alone: `File.WriteAllTextAsync`, used by the save
> system, needs .NET Standard 2.1, which is Unity 6's default.
>
> If the Console does show errors, they are far more likely to be a missing
> Input System package (step 2) than the code.

## 4. Build the scene

**The short way:** menu **Terraverse → Build Playground Scene**. That creates
`Assets/Scenes/Terraverse_Playground.unity` with everything below already wired
— bootstrap, player, camera, ground and a landmark — and saves it.

It is worth reading §4.1–4.5 anyway, once. You should know what the scene
contains before you start changing it, and the hand-built version is how you
learn where these components live in the editor.

Either way the result is the same. The generated scene has one real advantage:
delete it, run the menu item, and it comes back identical. A hand-wired scene
is a sequence of mouse gestures nobody can review or repeat.

---

**The long way.** Open `Assets/Scenes/SampleScene` (or make a new one). Five
things:

### 4.1 Bootstrap

Empty GameObject named `Bootstrap` → add **Game Bootstrap**.

It creates the save system and input device tracker at runtime, so you never
have to wire them into every scene by hand.

### 4.2 Player

1. Empty GameObject named `Player`, placed above the ground.
2. Add **Character Controller**. Set Height `2`, Radius `0.3`, Center `(0, 1, 0)`.
3. Add **Player Character**.
4. Drag `Assets/Terraverse/Input/Terraverse.inputactions` onto its **Input Actions** field.

> **Two assets will appear in that picker.** Unity 6's template generates its
> own `InputSystem_Actions` at the project root. Pick **Terraverse** — the one
> under `Assets/Terraverse/Input/`.
>
> Getting this wrong doesn't throw an error. The template's asset also has a
> `Player` map with similarly-named actions, so movement might work while
> sprint quietly does nothing — and rebinding in our asset would change
> nothing at all, because the game isn't reading it.

> If you skip that last step, nothing moves — and the Console will tell you so
> explicitly rather than leaving you guessing.

For something visible, add a Capsule as a child, scaled to about `(0.5, 1, 0.5)`
at local position `(0, 1, 0)`. A proper character mesh comes later.

> **Remove that child Capsule's Capsule Collider.** Unity's primitive Capsule
> ships with one, and the player should have exactly one collider — the
> Character Controller. A second collider riding along is a source of odd
> physics and of probes hitting the player instead of the world. The scripts
> filter out self-hits either way, so this is hygiene, not a fix.

### 4.3 Camera

Select **Main Camera** → add **Third Person Camera**:

- **Input Actions** → the same `.inputactions` asset
- **Target** → the `Player` object

Leave the rest at defaults; they're tuned.

### 4.4 Ground

GameObject → 3D Object → **Plane**, scaled to about `(10, 1, 10)`. Placeholder
until there's real terrain.

### 4.5 A point of interest

1. GameObject → 3D Object → **Cube**, somewhere out across the plane.
2. Add **Point Of Interest** (it adds a Sphere Collider automatically).
3. Set the Sphere Collider's **Is Trigger = true**, Radius `15`.
4. Fill in **Point Of Interest Id** — e.g. `poi_first_landmark`.

> The ID is what the save file records. **Never change it once you have a save
> you care about**, or that discovery is orphaned. The component warns in the
> Console if you leave it empty.
>
> The cube's own Box Collider is what the interaction probe hits; the trigger
> sphere is only for discovery. You need both.

## 5. Press Play

You should be able to:

- Move with WASD or the left stick, camera-relative
- Look with the mouse or the right stick — **and both should feel right**
- Jump (Space / A), sprint (Shift / L3) until stamina runs out
- Walk near the cube and see `Discovered 'poi_first_landmark'` in the Console
- Press E / X at it and see a save written

Check the Console for the save path. On Windows that's under
`%AppData%\..\LocalLow\<company>\Terraverse\`.

> **The camera locks your mouse cursor on Play.** That's deliberate — a
> third-person camera needs the pointer captured. Press **Escape** to get the
> cursor back so you can click out of the Game view. (Escape is also bound to
> Pause, which does nothing yet.)

## 6. Commit

```bash
git add -A
git commit -m "Unity project scaffold"
git push
```

This commit includes the `.meta` files Unity generated for the scripts. **That
matters for what comes next** — see below.

---

## What unlocks after that first commit

Unity assigns every asset a GUID, stored in its `.meta` file. Scenes and
prefabs reference scripts by that GUID, not by name.

Until those `.meta` files are in the repo, a generated scene can't reference
`PlayerCharacter` — there's no stable ID to point at. Once they are committed,
scene and prefab generation becomes possible, because everything needed to
write valid YAML is in the repo.

So: do the manual pass once, commit the `.meta` files, and after that scenes
can be built for you rather than by you.

## Controls

| Action | Keyboard & Mouse | Gamepad |
|---|---|---|
| Move | WASD | Left stick |
| Look | Mouse | Right stick |
| Jump | Space | A / Cross |
| Sprint | Left Shift | L3 (click left stick) |
| Interact | E | X / Square |
| Pause | Escape | Start / Options |

Rebind in `Assets/Terraverse/Input/Terraverse.inputactions` — double-click to
open the editor.

> **The Input Actions editor does not auto-save.** This catches everyone once.
> Changes live in the window until you press **Save Asset** in its toolbar;
> close it without pressing that and they are gone, with no warning.
>
> Tick **Auto-Save** in the same toolbar and the problem never returns. It is a
> per-user editor preference, not a project setting, so it does not travel with
> the repo — set it once on each machine.
>
> To confirm an edit actually landed, the asset is a text file under version
> control:
>
> ```bash
> git status --short Assets/Terraverse/Input/
> ```
>
> A saved change shows the file as modified. Nothing listed means nothing was
> written, whatever the editor window appeared to show.

## Layers — the next refinement

Both probes (camera collision, interaction) default their Layer Mask to
*Everything*. That works, because the scripts explicitly skip colliders
belonging to the player. The tidier version, once you have more than a
placeholder scene: make a `Player` layer, put the Player on it, and uncheck it
on both masks. Then the probes never consider the player at all, which is
cheaper than filtering the results.

Worth doing when you add a second character, not before.

## If the input asset won't import

It was hand-written as JSON rather than saved from the editor, so it was the
most likely thing here to need fixing.

It has since been checked field-by-field against the Input System's own
serializer (`InputActionAsset.ReadFileJson`, `InputActionMap.ReadMapJson`,
`ReadActionJson`, `BindingJson`, `InputControlScheme.SchemeJson`) and every
control path against the `Gamepad` layout. The schema matches and the GUIDs are
well-formed, so it should import as-is.

If Unity still rejects it: delete it, right-click in
`Assets/Terraverse/Input/` → Create → Input Actions, name it `Terraverse`, and
recreate the table above. Ten minutes, and you'll learn the editor you'll be
living in anyway.
