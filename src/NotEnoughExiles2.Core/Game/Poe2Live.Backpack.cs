using System.Runtime.InteropServices;

namespace NotEnoughExiles2.Core.Game;

public sealed partial class Poe2Live
{
    // Null means the entire sample must be discarded. Empty is a successfully read empty grid.
    public IReadOnlyList<ItemDetails>? ReadBackpack(nint area)
    {
        var server = Ptr(area + Poe2.AreaInstance.ServerDataPtr);
        if (server == 0 || !ReadVector(server + Poe2.ServerData.PlayerServerDataVec, IntPtr.Size, 2048, out var players))
            return null;
        var player = Ptr(players.First);
        if (player == 0 || !ReadVector(player + Poe2.ServerData.PlayerInventoriesVec,
                Poe2.ServerData.InvArrayStride, 400, out var inventories)) return null;

        nint bag = 0;
        for (var entry = inventories.First; entry < inventories.Last; entry += Poe2.ServerData.InvArrayStride)
        {
            if (!_reader.TryReadStruct<int>(entry + Poe2.ServerData.InvArrayId, out var id)) return null;
            if (id != 1) continue; // MainInventory, Research --inventory
            bag = Ptr(entry + Poe2.ServerData.InvArrayPtr);
            break;
        }
        if (bag == 0 || !_reader.TryReadStruct<int>(bag + Poe2.Inventory.TotalBoxesX, out var x) ||
            !_reader.TryReadStruct<int>(bag + Poe2.Inventory.TotalBoxesY, out var y) ||
            x is < 1 or > 128 || y is < 1 or > 128 || x * y > 128 ||
            !ReadVector(bag + Poe2.Inventory.ItemListVec, IntPtr.Size, x * y, out var grid) ||
            grid.Last - grid.First != x * y * IntPtr.Size) return null;

        Span<nint> slots = stackalloc nint[x * y];
        var bytes = MemoryMarshal.AsBytes(slots);
        if (_reader.TryReadBytes(grid.First, bytes) != bytes.Length) return null;
        var seen = new HashSet<nint>();
        var items = new List<ItemDetails>();
        foreach (var slot in slots)
        {
            if (slot == 0) continue;
            var item = Ptr(slot + Poe2.InventoryItem.Item);
            if (item == 0) return null;
            if (!seen.Add(item)) continue;
            if (BackpackItem(item) is not { } details) return null;
            items.Add(details);
        }
        // Reject moving grids and zone transitions during the walk.
        Span<byte> after = stackalloc byte[bytes.Length];
        return _reader.TryReadBytes(grid.First, after) == after.Length && bytes.SequenceEqual(after) &&
            ReadVector(bag + Poe2.Inventory.ItemListVec, IntPtr.Size, x * y, out var end) &&
            end.First == grid.First && end.Last == grid.Last && Ptr(area + Poe2.AreaInstance.ServerDataPtr) == server &&
            TryResolve(out _, out var current, out _) && current == area ? items : null;
    }

    private bool ReadVector(nint address, int stride, int limit, out StdVector vector)
    {
        if (!_reader.TryReadStruct(address, out vector) || vector.First < 0x10000 ||
            vector.Last <= vector.First || vector.Last > vector.End) return false;
        var size = vector.Last - vector.First;
        return size <= stride * limit && size % stride == 0;
    }

    private ItemDetails? BackpackItem(nint item)
    {
        var metadata = ReadMetadata(item);
        if (!metadata.StartsWith("Metadata/Items/", StringComparison.Ordinal)) return null;
        // Walk once so an unreadable Stack or Mods entry cannot masquerade as an absent component.
        var details = Ptr(item + Poe2.Entity.EntityDetailsPtr);
        var lookup = details == 0 ? 0 : Ptr(details + Poe2.EntityDetails.ComponentLookUpPtr);
        if (lookup == 0 || !ReadVector(item + Poe2.Entity.ComponentList, IntPtr.Size, 256, out var components))
            return null;
        var bucket = lookup + Poe2.ComponentLookUp.NameAndIndexBucket;
        var componentCount = (int)((components.Last - components.First) / IntPtr.Size);
        var first = Ptr(bucket);
        const int stride = Poe2.ComponentLookUp.EntryStride;
        if (first == 0 || !_reader.TryReadStruct<nint>(bucket + IntPtr.Size, out var last) ||
            last <= first || last - first > 256 * stride || (last - first) % stride != 0) return null;
        Span<byte> entries = stackalloc byte[(int)(last - first)];
        if (_reader.TryReadBytes(first, entries) != entries.Length) return null;
        Span<bool> mapped = stackalloc bool[componentCount];
        mapped.Clear();
        var stack = 1;
        var rarity = Rarity.NonMonster;
        var identified = true;
        string? name = null, art = null;
        for (int i = 0; i < entries.Length; i += stride)
        {
            var keyPtr = (nint)BitConverter.ToInt64(entries[i..]);
            if (keyPtr == 0) continue;
            var key = _reader.ReadStringUtf8(keyPtr, 32);
            var index = BitConverter.ToInt32(entries[(i + IntPtr.Size)..]);
            if (key.Length == 0 || index < 0 || index >= componentCount) return null;
            mapped[index] = true;
            if (key is not ("Base" or "RenderItem" or "Stack" or "Mods")) continue;
            var component = Ptr(components.First + index * IntPtr.Size);
            if (component == 0) return null;
            switch (key)
            {
                case "Base": name = ReadBaseName(component); break;
                case "RenderItem": art = ReadItemArt(component); break;
                case "Stack":
                    if (!_reader.TryReadStruct(component + Poe2.StackComponent.Count, out stack) ||
                        stack is < 1 or > 1_000_000) return null;
                    break;
                case "Mods":
                    if (!_reader.TryReadStruct<int>(component + Poe2.ModsComponent.Rarity, out var r) || r is < 0 or > 3 ||
                        !_reader.TryReadStruct<int>(component + Poe2.ModsComponent.Identified, out var id)) return null;
                    rarity = (Rarity)r;
                    identified = id != 0;
                    break;
            }
        }
        if (mapped.Contains(false) || string.IsNullOrWhiteSpace(name) ||
            (rarity == Rarity.Unique && string.IsNullOrWhiteSpace(art))) return null;
        return new ItemDetails(item, rarity, identified, metadata, name, 0, [], art, stack);
    }
}
