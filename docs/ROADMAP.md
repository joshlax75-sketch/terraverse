# Roadmap

Ordered by what de-risks the project fastest. Each milestone ends with
something you can put in front of someone.

## M0 — Foundation ✅

Scripts for input, save, settings, player, camera, landmarks. See
[ARCHITECTURE.md](ARCHITECTURE.md).

## M1 — Playable slice

**Goal: ten minutes of play that feels good, in one small area.**

- [x] Scene wired up per [SETUP.md](SETUP.md), walking around on a plane
- [ ] Infinite streamed procedural world (`ProceduralWorld`), 8 biomes
      (replaced the bounded 500m terrain — that approach was dropped)
- [ ] Character model + animations (Mixamo is free and retargets onto Unity rigs)
- [x] HUD: stamina bar, interaction prompt, saving indicator
      (the events already exist — `StaminaChanged`, `FocusChanged`, `SaveActivityChanged`)
- [x] Pause menu: Resume / Settings / Quit, fully navigable by gamepad
- [ ] 5–8 landmarks, each with a reason to be there
- [ ] Footsteps and ambient audio — cheap, and enormous for how a place feels

**Done when** someone plays for ten minutes without you narrating, and walks
somewhere *because it looked interesting*. That last part is the whole test for
an open world.

## M2 — Traversal and systems

**Goal: moving through the world is itself enjoyable.**

- [ ] Climbing, gliding, or a mount — pick one, make it excellent
- [ ] Day/night cycle and weather
- [ ] Fast travel between discovered landmarks (discovery is already saved)
- [ ] Map and compass
- [ ] Inventory, and items on `IInteractable`
- [ ] Expand `SaveData` for world object state

## M3 — Content pipeline

**Goal: adding a new area takes days, not months.**

The milestone solo open-world projects skip and then die on.

- [ ] Data-driven landmarks (ScriptableObjects, not a prefab per landmark)
- [ ] Modular kit for structures — one set of walls/floors/roofs, snapped to a grid
- [ ] Terrain streaming — by this point, one scene won't hold the world
- [ ] Automated performance check: fixed camera path, record frame times, fail on regression

## M4 — Vertical slice

- [ ] One area fully art-passed
- [ ] A complete quest with a beginning, middle and end
- [ ] Full audio pass
- [ ] Settings menu covering everything in `GameSettings`
- [ ] Sixty seconds of trailer-quality footage

## M5 — Ship on PC

- [ ] Steamworks integration (achievements, cloud saves)
- [ ] Gamepad verified end to end, including hot-plug mid-session
- [ ] Steam Deck check — it's a real market and a good performance floor
- [ ] Localisation pass
- [ ] Age rating via IARC (free through the storefront for digital)
- [ ] Playtesting with people who have never seen it
- [ ] Steam page up early — wishlists before launch matter more than launch day

---

## Scope advice

The most common failure for a solo open-world project isn't technical. It's
building an enormous world with nothing in it.

Cut the map size hard. Then cut it again. A 500m × 500m area genuinely worth
exploring beats 10km² of procedurally generated hills, and you can finish it
before you lose interest. Areas can always be added — M3 exists to make that
cheap.

## If console ever comes back

You dropped console scope, which was the right call for a first project. The
architecture doesn't close the door: input is already gamepad-first, saves are
already async and atomic, settings already separate mouse from gamepad. Those
are the expensive habits, and you have them for free.

Revisiting means Unity Pro, platform approval, and dev kits — but only after a
shipped PC game, which is the normal path anyway.
