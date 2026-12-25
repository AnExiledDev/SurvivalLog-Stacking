using System;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;

namespace Stacking.Adapters;

/// <summary>
/// The game refuses to cut a carcass on the ground when the meat it gives has a limit above 1. So the meat has the
/// game's limit of 1 while the cut runs and its raised limit again right after. The pieces lie on the ground as one
/// item with a count, like anything else the game drops in numbers. Static because Harmony patches are.
/// Checked in the asm of game build 1.2.25264: CutGroundItem (rva 0x3558040) has no relative jump or call in its
/// first 14 bytes.
/// </summary>
internal static class CutMeat
{
    private const int GameLimit = 1;

    private static PatchKit? _hooks;

    public static void Apply(PatchKit hooks)
    {
        _hooks = hooks;

        hooks.Patch(typeof(CutMeat), typeof(DropItemManager), nameof(DropItemManager.CutGroundItem), prefix: nameof(LowerLimit), finalizer: nameof(RestoreLimit),
            consequence: "a carcass on the ground can't be cut while its meat stacks");
    }

    private static void LowerLimit(DropItemManager __instance, long dropInstanceId, out (Config_Item Meat, int Limit)? __state)
    {
        __state = null;

        try
        {
            if (__instance.FindDropItem(dropInstanceId)?._item is not { } carcass || GameSingleton.Existing<ConfigManager>() is not { } config) return;
            if (config.Get_Config_Item(carcass.ItemConfigId) is not { } row || row._CutProductId_k__BackingField <= 0) return;
            if (!StackGuard.GameSingles.Contains(row._CutProductId_k__BackingField)) return;
            if (config.Get_Config_Item(row._CutProductId_k__BackingField) is not { } meat || meat._StackLimit_k__BackingField <= GameLimit) return;

            __state = (meat, meat._StackLimit_k__BackingField);
            meat._StackLimit_k__BackingField = GameLimit;
        }
        catch (Exception ex)
        {
            _hooks?.Fail("cutting a carcass on the ground", ex);
        }
    }

    /// <summary>A finalizer, so the raised limit comes back even when the cut throws.</summary>
    private static void RestoreLimit((Config_Item Meat, int Limit)? __state)
    {
        if (__state is not { } state) return;

        try
        {
            state.Meat._StackLimit_k__BackingField = state.Limit;
        }
        catch (Exception ex)
        {
            _hooks?.Fail("putting the meat's stack limit back after a cut", ex);
        }
    }
}
