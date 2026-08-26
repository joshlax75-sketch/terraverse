# Content

Unreal's binary assets live here. This directory is committed empty because
`.uasset` and `.umap` files have to be authored in the editor.

Expected layout, per [docs/SETUP.md](../../docs/SETUP.md):

```
Content/Terraverse/
├── Core/     BP_TerraverseCharacter, BP_TerraversePlayerController, BP_TerraverseGameMode
├── Input/    IA_* input actions, IMC_Gameplay, DA_TerraverseInput
├── Maps/     L_Terraverse_Overworld (Open World template)
└── UI/       WBP_PauseMenu, WBP_HUD
```

Run `git lfs install` before committing anything here. Binary assets that land
in normal git history are painful to remove later.
