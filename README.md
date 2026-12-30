# Terraverse

An open world action-adventure in **Unity 6**, targeting PC.

## Status

**Scripts done, scene not built yet.** The C# layer is here — movement, camera,
saves, settings, landmarks. Wiring it into a scene is a ~20 minute pass in the
editor, documented in **[docs/SETUP.md](docs/SETUP.md)**.

## What's here

```
Assets/Terraverse/
├── Input/Terraverse.inputactions   Bindings for keyboard+mouse and gamepad
└── Scripts/
    ├── Core/        Bootstrap
    ├── Player/      Character controller, third-person camera
    ├── Input/       Active-device tracking
    ├── Save/        Versioned data, async atomic save system
    ├── Settings/    PlayerPrefs-backed preferences
    └── World/       Interactable interface, points of interest
```

Once the scene is wired:

- Third-person movement, camera-relative, with sprint on a stamina budget
- **Keyboard+mouse and gamepad both feel correct** — not the same code path
- Landmarks discovered by walking near them, used by pressing a button
- Async, atomic, versioned saving with autosave
- Separate mouse and gamepad sensitivity, invert-Y, subtitles toggle

## Documentation

| | |
|---|---|
| **[SETUP.md](docs/SETUP.md)** | Connect the repo, wire the scene, press play. **Start here.** |
| **[ARCHITECTURE.md](docs/ARCHITECTURE.md)** | How it fits together and why |
| **[GIT_AND_UNITY.md](docs/GIT_AND_UNITY.md)** | Meta files, LFS, scene merges |
| **[ROADMAP.md](docs/ROADMAP.md)** | What to build next, in order |

## Requirements

- Unity 6 LTS, Universal Render Pipeline
- Input System package (included in the URP template)
- Git LFS — run `git lfs install` before adding art

## Note on history

This repo previously held an Unreal Engine 5 version of the same project. That
work is still in git history if ever needed, but the project is Unity now.
