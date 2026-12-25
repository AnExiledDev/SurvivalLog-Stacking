using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using GameCore.HotUpdate.ReduxUI;
using Il2CppInterop.Runtime;

namespace Stacking.Adapters;

/// <summary>
/// Which containers are stations, by the game's tests: its cooking furniture (benches, pots, juicers and the rest of
/// the cooking table), hot pots, brew barrels, the bar counter, and the compressor and shredder trays. Compost bins,
/// racks and robot molds are not stations; they keep their own rules. Neither is the crafting table's bench: the game
/// counts the units in each stack there and cuts a stack itself when a recipe needs part of it.
/// The bar counter mixes a drink from the uses left on each item it holds, so a stack in it counts as one ingredient.
/// </summary>
internal static class Stations
{
    /// <summary>The game's type for the crafting table's window, looked up once: each lookup makes a new object.</summary>
    private static Il2CppSystem.Type? _craftingScreen;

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

    /// <summary>
    /// True for an item a running craft was started with. The craft ends by using up that whole stack, so nothing may
    /// be added to it or taken from it until then.
    /// </summary>
    public static bool IsBeingCrafted(long itemId) =>
        GameSingleton.Existing<BattleLogicWorld>()?._ToolTableManager?.IsItemBeingMade(itemId) == true;

    /// <summary>
    /// The bench of the crafting table whose window is open. The game puts materials there one at a time and keeps its
    /// own list of what lies on it, so a drop there is never split or joined by this mod.
    /// </summary>
    public static bool IsOpenCraftingBench(long ownerId)
    {
        if (ownerId == 0) return false;

        var ui = GameSingleton.Existing<ReduxUISystem>();
        var screen = _craftingScreen ??= Il2CppType.Of<WebUI_ToolTable>();

        if (ui == null || !ui.IsUIActive(screen)) return false;

        return ui.GetStateByUI(screen)?.TryCast<State_Web_ToolTable>()?.WorkbenchOwnerId?.Value == ownerId;
    }
}
