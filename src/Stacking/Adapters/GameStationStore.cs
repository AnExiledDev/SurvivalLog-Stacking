using System;
using System.Collections.Generic;
using GameCore.HotUpdate.Battle.Logic;
using Stacking.Core;
using UnityEngine;

namespace Stacking.Adapters;

/// <summary>
/// The game's items as the station steps see them, for one stack: its units are given back the freshness it had
/// before it moved. Every call goes through the game's item calls, and every check is the core's. A move that
/// takes one unit into a plain container names it as a station for that move alone.
/// </summary>
internal sealed class GameStationStore : IStationStore
{
    private readonly ItemManager _items;
    private readonly StackCopy _stack;
    private readonly Action<string> _log;
    private readonly long? _oneUnitTarget;

    public GameStationStore(ItemManager items, StackCopy stack, Action<string> log, long? oneUnitTarget = null)
    {
        _items = items;
        _stack = stack;
        _log = log;
        _oneUnitTarget = oneUnitTarget;
    }

    public ItemLookup Find(long itemId) => Find(_items, itemId);

    /// <summary>Where an item is now, for steps that need no stack of their own. Never throws.</summary>
    public static ItemLookup Find(ItemManager items, long itemId)
    {
        try
        {
            return items.GetItemData(itemId) is { } item
                ? new ItemLookup.Found(new Placed(item.OwnerId, new Cell(item.BagPos.x, item.BagPos.y), item.ItemCount))
                : new ItemLookup.Gone();
        }
        catch (Exception ex)
        {
            return new ItemLookup.Unreadable(ex.ToString());
        }
    }

    public bool IsStation(long ownerId) => ownerId == _oneUnitTarget || Stations.IsStation(_items, ownerId);

    public IReadOnlyDictionary<long, int> CountsIn(long ownerId) => StackCounts.In(_items, ownerId);

    public void SetCount(long itemId, int count)
    {
        if (count < 1) throw new ArgumentOutOfRangeException(nameof(count), count, "a stack never holds less than one unit");

        var item = Existing(itemId);

        StackCounts.Restore(_items, item, count);
        StackCounts.Expect(item, count);
    }

    public void MoveTo(long itemId, long ownerId, Cell at) =>
        _items.OnMoveItem(Existing(itemId).OwnerId, itemId, ownerId, new Vector2Int(at.X, at.Y));

    /// <summary>A throw from the add is passed on as it is: the steps judge from the container and the ground whether the units went in anyway.</summary>
    public long? AddStack(long ownerId, Cell at, int units) => _stack.AddNewStack(_items, ownerId, at, units)?.InstanceId;

    public IReadOnlyDictionary<long, int> CountsOnGround() => GroundDrops.Counts();

    public void CopyFreshness(long stackId)
    {
        var stack = Existing(stackId);

        _stack.CopyFreshnessTo(stack);
        _stack.CopyLockTo(stack);
    }

    /// <summary>A stack on the ground is collected with its drop; the game's item removal alone would leave the drop behind (see GroundDrops).</summary>
    public void Remove(long itemId) => GroundDrops.RemoveStack(_items, itemId);

    public Cell? FreeCell(long ownerId, long itemId, Cell near)
    {
        if (BagCells.Read(_items, ownerId, _stack.ConfigId, out var why) is not { } layout)
        {
            _log($"no free cell looked for: {why}");

            return null;
        }

        var taken = new List<GridItem>();
        var inBag = _items.GetItemDataList(ownerId);

        for (var i = 0; inBag != null && i < inBag.Count; i++)
        {
            if (inBag[i] is { } item) taken.Add(new GridItem(item.InstanceId, new Footprint(item.BagPos.x, item.BagPos.y, item.ItemSize.x, item.ItemSize.y), item.ItemCount, StackMatch.OtherItem));
        }

        var size = _items.GetItemData(itemId)?.ItemSize ?? _stack.Size;

        return Splitting.NearestFreeCell(new BagGrid(layout.Columns, layout.Rows, taken, Blocked: layout.Blocked), size.x, size.y, near);
    }

    private ItemData Existing(long itemId) => _items.GetItemData(itemId) ?? throw new InvalidOperationException($"item {itemId} is gone");
}
