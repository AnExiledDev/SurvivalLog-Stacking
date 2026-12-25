using System;
using ExiledToolkit.Game;
using GameCore.HotUpdate.Battle.Logic;
using Stacking.Core;

namespace Stacking.Adapters;

/// <summary>
/// Fitting a robot module, putting a cart in the TV game and starting the compressor each use one item and then remove
/// the whole stack it came from. While one of them runs, that removal takes one unit and leaves the rest. Outside them
/// the game's removal is untouched. Static because Harmony patches are.
/// Checked in the asm of game build 1.2.25264: TryInstallModule (rva 0x32916e0), TryInsertTVGameCart (0x333baa0),
/// OnCompressorStart (0x3310080) and ForceRemoveItem (0x3667c70) have no relative jump or call in their first 14 bytes.
/// </summary>
internal static class OneUnitUse
{
    /// <summary>The frame the running use started on. A use that threw leaves this set, and a frame later it no longer counts.</summary>
    [ThreadStatic] private static int? _openedOn;

    private static PatchKit? _hooks;

    public static void Apply(PatchKit hooks)
    {
        _hooks = hooks;

        if (!hooks.Patch(typeof(OneUnitUse), typeof(ItemManager), nameof(ItemManager.ForceRemoveItem), new[] { typeof(long) }, prefix: nameof(TakeOneUnit),
                consequence: "a robot module, a game cart or an item in the compressor uses up its whole stack"))
        {
            return;
        }

        Watch(typeof(RobotComponent), nameof(RobotComponent.TryInstallModule), "fitting a robot module");
        Watch(typeof(Furniture), nameof(Furniture.TryInsertTVGameCart), "putting in a game cart");
        Watch(typeof(Furniture), nameof(Furniture.OnCompressorStart), "starting the compressor");
    }

    private static void Watch(Type owner, string method, string what) => _hooks?.PatchScope(typeof(OneUnitUse), owner, method, what, nameof(Open), nameof(Close));

    private static void Open() => _openedOn = UnityFrame.Count();

    private static void Close() => _openedOn = null;

    /// <summary>Runs before every removal of this kind in the game, so anything outside a use returns at the first check.</summary>
    private static bool TakeOneUnit(ItemManager __instance, long itemId)
    {
        if (_openedOn is not { } frame) return true;

        try
        {
            if (frame != UnityFrame.Count())
            {
                _openedOn = null;

                return true;
            }

            if (__instance.GetItemData(itemId) is not { } item || !StationRule.KeepsRest(StackGuard.GameSingles.Contains(item.ItemConfigId), item.ItemCount)) return true;

            var left = item.ItemCount - 1;

            __instance.DecreaseItemCount(item, 1);
            StackCounts.Expect(item, left);

            return false;
        }
        catch (Exception ex)
        {
            _hooks?.Fail("taking one unit off a stack", ex);

            return true;
        }
    }
}
