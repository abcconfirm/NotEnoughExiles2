# PoE2 1.0 launch recovery

## Map / Session grind tracker (offline, off by default)

The optional Session-aside tracker is experimental and defaults to off (`RadarSettings.Grind.Enabled`);
no live game validation was performed for this feature. It reuses existing readers and data:

- Area classification uses `ZoneGuide.Shared` and the committed `world_areas.json` evidence. Of 440
  codes, 148 start with `Map` (155 `Map*` minus 7 `MapHideout*_Claimable` hideouts); 88 hideout
  codes/names and 10 town codes (`Town` flag plus `*_town`, `CurrentTown`, `G_login`) classify as
  town/hideout. Only real `Map*` codes create map rows; towns/hideouts accumulate separately, and
  campaign, logbook and town-named event zones (`G*`, `ExpeditionLogBook_*`, `Delirium_*`) are neither.
- Session time and priced ground loot seen are tracked per area hash, using the existing
  `AreaInstance.InstanceSequence`-based `areaHash` (a revisit can change it without changing the
  layout, per the December 17 area-identity note). There is no verified map-completion signal:
  leaving a map marks it left, never completed. Each unique map hash creates one row; returning
  resumes the same row as active/resumed with a visit count, without double counting time, drops,
  visited maps or last/best rows. Zero priced drops are still valid rows, and a new hash is a new
  map row.
- Ground loot is observed from world entities by entity id and priced with the same resolution as the
  ground-value overlay (`TryByArt` for uniques, `TryByName` otherwise, `PriceBook.Format` and value
  floors from `GroundItems.UniqueMinEx` / `CurrencyMinEx` / `OtherMinEx`). Entries are not re-priced
  every tick: new or identity-changed entries are quoted once, stack changes reuse the unit quote,
  and all stored entries refresh once when `PriceBook.Revision`, a value floor or `MinQuantity`
  changes (including between maps). Initially unavailable prices stay unknown until such a refresh;
  true-zero map/session totals and hourly rates format as `0ex` / `0ex/h`, while invalid/non-finite
  values stay unknown (not zero). Stack counts use the existing validated `StackComponent.Count` on
  the inner WorldItem entity (`Poe2Live.GroundItemStack`). Totals are labeled as priced ground loot
  seen, never collected or profit.
- The render thread reads one immutable preformatted HUD snapshot published from the cheap
  `LiveSummary` (no per-frame `Snapshot`, sorting or top-drop walk). `GrindSettings.ShowHud`
  (default true, tracker itself still off by default) draws a small noninteractive bottom-left
  panel in the nav-menu style with active map time, priced ground loot seen and session rate; it
  hides when disabled, outside an active map, under the Atlas, or behind any recognized game/reward
  panel. The dashboard shows settings, HUD toggle, maps visited, per-map active/left/resumed
  history and top session drops.
- `GET /api/grind` returns session and history summaries and rows. `POST /api/grind` with
  `{"action":"reset"}` resets under the tracker lock. The Session aside toggle persists `grind.enabled` and the HUD toggle
  `grind.showHud` through `/api/settings`.
- Offline fixtures live in `tests/MarketAndAtlas/MapGrindTests.cs` (wired from `Program.cs`) and
  cover duplicate entity ids, unpriced/invalid items, late price availability, exact quote-call
  counts for new/changed/unchanged/stack/price-revision/floor/MinQuantity ticks, active/left/resumed
  states, same-hash returns and duplicate-count prevention, coherent time buckets and last/best/top
  rows, town-time refresh, repeated town and hideout visits, zero-drop maps, reset mid-map,
  disabled-gap pausing, HUD summary formatting/visibility/panel hiding, priced-ground-loot-seen
  labels, zero-vs-unknown formatting and concurrent snapshots/summaries/resets. Builds via
  `dotnet build NotEnoughExiles2.slnx -c Release` and `dotnet run --project tests/MarketAndAtlas -c Release`.

### Farm counter — NOT validated live

The world reader samples MainInventory (ID 1) about once per second in maps. Compare with
Research `--inventory --inv 1` on a future authorized live check, including a full grid, mixed
equipment, a unique and currency stacks. Confirm that the first complete sample on each visit sets
the baseline, split stacks and brief cursor moves leave it unchanged, and dropping then retrieving
an item cancels out. Changes need two matching reads, so a last-second pickup can be missed.
Check town stashing and portal returns. Only an unchanged area hash resumes a session row.
A changed client sequence or a restart starts a new row because a stable server key is unverified.

Compare observed kills by rarity and boss phase with nearby enemies. Check both HUD positions,
currency conversions and panel hiding at different resolutions. Check world tick time with a full bag.
Verify that leaving, resetting and exiting retain the newest 500 summaries in `config/map_history.json`.
Session rates include town time. History rates use map time and past sessions keep their saved prices.
The Session drawer calls the trusted `clearHistory` POST action after a second click.

Pending manual checks (no game access was used for this work): confirm in a real endgame map that the
ground entity id is stable while a drop remains on the ground, that stack changes and late-loaded prices
are reflected, that portal/revisit hash behavior matches the in-memory design, that town/hideout and
campaign zones create no map rows, and that the Session aside and in-game HUD render/update correctly
at narrow widths including the reset/HUD toggles and panel hiding. Exact `world_areas` town/hideout
coverage for every live area code and the ground-item stack read still need a live sample before
removing the experimental default-off.

## Steam build 27491293, December 18

Read-only validation on `PathOfExileSteam.exe`, SHA-256
`E2631A38D0F60BF6B09A65322FE89832E179E72BC1446BE235A2BED27292CB8E`.
The loaded character was in Early Access league, in Shoreline Hideout. Both the previous
and newly integrated readers were checked against this process before adjusting offsets.

| Read | Live result |
| --- | --- |
| State and map | Core smoke passed. AreaInfo `+0xA8`, level `+0xCC`, instance counter `+0x8E0`, terrain `+0x940`, GameUi `+0x308`, camera `+0x328`; 898 × 1035 walkable grid. Two map elements at zoom 0.5. |
| Entities and vitals | Awake `+0x750`, sleeping `+0x760`; 2,445 dormant records, 256/256 sampled live IDs matched map keys. An eight-second distant-reader sample in the hideout returned zero false monster/chest markers. Health `Life+0x1B0` 2,137/2,137, mana `+0x208` 637/637, ES `+0x248` 1,031/1,031. |
| Atlas | World panel child 23 with 21 children; 561/561 nodes named, grid `+0x348`, connection vector `+0x5F8`, 862 edges, all sampled endpoints valid, 559 graph vertices. The Early Access Atlas had no loaded Conquerors castles, Recruitment Outposts or player-hideout nodes. |
| AreaGraph | `AreaInstance+0x4D8`, graph stride `0x98`, room vector `+0x58`, room stride `0x38`; one room resolved to `shoreline_hideout.arm` with bounds (4,4)–(35,41). `TgtFile+0x28` → short detail StdWString at `+0x00` resolved `Hideout` for `Shoreline_Hideout.tdt`. Campaign target matching still needs a corresponding campaign zone. |
| Item slots | Inventory hover identified Gothic Quarterstaff at `UiElement+0x4E0` (one visible matching reference); `+0x4F8` had none. Prefer `0x4E0`, retain `0x4F8` as a validated-item fallback for older layouts. |
| Gear | Equipped Hawker's Jacket: Mods `+0x240` item level 80, six explicit mods; Sockets `+0x18` inline types returned one socket, matching the socketed RuneEnhance entity at `+0x30`. Hovered quarterstaff item level 25 with four explicit mods and one socket on the socketed sample. |
| Exchange | The structural panel matcher resolved the open exchange with `HaveQty=1` from child 8. Offered stock `+0x490` had five priced rows (top 182:1) and a remainder. Wanted stock `+0x478` had a valid single priced row (1:5000, count 11), without a remainder. Keep support for one-row and one-sided markets. |
| League | ServerData `+0x22E0` still reads the active league, Early Access. |

The `--verify-new-offsets` probe reports the sleeping map, AreaGraph, hover-slot references,
gear inspection and any visible reward or battlefield panels. League-specific encounter offsets
need a corresponding loaded encounter for independent confirmation on this build.

## Tab map and minimap (2026-12-21)

Live Tab toggles confirmed that GameUi +808 points to the gameplay viewport. Its +368
child is the zero-size Tab anchor and +370 is the corner minimap. Both use height-scaled
UI coordinates. The Tab default shift is (0, -20), the corner default is (0, 0). The
other (0, -20) candidate at GameUi +9C8 then +300 kept its local visibility bit set under
a hidden parent. Counting visible candidates misidentifies the active map.

Opening a side panel changed the viewport width and sometimes its X origin while
the pan stayed at zero. Use the viewport midpoint for Tab and the minimap's own
parent-relative rectangle for the corner. Read the current pointers every frame.
The slower item classifier still controls hover and ground-route behavior.

After a patch, run `--map-probe` to check the active clip and center, then `--map-watch`
while toggling Tab and opening panels on either side. Check for opposite visibility
bits, matching child-to-parent pointers, and restoration of the original bounds on
close. The structural search for (0, -20) alone cannot identify the corner map.
The synthetic transitions are in `tests/MarketAndAtlas/PanelMapRegression.cs`.

## Expedition currency chests

The two tiers share a model. On an ExpeditionMarker, follow MinimapIcon +0x20 to the
MinimapIcons row and read its first UTF-16 pointer. Only `RewardChestCurrencyRare` gets
the gold chest bonus. `RewardChestCurrency` and an unreadable icon on ChestCurrency.ao
keep the ordinary weight. After patches compare the rare count in the Expedition tab
with the gold currency icons on a fresh island.

## Grand Expedition rune checks

Run `--monolith` on a fresh island. The anchor at RuneStation +28 and position at +3C
constrain the recipe list. The +40 vector held one or two distinct zero-based indices
within the slot count on all 17 sampled stations. These are candidate spread positions.
Check the printed one-based slots against gold borders in the recipe panel after patches.
The row at +60 yielded matching recipe IDs for nine selected stations. Unknown selections
are excluded from the plan. Unreadable slot lists get no spread bonus.

The route assumes the suggested recipe is chosen. It infers a high minimum from at least
two observed stations all having five or more holes. The island modifier itself remains
unverified. The final 35% of charges count as late for keep advice.

## v0.20.0 feature integration

- PR #27 (davidgao93) supplied the Expedition animated marker `+0x288`, HUD child 102 and map-info
  child 6, with a live 19-explosive Grand Expedition Logbook capture. The optional planner validates
  the detected HUD counter, marker paths, walkable terrain, placement range and selected warnings.
- PR #15 (Sunkyoku) supplies community tile/detail and entity targets. The existing short tile-name
  and AreaGraph validation above supports the expanded catalog.
- PR #17 (Sunkyoku) supplies vendor/stash panel classification and item rules. The new reader uses
  the shared validated item-slot and inspection paths, including `+0x4E0` and the `+0x4F8` fallback.
- PR #25 (xmrea / shanhq96) supplies persistent Abyss observations, optional price tiers, localized
  item-name aliases and the bundled rare gear fit tables.

`--verify-new-offsets --sample-expedition --sample-ui-items --sample-community` prints read-only
observations for the corresponding active encounter, open panel and area. Build and fixture checks
cover the new readers' structural classification and planner behavior. A live game session was
unavailable when this release's additional features were integrated.

## Ritual Reward Advisor (feature 4, experimental)

The advisor reuses the existing validated Ritual tribute-shop grid reader and adds read-only
Favours-panel reads validated live on 2026-12-20 (Steam client, Ritual Favours page open with 7
rewards; no input was sent to the game). New offsets in `Poe2.Ritual`
(`src/NotEnoughExiles2.Core/Game/Poe2Offsets.cs`):

| Offset | Read | Live evidence |
| --- | --- | --- |
| `BalanceLabel +0x310` | tooltip-bound UiElement text | "3.501 Tribute" parsed to 3,501 |
| `Balance +0x40C` | int32 balance | 3501, cross-checked against the label text |
| `RerollTooltip +0x360` | tooltip text | "Reroll … Cost: 1,000 Tribute" parsed to 1,000 |
| `RerollsLabel +0x368` | button child text | "2" → 2 rerolls remaining (user-confirmed meaning) |
| `RewardGrid +0x3B8` | panel → grid pointer | matches the signature text parent and reward grid |
| `TileOffer +0x6C8` | per-tile offer struct pointer | int32 displayed cost `+0`, uint16 cost copy `+4`, uint16 original price `+6`, byte defer mode `+9` |

`Poe2Live.ReadRitualRewards` keeps the signature-gated reward grid walk (tile item entity, rarity,
art, name, stack, screen rect) and, for Ritual pages, reads the balance/reroll/rerolls text from
the panel that owns both the grid and the signature. `RitualTribute.ParseAmount` handles locale
thousands separators (`.`, `,` or spaces) and plain digits; `RitualOffer.TryDecode` requires
defer mode ≤ 1, positive cost/original values and a matching uint16 copy of the displayed cost.
`RitualCosts.Merge` keeps purchase price and defer fee separately: opening Defer mode (top-right
`layby_pay_button`) switches the displayed price field for all seven rewards at once (observed:
Blazon Crest Shield 1,800 → 90; top-left Omen 1,045), and switching back restored 1,800 / 1,045.
The game's help text mentioned 10%, but the displayed fee was 90 on an 1,800 reward; the reader
uses the displayed fee. Prices are cached per reward entity + original price for the current page
(panel, reroll count, balance) and cleared on area/cache invalidation, so one Defer-mode pass per
page is enough. After the tile loop the reader re-reads the panel/grid/balance and rejects the
snapshot if anything changed mid-read, so a reroll or mode switch never publishes a mixture of two
pages. `Research --ritual-shop` returned all seven purchase prices without hovering and prints
`Balance=… Reroll=… Left=…` plus each reward's `purchase=` and `defer=` values.

`RitualShopSnapshot` in `/state` carries `balance`, `rerollCost`, `rerollsRemaining` and
per-reward `tributeCost`/`deferCost`; the page fingerprint includes them. The world thread computes
the pure `RitualShopSnapshot.Plan` and immutable overlay render data from the same coherent live
read; no browser or network request is required for advice. `POST /api/ritual/advice` and all manual
game-state inputs (balance, reroll cost/count, final page, reward cost/fee/value overrides) are
removed. The dashboard Ritual tab only edits preferences and saves via `/api/settings`. `PageKey`
still changes on area/page/grid/balance/reroll changes, and overlay data is dropped on close,
page/area change or stale capture time (2 s).

The pure planner is `RitualAdvisor.Plan`/`PlanShop` (`src/NotEnoughExiles2.Core/Game/RitualAdvisor.cs`) with
a configurable `RitualAdvisorConfig` and `RitualAdvisorSettings` (off by default):

- **ReserveTribute** (default 1000): kept after buying and rerolling so a late chase belt can still be
  deferred. Ignored when no rerolls remain, because leftover tribute is lost with the map.
- **MinValueEx / MinUniqueEx** (default 30 / 100 Ex): stack totals below these get no price chip or label.
- **MinValuePerTributeEx** (default 0.005 Ex/tribute): minimum value per tribute for a Take.
- **ValuableMinEx** (default 5 Ex): minimum value for a blocked reward to be deferred.

Order of the plan, from one tribute budget:

1. **Headhunter and Mageblood** (matched by market or art name, so unidentified ones count): take if
   affordable, otherwise defer. Floors, quote quality and the reserve do not apply. If neither is possible
   yet, the plan shows CHECK, holds all tribute and advises against rerolling.
2. Other rewards above the floors: take by best value per tribute, or defer when blocked.
3. Reroll whenever the cost still fits above the reserve. Missing prices, costs or defer fees on
   rewards above the floors show CHECK and hold the reroll advice.

The strategy follows the [Maxroll Ritual guide](https://maxroll.gg/poe2/resources/ritual) for 1.0: see
many pages, skip small items, keep at least 1,000 tribute after the final reroll and spend it before
leaving the map. PASS is not drawn. The summary avoids the reward tiles, the balance label and the
reroll button (parent of `RerollsLabel`). War Spoils and Provisions keep all price chips.

Synthetic fixtures in `tests/MarketAndAtlas/RitualAdvisorTests.cs` cover stack pricing, affordable
Take, unaffordable Defer, configured-reserve preference/warning, single-budget allocation,
chase belts, Reroll with post-reroll tribute, zero/low tribute and insufficient funds, unknown
cost/value/low-confidence/stale quotes as CHECK, unknown balance CHECK, missing-defer-fee CHECK with
the Open Defer hint, unknown and zero rerolls (including deferral still possible with zero
rerolls), absence of King recommendations, configurable thresholds, mixed unknown items and
slot/order mapping of tile labels, summary formatting/layout/freshness/toggle gates, page
fingerprint invalidation, known-value text parsing (including the observed "3.501 Tribute" and
"1,000" reroll formats), offer byte decoding and purchase/defer fee merging. `dotnet run --project
tests/MarketAndAtlas -c Release` was executed after these changes and passed.

What remains unvalidated live:

- No purchase, defer or reroll was clicked; the cache reset expected when balance/rerolls change
  (page fingerprint) and the 2 s stale-overlay timeout were not observed across a real reroll.
- Tooltip wording/number formats outside the captured English sample, and rewards whose displayed
  cost exceeds the uint16 copy check (65,535), are unverified.
- The overlay verdict layout/summary placement is fixture-tested offline only (no live overlay run).
- War Spoils/Provisions panels share the grid reader but have no Ritual balance fields, so the
  advisor snapshot stays null there.
- The advisor only recommends; the overlay/dashboard never click, type or send input to the game.
  `NotEnoughExiles2.Research --ritual-advisor-text` remains available to re-dump visible keyword text.

## Steam build 27464856, December 17

Compared [poe2-helper at 7b916ea](https://github.com/mooltik/poe2-helper/blob/7b916ea35676e193ae8a2a9302f1a7468505321c/src/memory/offsets.rs)
with [GameHelper2Fork at 886d798](https://github.com/gahehe/GameHelper2Fork/blob/886d798348912785d56cc0120df2e52c35523508/GameHelper/RemoteObjects/States/InGameStateObjects/ImportantUiElements.cs).
The Rust offsets credit GameHelper2Fork, so agreement counts as one source. The following
observations come from the running Steam client. All offsets are hexadecimal.

| Read | Evidence and decision |
| --- | --- |
| Core state | State +290 reaches AreaInstance, +308 GameUi and +328 the camera controller. Area +5D0 points to the player vector's inline storage at +5E8 here. Keep the vector lookup. Area +750 produced 54 entities including 17 POIs in Shoreline Hideout. The terrain at +940 produced an 898 × 1035 grid. |
| Area identity | The community area hash at +12C and our client instance sequence at +8E0 are different. The API's historical `areaHash` field uses the latter for cache invalidation. A revisit can change it without changing the layout. |
| UI | The two initial (0, -20) candidates both had zoom 0.5 at +394. See the corrected Tab and minimap identification above. Hovering Ange resolved `Metadata/NPC/Hideout/Ange` through state +2F0 → +3F0 → +A8 and cleared over UI. The old +310 returned an invalid entity. |
| Atlas catalog | The previous prefix scan picked up 16 MapKeyTier item rows. Area +B0 is the WorldAreas.dat holder. Check its file name at +08 and read the row vector through +28. Its 558 rows used stride 2E0. Verify that the current area row at area +A8 belongs to the vector. The code and localized name pointers are at +00 and +08. |
| Atlas nodes | The character had 670 distinct grids at node +348 and 126 distinct area codes via node +320. The canvas vector moved from +5E8 to +5F8. All 1,007 edges had both endpoints on known grids, covering 669 nodes. Each edge spans 20 decimal bytes with endpoints at +04 and +0C. A badge child's name moved to +2C8. This restored three Deadly Map Boss tags. Four routes were published from accessible nodes. No player marker was available in the hideout. |
| Exchange | Panel +490 held the visible depth ladder. Reverse +478 was empty. Validate the +4A8 ratio label against child 14 and read quantity from child 8 (decimal indices). At 324 Exalted per Chaos the top row held 2,592 Exalted, enough for eight Chaos. The other four rates were 164, 163, 160 and 157. Skip the zero/zero remainder. No order was submitted. The reverse market still needs its own live check. |
| Expedition | The reference recipe file and ours agree after parsing all 34 runes, 321 recipes and 175 weights. That does not validate the patch's station layout or market prices. Monolith and Runeforge prices default off until an actual encounter can be checked. Keep encounter markers and ignore the minimum-value gate while pricing is off. |

### Castle identification

Match the internal prefix `Conquerors_Castle_` on a loaded node. The table below lists
WorldAreas records. Their existence establishes names only. The Early Access Atlas had zero
matching nodes and one `MapUberBoss_JadeCitadel` (The Jade Isles) at grid (0, −26).
Keep the Castle filter available at count zero. Ordinary Fortress, Stronghold and Hive
Fortress nodes must never qualify from their names alone.

| Code suffix | In-game area name |
| --- | --- |
| Ezomyte, Maraketh, Karui | Rathmire Castle, Lazarin Castle, Morukoa Castle |
| EzomytePvP, MarakethPvP, KaruiPvP | Ezomyte Castle, Maraketh Castle, Karui Castle |
| Unclaimed | The Last Bastion |
| Vampire, Vampire_Arena | Frozen Lake, The Sanguar Sanctuary |

Run `dotnet run --project tests/MarketAndAtlas -c Release` for offline checks.
With the Endgame tab visible, Research `--atlas-live` prints loaded counts and grid
coordinates by code. Use `--atlas-graph` to validate connectivity and `--atlas-gates`
to check how many names resolved. Cross-check the dashboard's `/api/atlas` node list
against the Conquerors Atlas before treating castle routing as verified. For prices,
compare `--exchange-read` against Market Ratio and use `--monolith` and `--runeforge`
at the same Expedition encounter before re-enabling predictions.

## Original launch observations

This candidate targets the Steam Windows client, build `27312575`, inspected on December 11,
2026. The SHA-256 of `PathOfExileSteam.exe` is
`FD0F0DAACFA58992E8212C4B00AFD9E0418D009DF4F058934B3DF6D84BEA4842`.
The root was first checked during maintenance. After launch, the core probe passed in Deserted
and the user confirmed that the terrain drew in the game.

## What the installed build shows

Offsets below are hexadecimal. RVAs are relative to the executable image.

| Area | Evidence |
| --- | --- |
| GameState | The shipping overlay signature reaches slot RVA `4C12098` at login. The root contains an active-state vector at `+10` and a state array at `+50` with twelve initialized interface pointers. Code that requests InGameState reads the interface at GameState `+90` (RVA `1B7F75E`). |
| Area and player | Area activation stores the AreaInstance at interface `+290` (RVA `11D4575`). The live player's entity is the first entry in the vector at area `+5D0`, with inline storage at `+5E8`. The `+670` field was empty during normal play. |
| Entity maps and POIs | The area constructor initializes matching tree sentinels at `+750` and `+760`. The first tree is walked during the local-player update (RVA `25138E8`). Confirm both maps and the MinimapIcon component on live entities. |
| Terrain and tiles | The area calls the inline terrain constructor at `+940` (RVA `18C1BC2`). The terrain base constructor initializes four consecutive vectors at `+D0` with stride `18`. Confirm the grid dimensions, walkable layer, tile stride, and tile path reads on a loaded map. |
| Area metadata | The area initializer stores the world-area row at `+A8` and writes level as a byte at `+CC` (RVAs `250EEE3` and `250EF8D`). The candidate uses the client instance counter at `+8E0` for the API's `areaHash` and for area freshness. A fresh client area object receives a new ID, including on revisits. |
| Map and camera | The gameplay UI getter reads interface `+308`. Map constructors reference shift `+350`, default shift `+358`, and the zoom candidate `+390`. The camera controller at interface `+328` exposes duplicate matrices at `+190` and `+1D0` in the live login process. Check map visibility and camera projection in-zone. |
| Loot, pricing, and vitals | Ground item names and art resolved on live drops. The league string at ServerData `+22E0` matched the poe.ninja ID and the overlay loaded prices. Life, mana, and energy shield matched the game UI. |
| Remaining samples | In-game placement of loot value chips, league reward panels, Atlas nodes/routes, and a second zone transition still need verification. |

## Feature checks

Run the NotEnoughExiles2.Research probes in the relevant area or with the panel open.

| Name | Capture |
| --- | --- |
| Root | `--recover --root-only` works at login. Build `27312575` reports one structural root and `overlay signature: match`. |
| Fields | `--recover` and `--verify-fields` search for chain and field offsets by structure. |
| Map | `--map-probe` logs visibility flags, intrinsic sizes, shift, and zoom. Toggle Tab twice during the 15-second `--map-watch`. |
| Tiles / Entities | `--tiles` and `--validate` report tile paths, landmarks, and entity component samples. |
| Loot / Inventory | `--league`, `--groundlabels`, and `--inventory --itemmods`. |
| Atlas | `--atlas-probe` and `--atlas-graph` with the Atlas open. |
| Ritual / Monolith / Runeforge | Use with the corresponding reward panel visible. `--ritual-advisor-text` additionally lists visible Ritual/tribute/defer/reroll text for advisor input validation. |
| Waystone / Tablet | `--waystone-probe [--secs N]` with a Waystone or Precursor Tablet hovered in inventory/stash/vendor. |
| Vitals | `--vitals` with known life, mana, and energy shield values. |

### Automatic recovery

The overlay tries the configured signature first, then the shorter RIP-relative reference. Any
candidate needs a loaded chain ending at a character. Terrain recovery requires one plausible
match between tile dimensions, the byte stride, and the packed walkability vector. Entity-map
recovery requires the local player's ID and address in the same tree node. Map UI recovery
checks nearby self-referencing UI roots for a pair of map elements. These searches run at a
limited rate and do not edit the offset table.

If Steam installs another executable before first login, rerun the root check against the
running client and record the new build and hash before using these offsets.

### Boss-room routing validation (2026-12-20)

Offline review of the tracked catalog and navigation code found two pre-spawn routing defects. The
global catalog labels short-name tiles `boss_transition` / `bosstransition` as "Boss Transition"
and `entrancedownboss` as "Entrance Down to the Boss", so the label can contain the transition
wording while the tile path does not. Those labels were classified as Boss targets, and the room
merger's coverage check only inspected tile paths, letting a transition/entrance tile suppress the
AreaGraph "Boss Room" marker. Ritual Grind also did not enable room/community landmark sources
unless Auto-Radar was separately enabled, so map bosses were missing before spawn while the live
unique boss entity still appeared after spawn.

The routing now classifies transition/entrance/stairs labels as transitions before boss terms,
keeps them from covering a room boss target (including by label), and loads room/community
landmark sources when Ritual Grind is enabled. Live unique boss shadowing is unchanged. No
checkpoint-based pre-spawn target was added: the entity-name table distinguishes
`checkpoint_endgame_boss`, `checkpoint_endgame`, `checkpoint_incursion` and `checkpointbase`, but
all map to plain "Checkpoint", the reader does not observe icon colour or activation before
approach, and sleeping-map reads only surface monsters, chests and Abyss markers. Those checkpoint
types therefore remain untrusted as boss-room signals.

Ritual Grind visits the map boss first, then the altars by shortest walk. A static boss-room marker
drops behind the altars once the player comes within 40 grid cells, so an unconfirmed kill cannot hold
the route there. A live boss entity keeps first place until it is confirmed dead.

Pending manual checks with a map open before and after boss spawn: confirm the Boss Room/Boss Arena
target sits inside the arena rather than at a transition/entrance tile; confirm Ritual Grind (with
Auto-Radar off) routes to the arena before spawn; confirm the live unique boss still replaces the
static marker after spawn; and confirm checkpoint markers outside the arena remain Checkpoint
targets. Maps with only generic "Boss"/"Bosses" markers keep their existing behavior.

### Boss objective completion lifecycle (2026-12-20)

Offline routing review found that after a boss objective completed, its live entity id and the
pre-spawn static Boss Room/Boss Arena target could come back through `CampaignNavigationState`'s
known alias fallback. `CleanTargets` only retired a static tile when the same-tick dead entity
matched the tile's label/name; overlapping aliases that had been shadowed by the live boss (or
appeared again on a later landmark refresh) were not retired, and the fallback in `Reconcile`
moved the selection back to that static tile. Generic "Boss Room"/"Boss Arena" markers could also
be retired by any dead unique close by, even when unrelated.

The lifecycle now remembers confirmed completed boss entity ids in the per-instance
`CampaignNavigationState`, retires known static aliases without conflating duplicate boss entity
ids, and removes completed live routes even after the live entity leaves the awake map. Completion
is exact-id only: one dead duplicate/multi-boss entity never marks another live boss complete.
Named boss markers retire by normalized name equality (full label, stripped `Boss - `/`Boss: `
label, or short name before a comma) rather than substring containment, so a partial-name
unrelated unique cannot shadow or retire them. Completed generic Boss Room/Boss Arena markers
require a known live-boss alias to a unique/marker entity whose metadata path explicitly carries a
`boss`/`arena` token; an unrelated unique with a generic metadata path does not retire a generic
marker even if it shadowed it while alive. Transitions, altars, manual destinations and other
automatic objectives are preserved. Selecting the next valid objective (or clearing the auto route
when none remains) removes the old target from `_navTargets`, so the tick's
`ReconcileTrackers`/`MaintainRoutes` drop its route tracker and invalidate the cached Ritual tour.
The state is kept per area hash and restored by the existing same-hash zone-selection memory, while
a new map instance hash starts fresh. RadarApp also allows a completed non-unique POI monster (such
as a completed boss-room marker entity) into the completion list.

Trusted evidence remains the existing read-only signals only: `Poe2Live.EntityDot.IconComplete`
(`MinimapIcon.CompletedState != 0`), `!IsAlive` on a monster with `HpMax > 0 && HpCur <= 0`, and
opened chests for chest objectives. No new offsets, icon-colour/activation reads or arrival
completion were added. If a killed boss's dead/complete state is never observed before the entity unloads
(missing entity or `HpMax <= 0`/unread Life), no completion is recorded and the static marker
remains available as the fallback for a later observation; the same applies to a transient
phase-change disappearance and a phased boss returning under a new entity id. Checkpoint metadata
variants (`checkpoint_endgame_boss`, `checkpoint_endgame`, `checkpoint_incursion`,
`checkpointbase`) all map to plain "Checkpoint"; icon colour (including any orange boss checkpoint
icon) and activation before approach are not read, so they cannot identify a boss room.

Remaining identity limitation: unnamed generic Boss Room/Boss Arena markers have no boss name to
match. Their completion retirement still relies on the existing proximity alias plus the explicit
`boss`/`arena` metadata token above. A real map boss whose metadata lacks that token will leave
the generic marker as fallback after death, while an unrelated unique whose metadata contains that
token and that previously shadowed the marker could still retire it. Without a validated live
boss-identity signal (for example a distinguishable minimap icon state) this cannot be resolved
offline without guessing; no checkpoint colour, proximity-only, disappearance or speculative offset
logic was added.

Synthetic offline fixtures in `tests/MarketAndAtlas/BossRoomRoutingChecks.cs` cover pre-spawn room
and arena selection (Ritual Grind and Auto-Radar), live boss alias handoff, confirmed dead/completed
observation, overlapping static alias retirement, exact-id duplicate/multi-boss completion, distinct
multi-boss retention, persistence after the entity disappears and on same-instance refresh,
new-instance reset, same-hash state reuse, unobserved/phase-change disappearance fallback and new-id
return, unrelated unique protection (including a previously shadowing unrelated unique and
partial-name named markers), named and short-name boss markers, transitions, altars, manual
destination preservation, clearing when no objective remains, and checkpoint metadata variants.
Pending manual checks: confirm in a live map that the dead unique boss or its boss-room minimap
marker supplies `IconComplete` or zero HP for at least one world tick, that the route disappears
promptly after the kill with both Ritual Grind and Auto-Radar, that a same-hash portal return keeps
it retired, and that a new map instance restores pre-spawn routing. Also confirm which live signal
(if any) remains available when the client removes a boss entity immediately on death, and whether
real map-boss metadata paths carry an explicit `boss`/`arena` token for generic marker retirement.

### Campaign navigation validation (2026-12-19)

The v0.20.1 campaign marker work reuses the existing read-only AreaGraph and terrain readers.
In Ziggurat Encampment (`G3_town`), the live probe found three AreaGraphs with 33 rooms,
18 valid `.arm` room records and 16 of 25 sampled tile-detail names, including an area transition.
All 256 sampled sleeping-entity map keys matched their entity IDs. The town had no applicable
community objectives, so catalog precedence, marker snapping, completion and live-target handoff
were also checked with the campaign navigation regression fixtures in `tests/MarketAndAtlas`.

### Waystone and Precursor Tablet analyzer (experimental)

This feature is off by default and has only offline repo evidence so far; no live client validation
was performed in this change. It reuses the existing hover slot (+0x4E0, validated fallback +0x4F8),
the visible item-panel walk, and the validated `InspectItem` path (Mods `+0x240` item level and the
implicit/explicit affix vectors). No new offsets, game files, network calls, input or release tags
were added.

Evidence used:
- `poe2_mod_stats.json` / `poe2_stat_descriptions.json` contain the Waystone families
  (`MapMonster*`, `MapPlayer*`, `MapSpread*`, `MapAbyss*`, `MapAdditional*`, `MapExpedition*`) and
  the tablet families (`TowerAdd*ToMapsImplicit`, `Tower*`). The tablet implicit description renders
  its first rolled value as `{0} use(s) remaining`; `Uses` is taken only from implicit mods whose
  translated stat line actually contains that `use(s) remaining` signal (a `TowerAdd*`/`TowerAdditional*`
  ID alone never implies a use count; unknown or untranslated mods stay unknown).
- `i18n/zh-TW/items_to_en.json` and `PriceBook` name the exact bases `Waystone (Tier 1..16)` and
  `Abyss/Temple/Ritual/Overseer/Breach/Delirium/Irradiated/Expedition Tablet`.
- Item metadata paths for waystones and tablets are **not** present in the repo. Classification uses
  only the displayed base name through `LocalizedItemNames.ToEnglish` (never guessed metadata or
  offsets); the probe prints hovered metadata for later validation. A tier↔area-level table is also
  absent, so `AreaLevel` stays null/unknown. Item level stays null when `InspectItem` cannot read it.
  Unknown mod IDs, unknown tablet types, unknown uses and unknown tiers stay unknown.

The hover card rates individual lines by signed stat rolls. Overrides apply to an entire mod ID.
For mods without English templates, it can label complete rolls of item quantity, rarity, pack size
and magic or rare pack counts. Other untranslated mods display "Unrecognized mod". All untranslated
mods remain incomplete for profiles. Missing rolls are never filled with guessed zeroes.
`ModsReadable` requires an identified item with affix entries, and `ModsComplete` requires every mod
to have a translated line and non-empty values. The overlay card hides unavailable fields (such as
area level or unknown uses/tier/type/ilvl), duplicate lines (base line, tablet uses line already in
the title, verdict/flag summaries) and raw technical IDs. It shows the actual translated mod lines,
a `Profile: <name>` line for the first explicit user profile match, and the optional labelled
`Base estimate (base item only, not mod-specific)` from `PriceBook`; no automatic "keep" or "safe"
verdict is emitted when mods are unidentified, missing or incomplete.

Profiles evaluate against the existing item-slot scan and highlight pipeline and keep factual
kind/tier/tablet-type/uses filters (unknown fields fail closed for profiles that constrain them).
Any profile with required or avoided mod clauses requires `ModsComplete`; required clauses match
verified rolls/thresholds via the existing AND/OR/NOT matcher, avoided clauses reject on match, and
a negative-only profile (avoided clauses without required clauses) fails closed whenever mods are
unreadable, missing, partial or contain unknown/untranslated mods. The copy-stash-search button was
removed because its in-game search syntax was never validated. Hover refresh now uses the existing
`ReadHoveredItem`/`InspectItem` readers with cheap visibility gates every world tick and a bounded
scan cadence (~150 ms while moving or showing a chip, ~400 ms stationary refresh) instead of the old
1.5 s initial delay / 3 s stationary back-off; no per-render-frame UI-tree scan was added.

Pending manual checks:
- Run `--waystone-probe` (not executed here) while hovering each waystone tier and each tablet type
  in inventory, stash and vendor; verify metadata, observed base name, tier/uses, item level and mod
  translations match what the game shows.
- Confirm the analyzer card placement beside the hover price chip, the dashboard card and match
  list, stash/vendor highlights, prompt hide on map/focus/entity/cursor changes and stationary item
  swaps in a live client.
- Confirm map-device slots are not intentionally supported; inventory support is hover only.

### Item labels and ratings (NOT validated live)

- Check signed rolls, colours, overrides, card placement and the five fallback labels on actual
  Waystones and Tablets. The embedded catalogue includes historical IDs.
- Verify gold at the Divine boundary on ground tags, projected drops and stash or backpack
  stack totals after a price refresh. Keep low-confidence prices subdued and respect label floors.
- Gem tags need validated fields for the skill gem's own level and quality percentage. Item level,
  socket count and modifiers to socketed skills do not supply them.

### Atlas and item panel follow-up (v0.20.2, PR #30)

The Atlas reader now bulk-reads canvas pointers and node fields, with a bounded full scan cadence
and deduplicated per-frame position reads. The Shrine component's `+0x24` consumed byte and
Targetable `+0x69` were reported by the contributor from before/after live interaction samples.
The Expedition counter discovery now checks visible HUD branches for the known detonator layout.
The live core probe in Shoreline Hideout passed all six core checks; the optional valuation scan
identified 17 backpack items, verified visible slot references and read stack counts, including a
36-stack of Scrolls of Wisdom. Stash valuation shares the existing bounded background panel scan.

### Currency exchange guide (neutral; pending manual check)

Recorded exchange evidence is the structural reader in `Poe2CurrencyExchange` and the tables
above: offered stock `+0x490` (Get = want amount, Give = have amount, ListedCount = want units),
optional reverse wanted stock `+0x478`, ratio label `+0x4A8` validated as panel child 14 and the
actual "I Have" quantity read as panel child 8. There is **no repo-validated ordered currency-name
field**. The earlier panel-subtree text walk (`ReadPanelTexts`) and rate-proximity direction
inference (`ResolvePair` guessing) were therefore removed rather than kept guessing: no subtree
scan runs, and no directional recommendation, ▲ row marker, spread, profit/gain or fee/gold
assumption is derived live. Legacy `CurrencyExchangeSettings.ArbitrageEnabled` / `MinSpreadPct`
properties remain loadable/sanitized for existing config compatibility but do not drive live
direction, spreads or markers.

The overlay card is a compact neutral guide: actual offered ladder tiers (rate want:have,
marginal-stock bars, cumulative stock), a whole-lot fill for the actual in-game quantity, and the
separate reverse wanted reference in the subtitle. Wanted rows are normalized separately and are
never executable or used by fill math. `MaxRows` caps displayed rows only; fill and depth use the
untrimmed ladder (up to 64 tiers). The dashboard Exchange tab shows enabled/max-rows settings, the
same neutral live ladder/fill/depth, a separate reverse-only section and a bounded (8-entry) recent
session-observation history (UTC timestamps, updated in place for duplicate fills and cleared
when the exchange closes); it has no manual pair or quantity input.

Pure helpers in `src/NotEnoughExiles2.Overlay/Overlay/ExchangeArbitrage.cs` keep explicit ordered
reference resolution guarded for future confirmed structural names: only an explicitly supplied
Have→Want order resolves, swapped orders invert only when supplied swapped, and legacy
`ResolvePair` fails closed (`Missing`) for unordered names/observed-rate proximity. Reference
quotes are usable only when fresh within one PriceBook refresh interval (120 minutes by default,
matching `PriceBook.IsStale`), matching Currency identity/category, finite/positive, and not
flagged low-confidence (`PriceResult.LowConfidence`); unknown/stale/mismatched/low-confidence
quotes produce no favorable signal or spread. Any guarded gross spread is explicitly not net
profit and excludes market fees/gold costs; no fee or gold constants are modeled. The live path
supplies a disabled reference, so no directional/gain output is exposed there. Synthetic fixtures
in `tests/MarketAndAtlas/ExchangeArbitrageTests.cs` cover whole-lot/partial/insufficient fill,
inverted quotes, swapped pairs, reciprocal/near-1:1 quotes, ambiguous/duplicate/mismatched names,
stale/unknown/low-confidence quotes, row limits vs fill/depth, two-hour freshness alignment,
history bounding, settings defaults/compatibility and a temp-file PriceBook league fixture. Only
offline build/test execution was performed for this change; no live game, probe, API or UI
verification was performed.

Pending manual checks: confirm the compact neutral card and dashboard Exchange tab layout on
live open/close and narrow widths; verify that the offered ladder matches the in-game Market
Ratio and that fill/depth use the entered in-game quantity; verify wanted rows stay reverse-only;
and confirm the actual panel-name text format only if a future change records confirmed ordered
fields before re-enabling any directional comparison.

### Pricing cache and display follow-up (2026-12-20)

`PriceBook` now default-refreshes successful poe.ninja data after 120 minutes instead of 30. A
matching disk cache (`config/price_cache.json`, with the detected league alias stored alongside the
resolved ID) stays fresh across restarts, while a matching detected league or override no longer
forces a refetch. Cache writes use a temporary file plus replace. Refreshes are single-flight:
repeated or concurrent ticks do not add requests, valid data remains visible while a background
refresh runs, and a refresh for a previous league is discarded if the league changes mid-flight.
Changing league clears mismatched in-memory prices instead of showing them as current. Failed
passes keep the old data marked stale (`LastFetchUtc` / `IsStale`), abort on the first systemic
network error rather than trying every feed, and back off retries for 15 minutes. Feed price math
rejects non-finite or non-positive values.

Display formatting is invariant and compact: `20ex`, `1.5ex`, `1div`, `1.5div`; invalid or
non-positive values return an empty string and unknown items still resolve to no price. Price
revision changes force hover, loot-tag, ritual, monolith and stash valuation refreshes so stale
values do not linger after a swap or league change. `/api/prices` also reports `stale`,
`refreshing` and `refreshIntervalMinutes`; the dashboard pricing status shows stale/refreshing
state and compact Exalted suffixes. Offline regression fixtures live in
`tests/MarketAndAtlas/PriceBookRegression.cs` (formatting, expiry, restart, concurrency, failures,
league separation, stack totals).

Pending live verification: run the overlay against the game, confirm `/api/prices` and the
dashboard show the detected league and fresh cache immediately on restart without poe.ninja
requests, confirm a two-hour expiry/background refresh updates prices without blanking labels, and
verify compact `20ex`/`div` formatting in ground loot, hover, stash, Runeforge, Ritual and monolith
displays across Windows locales. Also verify switching between SC/HC clears old prices and loads
the correct league, and that blocking the network keeps stale prices flagged while retries back off.
The sub-agent compiled the solution and `tests/MarketAndAtlas` only; no live game, API or test
execution was performed.

### Pricing degraded-refresh protection (2026-12-20)

`PriceBook` now rejects a degraded poe.ninja refresh atomically instead of publishing a partial
snapshot. A pass is degraded when a feed is malformed (invalid JSON, missing `lines`, invalid core
rate, or non-empty `lines` with no usable rows), when a category that populated the prior
same-league snapshot returns empty or HTTP 400/404, or when the divine or chaos conversion rate is
missing/non-finite/non-positive. The prior snapshot stays untouched: prices, rates, `LastFetchUtc`,
`IsStale` state, revision and the version-3 disk cache are unchanged, so old values never inherit a
new freshness timestamp. The status reports `degraded refresh rejected (...)` with the reason and
retry window, and the existing 15-minute failure backoff throttles the next attempt.

A category unavailable (HTTP 400/404) or empty when it had no rows in the prior same-league
snapshot is treated as legitimately absent for that league and does not block a valid pass. Full
recovery still swaps the complete snapshot and saves the same two-hour cache format; offline
version-2/version-3 caches remain readable. Request cadence is unchanged (one league lookup when
needed plus the normal 24-feed pass; systemic transport errors still abort on the first failure).
`tests/MarketAndAtlas/PriceBookRegression.cs` adds synthetic transport/cache fixtures for
malformed, empty and missing categories, missing conversion rates, legitimate absent categories,
new-league rejection/backoff/recovery, stale preservation, disk-cache non-overwrite, revision
coherency and restart reuse. Verification was offline only: `dotnet build NotEnoughExiles2.slnx -c
Release` and `dotnet run --project tests/MarketAndAtlas -c Release` passed; no live game, network
feeds or probes were run.

## Community fork comparison

The inspected download points to `chickyd3v/POE2Radar`. Its main-chain layout precedes 1.0,
including GameState's `+08` vector and the November area maps at `+718` / `+728`. Steam 1.0
puts these at `+10` and `+750` / `+760`, respectively.

| Fork change | Launch candidate |
| --- | --- |
| Cached signature slots while waiting for a loaded area | Adopted in the launch watcher. It scans once per attached client and polls the chain. |
| Vitals on the render reader | Adopted. The render loop now uses its own reader and cache while the world loop reads independently. |
| Map size and visibility diagnostics | Adapted into `--map-probe` and the Tab toggle capture. Use the samples to verify the fork's corner widget and ultrawide layout behavior in 1.0. |
| Terrain height and sleeping POIs | Useful follow-up candidates after a live baseline. Height sampling and sleeping entities each add an independent read path. |
| Atlas badge content and completion | Useful targeted probes after reaching the Atlas. The prior-season node fields and badge tree need live confirmation. |

### Unique roll pricing (2026-12-22)

poe.ninja lists one average per unique. `RollPricer` searches the official trade2 API for identified
uniques that are hovered for 500 ms or offered in the Ritual shop. Explicit rolls in the top 20% of
their range (`poe2_unique_rolls.json`) become joint minimum filters: exact for a perfect roll, otherwise
10% of the range below the item's value, widened once to 30% when fewer than three listings match. The
price is the median of the five cheapest instant-buyout sellers. Average rolls send nothing and keep the
poe.ninja price. Quotes last 30 minutes, failures 5. Requests stay below the published limits and pause on
`Retry-After`. Stash and ground labels keep the average to avoid bulk searches. `hoverPrice.rollPrices`
turns the feature off. Uniques averaging below `hoverPrice.rollMinAverageEx` (5 ex) are not searched
unless they have two or more high rolls and at least 90% overall quality; 0 searches all.

trade2 is an internal website API. GGG's [developer docs](https://www.pathofexile.com/developer/docs) do not
list it and say endpoints outside the documentation may not be reverse-engineered (Terms of Use 7i). Staying
below the rate limits does not make its use approved.

### Ritual range and map done cues (2026-12-22)

Guided Play draws a circle around `Metadata/Monsters/LeagueRitual/RitualWispDaemon` entities and warns once
when the player leaves it. The path and the 3 m radius (10 grid units per metre) come from GameHelper2. The
wisps are taken out of the entity list, so they appear neither on the map nor in `/entities`. The circle lies
on the plane of the player's feet and can be off on slopes.

"Map done" needs a boss death seen in the boss room (120 grid units) and every altar seen so far to be
complete. An altar that was never loaded cannot be counted.

Only offline checks ran. Still to confirm in the game: the wisp path and its position, whether wisps exist
before or after the Ritual, the real radius, and that a boss death falls within the boss room distance.

### Character helpers (2026-12-22, NOT validated live)

The low life warning uses the existing vitals, but its timing has only been tested offline. The buff
offsets come from GameHelper2 (2026-12-21) and were never read from a running game: `Buffs` status effect
vector `+0x160`, effect definition `+0x08`, total time `+0x18`, time left `+0x1C`, charges `+0x40`, and the
UTF-16 key pointer at definition `+0x00`. Implausible data shows as "Not readable" in the dashboard.
Run Research `--buffs` in game with an aura, a flask and a timed buff active and compare the names, times and
stacks. Then mark the offsets in `Poe2Offsets.cs` as validated.

### Crux of Nothingness on the Atlas (2026-12-23)

Read live with the Atlas open, using the existing node offsets. A Crux is a normal node with WorldArea code
`RitualLeagueBoss`. The ticket "An Audience with the King" is the item
`Metadata/Items/MapFragments/CurrencyRitualBossFragment`. Of 19 Crux nodes, 2 were completed and visible.
The other 17 had the UI visible bit clear: 16 had state 0 and one had state 1 (accessible), while nearly every
other accessible node was visible. "Crux ready" therefore means accessible and unfinished. Still to confirm: that
the Audience reveals exactly that node, and how the node changes afterwards.

Atlas node positions are a perspective projection of the grid, fitted to about 1% error over 2360 nodes. Nodes
behind the camera get a mirrored position. `AtlasPerspective` finds them by fitting that projection and the
overlay mirrors them back, so arrows and routes point the right way. The unrevealed Crux nodes are not
affected because their positions stay linear in the grid.

A finished Crux unlocks its neighbours like any other map (seen on two of them), so a route may lead through
one. A few finished maps have neighbours that stay locked, so only the accessible flag counts as reachable.

### Blue spirits in the Crux of Nothingness (2026-12-23)

Recorded live in one run (area code `RitualLeagueBoss`). A `Metadata/Monsters/LeagueAzmeri/GuidingLight/GuidingLightDaemonMaze_`
waits motionless at each maze node. When the player comes close it flies ahead, waits if the player falls behind
and disappears at the end of its leg. `SpiritGuide` therefore announces a spirit once it has moved 3 grid units.
The boss portal is `Metadata/MiscellaneousObjects/PortalToggleableReverseVoodooKing`, loaded within about 175 grid units.
The prompt was confirmed in game the same day. A dot is also drawn on each loaded spirit and the portal, with one
edge arrow, because the map markers are invisible while the Tab map is closed. Whether the portal's open state is readable is unknown.

The prompt itself was only tested against the recorded positions. Whether the portal's open state is readable is unknown.

### Player hideout rewards, classes, skill slots and Rite routes (2026-12-23)

One live character, one session. Repeated reads below are consistency checks on that same sample.
The new Research switches each take one snapshot. Offsets are hexadecimal. Public layout hints
refer to GameHelper2 revision `b671bbaa`. No overlay changes.

#### Player hideout rewards — plausible, zero live nodes sampled

The Endgame canvas was closed. A populated WorldAreas catalog alone says nothing about loaded
hideouts. [Widget layout](https://github.com/Gordin/GameHelper2/blob/b671bbaaf115ebdcd00e1ddb153bb4ad86d08eee/GameOffsets/Objects/UiElement/AtlasNodeOffsets.cs)
and [reader](https://github.com/Gordin/GameHelper2/blob/b671bbaaf115ebdcd00e1ddb153bb4ad86d08eee/GameHelper/RemoteObjects/States/InGameStateObjects/ImportantUiElements.cs)
suggest a direct reward reference on the widget, independent of hover.

- Use `Poe2Atlas.IsAtlasOpen` and `ReadNodes` (GameUi at state +308, usual child path 23/0/6).
  Require the exact code `PlayerAtlasHideout` through node +320 → WorldAreas row +00 → UTF-16.
  Keep `PlayerAtlasHideoutInert` and `MapHideout*_Claimable` separate.
- Node +3F8 (inline block +3D8, field +20) → EndgamePlayerHideoutRewards row.
  Signed 16-bit key at row +08 and **unaligned** pointer at +1E → localized UTF-16 reward label.
  Skip the owner field. Unknown whether this identifies a specific rolled item beyond the label.
  No evidence the +338 content row, +388 stat pairs, old indirect model or tooltip are required.
- Check node self, grid, area code and stable reward pointer across the read. Require a readable key
  and a nonempty terminated label under 96 code units. Fail closed on missing data, changed layout
  or a key/label contradiction. Refresh on region streaming and reopen. A local visibility flag
  or access state (+357 low nibble) does not establish fog status.
- For hop count use `RoutesFromSources` from the current marker (+35C) over validated +348 grids
  and +5F8 connection vector (20 decimal bytes per edge, endpoints +04/+0C). Subtract one from
  inclusive path length. With no marker or no path leave distance unknown. A route from accessible
  nodes measures frontier distance instead. `FindPath` optimizes geometric length.
- **Before building**, open Endgame with player hideouts in view. Run `--atlas-rewards` without hover,
  then `--atlas-rewards --expect-reward "exact localized reward"` against two different tooltips.
  Check the matching grid, pan away/back and compare known fogged and revealed grids before/after
  reveal. The probe prints no owners or arbitrary label text. Availability in fog, beyond streamed
  regions and on other hideout types remains unknown.

The overlay now reads the row and name as a `Reward: ...` content tag. Anything but a clean display name is
dropped, and the owner is never read. Still unverified: 2,107 loaded nodes on one Atlas held no player hideout.

#### Player class — recommend exact metadata matching

Area +750 awake tree → entity +08 → details +08 std::wstring. Require a Player component and
compare the entire path after `Metadata/Characters/` ordinally. [RePoE characters](https://repoe-fork.github.io/poe2/characters.json)
lists these rows. A table entry alone does not establish playability.

| Directory | Leaf ending in Four | Leaf ending in Fourb |
| --- | --- | --- |
| Str | StrFour → Marauder | StrFourb → Warrior |
| Int | IntFour → Witch | IntFourb → Sorceress |
| Dex | DexFour → Ranger | DexFourb → Huntress |
| StrDex | StrDexFour → Duelist | StrDexFourb → Mercenary |
| DexInt | DexIntFour → Shadow | DexIntFourb → Monk |
| StrInt | StrIntFour → Templar | StrIntFourb → Druid |

**Live** on one local entity, `Int/IntFour` agreed with Player +1A8 → row +10 → UTF-16
`Witch` and the level-up effect at row +18 → effect +00 → `WitchLevelUp`. Zero remote entities
sampled. Treat +1A8 as a cross-check candidate only. No verified ascendancy field. Reject unknown
paths and stale entity IDs, never infer ascendancy from base class. Run `--player-classes` in a
populated town or party with known classes, including two ascendancies of one base class and both
classes sharing a directory. Compare aggregate path and component results. No names are needed.

#### Skill damage — slot geometry and two bindings confirmed structurally, DPS unknown

- [Actor layout](https://github.com/Gordin/GameHelper2/blob/b671bbaaf115ebdcd00e1ddb153bb4ad86d08eee/GameOffsets/Objects/Components/Actor.cs)
  checked live. Local entity via area +5D0 vector [0] → Actor +B28 vector, stride +10, entry +00
  → skill. Full uint ID at skill +40, +48 → effect row +00 → UTF-16 internal name.
  Two snapshots each yielded 59/59 valid names and 59 distinct IDs. This includes skills outside
  the bar. No verified damage stat, scale or damage type.
- Live GameUi children 103/10/11 had 14 children. Slots 0–7 each had 17 children and an int at
  +430 equal to the slot index. `TryUiElementRect` yielded eight 64×64 rectangles in a 3+5 layout
  at the 2560×1600 reference size. Five keyboard labels resolved at slot children 16/0/0/1
  +358 (std::wstring). Slot +2D8 matched an Actor skill pointer and +2E8 its full +40 ID in
  slots 2 and 5 on both reads. Six pairs were zero. Low 16 bits alone had collisions.
  No numeric damage label was seen in the sampled slot subtrees. Whether the skills panel was
  open was not independently established. The probe uses the HUD alone.
- Use `--skill-slots` on keyboard HUD with known bindings. Check self, visible parent chain,
  index, finite in-client rectangles at actual client size and both pointer and ID per slot.
  Drop ambiguous, null or stale bindings. Child indices can drift. Pixel alignment and other
  HUD modes are unverified. Repeat after manually swapping two bindings, switching weapon sets
  and opening/closing Skills. Compare two known tooltip values before and after a damage buff,
  distinguishing average hit from DPS. **Defer damage display** until a value tracks those changes.

#### Head of the King — item identity confirmed, route layout plausible

[Item](https://poe2db.tw/us/Head_of_the_King) and [Rite of the Nameless](https://poe2db.tw/us/Rite_of_the_Nameless)
describe a Ritual chain with altars and a boss per map. Completing the altars yields an effigy
piece. Foretold Bounty identifies a reward, while Foretold Proliferation affects other maps after
completion. A city-heavy route is a strategy. No fixed map-name or pre-existing Ritual-tag
requirement was found.

**Live** inventory 1 contained two distinct `Metadata/Items/Currency/Ritual/RitualPinnacleKey`
entities. Both had Base, Stack, Usable and RenderItem only. Component enumeration and
`InspectItem` agreed that neither exposed Mods. Area +5C8 → ServerData +48 vector [0] →
+320 inventory vector (stride +18, inventory pointer +08) → +170 cell vector → cell +00 → item.
The +A0/+B8/+D0 affix readers cannot recover these combinations. The separate quest variant
`Metadata/Items/QuestItems/Gallows/Endgame/RitualPinnacleKeyQuest` was not sampled.

[Public planner](https://github.com/Gordin/GameHelper2/blob/b671bbaaf115ebdcd00e1ddb153bb4ad86d08eee/Plugins/Atlas2/RitualFeatures.cs)
and [node reader](https://github.com/Gordin/GameHelper2/blob/b671bbaaf115ebdcd00e1ddb153bb4ad86d08eee/GameHelper/RemoteObjects/States/InGameStateObjects/AtlasMapNode.cs)
give the following **unverified** 1.0 candidates. Zero active Rite samples.

- On the node canvas check line mode +687, line ID +690, pending grids +698 and committed
  grids +6B0 (vectors of signed int pairs). Start with pending choices. After a pick extend only
  the last committed grid, checking the offered next choices. Node +420 → label child, test
  +358 for current modifier text. Use ordinary graph routes to reach a start.
- For lookahead use the separate +5E0/+5E8 begin/end table. Each +44-byte record holds a grid
  then up to five (x,y,extra) triples from +08, stride +0C, skipping (0,0). Remove already chosen
  grids, sort by X then Y and retain zero-based ranks before excluding completed, unique, tower
  and hideout nodes. Keep only simple paths extendible to the full required length.
- Check the remaining-picks header against five base maps plus additional maps (stat 6685).
  Second-mod chance uses 6686. Candidate stat chain from canvas +310 → +1B0 → +3CA8 →
  holder +418/+420 begin/end, stride +28, int ID +00 and value +08. Require consistent bounds,
  unique grids, known endpoints and stable mode/line. Never assume a fixed six.
- Future rewards depend on line ID, committed count, candidate rank, eligible weighted mod rows
  and possible second modifier. Existing `RitualRiteContains*` and `RitualRiteOtherMaps*` stat
  names lack the roll weights and ordering. The normal Atlas graph alone cannot predict rewards.
  **Defer predictions** until the version-specific pool and prediction results are independently
  checked. Open Endgame, activate a Head and leave map selection visible. Run `--atlas-rewards`
  before and after each manual pick. Compare pending/committed counts and child text presence
  with the highlighted maps, header and actual modifiers across multiple branches and Heads.
  The probe checks these vectors and presence only, without selecting or consuming anything.
