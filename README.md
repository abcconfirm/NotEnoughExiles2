# POE2Radar

An external, read-only **map/radar overlay for Path of Exile 2**.

It attaches to the PoE2 client, reads game state directly out of process memory (no injection, no
hooks, no writes, no input sent to the game), and draws a terrain + entity overlay on top of the
game's map.

> ⚠️ **Use at your own risk.** This reads another process's memory. Using external overlays may
> violate Path of Exile's Terms of Service and could put your account at risk. This is a
> personal/educational tool — you are responsible for how you use it.

## Features

- **Map overlay** — when the in-game map is open, draws the walkable-terrain mask + entity dots,
  projected player-centered onto the game's map.
- **Panel-aware map visibility** — hides the radar map layers (terrain, dots, landmarks, paths,
  monoliths, player blip) while the Tab map sits over an open Ritual rewards / War Spoils / War
  Provisions window, Runeforge, Currency Exchange, or side item panel (inventory, stash, vendor,
  including both sides). Blocking shops/panels also hide the closed-Tab world navigation paths so
  route lines do not draw over them; closing restores normal paths. Non-map overlays (reward price
  labels/chips, hover cards, stash/vendor highlights, Exchange depth card, advisor overlays,
  atlas) are preserved. Side panels use conservative hiding by default; the experimental
  `ExperimentalFollowPanelMapShift` setting (default off) instead keeps the open Tab map visible
  using the live `MapUi.Shift` unchanged when the game reflects the panel shift (and only when a
  valid live map transform exists) — no extra panel offset is added. See **Panel-aware map
  overlay** below.
- **Entity radar** — alive enemies (red), NPCs, chests, area transitions, other players, and
  **POIs** (anything the game flags with a minimap icon) shown with a ring. Optional world-space
  **HP bars** over monsters. Enable **Distant entities** in Settings to experiment with the
  sleeping entity map for far monsters, chests and Abyss markers.
  **Remember Abyss markers** retains observed locations and completion for the current area.
- **Tile landmarks** — static features pulled from terrain tile data (boss arenas, area
  transitions, …), shown the moment you enter an area, with community-curated friendly names.
  Optional **Room landmarks** uses AreaGraph room geometry for additional campaign targets.
  **Community landmarks** adds area-scoped tile aliases and live entity targets, with optional
  auto-selection on area entry. **Partial navigation routes** guide to the nearest reachable cell.
  Static markers snap to nearby walkable terrain, confirmed room targets take precedence over
  decorative alternatives, and objective markers update as their matching live entities are discovered or completed.
  Boss routing ignores boss-transition, entrance and stairs tiles as boss objectives, so the arena room or
  tile target remains available before the boss spawns; Ritual Grind uses the same room/community targets.
  A confirmed boss death/completion retires its live route and, for named boss targets or explicit
  boss/arena-path entities, known overlapping static Boss Room/Arena aliases for that map instance,
  including after the entity disappears and same-hash portal returns. Unnamed generic markers have
  no reliable entity-to-boss identity signal and remain available as fallback when that evidence is absent.
- **Atlas overlay** — highlights maps and content, including Deadly Map Boss, Citadels and
  Conquerors castles, usable Recruitment Outposts and the player hideout. Routes start from
  accessible maps. Castle and outpost matches use live area codes and state. Batched reads and
  bounded canvas scans reduce memory-read load during Atlas panning.
- **Currency Exchange** — shows the neutral actual offered ladder (want:have, marginal-stock bars,
  cumulative depth) and a whole-lot fill estimate for the actual in-game **I Have** quantity in a
  compact overlay card. Wanted-side rows are kept separate as a reference only and are never
  executable or used by fill math. No ordered currency-name fields are validated in repository
  evidence, so Have/Want direction is not guessed from panel text or rate proximity; directional
  recommendations, ▲ markers, spreads, profit/gain and fee/gold estimates are omitted. Maximum
  rows per side caps only the displayed rows — fill and depth use the untrimmed ladder (up to 64
  tiers). Legacy
  cross-rate settings fields stay loadable for config compatibility. The Exchange dashboard tab
  shows settings (enabled, max rows), the neutral live ladder/fill/depth, the separate reverse
  reference and a bounded recent-observation history; there is no manual pair or quantity input.
- **Loot values** — prices dropped items from poe.ninja and draws the value on the drop / its loot
  tag, including revealing what **unidentified uniques** are. Unique variants use their base type
  when available; thin supply is flagged with `?`. Values use compact invariant units (`20ex`,
  `1.5div`). The poe.ninja price cache is kept for two hours, reused across restarts for the same
  league, and refreshed in the background without blanking valid prices; overlapping refreshes are
  single-flight and failed retries back off. Switching leagues drops mismatched prices instead of
  showing them as current, and unknown items stay unpriced. Filter by category and value floor.
  Optional **Gear inspection** shows item level, socket count and explicit-mod count for hovered
  gear. The Item Value tab also offers optional vendor/stash highlights, local rare gear build-fit
  hints, and currency-relative colors. Traditional Chinese item names match English market entries.
  Optional **Stash & Inventory Value** shows per-stack estimated value, totals and top items for
  the visible open stash tab and backpack. Partial scans are indicated in the panel.
- **Map / Session grind tracker** — optional **Session** aside tracker (experimental, off by default)
  records endgame `Map*` visits in memory by area hash: live timer, unique map rows with
  name/code/level/duration/priced item count/value/top drops, map vs overall vs town/hideout time,
  priced ground loot seen totals, Ex/h in-map and overall, last and best map, and top session drops.
  Leaving a map marks it left, never completed (there is no verified completion signal); returning
  resumes the same row, and active/left/resumed states plus visit counts stay coherent without
  duplicate rows or counts. Totals are priced ground loot seen — distinct ground entity ids priced
  by the existing ground-value pipeline and configured value floors, never collected items, sales
  or profit; unknown items stay unpriced. Towns, hideouts and campaign zones are excluded from map
  rows. True-zero totals and hourly rates show `0ex` / `0ex/h`, while invalid/non-finite values stay
  unknown. Optional small noninteractive in-game HUD (bottom-left, hidden over Atlas/panels while
  the tracker or HUD is disabled) shows active map time, priced ground loot seen and session rate.
  **New session** resets the tracker from the dashboard.
- **Waystone & Precursor Tablet analyzer (experimental, off by default)** — shows a compact factual
  card beside the hover price chip and in the dashboard for Waystones (Tier 1–16) and Precursor
  Tablets in inventory, stash and vendor UIs. The card shows only available name/tier/type/uses/ilvl
  fields, translated implicit/explicit mod lines with their actual rolls, an optional explicit user
  profile match and the labelled base-item price estimate (`base item only, not mod-specific`);
  unavailable area level/uses are hidden, raw technical IDs never appear on the overlay, and there
  are no automatic keep/avoid scores. Missing, unidentified or incomplete mods are never guessed or
  labelled safe. Editable dashboard preferences (minimum tier, tablet type/minimum uses, required
  AND/OR mod clauses and avoided NOT clauses) highlight visible stash/vendor matches through the
  existing highlight pipeline and fail closed for unreadable/incomplete mods (including
  negative-only avoided profiles). `--waystone-probe` in Research prints hovered metadata, mods
  and translations for later live validation.
- **League reward values** — prices Ritual rewards, War Spoils and War Provisions by stack total,
  including Forgemarks and Bloodmarks through poe.ninja. Expedition monolith and Runeforge pricing
  uses the recovered 1.0 rune layout. The **Monolith Rewards** switch controls the feature;
  saved settings are respected. Unresolved anchors produce no recipe predictions.
- **Guided Play prompts** (opt-in, off by default) — a dedicated **Guidance** dashboard tab controls short-lived,
  non-interactive, high-contrast upper-center suggestions drawn by the overlay. **Ritual completion** fires
  once per area/grid when a real Ritual altar at a previously observed location changes from unfinished to
  `IconComplete`; it reads raw markers before filtering and works with **Ritual Grind off**. When an existing
  route has a valid next target after filtering, the prompt adds `Follow the route to …` (next altar, named
  boss or another destination); it never points at the just-completed altar or edits your selection. With no
  verified route it stays factual (`Ritual complete`, or `Ritual complete · Next altar marked` only when
  another real unfinished altar marker is known) and never infers that all Rituals, rewards or the map are
  complete. **Ritual altar nearby** is a one-shot hysteresis cue for a tracked, unfinished altar already on
  your selected route (it requires that existing route). One prompt shows at a time; completion preempts the
  approach cue; prompts expire within a few seconds and clear on disable, zone change/loading, inactive game,
  Atlas or open panels/shops. No new process reads and no input/actions.
- **Ritual Reward Advisor** (experimental, off by default) — the world thread reads the open Favours
  panel's reward grid, PriceBook values, Tribute balance, reroll cost, rerolls remaining and each
  reward's purchase cost automatically (live-validated offsets), computes advice from that one coherent
  snapshot, and publishes immutable overlay data. Open Defer mode in game once per page to also read
  each reward's displayed defer fee; purchase prices and defer fees are kept apart while the panel
  switches modes. Existing price chips stay on the actual reward tiles; each reward gets a concise
  color-coded TAKE / DEFER / PASS / CHECK label on its own tile, plus a compact noninteractive
  panel-local summary of known tribute, planned remaining, rerolls and the Keep/Reroll/Check
  recommendation that fits the screen, avoids covering rewards, and disappears when the shop closes,
  the page/area changes or the data is stale. The advisor is independently toggleable from the price
  chips. Unknown prices/costs, low-confidence quotes and stale quotes produce CHECK rather than Pass or
  a confident spend; missing defer fees hint "Open Defer to check fees" instead of fabricating a fee.
  Zero rerolls disables reroll but still allows deferral; unknown rerolls never enable reroll; no
  King/Audience recommendation is made without confirmed availability. Plans use one shared tribute
  budget and an optional reserve preference (default 0, not a mandatory reserve). The dashboard Ritual
  tab only stores preferences (enable, reserve preference, value-per-tribute and valuable thresholds);
  no browser/network request is needed for advice. Read-only; you still perform all actions in game.
- **Expedition planner** — enable the Expedition dashboard tab before placing explosives. Search for
  a route across runic markers, chests, remnants, Logbook caves/bosses and priced monoliths, using
  the detected explosive count and placement geometry. Select the remnant hazards your build must
  avoid. The overlay draws the resulting numbered suggestions and blast circles for manual placement.
  F5 calculates a route during an eligible encounter (configurable in the Expedition tab).
- **Battlefield advisor** — enable in the Battlefield tab for experimental Conquerors placement suggestions
  based on troop traits and enemy resistances. The overlay displays suggested front/back lanes and
  siege reservation. Troop placement is performed manually in game.
- **Monster threat detection** — flags dangerous rare/magic monster mods and auras. Combine
  multiple mod terms with `+` (all required) and commas (any alternative). The Display rules tab also has
  a visual AND/OR builder with searchable English names.
- **Navigation** — pick any landmark, POI, or entity as a destination and the overlay draws a
  smoothed A* route to it: on the in-game map when it's open, or as waypoints on the world ground
  when it's closed. Multi-select (each route its own color). Auto-nav patterns (e.g. the expedition
  encounter) re-acquire their target automatically in each new zone.
  Optional **Campaign Auto-Radar** selects routes to exits, bosses, waypoints, checkpoints,
  quest rewards and league mechanics by category. Configure it in the navigation widget or the
  dashboard. F7 pauses automatic route selection for the current instance; toggle Auto-Radar to resume.
- **Customizable icons & display rules** — per-rule icon shape/color/size/opacity, editable live in
  the dashboard; drop your own `*.svg` into the `icons/` folder next to the exe to add or override
  any icon. Normal and magic chest icons have optional individual styles.
- **Web dashboard** (`http://localhost:7777`, or **F12** in-game) — search and edit the
  ordered list in **Display rules**. Each mechanic tab shows rules matching its terms and any
  dedicated controls. Reorder rules in the full list. New blank and mechanic rules start disabled.
  **Item Value** controls global pricing. On smaller screens, open **Session** for zone and character
  stats. Served same-origin only. Setting and navigation writes are loopback-gated.
  Read endpoints: `GET /state` (includes the neutral live exchange ladder, whole-lot fill,
  separate reverse reference, guide stats and bounded recent history under `currencyExchange`),
  `/entities`, `/landmarks`, `/api/icons`, `/api/grind`,
  `/api/waystone`.
  `POST /api/grind` with `{"action":"reset"}` clears the current grind session (loopback-gated).
  The Ritual advisor has no advice POST endpoint; its live snapshot and plan are computed on the
  world thread and published under `ritualShop` in `GET /state`.

## Panel-aware map overlay

The Tab map overlay follows the game's panels without new offsets, guessed pixel shifts or
additional reads beyond the existing UI visibility/panel signals. `MapPanelPolicy` combines the
live map visibility/Tab state with cached panel signals; the renderer suppresses only the map
bundle/world-path layer (`MapOverlayMode.Hidden`), leaving non-map overlays and the Atlas branch
intact. With Tab closed, world navigation paths are normal when no blocking panel is open and
hidden while a blocking panel is open.

| Panel | Signal reused | Default behavior (Tab open / closed) | Experimental follow |
| --- | --- | --- | --- |
| Ritual rewards / War Spoils / War Provisions | Existing visible-tree signature text scan (`ReadRitualRewards` signatures), cached signature anchors | Map layers hidden / world paths hidden | Never followed (fullscreen rewarded panel) |
| Runeforge (`Runeshape Combinations`) | Existing `Poe2Runeforge.PanelOpen` probe with cached live-validated panel element; discovery walk throttled | Map layers hidden / world paths hidden | Never followed |
| Currency Exchange | Existing structural `Poe2CurrencyExchange` panel resolve, cached panel element and same-tick observation reuse | Map layers hidden / world paths hidden | Never followed |
| Inventory / Stash / Vendor (either or both sides) | Existing `ScanOpenItemPanels` / `UiItemPanelClassifier` classification, cached slot elements | Map layers hidden / world paths hidden (fallback) | `ExperimentalFollowPanelMapShift` (default off) draws the open Tab map using the game's live `MapUi.Shift` unchanged only with a valid map transform; missing transform or closed Tab still hides |
| Atlas | Existing `AtlasOpen`/World panel state | Radar map/paths suppressed; Atlas overlay unchanged | n/a |

Assumptions and behavior:
- Panel anchors and cached Runeforge/Exchange panel elements are validated for live UI hierarchy
  visibility every world tick (existing `UiElement` flags/parent chain), so closing a panel,
  switching panels, changing areas or toggling Tab restores the right layer immediately at the
  next tick/frame. Heavy discovery (Runeforge fingerprint walk, Exchange/item-panel probes) is
  throttled and single-flight; same-tick Runeforge/Exchange reads are reused when safe.
- Panel map signals keep working with every optional item/pricing feature off; the lightweight
  label gate only skips the heavier item-slot scan for unrelated UI. No shared reader state is
  accessed across threads.
- `MapUi.Shift` remains the only alignment source (`MapPanelPolicy.MapCenter`), so any shift the
  game already reflects is never double-applied. The experimental setting defaults off and fails
  closed when the live map transform is absent until manual testing confirms the game updates
  `MapUi.Shift` for side-panel layout changes.
- Unsupported / limits: panels with no readable item slot (for example an empty backpack/stash
  tab) may not be classified by the existing item-slot classifier; other game windows not listed
  above (login, settings, non-item fullscreen dialogs) are not detected. Covered paths are
  synthetic fixture-tested only; live game testing and the experimental follow path remain manual
  validation items.
- Offline regression fixtures: `tests/MarketAndAtlas/PanelMapRegression.cs` (normal Tab/closed
  Tab, all blocking panels with Tab open/closed, close restoration, missing/invalid transform,
  experimental follow defaults, other side/fullscreen panels, Atlas priority, repeated panel
  transitions and feature-off detection).

## Download (no build required)

Grab the latest **`POE2Radar-vX.Y.Z-win-x64.zip`** from the
[Releases page](https://github.com/Sikaka/POE2Radar/releases), unzip, and run `POE2Radar.Overlay.exe`
**as Administrator** (reading another process's memory requires it) with PoE2 already running.
The build is self-contained — no .NET install needed.

Notes:
- Windows SmartScreen may warn about an unsigned exe (expected for a community tool) — "More info →
  Run anyway".
- Antivirus may flag it because it reads game memory; that's inherent to what the tool does.

## Build from source

Requires the **.NET 10 SDK**, Windows x64.

```
dotnet build POE2Radar.slnx
# launch with PoE2 already running and you in a zone:
src\POE2Radar.Overlay\bin\Debug\net10.0-windows\POE2Radar.Overlay.exe
```

Run `.\publish.ps1` in PowerShell to build a self-contained executable in `publish/`.

Reading another process generally requires running the overlay **as Administrator**.

To **exit**: right-click the **POE2Radar system-tray icon → Exit**, or press **F9** (or close the
console window).

With the Atlas open, hover a node and press **F6** or **F10** to set the start. Press again over another node to draw the shortest path. A third press resets it.
Outside the Atlas, **F6** adds the nearest landmark/POI and **F7** clears landmark routes.
**F9** quits and **F12** opens the dashboard. All other settings live in the dashboard (no calibration hotkeys, to avoid accidental
presses). The overlay is strictly read-only and never sends input to the game.

## Architecture

Three projects:

- `src/POE2Radar.Core` — memory plumbing (`OpenProcess` + `ReadProcessMemory`), the PoE2 offset
  table (`Game/Poe2Offsets.cs`), and the live read layer (`Game/Poe2Live.cs`).
- `src/POE2Radar.Overlay` — the radar `.exe`: attaches, AOB-resolves the game roots, runs the tick
  loop, renders the Direct2D overlay, and serves the API.
- `src/POE2Radar.Research` — dev-time offset discovery/validation tools (AOB scan, HP value-scan,
  entity/tile/UI probes, an area-change watcher). Never linked into the overlay binary.

## Offsets & patches

See the [patch notes](docs/poe2-1.0-recovery.md) for Steam build `27464856`, including live
Atlas, exchange and hover checks, plus the original launch recovery procedure.

PoE2 memory offsets drift with game patches. Validated offsets live in `Game/Poe2Offsets.cs`
(each marked `✓` when confirmed live). After a patch that breaks reads, use the `POE2Radar.Research`
probes to re-discover them. There is no live oracle for PoE2, so validation is value-scan / manual.

## Credits

Memory-layout research and the AOB approach draw heavily on the open-source **GameHelper2** project
(its `GameOffsets` were the starting reference for PoE2's struct shapes). GameHelper2 is not
redistributed here; only independently re-validated offset values are recorded in this repo.

Community contributions include davidgao93's [Expedition planner](https://github.com/Sikaka/POE2Radar/pull/27),
[Atlas performance, shrine, Expedition and stash valuation improvements](https://github.com/Sikaka/POE2Radar/pull/30),
Sunkyoku's [radar target catalog](https://github.com/Sikaka/POE2Radar/pull/15),
[mod rule builder](https://github.com/Sikaka/POE2Radar/pull/16) and [item highlights](https://github.com/Sikaka/POE2Radar/pull/17),
and xmrea / shanhq96's [Abyss, pricing and rare gear improvements](https://github.com/Sikaka/POE2Radar/pull/25).

## License

MIT — see [LICENSE](LICENSE).
