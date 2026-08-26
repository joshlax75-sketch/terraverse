# Roadmap

Ordered by what de-risks the project fastest, not by what's most fun to build.
Each milestone is meant to end with something you can actually put in front of
someone.

## M0 — Foundation ✅ (this commit)

The C++ layer: input, save, settings, platform seams, third-person character,
points of interest, menu base class. See [ARCHITECTURE.md](ARCHITECTURE.md).

## M1 — Playable slice

**Goal: 10 minutes of play that feels good, in one small region.**

- [ ] Create the content assets in [SETUP.md](SETUP.md) and confirm the game runs
- [ ] Landscape for a ~2x2 km region — small and dense beats large and empty
- [ ] Character mesh + animation blueprint (idle / walk / run / jump / fall)
- [ ] HUD: stamina bar, interaction prompt, saving indicator
- [ ] Pause menu with working Resume / Settings / Quit
- [ ] 5-8 points of interest, each with a reason to be there
- [ ] Ambient audio and footsteps — cheap, and enormous for how a world feels

**Done when:** someone else plays for 10 minutes without you narrating over
their shoulder, and chooses to walk somewhere because it looked interesting.
That last part is the whole test for an open world.

## M2 — Traversal and systems

**Goal: moving through the world is itself enjoyable.**

- [ ] Climbing, sliding, or a mount — pick one and make it excellent
- [ ] Day/night cycle and weather
- [ ] Fast travel between discovered points of interest (the save already
      tracks discovery)
- [ ] Map / compass UI
- [ ] Expand `FTerraverseWorldState` for actor state and inventory
- [ ] PCG for foliage and prop scattering — hand-placing an open world's
      vegetation is not viable

## M3 — Content pipeline

**Goal: adding a new region takes days, not months.**

This is the milestone most solo open-world projects skip and then die on.

- [ ] Data-driven POI definitions (data tables, not hand-configured actors)
- [ ] Reusable modular kit for structures
- [ ] Level-streaming budget per World Partition cell, and a way to check it
- [ ] Automated performance test: fly a fixed route, record frame times, fail
      loudly on regression

## M4 — Vertical slice for real

**Goal: something you could show a publisher, or a platform holder.**

- [ ] One region fully art-passed
- [ ] A complete quest with beginning, middle and end
- [ ] Full audio pass
- [ ] Settings menu covering every accessibility option in the settings class
- [ ] Trailer-quality 60 seconds

This is also the artefact console developer programmes want to see.

## M5 — PC ship

- [ ] Steam integration (achievements map onto the existing platform subsystem)
- [ ] Controller support verified end to end, including hot-plug and disconnect
- [ ] Localisation pass — text is already in `FText`, keep it that way
- [ ] Age rating via IARC
- [ ] Playtesting with people who have never seen it

## M6 — Console port

Only after M5 ships. See [CONSOLE_PATH.md](CONSOLE_PATH.md) for what gates this.

- [ ] Platform developer approval, NDAs, dev kits
- [ ] Console builds of Unreal
- [ ] Real implementations behind `UTerraversePlatformSubsystem`
- [ ] Fix `GetSaveUserIndex()` to use the real platform user
- [ ] Controller disconnect and suspend/resume handling
- [ ] Platform button glyphs and terminology
- [ ] Performance passes per SKU
- [ ] XR / TRC checklist run, then submission

---

## The one piece of scope advice

The most common failure mode for a solo open-world project isn't technical, and
it isn't the console gate. It's building a 64 km² world with nothing in it.

Cut the map size hard. Then cut it again. A 1 km² region that's genuinely worth
exploring beats 100 km² of procedurally generated hills, and you can build it
before you lose interest. You can always add regions — M3 exists to make that
cheap.
