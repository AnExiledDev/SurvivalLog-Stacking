using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;

namespace Stacking.Adapters;

/// <summary>
/// Which containers are stations, by the game's tests: its cooking furniture (benches, pots, juicers and the rest of
/// the cooking table), hot pots, brew barrels, the bar counter, and the compressor and shredder trays. Compost bins,
/// racks and robot molds are not stations; they keep their own rules. Neither is the crafting table's bench: the game
/// counts the units in each stack there and cuts a stack itself when a recipe needs part of it. The bar counter mixes a drink from the uses left on each item it holds, so a stack in
/// it counts as one ingredient.
/// </summary>
internal static class Stations
{
    public static bool IsStation(ItemManager items, long ownerId) =>
        ownerId != 0
        && (ItemManager.IsCookingFurniture(ownerId)
            || items.IsCookingFurnitureBag(ownerId)
            || ItemManager.IsNoMergeCookingBench(ownerId)
            || Furniture.IsBrewBarrelOwner(ownerId)
            || Furniture.IsBartendOwner(ownerId)
            || CompressorConfig.IsTrayOwner(ownerId)
            || ShredderConfig.IsTrayOwner(ownerId));

    /// <summary>Containers a station view feeds, one unit per click: the shredder hopper, the compressor bin and the dye vat.</summary>
    public static bool IsFeeder(long ownerId) =>
        ownerId != 0
        && (Furniture.IsShredderHopperOwner(ownerId)
            || Furniture.IsCompressorBinOwner(ownerId)
            || Furniture.IsDyeVatOwner(ownerId));
}
