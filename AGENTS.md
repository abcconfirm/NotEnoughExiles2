# NotEnoughExiles2 — Agent Guide

External memory-reading **map/radar overlay for Path of Exile 2**. .NET 10, Windows, x64 only.
Reads game state out of process and draws a Direct2D overlay on top of the game window.

## RULE 1 — EXTERNAL READ ONLY

**Never interact with, execute code in, or write to the game process — nothing else.** No injection,
no hooking, no packet manipulation, no input sending, no memory writes. Read-only external memory
access (`OpenProcess` + `ReadProcessMemory`) is the only allowed game access. This rule is
non-negotiable and overrides everything else.

## RULE 2 — NO PERSONAL DATA IN TRACKED FILES

Never commit personal data from a developer PC or account: machine, host, or user names; emails or
real names; absolute personal paths; Path of Exile 2 or Path of Exile account/character names;
personal IDs; or raw logs and screenshots. Use anonymous placeholders, synthetic fixtures, relative
paths, or runtime lookup. Check staged artifacts before every commit. Keep legitimate upstream
credits and functional repository links.

## Every new chat starts with Ponytail

At the start of every project chat, read and apply the bundled
[Ponytail skill](.agents/skills/ponytail/SKILL.md) in **full** mode by default.
Use the smallest complete change, verify it and keep replies concise. Honor mode
changes or opt-outs for the session. Project safety and delivery rules still apply.
The [upstream skill](https://github.com/dietrichgebert/ponytail/tree/c01848810e995f356b91dfcf5d1d24fa8c5dda67)
and its MIT license are tracked here so every worktree can load them offline.

## Required workflow for every development agent

**One agent, one Git worktree, one branch per task.** This applies even when working
alone, including documentation changes. Keep the primary checkout available to the
user. Use your own worktree from the first edit or build through verification and push.
Read-only inspection can happen in any checkout.

### Start in an isolated checkout

1. Check `git worktree list`, `git status --short --branch` and `git remote -v`.
   If the runner already assigned you a dedicated worktree and branch for this task,
   verify them and use them. A branch in a shared directory provides no file isolation.
2. Otherwise create a sibling worktree from fresh `origin/main`. Use the requested base
   instead when the task depends on another branch or commit. This PowerShell example
   runs from the primary repository root. Replace `map-fix` with a short task name.

   ```powershell
   $id = "map-fix-$([guid]::NewGuid().ToString('N').Substring(0,8))"
   $tree = Join-Path (Split-Path -Parent (Get-Location).Path) "NotEnoughExiles2-$id"
   git fetch origin main
   if ($LASTEXITCODE -ne 0) { throw "Fetch failed" }
   git worktree add --no-track -b "agent/$id" $tree origin/main
   if ($LASTEXITCODE -ne 0) { throw "Worktree creation failed" }
   Set-Location -LiteralPath $tree -ErrorAction Stop
   git rev-parse --show-toplevel
   git status --short --branch
   ```

3. Set the working directory explicitly for every new shell, editor, patch and build
   tool. Shell location may reset between calls. If isolation fails, resolve it before
   editing. Never switch branches, stash, reset or clean another checkout.
4. Give each delegated agent a separate worktree using the runner's worktree isolation.
   Agree on file ownership. For a split task, the parent integrates the delegated
   branches and publishes the complete task once all parts pass together.

### Keep builds and processes separate

- Restore, build, test, publish and launch only from your worktree. Keep `bin/`,
  `obj/`, publish folders, logs and generated files local to it. Never copy over a
  shared executable. For code changes run `dotnet build NotEnoughExiles2.slnx -c Release`
  and relevant targeted checks. For documentation alone review the diff and run
  `git diff --cached --check`.
- Track the PID and executable path of each process you start. Before rebuilding,
  stop only your own instances after checking both. Never kill by image name or
  delete another agent's outputs to clear a lock.
- Worktrees still share the desktop and port 7778. Coordinate live overlay
  and DevTree runs. If busy, continue offline checks and report any untested behavior.
  Never assume a response from an existing server verifies your build.

### Automatically merge completed tasks into GitHub main

Every independent agent owns integration of its finished task. **Push and merge
automatically without waiting for another prompt.** Honor explicit local-only,
review, branch-only or alternate-target instructions. Delegated parts stop after
the verified task branch push and hand their commit to the parent.

1. Review the diff, stage only task files, run `git diff --cached --check` and commit.
   Run `git fetch origin main` and `git merge --no-edit origin/main` in your own
   task worktree. Resolve overlaps without discarding concurrent work. Review
   `git diff origin/main...HEAD`, run `git diff --check origin/main...HEAD` and
   verify the integrated result with the applicable checks above.
2. Push with `git push -u origin HEAD`. Confirm the SHA from
   `git ls-remote origin "refs/heads/$(git branch --show-current)"` matches
   `git rev-parse HEAD`.
3. Fast-forward GitHub main with `git push origin HEAD:refs/heads/main` from the
   task worktree. If another agent advanced main, repeat the fetch, merge, checks
   and both pushes. Never force-push or bypass branch protection. If a PR is
   required, use the repository's PR and auto-merge workflow.
4. Run `git fetch origin main` and confirm `git merge-base --is-ancestor HEAD origin/main`
   exits 0 (for a squash or rebase PR verify the merged PR and resulting commit).
   Never publish failed checks or unresolved conflicts to main. Never push release tags
   without explicit approval.
5. **After every verified push to GitHub main, update the user's primary checkout**
   so local rebuilds include the change. Find the primary path with `git worktree list`.
   Confirm it is on `main`, has a clean working tree and can fast-forward to the freshly
   fetched `origin/main`. Run `git -C <primary> merge --ff-only origin/main` and verify
   its HEAD matches origin/main. If blocked, preserve local work and report the reason.
   This sync is the only exception to checkout isolation. A Git sync does not rebuild
   or restart the published executable.
6. Report branch, commit, checks and merge status. If blocked, keep the worktree and
   report its path and the failure. After a verified push and completed handoff,
   stop your processes, check for uncommitted or valuable generated files, then
   remove only your own clean, manually created worktree from outside it with
   `git worktree remove <path>`. Leave runner-managed cleanup to the runner.

## Project rules

**PoE2, not PoE1.** Offsets are PoE2-specific and drift with patches. Validated values live in
`Game/Poe2Offsets.cs` (marked `✓` when confirmed live); re-discover via the `NotEnoughExiles2.Research` probes.

**Offset discovery lives in Research.** The overlay just reads; reverse-engineering/probes live in
`NotEnoughExiles2.Research`. When a patch breaks reads, run the Research probes, re-validate, commit.

**Three-pillar layout.** Exactly three projects:
- `src/NotEnoughExiles2.Core` — memory plumbing + the PoE2 offset table + the live read layer. Read-side.
- `src/NotEnoughExiles2.Overlay` — tick loop, Direct2D overlay, HTTP API. The deliverable `.exe`.
- `src/NotEnoughExiles2.Research` — dev-time discovery/validation tooling. Never linked into the overlay.

## Architecture

**Entry point:** `src/NotEnoughExiles2.Overlay/Program.cs` — attach (`ProcessHandle.AttachToPoE`) →
`Bootstrap.ResolveGameStateSlot` (AOB scan for the GameState pointer, validated by a working chain)
→ `RadarApp.Run`.

**Core read layer:**
- `MemoryReader.cs`, `ProcessHandle.cs`, `Native/` — Win32 + typed reads. `AttachToPoE` lists the
  PoE2 client process names.
- `Game/Poe2Offsets.cs` — **single source of truth for all PoE2 offsets** (validated + GameHelper2-
  sourced; markers `✓` = confirmed live).
- `Game/Poe2Live.cs` — the live reader: resolves GameState → InGameState → AreaInstance →
  LocalPlayer each tick; reads player vitals, walks the entity std::maps into categorized dots
  (rarity, reaction/hostility, POI via MinimapIcon, HP), reads the walkable terrain grid, the map
  UI element (visibility/shift/zoom), tile landmarks, and area/character info. Caches per-entity
  component addresses; cache key is the AreaInstance address (invalidates on zone change).
- `Game/GameStructs.cs` — blittable structs (`StdVector`, `Vector2/3`, `VitalStruct`).
- `Game/AobScanner.cs` + `AobPatterns.cs` — pattern scan for the GameState global slot.
- `Game/LifeValidator.cs` — value-scan to find the Life component by HP (Research `--hp`).
- `Game/ItemModTranslator.cs` — renders item mods (internal mod id + rolled values read from memory) to
  the game's English stat lines (e.g. `IncreasedLife5 [67]` → "+67 to maximum Life"). Two embedded RePoE
  PoE2 tables (`poe2_mod_stats.json` mod→stat-ids, `poe2_stat_descriptions.json` GGG stat descriptions).
  Refresh the mod ids and unique roll ranges (`poe2_unique_rolls.json`) per patch from the repository root via
  `python src/NotEnoughExiles2.Core/Game/regenerate_mods.py`. Validate with `--inventory --itemmods`.
- `Pathfinding/MapProjection.cs` + `GridConstants.cs` — isometric grid→screen projection and the
  grid↔world scale (250/23 ≈ 10.87).

**Overlay** (`src/NotEnoughExiles2.Overlay/`):
- `RadarApp.cs` — **two threads** (the render thread is never blocked by the heavy walk):
  - *Render loop* (`Tick`, ~`FpsCap` Hz): fast per-frame reads on its OWN reader stack (`_liveRender`) —
    live player/vitals/camera/map + HP-bar live pos — then draws from the lock-free published
    snapshots. Publishes `RadarState` for the API.
  - *World loop* (`WorldLoop`→`WorldTick`, ~30 Hz, own thread + reader `_live`): the heavy entity/terrain/
    landmark walk + mod catalog + HP-bar specs + item labels + atlas update + nav/route maintenance.
    Publishes an immutable `WorldSnapshot` (+ a separate `AtlasRender` bundle) the render thread reads
    lock-free (volatile reference swap, same idiom as `_state`).
  - Three INDEPENDENT reader stacks over the one `ProcessHandle` (RPM is concurrency-safe; the per-instance
    buffers/caches are NOT): `_live` (world), `_liveRender` (render), `_liveApi` (HTTP/tile scans). `_atlas`
    is internally locked, so it's shared. HP-bar live reads carry the mob's Render/Life component addresses
    in the spec (`Poe2Live.TryBarComponents`/`TryLiveBarAt`) so the render thread reads them with no shared
    cache. The render thread gates drawing of snapshot data on `snap.AreaHash == liveAreaHash` (zone-load
    guard). `/state` exposes `worldMs`/`renderMs` timers.
- `Overlay/OverlayWindow.cs` — per-pixel-alpha layered window (`UpdateLayeredWindow`), tracks the
  game window. `Overlay/OverlayRenderer.cs` — Direct2D: terrain bitmap + entity dots + landmark
  markers + world-space HP bars + player blip + HUD. Drawn only when PoE2 is focused. Icon
  shape/color/opacity/size per item, metadata-matched "mechanic" overrides, and HP-bar geometry are
  config-driven via `RadarSettings.Styles` / `.HpBars` (defaults mirror the old hardcoded look) and
  editable live in the settings window. HP-bar rarity is signaled by scaling border weight.
  Icon *shapes* are named SVGs from `Overlay/IconLibrary.cs` — built-in set materialized to an
  `icons/` folder on first run (sibling of `config/`, see `Config/DataFolder.cs`: `Documents\NotEnoughExiles2`
  in releases, next to the exe in local builds); any `*.svg` dropped there
  (single/multi `<path>`) overrides a built-in or adds a new icon. `Overlay/SvgPath.cs` parses each
  path `d` (M/L/H/V/C/S/Q/T/Z + A→cubic) into figures the renderer normalizes (viewBox→unit) and
  caches as an `ID2D1PathGeometry` per name.
- `Overlay/TerrainBitmap.cs` — bakes the walkable grid into a bitmap, rebuilt per area.
- `Gui/DashboardWindow.cs` — the settings window: raw Win32 window on its own STA thread that hosts the
  dashboard (`Web/DashboardHtml.cs`) through WebView2. Closing it exits the overlay. F12 toggles visibility.
  A missing runtime falls back to the browser. Placement and navigation rules live in `Gui/WindowRules.cs`.
  In the dashboard's `pages` list the fourth entry is the master switch shown next to a feature.
  The overlay is a WinExe.
  Its Console page reads stdout and stderr from a bounded in-memory log via `GET /api/console?after=N`.
- `Web/ApiServer.cs` — read-only local HTTP API behind the settings window (`/state`, `/entities`,
  `/landmarks`, `/api/icons`). There is no web UI for users: every start picks a free port. Set the
  environment variable `NEE2_API_PORT` to pin it while developing.

**Research** (`src/NotEnoughExiles2.Research/Program.cs`) — **post-patch recovery starts here**:
`--recover [--deep]` (relaxed AOB + structural GameState validation, then brute-forces
InGameState→AreaInstance→LocalPlayer and prints the block shift), `--verify-fields` (re-locates the
fields that DON'T move with that block — AreaInfo, area level/hash, entity maps, terrain, UiRoot,
Camera — each by shape, marking which committed offsets still match), and `--map-watch` (toggle-diff
to re-pin the UiElement visibility bit). Run those three in order after a patch before anything else.
⚠ These hunts must NOT require 8-byte-aligned pointers: PoE2 stores raw pointers into string blobs
and mid-buffer (WorldAreas row strings, terrain StdVector end pointers), so an alignment filter
silently hides the very fields you are looking for.

Other probes: `--hp` (value-scan), `--vitals`
(dump the local player's Life component — what the configured Health/Mana/ES offsets read + every
valid VitalStruct in the component; the per-patch re-validation for the displayed vitals), `--buffs`
(raw and parsed local-player buffs; the offsets still need live validation), `--chain`,
`--entity`, `--find`/`--find-entities`/`--find-terrain`/`--find-map`, `--tiles`, `--rarity`,
`--info`, `--inventory` (player inventory + item structure: lists every inventory with box dims, dumps
each item's slot/rarity/identified/art/stack/components, `--inv N` for one inventory by id, `--itemmods`
for explicit/implicit mod ids + rolled values; self-validates the drift-prone vec hops) + `--itemdump
<hexItemAddr>` (deep single-item probe: Mods rarity/identified + per-affix id/value + Mods.dat row scan,
LocalStats statIndex→value, Sockets contents), `--watch` (area-change logger),
`--dump`, `--presence` (walk-stable before/after diff to
find a buffed scalar), `--devtree` (browser-based live memory/UI/entity explorer at
`localhost:7778` — `DevTree/DevTreeServer.cs` + `DevTreeHtml.cs`; the PoE2 stand-in for ExileApi's
DevTree), and `--atlas-probe` (one-shot ATLAS PROJECTION recovery/validation — run with the Atlas map
open after a patch: re-locates the node class + canvas, validates every offset (PASS/⚠DRIFT), and prints
the derived projection + paste-ready offsets; the `--atlas-{xform,canvas,nodes2,readnodes,corr}` probes
remain for deep re-discovery), and `--atlas-graph` (validates the node GRAPH — per-node grid coords
`AtlasNode.GridPos +0x320` + the connection-edge `StdVector` `AtlasGraph.ConnectionsVec` on the canvas
`+0x648`; brute-scans for both so it self-heals on drift — the basis for node-to-node atlas pathfinding).

**Atlas overlay projection** (✓ live, pan + zoom): atlas nodes are UiElements; a node's screen pos is
`screen = (UIscale × zoom) × relPos + offset` — relPos `+0x118` (read live; PAN is baked in), zoom =
node/canvas scale `+0x130` (read live), UIscale = winH/1600, offset calibrated once (F10/F11). NOT a
perspective homography. Calibration is a scale+translate RANSAC fit (`AtlasHomography`); the linear part
is rescaled by liveZoom/calibZoom each frame. See `resources/atlas-research-notes.md` "FULLY SOLVED".

## Key facts (validated live; re-verify per patch)

- Chain: AOB "Game States" → GameState → InGameState (active state) → `AreaInstance @ +0x2A0` →
  `LocalPlayer @ +0x5D0`. **The AOB pattern must NOT pin the trailing jnz displacement** — the
  2026-09-05 league patch shifted it and killed the scan outright. Match `48 39 2D ?? ?? ?? ?? 0F 85`
  only; that leaves ~3 candidate slots which `Bootstrap` disambiguates by validating the chain.
- AreaInstance: AreaInfo `+0x98` (→ WorldAreas row: Code `+0x00`, Name `+0x08`, both raw UTF-16
  pointers), AreaLevel `+0xBC`, AreaHash `+0x114`, AwakeEntities std::map `+0x6F0` / Sleeping `+0x700`,
  TerrainStruct `+0x8D0` (inline, not a pointer; walkable `+0xD0`, BytesPerRow `+0x130`).
  The entity-map/player/terrain/ServerData block shifted +0x10 in the 2026-09-05 league patch, but the
  **header moved the other way (-0x08)** — do not assume one uniform shift. `+0xA0` still holds a valid
  pointer, but to the WorldAreas.dat *file object*, not the row, so a stale AreaInfo offset fails
  silently rather than nulling out.
- Entity: Details `+0x08`, ComponentList `+0x10`; component map via ComponentLookUp StdBucket.
  Rarity = ObjectMagicProperties `+0x144`; hostility = Positioned.Reaction `+0x1E0` (friendly = bit
  pattern `(b&0x7F)==1`); grid = Render world `+0x138` / 10.87; Life HP `+0x1A8` / Mana `+0x1F8` / ES
  `+0x230`; Player name `+0x1B0`, level `+0x20C`.
- Map UI: UiRoot `InGameState +0x300`; Camera `+0x378`; MouseOver host `+0x310`. UiElement Self `+0x08`,
  Children `+0x10` (both UNCHANGED), but **everything after Children shifted -0x18** in the 2026-09-05
  league patch: Flags `+0x168` (visible = bit `0x0B`), RelativePos `+0x100`, LocalScaleMul `+0x118`,
  SizeW/H `+0x270`/`+0x274`, Text `+0x378`. MapUiElement Shift `+0x350`, DefaultShift `+0x358`
  (= (0,-20)), Zoom `+0x390`. Re-pin the visibility bit with `--map-watch` (toggle-diff) rather than by
  eye: the map elements are the only ones whose DefaultShift is exactly (0,-20).
- Inventory (✓ live, Research `--inventory`): `AreaInstance +0x5B0` → ServerData → `+0x48` PlayerServerData
  vec `[0]` → ServerDataStructure → `+0x320` PlayerInventories vec (InventoryArrayStruct stride `0x18`:
  `+0x00` id, `+0x08` → InventoryStruct, `+0x10` = ptr−0x10 fingerprint). ServerData `+0x2160` =
  std::wstring **current league name** (✓ live 2026-09-05, Research `--league`) — verbatim
  poe.ninja/poe2scout `Value` incl. the "HC " prefix (e.g. "HC Runes of Aldur"), so it auto-detects the
  HC vs SC price league. InventoryStruct: TotalBoxes(X,Y)
  `+0x150`, ItemList vec(ptr→InventoryItemStruct, len X·Y) `+0x170`. InventoryItemStruct: Item entity
  `+0x00`, Slot `+0x08`. Item = Entity; Mods rarity `+0x94`/identified `+0x90`, affix vecs Implicit
  `+0xA0`/Explicit `+0xB8`/Enchant `+0xD0` (ModArrayStruct stride `0x40`, `+0x28` → Mods.dat row → first
  qword → UTF-16 internal mod id); Stack count `+0x18`; RenderItem art `+0x28`.
- **Still TBD:** camera world→screen matrix (for world-space nameplates). (Area Name is solved — see
  AreaInfo `+0x08` above.)

## Releasing

GitHub Actions is disabled. Branch and tag pushes do not build releases.
Use `.\publish.ps1` for a local development build without automatic updates.

**Only publish when explicitly asked.** From a clean worktree at the current GitHub
main commit, run `.\publish.ps1 -ReleaseVersion X.Y.Z -Upload` with a version newer
than the latest release. Omit `-Upload` to test packaging locally. The script runs
the build and regression checks, publishes a single win-x64 executable, signs and
verifies the update manifest, then uses authenticated GitHub CLI to create the tag
and release with only `NotEnoughExiles2.exe`, `update.json` and `POE2Radar.exe`, an identical copy
that clients up to v0.23.1 need to update. The `POE2RADAR_UPDATE_READY` variable stays for the same reason.

Releases require the non-exportable Windows CNG key `POE2Radar.Release.abcconfirm`
in the signing user's profile. Keep the private key out of Git and GitHub. Losing
it requires a new public key in `UpdateChecker.cs` and another manual upgrade.

## Dependency

`Vortice.Direct2D1` (overlay rendering). Targets `net10.0-windows`, x64.
