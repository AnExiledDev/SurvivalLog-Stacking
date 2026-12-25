using System;
using ExiledToolkit.Web;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Stacking.Core;

namespace Stacking.Adapters;

/// <summary>
/// Hears a stack let go over another item in a station view or the trade window, which the page puts back without telling the game:
/// drops.js, in the game's web UI, says which item was dropped onto which, and with Shift or Ctrl held that drop is
/// a split onto the item under it, and without them a join when it is the same item. The web UI can reload and lose the script at any time, so a short check
/// runs on the page every few seconds, and the script is sent again only when the page says it lost it; it installs itself once.
/// </summary>
internal sealed class DropWatch
{
    /// <summary>drops.js sets it as it installs, so a page that has it says nothing to the check.</summary>
    private const string Global = "window.__slstackingDrops";

    private static readonly StationDrops Drops = new();

    private readonly WebPage _page;

    public DropWatch(Action<string> log)
    {
        _page = new WebPage(typeof(DropWatch).Assembly, "Stacking.drops.js", Global, PickerAnswer.Prefix + "drops", log) { Name = "drop watcher", CheckSeconds = 3 };
    }

    /// <summary>Each frame: makes sure the station pages are watched, and carries out the drops the game got no move for.</summary>
    public void Tick(float now)
    {
        _page.KeepInstalled(now);

        foreach (var drop in Drops.Settled(now)) DroppedOnto(drop);
    }

    /// <summary>The page's check found drops.js gone, so it goes again now.</summary>
    public void Missing() => _page.Install();

    /// <summary>The page let a stack go over another. The keys are read now, and the drop waits to see whether the game gets a move of its own.</summary>
    public static void Reported(PickerAnswer.Onto drop, float now) => Drops.Reported(new StationDrop(drop.ItemId, drop.TargetId, SplitKeys.ForDrop()), now);

    /// <summary>The game was sent a move of this item, so the page's word on the same drop is dropped.</summary>
    public static void Moved(long itemId) => Drops.Moved(itemId, SplitTicker.Now);

    /// <summary>The page put the stack back, so a drop the core hands to the game leaves it where it was.</summary>
    private static void DroppedOnto(StationDrop drop)
    {
        var items = SplitScene.LiveItems();
        var dragged = items?.GetItemData(drop.ItemId);
        var target = items?.GetItemData(drop.TargetId);

        if (items == null || dragged == null || target == null || dragged.ItemCount < Splitting.SmallestStack(drop.Kind) || dragged.InstanceWeight != 0) return;

        // The game has already put one on the bench for this drop, or refused it.
        if (Stations.IsOpenCraftingBench(target.OwnerId)) return;

        if (DropPlace.Refuses(PlaceOf(items, dragged.OwnerId), PlaceOf(items, target.OwnerId), dragged.OwnerId == target.OwnerId)) return;

        var at = new Cell(target.BagPos.x, target.BagPos.y);
        var request = new SplitRequest(dragged.InstanceId, dragged.OwnerId, target.OwnerId, drop.Kind, at, Cursor: at);

        if (!TradeSplit.DroppedOnto(request, dragged.ItemCount)) SplitHooks.RunsOriginal(request);
    }

    private static DropPlace PlaceOf(ItemManager items, long ownerId) => new(
        items.GetDropPolicy(ownerId).AllowSwap,
        ItemManager.IsMaterialRackOwner(ownerId),
        VehicleConfig.IsBoxOwner(ownerId) || TrapStoreConfig.IsStoreOwner(ownerId) || ShredderConfig.IsTrayOwner(ownerId) || CompressorConfig.IsTrayOwner(ownerId));
}
