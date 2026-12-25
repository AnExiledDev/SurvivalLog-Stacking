using System;
using ExiledToolkit.Game;
using GameCore.HotUpdate.Battle.Logic;

namespace Stacking.Adapters;

/// <summary>
/// The game reads every stack limit while a save loads, and splits any stack above its limit: it tops up other stacks,
/// starts new ones where there is room, and drops the rest on the ground. The limits are written over a few frames
/// once the tables load, so a save loaded before that would be split to the game's limits. This finishes the write first.
/// </summary>
internal static class LoadLimits
{
    private static Action<string> _log = _ => { };

    public static bool Apply(PatchKit hooks, Action<string> log)
    {
        _log = log;

        return hooks.Patch(typeof(LoadLimits), typeof(ItemManager), nameof(ItemManager.LoadItemsFromSave), prefix: nameof(WriteFirst), postfix: nameof(CheckLeftovers),
            consequence: "a save loaded in the first seconds after the game starts can have its stacks split to the game's limits");
    }

    private static void WriteFirst()
    {
        try
        {
            StackTicker.Writer?.WriteBeforeLoad();
        }
        catch (Exception ex)
        {
            _log("writing stack limits before the save loaded failed, so stacks above the game's limits may be split: " + ex);
        }
    }

    /// <summary>The game doesn't split stacks on every load, so some can come back above their limit.</summary>
    private static void CheckLeftovers(ItemManager __instance)
    {
        try
        {
            StackTicker.Writer?.CheckAfterLoad(__instance);
        }
        catch (Exception ex)
        {
            _log("looking for stacks above their limit in the loaded save failed: " + ex);
        }
    }
}
