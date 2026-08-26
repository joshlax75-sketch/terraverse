# Getting onto Xbox and PlayStation

This is the part that no amount of code solves, so it's worth being blunt about
it early rather than discovering it two years in.

**None of the console-specific code can live in this repository.** Both console
SDKs are distributed under NDA. Their headers, their Unreal integrations, even
their documentation cannot be committed to a public repo. That is why
`.gitignore` excludes `Platforms/` and why `UTerraversePlatformSubsystem` is an
abstraction with a logging stub behind it rather than real calls.

> Terms, program names and requirements below change. Treat this as a map of
> the terrain, and confirm current details with each platform directly before
> you make plans that depend on them.

---

## The gate: you need platform approval before you can build at all

You cannot download a PlayStation or Xbox SDK, and you cannot get the console
builds of Unreal Engine, until a platform holder has approved you as a
registered developer. The order of operations is:

1. **Register as a developer with the platform.**
   - Xbox: the **ID@Xbox** program (`xbox.com/developers/id`) is the route for
     independent developers. Approval is not automatic — expect to submit
     information about your studio and what you're making.
   - PlayStation: the **PlayStation Partners** program
     (`partners.playstation.net`). Same shape: apply, be assessed, sign
     agreements.
   - Both generally expect a registered business entity rather than an
     individual, and both want to see evidence you can finish and ship a game.
     A playable vertical slice is the single most useful thing you can show.

2. **Sign the NDAs and licence agreements.** This is what unlocks SDK access,
   developer documentation, and the platform's own support channels.

3. **Get dev kits.** These are purchased hardware, not free, and not the same as
   a retail console. Budget for at least one per platform. (Xbox also offers a
   limited developer mode on retail hardware for a small one-time fee, which is
   useful for early experimentation but is not a substitute for a dev kit for a
   GDK title.)

4. **Get the console builds of Unreal.** Epic ships platform support for
   consoles separately from the public engine, gated on your verified developer
   status with that platform. You link your Epic account, Epic confirms your
   standing with Microsoft/Sony, and you gain access to the platform extension
   for the engine.

Only after all four does `Platforms/XboxOne/`, `Platforms/PS5/` etc. become
something you can actually populate.

## What certification actually checks

Each platform has a technical requirements checklist — Xbox calls them **XR**
(Xbox Requirements), PlayStation calls them **TRC** (Technical Requirements
Checklist). These are not about whether your game is good. They're about whether
it behaves correctly as a citizen of the platform. The recurring themes:

| Area | What they check | Where this repo already addresses it |
|---|---|---|
| **Saving** | Never block, never corrupt, show an indicator while writing, handle storage-full and signed-out-mid-write | `UTerraverseSaveSubsystem` — async, single-writer, `OnSaveActivityChanged` |
| **User profiles** | The save belongs to the signed-in user; handle sign-out mid-session | `GetSaveUserIndex()` — **stubbed to 0, must be fixed before submission** |
| **Controller** | Every menu fully navigable by pad alone; handle disconnect mid-game with a pause + reconnect prompt | `TerraverseMenuWidget` focus handling — disconnect handling **not yet implemented** |
| **Display** | Critical UI inside the title-safe area; player-adjustable; no tearing | `SafeZonePadding` setting; VSync forced on non-desktop |
| **Suspend / resume** | Survive the OS suspending you mid-frame and resuming hours later | **Not yet implemented** |
| **Performance** | Hold your stated framerate target; no sustained hitching | Performance/Quality modes in `TerraverseGameUserSettings` |
| **Terminology** | Platform-specific button and feature naming used exactly as specified | Handled by the device subsystem seam, but glyph assets are **not yet made** |
| **Age rating** | ESRB / PEGI / CERO as applicable, plus IARC for digital storefronts | Process, not code |

Failing cert is normal. Budget for at least one resubmission.

## Cost and time, honestly

For a **solo developer building an open world game**, the realistic picture:

- **Open world is the most expensive genre per hour of play.** The systems in
  this repo are perhaps 5% of the work. Content — terrain, buildings, props,
  animation, audio, quests — is the other 95%, and open worlds need enormous
  amounts of it. A single square kilometre of hand-authored, interesting
  terrain is weeks of work.
- **Console approval strongly favours a track record.** The most common path is
  not "first game ships on PS5", it's "ship on PC first, build an audience,
  then apply with a proven title". Steam and itch.io have no gatekeeper.
- **Unreal's royalty**: 5% of gross revenue on a product, beyond the first $1M
  USD lifetime. The engine itself costs nothing, and the per-seat subscription
  Epic introduced around 5.4 applies to non-game industries only — games stayed
  on the free + royalty model. Epic **waives the royalty entirely for revenue
  earned through the Epic Games Store**, which is worth weighing at ship time.
  Confirm how "gross revenue" is computed against your storefront's cut before
  you model any of this; Epic has revised these terms more than once.
- **Ratings, dev kits, and possibly a business entity** all cost real money
  before you earn any.

None of this is a reason not to build it. It *is* a reason to sequence it:

> **Build the PC version. Make it good. Ship it. Then port.**

This project is structured so that porting later is a small job rather than a
rewrite: the four seams in [ARCHITECTURE.md](ARCHITECTURE.md) are exactly the
places console support plugs in. Keeping them clean while you build the PC game
is the highest-leverage console work you can do right now — and it costs you
nothing extra today.

## Practical habits that keep the console door open

Do these from the start; each is nearly free now and expensive to retrofit:

1. **Play with a controller regularly.** Not once — regularly. Camera feel and
   menu navigation problems are invisible on a mouse.
2. **Never call file I/O directly.** Everything through the save subsystem.
3. **Never branch gameplay on platform.** Branch on capability, behind a seam.
4. **Watch `stat unit` constantly** and keep a frame budget in mind. Consoles
   are meaningfully slower than a modern development PC, and a title that only
   just holds 60fps on your machine will not hold 30 on a base console.
5. **Keep memory bounded.** Consoles have a hard ceiling with no swap. Profile
   with `stat memory` and World Partition's streaming debug views.
6. **Design UI for a TV at three metres.** Larger text than feels necessary on a
   monitor, and inside the safe area.
7. **Version your save format** and never break it. Already set up.
