# NotEnoughExiles2

An external, read-only **map and radar overlay for Path of Exile 2** on Windows x64.
It reads game state from process memory and draws on top of the game. It never injects, hooks,
writes memory or sends input.

> **Use at your own risk.** External overlays may violate Path of Exile's Terms of Service and
> could put your account at risk.

## Features

- **Map and radar:** terrain, monsters, NPCs, chests, exits and points of interest on the Tab map and minimap, plus optional HP bars.
- **Navigation:** colored routes to landmarks, bosses and objectives, with optional automatic campaign targets.
- **Atlas** highlights maps and content and routes between nodes. Under **Targets -> Cities**, choose
  All Cities or a single city biome. Counts show unfinished / total ordinary maps, excluding Citadels.
  The Vaal City map name remains a separate filter. A fourth Tablet depends on your Atlas passives.
  **Crux** marks every unfinished Crux of Nothingness, even in the fog. **Crux ready** marks the ones you
  have reached, where An Audience with the King can be used. A bold line shows the shortest way to every
  other Crux, and its arrow counts the maps to run.
  **Ritual -> Crux grinder** numbers them in the order that reaches the most Crux with the fewest maps,
  shows only that route and marks the map to run next.
  **Player Hideout** marks other players' hideouts and shows the reward when it can be read (experimental).
  **Find a map** routes in light blue to the nearest unfinished map matching all name or content words.
  Click a result to pin it. Completion, Clear or Escape in the field ends the search.
- **Prices:** poe.ninja values for ground loot, items, stash tabs and league rewards. Uniques with high rolls are priced from similar listings on the official trade site.
- **Currency Exchange:** pick an item to see whether Divine, Chaos or Exalted Orbs buy it cheapest.
- **League helpers:** Expedition planner, Ritual reward advisor, Runeforge and monolith values, and Battlefield advice.
- **Mapping tools:** dangerous monster mods, Waystone and Tablet analyzer with shareable mod ratings and colours, session tracker, a range circle around Ritual wisps, the blue spirits that lead to the boss portal in a Crux of Nothingness, and prompts with an optional voice when a Ritual, boss or map is done or something valuable drops. An optional low life warning and buff timers cover your own character.
- **Customization:** display rules, colors and your own SVG icons, edited live in the settings window.

Several helpers are experimental and off by default. Turn them on in the settings window.

## Download

1. Download the `.exe` from the [latest release](https://github.com/abcconfirm/NotEnoughExiles2/releases/latest)
   into any writable folder. No .NET installation is needed.
2. Start Path of Exile 2, then run the overlay as Administrator.
3. The settings window opens on a monitor that does not hold the game. Press **F12** in game to show or
   hide it, or use the tray icon. With one monitor it opens only when you ask for it.

Settings, your own icons and logs live in `Documents\NotEnoughExiles2`. You can move, delete or download
the `.exe` again without losing them. To start over, delete its `config` folder while the overlay is closed.

**Closing the settings window exits the overlay.** Use **F12** to hide it and keep playing.
If Microsoft Edge WebView2 is unavailable, F12 opens settings in your browser. Closing that browser
tab leaves the overlay running.

Start in **Radar settings**. Use **Ctrl+F** to find a page or setting, then press **Enter**.
Under **Navigation**, select individual targets in the current area or clear routes.
Automatic routes live under **Campaign** and **Ritual**. **Session** shows vitals, area information
and the map grind tracker. Enable **Map grind** to compare ground sightings with net backpack gains,
track observed kills, customize the HUD and review the last 500 maps. **Display rules** controls
global priority, including rules edited on individual mechanic pages.

Open **Console** in settings to view or copy the latest 1,000 lines of session output.
**Clear** only clears the view. Press **F9** or use the tray menu to exit.

Windows SmartScreen or antivirus software may warn because the executable has no Windows code-signing
certificate and reads game memory.

### Updates

Release builds check GitHub on startup, verify the signature and checksum, install the new version and
restart. The old executable is kept as `.previous`. If the update fails or you are offline, the
installed version starts normally.

While running, the overlay checks every 30 minutes. In release builds, choose **Update now** in the
overlay or settings to install and restart. **Later** hides the overlay prompt for that version until
restart. Local builds only notify you. The download link remains available in settings.

**On v0.21.3 or earlier?** Replace the executable manually once, keeping its filename, folder and settings.

## Hotkeys

| Key | Action |
|---|---|
| F5 | Plan a new Expedition route before placing explosives. Green marks the next one. |
| F6 | Add the nearest target. On the Atlas, set the route start, then the end |
| F7 | Clear routes |
| F9 | Exit (also in the tray icon menu) |
| F10 | Same as F6 on the Atlas |
| F12 | Show or hide the settings window (also in the tray icon menu) |

Change keys in the settings window. Optional keys hide the whole overlay or only the prices.

## Build from source

Requires the **.NET 10 SDK** on Windows x64.

```powershell
dotnet build NotEnoughExiles2.slnx -c Release   # build
.\publish.ps1                            # single-file executable in publish/
```

Local builds never update themselves. Releases are built, signed and uploaded from the maintainer's
PC with `.\publish.ps1 -ReleaseVersion X.Y.Z -Upload`.

## Architecture

Three projects:

- `src/NotEnoughExiles2.Core` — memory plumbing (`OpenProcess` + `ReadProcessMemory`), the PoE2 offset
  table (`Game/Poe2Offsets.cs`), and the live read layer (`Game/Poe2Live.cs`).
- `src/NotEnoughExiles2.Overlay` — the radar `.exe`: attaches, AOB-resolves the game roots, runs the tick
  loop, renders the Direct2D overlay, and serves the API.
- `src/NotEnoughExiles2.Research` — dev-time offset discovery/validation tools (AOB scan, HP value-scan,
  entity/tile/UI probes, an area-change watcher). Never linked into the overlay binary.

## Offsets & patches

See the [patch notes](docs/poe2-1.0-recovery.md) for Steam build `27464856`, including live
Atlas, exchange and hover checks, plus the original launch recovery procedure.

PoE2 memory offsets drift with game patches. Validated offsets live in `Game/Poe2Offsets.cs`
(each marked `✓` when confirmed live). After a patch that breaks reads, use the `NotEnoughExiles2.Research`
probes to re-discover them. There is no live oracle for PoE2, so validation is value-scan / manual.

## Credits

NotEnoughExiles2 is an independent continuation of [POE2Radar](https://github.com/Sikaka/POE2Radar) by Sikaka and contributors.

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
