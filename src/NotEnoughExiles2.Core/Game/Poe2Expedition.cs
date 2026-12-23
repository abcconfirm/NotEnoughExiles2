using System.Globalization;
using System.Text.RegularExpressions;
using NumVec2 = System.Numerics.Vector2;

namespace NotEnoughExiles2.Core.Game;

/// <summary>
/// Read-only live reader for classic PoE2 Expedition encounters (in maps and Grand Expedition Logbooks):
/// accumulates the Detonator, Remnants (<c>ExpeditionRelic</c> + <c>ExpeditionRelicUpside*/Downside*</c>
/// mods), Runic/Normal/Chest markers (<c>ExpeditionMarker</c> → <c>Animated+0x288</c> → <c>.ao</c> path),
/// Logbook caves/bosses, placed explosives (<c>ExpeditionExplosive</c>), remaining explosive count from
/// the HUD detonator widget, and explosive radius/range bonuses from the area mod list.
/// </summary>
public sealed class Poe2Expedition
{
    public enum TargetKind
    {
        RunicMonster,
        NormalMonster,
        ChestCurrency,
        ChestCurrencyRare,
        ChestMaps,
        ChestUniques,
        ChestJewellery,
        ChestLeague,
        ChestEssence,
        ChestFragments,
        ChestArmour,
        ChestWeapon,
        ChestOther,
        Cave,
        Boss,
        Monolith,
    }

    public readonly record struct MonolithInput(NumVec2 Grid, double BestEx, string BestName, bool Collected,
        GrandExpedition.Site? Site = null);

    public sealed record Remnant(uint Id, NumVec2 Grid, Vector3 World, IReadOnlyList<string> Mods);
    public sealed record Target(uint Id, NumVec2 Grid, Vector3 World, TargetKind Kind, string SubMeta, double ValueEx = 0, string Label = "",
        GrandExpedition.Site? Site = null);

    public sealed record Snapshot(
        bool HasEncounter,
        bool Detonated,
        bool IsLogbook,
        NumVec2 DetonatorGrid,
        Vector3 DetonatorWorld,
        int TotalExplosives,
        int RemainingExplosives,
        int RadiusBonusPct,
        int RangeBonusPct,
        float AutoRadiusGrid,
        float AutoRangeGrid,
        IReadOnlyList<Remnant> Remnants,
        IReadOnlyList<Target> Targets,
        IReadOnlyList<Vector3> PlacedExplosives,
        bool CounterVerified = true)
    {
        public static readonly Snapshot None = new(
            false, false, false, NumVec2.Zero, default, 0, 0, 0, 0,
            Poe2.Expedition.MapBaseRadiusGrid, Poe2.Expedition.MapBaseRangeGrid,
            Array.Empty<Remnant>(), Array.Empty<Target>(), Array.Empty<Vector3>(), false);
    }

    private static readonly Regex RxRadiusPct = new(@"(\d+)%\s+increased\s+(?:[^\n]*?\s)?Explosive\s+Radius", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxRangePct  = new(@"(\d+)%\s+increased\s+(?:[^\n]*?\s)?Explosive\s+Placement\s+Range", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly MemoryReader _reader;
    private nint _lastArea;
    private bool _bonusesRead;
    private int _radiusBonusPct;
    private int _rangeBonusPct;
    private int _maxExplosivesSeen;
    private bool _hasDetonator;
    private NumVec2 _detonatorGrid;
    private Vector3 _detonatorWorld;
    private bool _detonated;
    private nint _hudCounterEl;
    private nint _hudPanelEl;
    private long _nextHudDiscovery;
    private long _nextHudDiag;

    private readonly Dictionary<uint, Remnant> _remnants = new();
    private readonly Dictionary<uint, Target> _targets = new();

    public Poe2Expedition(MemoryReader reader) => _reader = reader;

    public void Reset()
    {
        _lastArea = 0;
        _bonusesRead = false;
        _radiusBonusPct = 0;
        _rangeBonusPct = 0;
        _maxExplosivesSeen = 0;
        _hasDetonator = false;
        _detonatorGrid = NumVec2.Zero;
        _detonatorWorld = default;
        _detonated = false;
        _hudCounterEl = 0;
        _hudPanelEl = 0;
        _nextHudDiscovery = 0;
        _remnants.Clear();
        _targets.Clear();
    }

    public static bool IsExpeditionEntity(string meta) =>
        meta.Contains("Expedition", StringComparison.OrdinalIgnoreCase) &&
        (meta.EndsWith("/ExpeditionDetonator", StringComparison.Ordinal) ||
         meta.EndsWith("/ExpeditionRelic", StringComparison.Ordinal) ||
         meta.EndsWith("/ExpeditionMarker", StringComparison.Ordinal) ||
         meta.EndsWith("/ExpeditionExplosive", StringComparison.Ordinal) ||
         meta.Contains("ExpeditionSubareaEntrance", StringComparison.OrdinalIgnoreCase) ||
         meta.Contains("ExpeditionChamber", StringComparison.OrdinalIgnoreCase) ||
         meta.Contains("ExpeditionBossDispenser", StringComparison.OrdinalIgnoreCase) ||
         meta.Contains("Expedition2Encounter", StringComparison.OrdinalIgnoreCase));

    /// <summary>Update Expedition state from the world tick's already-read entity list (cheap: no duplicate
    /// entity walk; caches Animated metadata per marker entity once per area).</summary>
    public Snapshot Read(
        Poe2Live live,
        nint inGameState,
        nint areaInstance,
        string areaCode,
        IReadOnlyList<Poe2Live.EntityDot> entities,
        IReadOnlyList<MonolithInput>? monoliths = null)
    {
        if (areaInstance == 0 || inGameState == 0)
        {
            if (_lastArea != 0) Reset();
            return Snapshot.None;
        }
        if (areaInstance != _lastArea)
        {
            Reset();
            _lastArea = areaInstance;
        }

        var isLogbook = areaCode.StartsWith("ExpeditionLogBook_", StringComparison.OrdinalIgnoreCase);
        var placed = new List<Vector3>(16);
        foreach (var e in entities)
        {
            var meta = e.Metadata;
            if (e.Address == 0 || !float.IsFinite(e.Grid.X) || !float.IsFinite(e.Grid.Y) ||
                !float.IsFinite(e.World.Z) || e.Grid.X < 0 || e.Grid.Y < 0 || !IsExpeditionEntity(meta)) continue;

            if (meta.EndsWith("/ExpeditionDetonator", StringComparison.Ordinal))
            {
                _hasDetonator = true;
                _detonatorGrid = e.Grid;
                _detonatorWorld = e.World;
                if (e.IconComplete) _detonated = true;
                continue;
            }

            if (meta.EndsWith("/ExpeditionExplosive", StringComparison.Ordinal))
            {
                placed.Add(e.World);
                continue;
            }

            if (meta.EndsWith("/ExpeditionRelic", StringComparison.Ordinal))
            {
                if (_remnants.Count >= 512 && !_remnants.ContainsKey(e.Id)) return Snapshot.None;
                if (live.ReadExpeditionRemnantMods(e.Address) is { Count: > 0 } mods)
                {
                    _remnants[e.Id] = new Remnant(e.Id, e.Grid, e.World, mods);
                }
                else if (!_remnants.ContainsKey(e.Id))
                {
                    _remnants[e.Id] = new Remnant(e.Id, e.Grid, e.World, Array.Empty<string>());
                }
                continue;
            }

            if (meta.EndsWith("/ExpeditionMarker", StringComparison.Ordinal))
            {
                if (_targets.TryGetValue(e.Id, out var prior))
                {
                    // A marker can load before its minimap icon. Retry without re-reading the model.
                    if (prior.Kind is TargetKind.ChestCurrency or TargetKind.ChestOther &&
                        live.ReadMinimapIconId(e.Address) == RareCurrencyIcon)
                        _targets[e.Id] = prior with { Kind = TargetKind.ChestCurrencyRare };
                    continue;
                }
                if (_targets.Count >= 2048) continue;
                var sub = ReadAnimatedMeta(live, e.Address);
                var kind = ClassifyMarker(sub, live.ReadMinimapIconId(e.Address));
                if (kind is { } k)
                    _targets[e.Id] = new Target(e.Id, e.Grid, e.World, k, sub);
                continue;
            }

            if (meta.Contains("ExpeditionSubareaEntrance", StringComparison.OrdinalIgnoreCase)
                || meta.Contains("ExpeditionChamber", StringComparison.OrdinalIgnoreCase))
            {
                _targets[e.Id] = new Target(e.Id, e.Grid, e.World, TargetKind.Cave, meta);
                continue;
            }

            if (meta.Contains("ExpeditionBossDispenser", StringComparison.OrdinalIgnoreCase))
            {
                _targets[e.Id] = new Target(e.Id, e.Grid, e.World, TargetKind.Boss, meta);
                continue;
            }
        }

        if (!_hasDetonator)
            return Snapshot.None;

        // Read area bonus modifiers (Explosive Radius / Range %) once per area from UiRoot[6].
        if (!_bonusesRead)
        {
            ReadAreaBonuses(inGameState);
            _bonusesRead = true;
        }

        // Read remaining explosives from the Expedition HUD widget (UiRoot[102]).
        var remaining = ReadRemainingExplosives(inGameState);
        if (remaining >= 0)
        {
            var totalNow = remaining + placed.Count;
            if (totalNow > _maxExplosivesSeen) _maxExplosivesSeen = totalNow;
        }

        var total = _maxExplosivesSeen;
        var remDisplay = remaining;
        var baseRadius = isLogbook ? Poe2.Expedition.LogbookBaseRadiusGrid : Poe2.Expedition.MapBaseRadiusGrid;
        var baseRange  = isLogbook ? Poe2.Expedition.LogbookBaseRangeGrid  : Poe2.Expedition.MapBaseRangeGrid;
        var autoRadius = baseRadius * (100 + _radiusBonusPct) / 100f;
        var autoRange  = baseRange  * (100 + _rangeBonusPct)  / 100f;

        // Merge priced Runeshape Monoliths (Expedition2Encounter inside Grand Expeditions) as high-value targets.
        IReadOnlyList<Target> allTargets;
        if (monoliths is { Count: > 0 })
        {
            var merged = new List<Target>(_targets.Count + monoliths.Count);
            merged.AddRange(_targets.Values);
            uint mId = 0x7F000000u;
            foreach (var m in monoliths)
            {
                if (m.Collected || (m.BestEx <= 0 && (!isLogbook || m.Site == null))) continue;
                // Match the live entity's world Z if present; else fall back to detonator Z.
                var wz = _detonatorWorld.Z;
                foreach (var e in entities)
                {
                    if (e.Metadata.IndexOf("Expedition2Encounter", StringComparison.OrdinalIgnoreCase) >= 0
                        && NumVec2.DistanceSquared(e.Grid, m.Grid) < 9f)
                    { wz = e.World.Z; break; }
                }
                var world = new Vector3 { X = m.Grid.X * Poe2.WorldToGridRatio, Y = m.Grid.Y * Poe2.WorldToGridRatio, Z = wz };
                merged.Add(new Target(mId++, m.Grid, world, TargetKind.Monolith, "Expedition2Encounter", m.BestEx, m.BestName, isLogbook ? m.Site : null));
            }
            allTargets = merged;
        }
        else
        {
            allTargets = _targets.Values.ToArray();
        }

        return new Snapshot(
            HasEncounter: _hasDetonator,
            Detonated: _detonated,
            IsLogbook: isLogbook,
            DetonatorGrid: _detonatorGrid,
            DetonatorWorld: _detonatorWorld,
            TotalExplosives: total,
            RemainingExplosives: remDisplay,
            RadiusBonusPct: _radiusBonusPct,
            RangeBonusPct: _rangeBonusPct,
            AutoRadiusGrid: autoRadius,
            AutoRangeGrid: autoRange,
            Remnants: _remnants.Values.ToArray(),
            Targets: allTargets,
            PlacedExplosives: placed,
            CounterVerified: remaining >= 0);
    }

    private const string RareCurrencyIcon = "RewardChestCurrencyRare";

    public static TargetKind? ClassifyMarker(string subMeta, string iconId = "")
    {
        // Both currency tiers share ChestCurrency.ao. Only the exact gold icon earns the bonus.
        if (iconId == RareCurrencyIcon) return TargetKind.ChestCurrencyRare;
        if (iconId == "RewardChestCurrency") return TargetKind.ChestCurrency;
        if (string.IsNullOrEmpty(subMeta)) return null;
        if (subMeta.Contains("elitemarker", StringComparison.OrdinalIgnoreCase)) return TargetKind.RunicMonster;
        if (subMeta.Contains("monstermarker", StringComparison.OrdinalIgnoreCase)) return TargetKind.NormalMonster;
        if (subMeta.Contains("ChestCurrency", StringComparison.OrdinalIgnoreCase)) return TargetKind.ChestCurrency;
        if (subMeta.Contains("ChestMaps", StringComparison.OrdinalIgnoreCase)) return TargetKind.ChestMaps;
        if (subMeta.Contains("ChestUniques", StringComparison.OrdinalIgnoreCase)) return TargetKind.ChestUniques;
        if (subMeta.Contains("ChestTrinkets", StringComparison.OrdinalIgnoreCase)
            || subMeta.Contains("ChestJewellery", StringComparison.OrdinalIgnoreCase)) return TargetKind.ChestJewellery;
        if (subMeta.Contains("ChestLeague", StringComparison.OrdinalIgnoreCase)
            || subMeta.Contains("ChestExpedition", StringComparison.OrdinalIgnoreCase)) return TargetKind.ChestLeague;
        if (subMeta.Contains("ChestEssence", StringComparison.OrdinalIgnoreCase)) return TargetKind.ChestEssence;
        if (subMeta.Contains("ChestFragments", StringComparison.OrdinalIgnoreCase)) return TargetKind.ChestFragments;
        if (subMeta.Contains("ChestArmour", StringComparison.OrdinalIgnoreCase)) return TargetKind.ChestArmour;
        if (subMeta.Contains("ChestWeapon", StringComparison.OrdinalIgnoreCase)) return TargetKind.ChestWeapon;
        if (subMeta.Contains("chestmarker", StringComparison.OrdinalIgnoreCase)
            || subMeta.Contains("ChestMarkers", StringComparison.OrdinalIgnoreCase)) return TargetKind.ChestOther;
        return null;
    }

    private string ReadAnimatedMeta(Poe2Live live, nint entity)
    {
        var anim = live.ResolveEntityComponent(entity, "Animated");
        if (anim == 0) return "";
        var baseEnt = Ptr(anim + Poe2.Animated.BaseAnimatedEntity);
        if (baseEnt == 0) return "";
        var det = Ptr(baseEnt + Poe2.Entity.EntityDetailsPtr);
        if (det == 0) return "";
        var meta = ReadStdWString(det + Poe2.EntityDetails.Name);
        return meta.StartsWith("Metadata/", StringComparison.OrdinalIgnoreCase) &&
               meta.EndsWith(".ao", StringComparison.OrdinalIgnoreCase) ? meta : "";
    }

    private int ReadRemainingExplosives(nint inGameState)
    {
        // Fast path: cached HUD counter element if still valid and visible.
        if (_hudCounterEl != 0 && Ptr(_hudCounterEl + Poe2.UiElement.Self) == _hudCounterEl &&
            TryCounterFromDetonatorPanel(_hudPanelEl, requireVisible: false) == _hudCounterEl)
        {
            var s = ReadStdWString(_hudCounterEl + Poe2.UiElement.Text).Trim();
            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var cachedCount) && cachedCount is >= 0 and <= 99)
                return cachedCount;
        }
        _hudCounterEl = 0;
        _hudPanelEl = 0;
        var now = Environment.TickCount64;
        if (now < _nextHudDiscovery) return -1;
        _nextHudDiscovery = now + 1200;

        var uiRoot = Ptr(inGameState + Poe2.InGameState.UiRoot);
        if (uiRoot == 0) return -1;

        // Root child indices shift as league UI panels mount. Scan every root child for the
        // validated detonator panel layout, preferring visible ones, then allowing a hidden
        // HUD (e.g. while the large map is open) before falling back to a structural search.
        if (Children(uiRoot, out var rootFirst, out var rootCount) && rootCount > 0 && rootCount <= 1024)
        {
            int preferred = Poe2.Expedition.HudUiChildIndex;
            for (int visibilityPass = 0; visibilityPass < 2; visibilityPass++)
            {
                bool wantVisible = visibilityPass == 0;
                for (int pass = 0; pass < 2; pass++)
                {
                    for (long i = 0; i < rootCount; i++)
                    {
                        if (pass == 0 && i != preferred) continue;
                        if (pass == 1 && i == preferred) continue;
                        var hud = Ptr(rootFirst + (nint)(i * 8));
                        if (hud == 0) continue;
                        var hudVisible = HierarchicallyVisible(hud);
                        if (hudVisible != wantVisible) continue;
                        var known = Child(Child(hud, 10), 17);
                        var counter = TryCounterFromDetonatorPanel(known, requireVisible: wantVisible);
                        if (counter != 0)
                        {
                            var s = ReadStdWString(counter + Poe2.UiElement.Text).Trim();
                            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n is >= 0 and <= 99)
                            {
                                _hudCounterEl = counter;
                                _hudPanelEl = known;
                                return n;
                            }
                        }
                    }
                }
            }
        }

        // Bounded structural fallback across visible root children (and the two historical HUD
        // containers): locate an element mentioning explosives, then check its panel subtree for
        // the visible integer counter.
        var q = new Queue<(nint el, int d)>();
        var queuedRoots = new HashSet<nint>();
        foreach (var index in new[] { Poe2.Expedition.HudUiChildIndex, 102 }.Distinct())
        {
            var hud = Child(uiRoot, index);
            if (hud != 0 && queuedRoots.Add(hud)) q.Enqueue((hud, 0));
        }
        if (Children(uiRoot, out var allFirst, out var allCount) && allCount is > 0 and <= 1024)
        {
            for (long i = 0; i < allCount; i++)
            {
                var child = Ptr(allFirst + (nint)(i * 8));
                if (child != 0 && queuedRoots.Add(child)) q.Enqueue((child, 0));
            }
        }
        var seen = new HashSet<nint>();
        while (q.Count > 0 && seen.Count < 1800)
        {
            var (el, d) = q.Dequeue();
            if (el == 0 || d > 7 || !seen.Add(el)) continue;
            var txt = ReadStdWString(el + Poe2.UiElement.Text);
            if (txt.Contains("explosive", StringComparison.OrdinalIgnoreCase))
            {
                var panel = Ptr(Ptr(Ptr(el + Poe2.UiElement.Parent) + Poe2.UiElement.Parent) + Poe2.UiElement.Parent);
                var c = TryCounterFromDetonatorPanel(panel, requireVisible: true);
                if (c == 0) c = TryCounterFromDetonatorPanel(panel, requireVisible: false);
                if (c != 0)
                {
                    var s = ReadStdWString(c + Poe2.UiElement.Text).Trim();
                    if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n is >= 0 and <= 99)
                    {
                        _hudCounterEl = c;
                        _hudPanelEl = panel;
                        return n;
                    }
                }
            }
            if (Children(el, out var f, out var cn) && cn <= 64)
                for (long i = 0; i < cn; i++) q.Enqueue((Ptr(f + (nint)(i * 8)), d + 1));
        }
        if (Environment.GetEnvironmentVariable("NEE2_DEBUG_EXPEDITION") == "1" &&
            Environment.TickCount64 >= _nextHudDiag)
        {
            _nextHudDiag = Environment.TickCount64 + 3000;
            DumpHudDiagnostics(uiRoot);
        }
        return -1;
    }

    private void DumpHudDiagnostics(nint uiRoot)
    {
        if (!Children(uiRoot, out var first, out var count))
        {
            Console.Error.WriteLine("[exp-hud] uiRoot has no children");
            return;
        }
        Console.Error.WriteLine($"[exp-hud] uiRoot=0x{uiRoot:X} children={count}");
        var hits = new List<(nint El, int Depth, string Text)>();
        var queue = new Queue<(nint el, int depth)>();
        var seen = new HashSet<nint>();
        for (long i = 0; i < Math.Min(count, 512); i++)
        {
            var child = Ptr(first + (nint)(i * 8));
            if (child == 0 || !seen.Add(child)) continue;
            queue.Enqueue((child, 0));
        }
        while (queue.Count > 0 && seen.Count < 4000 && hits.Count < 40)
        {
            var (el, depth) = queue.Dequeue();
            if (el == 0) continue;
            var text = ReadStdWString(el + Poe2.UiElement.Text).Trim();
            if (text.Length > 0 && (text.Contains("explos", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("placement", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("remaining", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("charge", StringComparison.OrdinalIgnoreCase)))
                hits.Add((el, depth, text));
            if (depth >= 12 || !Children(el, out var cf, out var cn) || cn > 128) continue;
            for (long i = 0; i < cn; i++)
            {
                var child = Ptr(cf + (nint)(i * 8));
                if (child != 0 && seen.Add(child)) queue.Enqueue((child, depth + 1));
            }
        }
        foreach (var h in hits) Console.Error.WriteLine($"[exp-hud] d={h.Depth} vis={HierarchicallyVisible(h.El)} el=0x{h.El:X} text=\"{Trunc(h.Text, 90)}\"");
        if (hits.Count == 0) Console.Error.WriteLine("[exp-hud] no explosive-related text found");
        var target = hits.FirstOrDefault(h => h.Text.Contains("place explosives", StringComparison.OrdinalIgnoreCase));
        if (target.El != 0)
        {
            var ancestor = target.El;
            for (var up = 0; up < 6 && ancestor != 0; up++)
            {
                var par = Ptr(ancestor + Poe2.UiElement.Parent);
                var owner = par;
                long slot = -1;
                if (owner != 0 && Children(owner, out var of, out var oc))
                    for (long i = 0; i < oc; i++) if (Ptr(of + (nint)(i * 8)) == ancestor) { slot = i; break; }
                Console.Error.WriteLine($"[exp-hud] ancestor[{up}] el=0x{ancestor:X} childOfParent={slot} parent=0x{par:X} text=\"{Trunc(ReadStdWString(ancestor + Poe2.UiElement.Text), 70)}\"");
                ancestor = par;
            }
            var panel = Ptr(Ptr(Ptr(target.El + Poe2.UiElement.Parent) + Poe2.UiElement.Parent) + Poe2.UiElement.Parent);
            Console.Error.WriteLine($"[exp-hud] panel(el^3)=0x{panel:X} self={Ptr(panel + Poe2.UiElement.Self) == panel} vis={HierarchicallyVisible(panel)}");
            void Dump(nint el, string path, int depth)
            {
                if (el == 0 || depth > 6) return;
                var text = ReadStdWString(el + Poe2.UiElement.Text).Trim();
                if (text.Length > 0 || depth <= 2)
                    Console.Error.WriteLine($"[exp-hud]   {path} vis={HierarchicallyVisible(el)} text=\"{Trunc(text, 70)}\"");
                if (!Children(el, out var cf, out var cn) || cn > 64) return;
                for (long i = 0; i < cn; i++) Dump(Ptr(cf + (nint)(i * 8)), path + "." + i, depth + 1);
            }
            Dump(panel, "panel", 0);
        }
        // Diagnostic: find short numeric text elements (counter candidate) across the UI.
        var nQueue = new Queue<(nint el, int depth)>();
        var nSeen = new HashSet<nint>();
        if (Children(uiRoot, out var nf, out var ncount) && ncount <= 1024)
            for (long i = 0; i < ncount; i++)
            {
                var child = Ptr(nf + (nint)(i * 8));
                if (child != 0 && nSeen.Add(child)) nQueue.Enqueue((child, 0));
            }
        var numericHits = 0;
        while (nQueue.Count > 0 && nSeen.Count < 5000 && numericHits < 40)
        {
            var (el, depth) = nQueue.Dequeue();
            if (el == 0) continue;
            var text = ReadStdWString(el + Poe2.UiElement.Text).Trim();
            if (text.Length is > 0 and <= 12 && text.All(c => char.IsDigit(c) || c == '/' || c == ' ' || c == 'x'))
            {
                var p1 = Ptr(el + Poe2.UiElement.Parent);
                var p2 = Ptr(p1 + Poe2.UiElement.Parent);
                var p3 = Ptr(p2 + Poe2.UiElement.Parent);
                Console.Error.WriteLine($"[exp-hud] num d={depth} vis={HierarchicallyVisible(el)} el=0x{el:X} text=\"{text}\" p1=\"{Trunc(ReadStdWString(p1 + Poe2.UiElement.Text), 30)}\" p2=\"{Trunc(ReadStdWString(p2 + Poe2.UiElement.Text), 30)}\" p3=\"{Trunc(ReadStdWString(p3 + Poe2.UiElement.Text), 40)}\"");
                numericHits++;
            }
            if (depth >= 12 || !Children(el, out var cf, out var cn) || cn > 128) continue;
            for (long i = 0; i < cn; i++)
            {
                var child = Ptr(cf + (nint)(i * 8));
                if (child != 0 && nSeen.Add(child)) nQueue.Enqueue((child, depth + 1));
            }
        }
    }

    private static string Trunc(string s, int max) => s.Length <= max ? s : s[..max];

    private nint TryCounterFromDetonatorPanel(nint panel, bool requireVisible)
    {
        if (panel == 0 || Ptr(panel + Poe2.UiElement.Self) != panel) return 0;
        var hint = Child(Child(Child(panel, 1), 0), 0);
        if (hint == 0 || !ReadStdWString(hint + Poe2.UiElement.Text).Contains("place explosives", StringComparison.OrdinalIgnoreCase))
            return 0;
        var c = Child(Child(Child(Child(Child(panel, 1), 1), 0), 0), 0);
        return c != 0 && (!requireVisible || HierarchicallyVisible(c)) ? c : 0;
    }

    private void ReadAreaBonuses(nint inGameState)
    {
        var uiRoot = Ptr(inGameState + Poe2.InGameState.UiRoot);
        if (uiRoot == 0) return;
        var mapInfo = Child(uiRoot, Poe2.Expedition.MapInfoUiChildIndex);
        if (mapInfo == 0) return;

        var q = new Queue<nint>();
        q.Enqueue(mapInfo);
        var seen = new HashSet<nint>();
        var seenText = new HashSet<string>(StringComparer.Ordinal);
        int rad = 0, rng = 0;
        while (q.Count > 0 && seen.Count < 800)
        {
            var el = q.Dequeue();
            if (el == 0 || !seen.Add(el)) continue;
            var txt = ReadStdWString(el + Poe2.UiElement.Text);
            if (txt.Length > 10 && txt.Contains("Explosive", StringComparison.OrdinalIgnoreCase) && seenText.Add(txt))
            {
                var mr = RxRadiusPct.Match(txt);
                if (mr.Success && int.TryParse(mr.Groups[1].Value, out var rv)) rad += rv;
                var mg = RxRangePct.Match(txt);
                if (mg.Success && int.TryParse(mg.Groups[1].Value, out var gv)) rng += gv;
            }
            if (Children(el, out var f, out var cn) && cn <= 64)
                for (long i = 0; i < cn; i++) q.Enqueue((Ptr(f + (nint)(i * 8))));
        }
        _radiusBonusPct = Math.Clamp(rad, 0, 500);
        _rangeBonusPct = Math.Clamp(rng, 0, 500);
    }

    // ── low-level helpers ────────────────────────────────────────────────────────────────────────

    private bool HierarchicallyVisible(nint el)
    {
        var cur = el; var guard = 0;
        while (cur != 0 && guard++ < 16)
        {
            if (!_reader.TryReadStruct<uint>(cur + Poe2.UiElement.Flags, out var f) || (f & (1u << Poe2.UiElement.FlagVisibleBit)) == 0)
                return false;
            var par = Ptr(cur + Poe2.UiElement.Parent);
            if (par == cur) break;
            cur = par;
        }
        return true;
    }

    private bool Children(nint el, out nint first, out long n)
    {
        first = Ptr(el + Poe2.UiElement.Children); n = 0;
        if (first == 0 || !_reader.TryReadStruct<nint>(el + Poe2.UiElement.ChildrenEnd, out var last)) return false;
        var bytes = (long)last - (long)first;
        if (bytes <= 0 || bytes % 8 != 0) return false;
        n = bytes / 8;
        return n is > 0 and <= 4096;
    }

    private nint Child(nint el, int idx)
        => el != 0 && Children(el, out var f, out var n) && idx >= 0 && idx < n ? Ptr(f + (nint)(idx * 8)) : 0;

    private string ReadStdWString(nint addr)
    {
        if (!_reader.TryReadStruct<int>(addr + 0x10, out var len) || len <= 0 || len > 512) return "";
        if (len < 8) return _reader.ReadStringUtf16(addr, len);
        var ptr = Ptr(addr);
        return ptr == 0 ? "" : _reader.ReadStringUtf16(ptr, len);
    }

    private static bool IsCanon(nint p) => (ulong)p >= 0x10000 && (ulong)p <= 0x7FFFFFFFFFFF;

    private nint Ptr(nint addr)
        => _reader.TryReadStruct<nint>(addr, out var p) && IsCanon(p) ? p : 0;
}
