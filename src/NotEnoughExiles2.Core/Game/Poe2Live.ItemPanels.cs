using System.Diagnostics;

namespace NotEnoughExiles2.Core.Game;

public sealed partial class Poe2Live
{
    public readonly record struct ItemModInfo(string ModId, IReadOnlyList<int> Values, IReadOnlyList<string> TranslatedLines,
        AffixKind Kind = AffixKind.Explicit);
    public readonly record struct ItemDetails(nint ItemAddr, Rarity Rarity, bool Identified, string Metadata,
        string? BaseName, int Sockets, IReadOnlyList<ItemModInfo> Mods, string? Art = null, int Stack = 1,
        int? ItemLevel = null, string? PriceNote = null);
    public readonly record struct UiItemSlot(UiItemPanelKind Panel, nint Element, ItemDetails Item, float X, float Y, float W, float H, bool InViewport = true);
    /// <summary>A closed shop tab with the items the game already holds for it.</summary>
    public readonly record struct UiShopTab(nint Button, nint Page, float X, float Y, float W, float H, IReadOnlyList<ItemDetails> Items);
    public sealed record ItemPanelScan(IReadOnlyList<UiItemSlot> Slots, bool Complete, IReadOnlyList<UiShopTab>? ShopTabs = null);

    // Reuse the shared current item-slot offsets and inspection reader (PR #17).
    public IReadOnlyList<UiItemSlot> ReadOpenItemPanels(nint inGameState, float winW, float winH, CancellationToken ct = default)
        => ScanOpenItemPanels(inGameState, winW, winH, false, false, true, ct).Slots;

    public ItemPanelScan ScanOpenItemPanels(nint inGameState, float winW, float winH, bool valuation,
        bool includeInventory, bool inspectMods, CancellationToken ct = default, bool shopTabs = false)
    {
        var root = Ptr(inGameState + Poe2.InGameState.UiRoot);
        if (root == 0 || winW <= 0 || winH <= 0) return new([], false);
        var watch = Stopwatch.StartNew();
        var maxSlots = valuation ? 1024 : 256;
        var complete = true;
        var queue = new Queue<nint>();
        var visited = new HashSet<nint>();
        var texts = new Dictionary<nint, string>();
        var children = new Dictionary<nint, List<nint>>();
        var slots = new Dictionary<nint, List<(nint Element, nint Item)>>();
        var visibleElements = new List<nint>();
        queue.Enqueue(root);
        while (queue.Count > 0 && visited.Count < 6000 && watch.ElapsedMilliseconds < 250 && !ct.IsCancellationRequested)
        {
            var el = queue.Dequeue();
            if (el == 0 || !visited.Add(el)) continue;
            if (el != root && (Ptr(el + Poe2.UiElement.Self) != el || !IsVisible(el))) continue;
            if (el != root) visibleElements.Add(el);
            var text = ReadStdWString(el + Poe2.UiElement.Text).Trim();
            if (text.Length is > 0 and <= 80) texts[el] = text;
            if (!ChildSpan(el, out var first, out var count)) continue;
            if (count > (valuation ? 1024 : 512)) { complete = false; continue; }
            var kids = children[el] = new List<nint>((int)count);
            for (var i = 0; i < count; i++)
            {
                if (queue.Count >= 6000) { complete = false; break; }
                var child = Ptr(first + (nint)(i * 8));
                if (child == 0) continue;
                kids.Add(child);
                queue.Enqueue(child);
            }
        }
        // Most scans run while gameplay UI alone is open. Skip the item-offset probes in that case.
        complete &= queue.Count == 0 && !ct.IsCancellationRequested;
        if (!texts.Values.Any(text => UiItemPanelClassifier.IsPotentialPanelLabel(text, includeInventory))) return new([], complete);
        foreach (var el in visibleElements)
        {
            if (ct.IsCancellationRequested || watch.ElapsedMilliseconds >= 300) { complete = false; break; }
            var item = TileItem(el);
            if (item == 0) continue;
            var parent = Ptr(el + Poe2.UiElement.Parent);
            if (parent == 0) continue;
            if (!slots.TryGetValue(parent, out var items)) slots[parent] = items = new();
            items.Add((el, item));
        }

        // The shop title sits too deep for the label search below, so mark its whole window.
        var shops = new HashSet<nint>();
        foreach (var (el, text) in texts)
        {
            if (!UiItemPanelClassifier.IsMerchantTitle(text)) continue;
            var window = el;
            for (var up = 0; up < 16 && Ptr(window + Poe2.UiElement.Parent) is var parent && parent != 0 && parent != root; up++) window = parent;
            shops.Add(window);
        }

        var result = new List<UiItemSlot>();
        var itemCache = new Dictionary<nint, ItemDetails>();
        var viewportCache = new Dictionary<nint, (bool Ok, float X, float Y, float W, float H, nint Parent)>();
        foreach (var (grid, group) in slots)
        {
            if (ct.IsCancellationRequested || watch.ElapsedMilliseconds >= 400 || result.Count >= maxSlots) { complete = false; break; }
            var labels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var cur = grid; // the currency tab nests its cells 9 levels below the "Stash" title
            for (var up = 0; cur != 0 && cur != root && up < 16; cur = Ptr(cur + Poe2.UiElement.Parent), up++)
            {
                if (shops.Contains(cur)) labels.Add("Merchant");
                if (texts.TryGetValue(cur, out var own)) labels.Add(own);
                if (!children.TryGetValue(cur, out var kids)) continue;
                foreach (var child in kids)
                {
                    if (texts.TryGetValue(child, out var label)) labels.Add(label);
                    if (children.TryGetValue(child, out var grandkids))
                        foreach (var g in grandkids)
                            if (texts.TryGetValue(g, out var caption)) labels.Add(caption);
                }
            }
            if (labels.Count == 0) continue;
            var rects = new List<(nint Element, nint Item, float X, float Y, float W, float H)>();
            foreach (var (el, item) in group.Take(maxSlots))
            {
                if (valuation && (ct.IsCancellationRequested || watch.ElapsedMilliseconds >= 400)) { complete = false; break; }
                if (TryUiElementRect(el, winW, winH, out var x, out var y, out var w, out var h) &&
                    float.IsFinite(w) && float.IsFinite(h) && w > 2 && h > 2 &&
                    x >= 0 && y >= 0 && x + w <= winW && y + h <= winH)
                    rects.Add((el, item, x, y, w, h));
            }
            if (rects.Count == 0) continue;
            var left = rects.Min(r => r.X);
            var top = rects.Min(r => r.Y);
            var width = rects.Max(r => r.X + r.W) - left;
            var height = rects.Max(r => r.Y + r.H) - top;
            var inventoryGrid = includeInventory && left >= winW * 0.48f &&
                TryUiElementRect(grid, winW, winH, out _, out _, out var gw, out var gh) &&
                gw * gh >= rects.Max(r => r.W * r.H) * 3f;
            var kind = UiItemPanelClassifier.Classify(labels.ToArray(), left, top, width, height, rects.Count, winW, winH, inventoryGrid);
            if (kind == UiItemPanelKind.Unknown) continue;
            foreach (var r in rects)
            {
                if (ct.IsCancellationRequested || watch.ElapsedMilliseconds >= 400 || result.Count >= maxSlots) { complete = false; break; }
                var inViewport = !valuation || kind == UiItemPanelKind.Npc ||
                    SlotCenterVisible(r.Element, root, r.X + r.W / 2f, r.Y + r.H / 2f, r.W * r.H, winW, winH, viewportCache);
                if (!inViewport && !inspectMods) continue;
                if (!itemCache.TryGetValue(r.Item, out var details))
                {
                    if (ReadPanelItem(r.Item, kind, valuation, inspectMods) is not { } read) continue;
                    itemCache[r.Item] = details = read;
                }
                result.Add(new UiItemSlot(kind, r.Element, details, r.X, r.Y, r.W, r.H, inViewport));
            }
        }
        return new(result, complete, shopTabs && shops.Count > 0 ? ReadClosedShopTabs(shops, children, winW, winH, inspectMods, ct) : null);
    }

    private ItemDetails? ReadPanelItem(nint item, UiItemPanelKind kind, bool valuation, bool inspectMods)
    {
        var metadata = ReadMetadata(item);
        if (!metadata.StartsWith("Metadata/Items/", StringComparison.Ordinal)) return null;
        var (rarity, art, identified, name) = ReadIdentityFromItem(item);
        var inspection = inspectMods && kind != UiItemPanelKind.Inventory ? InspectItem(item, identified) : null;
        var mods = inspection?.Affixes.Select(a => new ItemModInfo(a.Id, a.Values,
            ItemModTranslator.Shared.RenderMod(a.Id, a.Values), a.Kind)).ToArray() ?? [];
        var stack = 1;
        if (valuation && ResolveComponent(item, "Stack") is var stackComp && stackComp != 0 &&
            _reader.TryReadStruct<int>(stackComp + Poe2.StackComponent.Count, out var count) && count > 0) stack = count;
        return new ItemDetails(item, rarity, identified, metadata, name, inspection?.SocketCount ?? 0, mods, art, stack,
            inspection?.ItemLevel, kind == UiItemPanelKind.Merchant && ResolveComponent(item, "Base") is var priced && priced != 0
                ? ReadStdWString(priced + Poe2.BaseComponent.PriceNote) : null);
    }

    private readonly Dictionary<nint, (ItemDetails Item, long ReadAt)> _shopItems = new();

    private List<UiShopTab> ReadClosedShopTabs(HashSet<nint> shops, Dictionary<nint, List<nint>> children, float winW, float winH,
        bool inspectMods, CancellationToken ct)
    {
        var tabs = new List<UiShopTab>();
        var watch = Stopwatch.StartNew();
        var now = Environment.TickCount64;
        if (_shopItems.Count > 8000) _shopItems.Clear();
        var queue = new Queue<nint>(shops);
        while (queue.Count > 0)
        {
            var host = queue.Dequeue();
            if (!children.TryGetValue(host, out var kids)) continue;
            foreach (var kid in kids) queue.Enqueue(kid);
            foreach (var (page, button) in TabEntries(host))
            {
                if (IsVisible(page) || !TryShopTabRect(button, page, winW, winH, out var x, out var y, out var w, out var h)) continue;
                var items = new List<ItemDetails>();
                var level = new List<nint> { page };
                for (var depth = 0; depth < 4 && level.Count > 0; depth++)
                {
                    var next = new List<nint>();
                    foreach (var parent in level)
                    {
                        if (!ChildSpan(parent, out var first, out var count) || count > 1024) continue;
                        for (var i = 0; i < count; i++)
                        {
                            if (ct.IsCancellationRequested) return tabs;
                            var el = Ptr(first + (nint)(i * 8));
                            if (el == 0) continue;
                            // Big shops do not fit one scan. Cached items let every later scan get further.
                            var slow = watch.ElapsedMilliseconds >= 200;
                            var item = Ptr(el + Poe2.Ritual.TileSlotItem);
                            if (!_shopItems.TryGetValue(item, out var known) || (!slow && now - known.ReadAt > 10_000))
                            {
                                if (slow) continue;
                                item = TileItem(el);
                                if (item == 0) { next.Add(el); continue; }
                                if (ReadPanelItem(item, UiItemPanelKind.Merchant, false, inspectMods) is not { } read) continue;
                                _shopItems[item] = known = (read, now);
                            }
                            items.Add(known.Item);
                        }
                    }
                    level = next;
                }
                if (items.Count > 0) tabs.Add(new(button, page, x, y, w, h, items));
            }
        }
        return tabs;
    }

    /// <summary>Page and button of every tab, or nothing unless all entries really belong to this window.</summary>
    private List<(nint Page, nint Button)> TabEntries(nint host)
    {
        var entries = new List<(nint, nint)>();
        var first = Ptr(host + Poe2.TabHost.Tabs);
        if (first == 0 || !_reader.TryReadStruct<nint>(host + Poe2.TabHost.Tabs + 8, out var last)) return entries;
        var size = (long)last - (long)first;
        if (size <= 0 || size % Poe2.TabHost.EntrySize != 0 || size / Poe2.TabHost.EntrySize > 256) return entries;
        bool Belongs(nint el) => el != 0 && Ptr(el + Poe2.UiElement.Self) == el &&
            Ptr(Ptr(el + Poe2.UiElement.Parent) + Poe2.UiElement.Parent) == host;
        for (nint at = first; at < last; at += Poe2.TabHost.EntrySize)
        {
            var page = Ptr(at + Poe2.TabHost.EntryPage);
            var button = Ptr(at + Poe2.TabHost.EntryButton);
            if (!Belongs(page) || !Belongs(button)) return [];
            entries.Add((page, button));
        }
        return entries;
    }

    /// <summary>Visible part of a closed tab's button. False once the tab is open, scrolled away or gone.</summary>
    public bool TryShopTabRect(nint button, nint page, float winW, float winH, out float x, out float y, out float w, out float h)
    {
        x = y = w = h = 0;
        if (!IsUiElementLive(button) || Ptr(page + Poe2.UiElement.Self) != page || IsVisible(page) ||
            !TryUiElementRect(button, winW, winH, out x, out y, out w, out h) ||
            !TryUiElementRect(Ptr(button + Poe2.UiElement.Parent), winW, winH, out var barX, out _, out var barW, out _)) return false;
        var right = MathF.Min(x + w, barX + barW); // a long tab bar scrolls inside its own frame
        x = MathF.Max(x, barX);
        w = right - x;
        return float.IsFinite(w) && float.IsFinite(h) && w >= 8 && h > 2;
    }

    private bool SlotCenterVisible(nint element, nint root, float cx, float cy, float slotArea, float winW, float winH,
        Dictionary<nint, (bool Ok, float X, float Y, float W, float H, nint Parent)> cache)
    {
        var parent = Ptr(element + Poe2.UiElement.Parent);
        for (var i = 0; parent != 0 && parent != root && i < 24; i++)
        {
            // Ignore per-cell wrappers. Larger, resolved ancestors can be scroll viewports.
            if (!cache.TryGetValue(parent, out var rect))
            {
                var ok = TryUiElementRect(parent, winW, winH, out var x, out var y, out var w, out var h);
                cache[parent] = rect = (ok, x, y, w, h, Ptr(parent + Poe2.UiElement.Parent));
            }
            if (rect.Ok && rect.W * rect.H >= slotArea * 1.5f &&
                (cx < rect.X - 1f || cx > rect.X + rect.W + 1f || cy < rect.Y - 1f || cy > rect.Y + rect.H + 1f)) return false;
            var next = rect.Parent;
            if (next == parent) break;
            parent = next;
        }
        return true;
    }

    /// <summary>Cheap read-only stale-slot check before drawing a cached highlight.</summary>
    public bool ItemSlotStillVisible(nint el, nint item)
    {
        if (el == 0 || item == 0 || Ptr(el + Poe2.UiElement.Self) != el ||
            (Ptr(el + Poe2.Ritual.TileSlotItem) != item && Ptr(el + Poe2.Ritual.AlternateTileSlotItem) != item)) return false;
        var cur = el;
        for (var depth = 0; cur != 0 && depth < 16; depth++)
        {
            if (!IsVisible(cur)) return false;
            var parent = Ptr(cur + Poe2.UiElement.Parent);
            if (parent == cur) return true;
            cur = parent;
        }
        return cur == 0;
    }
}
