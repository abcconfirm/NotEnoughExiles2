namespace NotEnoughExiles2.Core.Game;

public sealed partial class Poe2Live
{
    /// <summary>
    /// Current stack count of a dropped WorldItem entity, read through its inner item entity's
    /// validated Stack component (Poe2.StackComponent.Count). Returns 1 when the inner item or
    /// Stack component is absent/unreadable.
    /// </summary>
    public int GroundItemStack(nint entity)
    {
        if (entity == 0) return 1;
        var worldItem = ResolveComponent(entity, "WorldItem");
        var item = worldItem == 0 ? 0 : Ptr(worldItem + Poe2.WorldItemComponent.ItemEntity);
        if (item == 0) return 1;
        var stackComponent = ResolveComponent(item, "Stack");
        return stackComponent != 0 &&
               _reader.TryReadStruct<int>(stackComponent + Poe2.StackComponent.Count, out var count) &&
               count is > 0 and <= 1000000
            ? count
            : 1;
    }
}
