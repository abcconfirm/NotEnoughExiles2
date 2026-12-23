"""Refresh the embedded mod tables from RePoE. Run from the repository root after a content patch."""
import json
import urllib.request

GAME = "src/NotEnoughExiles2.Core/Game/"
request = urllib.request.Request("https://repoe-fork.github.io/poe2/mods.min.json", headers={"User-Agent": "mod-data/1.0"})
mods = json.load(urllib.request.urlopen(request, timeout=60))

# Keep ids RePoE dropped: old items can still carry them.
with open(GAME + "poe2_mod_stats.json", encoding="utf-8") as f:
    stats = json.load(f)
stats.update({k: [s["id"] for s in m["stats"]] for k, m in mods.items() if m["stats"]})
# Unique mods that roll: [min, max] per stat, flattened in stat order.
rolls = {k: [v for s in m["stats"] for v in sorted((s["min"], s["max"]))] for k, m in mods.items()
         if m["generation_type"] == "unique" and any(s["min"] != s["max"] for s in m["stats"])}

for name, table in (("poe2_mod_stats", stats), ("poe2_unique_rolls", rolls)):
    with open(f"{GAME}{name}.json", "w", encoding="utf-8", newline="\n") as f:
        json.dump(table, f, separators=(",", ":"), ensure_ascii=False)
    print(name, len(table))
