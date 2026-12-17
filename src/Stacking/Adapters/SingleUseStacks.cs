using System;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Stacking.Core;

namespace Stacking.Adapters;

/// <summary>
/// Gives each item left in a stack of bait or drink ingredients the use the game took when it used one of them
/// (<see cref="SingleUses"/>). The trap's bait and the bar counter's ingredients are the two places the game uses up
/// items it never stacks by their uses; a save an earlier version left such stacks in is put right when it loads.
/// Both new targets were checked in the asm of game build 1.2.24330: ConsumeOneBaitPortion (rva 0x3614dc0) and
/// ConsumeUseTimesByConfigId (rva 0x33a6140) have no relative jump or call in their first 14 bytes. Static because
/// Harmony patches are.
/// </summary>
internal static class SingleUseStacks
{
    private static PatchKit? _hooks;
    private static Action<string> _log = _ => { };

    public static void Apply(PatchKit hooks, Action<string> log)
    {
        _hooks = hooks;
        _log = log;

        hooks.Patch(typeof(SingleUseStacks), typeof(TrapManager), nameof(TrapManager.ConsumeOneBaitPortion), prefix: nameof(BeforeBait), postfix: nameof(AfterBait),
            consequence: "a trap baited from a stack of bait gets the last of the stack for free");
        hooks.Patch(typeof(SingleUseStacks), typeof(ItemManager), nameof(ItemManager.ConsumeUseTimesByConfigId), postfix: nameof(AfterUsesTaken),
            consequence: "after a drink at the bar counter, the rest of a stack of that ingredient stops counting");
        hooks.Patch(typeof(SingleUseStacks), typeof(ItemManager), nameof(ItemManager.LoadItemsFromSave), postfix: nameof(RepairSave),
            consequence: "stacks of bait or drink ingredients an earlier version left with no use stay that way");
    }

    /// <summary>Bait an earlier version left at -1 would never run out, so it gets its use back before the trap takes it.</summary>
    private static void BeforeBait(ItemData item) => RepairBait(item, "giving bait its use back before a trap took it, the trap took it as the game does");

    /// <summary>The trap took one item and its use; the rest of the stack gets that use back.</summary>
    private static void AfterBait(ItemData item) => RepairBait(item, "giving the rest of a bait stack its use back, the next bait from it may be free");

    private static void RepairBait(ItemData item, string doing)
    {
        try
        {
            if (SplitScene.LiveItems() is { } items) Repair(items, item);
        }
        catch (Exception ex)
        {
            _hooks?.Fail(doing, ex);
        }
    }

    /// <summary>The game took uses from this kind of item in one container and one item of each stack it emptied.</summary>
    private static void AfterUsesTaken(ItemManager __instance, long ownerId, int itemConfigId)
    {
        try
        {
            if (!StackGuard.GameSingles.Contains(itemConfigId)) return;

            var list = __instance.GetItemDataList(ownerId);
            for (var i = 0; list != null && i < list.Count; i++)
            {
                if (list[i] is { } item && item._ItemConfigId_k__BackingField == itemConfigId) Repair(__instance, item);
            }
        }
        catch (Exception ex)
        {
            _hooks?.Fail("giving the rest of a stack its use back after the game took one, the rest may stop counting", ex);
        }
    }

    /// <summary>Stacks of bait or drink ingredients an earlier version left with no use get it back when the save loads.</summary>
    private static void RepairSave(ItemManager __instance)
    {
        try
        {
            var config = GameSingleton.Existing<ConfigManager>();
            var cache = __instance._Cache_k__BackingField;

            if (config == null || cache == null) return;

            var bait = config._Config_TrapBait_Dict;
            var ingredients = config.GetBartendIngredientByItem();
            var repaired = 0;
            foreach (var item in cache.Values)
            {
                if (item == null) continue;

                var id = item._ItemConfigId_k__BackingField;
                var isBaitOrIngredient = bait?.ContainsKey(id) == true || ingredients?.ContainsKey(id) == true;
                if (isBaitOrIngredient && Repair(__instance, item)) repaired++;
            }

            if (repaired > 0) _log($"fixed {repaired} stacks of bait or drink ingredients that were left with no use");
        }
        catch (Exception ex)
        {
            _hooks?.Fail("checking the save for stacks of bait or drink ingredients with no use, they stay as they were", ex);
        }
    }

    /// <summary>Gives an item still in the game the use it should have. True when it changed.</summary>
    private static bool Repair(ItemManager items, ItemData item)
    {
        if (item == null || item._ItemCount_k__BackingField <= 0) return false;

        var configId = item._ItemConfigId_k__BackingField;
        var row = GameSingleton.Existing<ConfigManager>()?.Get_Config_Item(configId);

        if (row == null || SingleUses.Repaired(StackGuard.GameSingles.Contains(configId), row._UseTimes_k__BackingField, item._UseTimes_k__BackingField) is not { } uses) return false;

        items.SetUseTimes(item, uses);

        return true;
    }
}
