#nullable enable
using NotEnoughExiles2.Core.Game;
using NotEnoughExiles2.Overlay.Items;
using NotEnoughExiles2.Overlay.Pricing;

internal static class StashTotalTests
{
    public static void Run(Action<bool, string> check)
    {
        static Poe2Live.ItemDetails Item(nint addr, int stack = 1) =>
            new(addr, Poe2Live.Rarity.Normal, true, "Metadata/Items/Currency/Stack", "Item", 0, [], Stack: stack);
        static Poe2Live.UiItemSlot Slot(nint addr, int stack = 1) =>
            new(UiItemPanelKind.Stash, 51, Item(addr, stack), 100, 100, 40, 40);

        var prices = new Dictionary<nint, double>();
        PriceResult? Price(Poe2Live.ItemDetails item) =>
            prices.TryGetValue(item.ItemAddr, out var value) ? new PriceResult("Item", value, 100, "Currency") : null;
        void Update(StashTotal total, bool complete, nint area, long revision, string? league,
            params Poe2Live.UiItemSlot[] slots) =>
            total.Update(new Poe2Live.ItemPanelScan(slots, complete), Price, area, revision, league);

        prices[1] = 5; prices[2] = 7; prices[3] = 4; prices[4] = 6;
        var total = new StashTotal();
        Update(total, true, 0x100, 1, "Test SC", Slot(1), Slot(2));
        check(total.Tabs == 1 && total.Exalted == 12, "One tab totals its priced items");
        Update(total, true, 0x100, 1, "Test SC", Slot(1), Slot(2));
        check(total.Tabs == 1 && total.Exalted == 12, "Seeing the same tab again counts once");
        Update(total, true, 0x100, 1, "Test SC", Slot(3), Slot(4));
        check(total.Tabs == 2 && total.Exalted == 22, "Two different tabs add up");
        Update(total, true, 0x100, 1, "Test SC", Slot(1, 2), Slot(2));
        check(total.Tabs == 2 && total.Exalted == 27, "Stack counts and a removed item update the tab");
        Update(total, true, 0x100, 1, "Test SC", Slot(3));
        check(total.Tabs == 2 && total.Exalted == 21, "Removing an item lowers the total");

        var moved = new StashTotal();
        Update(moved, true, 0x100, 1, "Test SC", Slot(1), Slot(2));
        Update(moved, true, 0x100, 1, "Test SC", Slot(3), Slot(4));
        Update(moved, true, 0x100, 1, "Test SC", Slot(3), Slot(4), Slot(1));
        check(moved.Tabs == 2 && moved.Exalted == 22, "An item moved to another tab is counted once");
        Update(moved, true, 0x100, 1, "Test SC", Slot(2));
        check(moved.Tabs == 2 && moved.Exalted == 22, "The source tab keeps only its remaining items");

        var beforeTabs = total.Tabs;
        var beforeExalted = total.Exalted;
        prices[99] = 100;
        Update(total, false, 0x100, 1, "Test SC", Slot(99));
        check(total.Tabs == beforeTabs && total.Exalted == beforeExalted, "An incomplete scan changes nothing");
        Update(total, true, 0x100, 1, "Test SC");
        check(total.Tabs == beforeTabs && total.Exalted == beforeExalted, "An empty scan changes nothing");
        Update(total, true, 0x100, 1, "Test SC", Slot(97) with { InViewport = false },
            Slot(98) with { Panel = UiItemPanelKind.Inventory });
        check(total.Tabs == beforeTabs && total.Exalted == beforeExalted, "Clipped and inventory slots are excluded");

        total.Reset();
        check(total.Tabs == 0 && total.Exalted == 0, "Reset clears seen tabs and total");

        var odd = new StashTotal();
        prices[10] = double.NaN; prices[11] = double.PositiveInfinity; prices[12] = 5;
        Update(odd, true, 0x200, 10, "Test SC", Slot(10), Slot(11), Slot(12));
        check(odd.Tabs == 1 && odd.Exalted == 5, "NaN or infinite prices are ignored");
        var unpriced = new StashTotal();
        prices[20] = double.NaN;
        Update(unpriced, true, 0x200, 10, "Test SC", Slot(20));
        check(unpriced.Tabs == 1 && unpriced.Exalted == 0, "Unpriced items count as zero");
        prices[20] = 5;
        Update(unpriced, true, 0x200, 10, "Test SC", Slot(20));
        check(unpriced.Tabs == 1 && unpriced.Exalted == 5, "Unpriced items still recognise the tab");

        var areas = new StashTotal();
        prices[30] = 5; prices[31] = 7;
        Update(areas, true, 0x300, 20, "Test SC", Slot(30));
        Update(areas, true, 0x400, 20, "Test SC", Slot(31));
        check(areas.Tabs == 1 && areas.Exalted == 7, "Area change resets remembered tabs");

        var refresh = new StashTotal();
        prices[40] = 5; prices[41] = 7;
        Update(refresh, true, 0x500, 30, "Test SC", Slot(40));
        Update(refresh, true, 0x500, 30, "Test SC", Slot(41));
        prices[40] = 10;
        Update(refresh, true, 0x500, 31, "Test SC");
        check(refresh.Tabs == 2 && refresh.Exalted == 12, "Same-league refresh keeps old values until seen again");
        Update(refresh, true, 0x500, 31, "Test SC", Slot(40));
        check(refresh.Tabs == 2 && refresh.Exalted == 17, "A seen tab is repriced after a refresh");
        Update(refresh, true, 0x500, 32, "Test HC", Slot(40));
        check(refresh.Tabs == 1 && refresh.Exalted == 10, "Another league resets seen tabs");
        Update(refresh, true, 0x500, 33, "", Slot(41));
        check(refresh.Tabs == 1 && refresh.Exalted == 7, "Missing league resets on a revision change");
        Update(refresh, true, 0x500, 34, null, Slot(40));
        check(refresh.Tabs == 1 && refresh.Exalted == 10, "Missing league resets on every revision change");
    }
}
