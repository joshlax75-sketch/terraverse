# Terraverse

An open world action-adventure built in **Unreal Engine 5**, targeting PC first
and structured so that Xbox and PlayStation are a port rather than a rewrite.

## Status

**Foundation layer, not yet playable.** This repo contains the C++ gameplay
layer and project configuration. Unreal's binary content assets — the map,
input assets, Blueprints, UI widgets — have to be authored in the editor, and
that's a ~45 minute pass documented step by step in
**[docs/SETUP.md](docs/SETUP.md)**.

It compiles and the systems are complete. It won't play until you do that pass.

## What's here

```
Source/Terraverse/
├── Core/         Game mode
├── Character/    Third-person pawn, player controller
├── Input/        Input config data asset, device detection
├── Save/         Versioned save object, async save subsystem
├── Settings/     Game user settings (look, accessibility, performance modes)
├── Platform/     Achievements / trophies / sign-in abstraction
├── World/        Interactable interface, points of interest
└── UI/           Menu base class with gamepad focus handling
```

Working features once the content pass is done:

- Third-person character with camera-relative movement and sprint on a stamina
  budget
- Gamepad and keyboard+mouse fully supported, with correct camera feel on both
- Points of interest that are discovered by proximity and used by interaction
- Async, versioned saving with autosave and a saving indicator hook
- Pause menu that is fully navigable with a d-pad
- Performance/Quality modes and TV-safe-area settings

## Documentation

| | |
|---|---|
| **[SETUP.md](docs/SETUP.md)** | Build it and create the content assets. **Start here.** |
| **[ARCHITECTURE.md](docs/ARCHITECTURE.md)** | How it's put together and why |
| **[CONSOLE_PATH.md](docs/CONSOLE_PATH.md)** | What shipping on Xbox/PlayStation actually requires |
| **[ROADMAP.md](docs/ROADMAP.md)** | What to build next, in order |

## The design premise

Every place where PC and console genuinely differ is pushed into one of four
named seams — input, save, settings, platform — and gameplay code never learns
which platform it's on. Keeping those seams clean while building the PC game is
the highest-leverage console work available right now, and it costs nothing
extra today.

The console gate is real and it is not a code problem: you need platform
approval, NDAs and purchased dev kits before you can compile a console build at
all, and the SDKs can never be committed to this repo.
[CONSOLE_PATH.md](docs/CONSOLE_PATH.md) covers it honestly, including why
"ship on PC first" is the recommended sequence.

## Requirements

- Unreal Engine 5.4+
- Visual Studio 2022 with the Game development with C++ workload (Windows), or
  Xcode 15+ (macOS)
- Git LFS — run `git lfs install` before adding any art
