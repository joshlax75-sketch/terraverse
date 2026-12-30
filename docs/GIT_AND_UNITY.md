# Git and Unity

Unity and git need a little setup to coexist. Most of it is already done in
`.gitignore` and `.gitattributes`; this explains why, and what to do when
something goes wrong.

## The two settings that matter

**Project Settings → Editor → Asset Serialization → Force Text.** Scenes,
prefabs and assets become YAML rather than binary. You can read diffs, resolve
conflicts, and generate assets outside the editor.

**Project Settings → Editor → Version Control → Visible Meta Files.** Every
asset gets a `.meta` file holding its GUID and import settings.

## Always commit `.meta` files

Unity identifies assets by the GUID in the `.meta` file, not by path. Scenes and
prefabs reference scripts and materials by that GUID.

Commit a script without its `.meta` and the next person's Unity generates a
*different* GUID — every reference to that script breaks, showing up as "missing
script" on components that were fine a minute ago.

The rule: **if you commit a file, commit its `.meta` too.** If you delete a
file, delete its `.meta`. `git add -A` handles both.

## Never commit `Library/`

It's the import cache — several gigabytes, machine-specific, rebuilt
automatically from `Assets/` + `ProjectSettings/`. The `.gitignore` excludes it.

If it does get committed, removing it means rewriting history. Avoiding that is
precisely why `.gitignore` lands before your first commit.

## Git LFS

Binary art (textures, models, audio) goes through LFS, configured in
`.gitattributes`. Run `git lfs install` once per machine, before adding art.

**Watch the quota.** GitHub's free allowance is roughly 1 GB of storage and
1 GB/month of bandwidth. Game art exceeds that quickly. Data packs are
inexpensive but not automatic — you'll get an email when you hit the wall.

## Merge conflicts in scenes

Two people editing the same scene is the one thing git handles badly even with
Force Text on. Unity ships **UnityYAMLMerge** for this, in the editor install
under `Editor/Data/Tools/`. Configure it:

```bash
git config merge.unityyamlmerge.name "Unity YAML merge"
git config merge.unityyamlmerge.driver '"C:/Program Files/Unity/Hub/Editor/<version>/Editor/Data/Tools/UnityYAMLMerge.exe" merge -p %O %A %B %A'
```

`.gitattributes` already marks `.unity`, `.prefab` and `.asset` to use it.

Working solo this rarely comes up. The real mitigation is working in **prefabs**
rather than directly in scenes — prefab changes are isolated and merge far
better.

## When Unity gets confused after a pull

Close Unity, delete `Library/`, reopen. It rebuilds from scratch — slow (minutes
on a big project) but fixes almost every "this worked before I pulled" problem.
Nothing is lost; `Library/` is pure cache.
