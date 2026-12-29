using System;
using System.Collections.Generic;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Stacking.Core;

namespace Stacking.Adapters;

/// <summary>
/// A split the player asked for: which stack, from which bag to which, the cell it landed on and the cell under the
/// cursor. A right-click split lands at the free spot nearest the stack. OnLanded hears the id of the stack the units
/// landed in: a new stack in the bag it was meant for, or the stack they topped up.
/// </summary>
internal sealed record SplitRequest(long ItemId, long SrcOwnerId, long DstOwnerId, SplitKind Kind, Cell DropAt, Cell? Cursor, bool IsRightClick = false,
    Action<long>? OnLanded = null);

/// <summary>Reads the live bags into the core's terms and asks it what a split drop should do.</summary>
internal static class SplitScene
{
    public static ItemManager? LiveItems() => GameSingleton.Existing<BattleLogicWorld>()?._ItemManager;

    /// <summary>The game can be left with a second item manager answering events for stale data; only the live one counts.</summary>
    public static bool IsLive(ItemManager items) => LiveItems() is { } live && live.Pointer == items.Pointer;

    /// <summary>
    /// Default when the stack is no longer the one dragged, or carries its own weight, which the game never stacks.
    /// Why a container could not be read goes to the log given.
    /// </summary>
    public static SplitPlan Plan(ItemManager items, ItemData source, SplitRequest request, int? chosenUnits, Action<string> log)
    {
        if (source.OwnerId != request.SrcOwnerId || source.InstanceWeight != 0) return new SplitPlan.Default();

        var config = GameSingleton.Existing<ConfigManager>()?.Get_Config_Item(source.ItemConfigId);

        if (config == null) return new SplitPlan.Default();

        var size = source.ItemSize;

        if (request.IsRightClick)
        {
            var stack = new StackDrag(source.InstanceId, source.ItemCount, size.x, size.y, new Cell(source.BagPos.x, source.BagPos.y), Cursor: null);

            if (BagCells.Read(items, request.DstOwnerId, source.ItemConfigId, out var why) is not { } layout)
            {
                log("a right-click split was refused: " + why);

                return new SplitPlan.Refused(Refusal.Unreadable);
            }

            var bag = Grid(items, source, request) with { Columns = layout.Columns, Rows = layout.Rows, Blocked = layout.Blocked };

            return Splitting.PlanRightClick(request.Kind, stack, bag, chosenUnits);
        }

        var drag = new StackDrag(source.InstanceId, source.ItemCount, size.x, size.y, request.DropAt, request.Cursor);

        return Splitting.Plan(request.Kind, drag, Grid(items, source, request), StackGuard.JoinLimit(source.ItemConfigId, config.StackLimit), UnitsWeightAllows(items, request, config.weight), chosenUnits);
    }

    private static BagGrid Grid(ItemManager items, ItemData source, SplitRequest request)
    {
        var size = items.GetOwnerBagSize(request.DstOwnerId);
        var inBag = items.GetItemDataList(request.DstOwnerId);
        var dragged = Facts(source);
        var isNewlyStackable = StackGuard.NewlyStackable.Contains(source.ItemConfigId);
        var isGameSingle = StackGuard.GameSingles.Contains(source.ItemConfigId);
        var neverSpoils = StackGuard.NeverSpoils.Contains(source.ItemConfigId);
        var nowHours = StackGuard.NowHours();
        var mix = MixedMerges.Setting();
        var stacks = new List<GridItem>();

        for (var i = 0; inBag != null && i < inBag.Count; i++)
        {
            var item = inBag[i];

            if (item == null) continue;

            var isSameQuality = item.ItemConfigId == source.ItemConfigId && IsSameQuality(source, item);
            var match = Splitting.MatchOf(dragged, Facts(item), isSameQuality, isNewlyStackable, neverSpoils, nowHours, mix);
            var cells = new Footprint(item.BagPos.x, item.BagPos.y, item.ItemSize.x, item.ItemSize.y);

            stacks.Add(new GridItem(item.InstanceId, cells, item.ItemCount, match));
        }

        // The trunk only refuses what goes in, which the executor checks, so a split may take units out of it. A
        // material rack lays out its own rows, which the game keeps when a stack is added to it, so a split may take
        // units out of a rack or put them down inside the one they came from, but never brings them in from elsewhere.
        var hasOwnRules = (HasOwnRules(items, request.SrcOwnerId) && !VehicleConfig.IsBoxOwner(request.SrcOwnerId) && !ItemManager.IsMaterialRackOwner(request.SrcOwnerId))
            || (HasOwnRules(items, request.DstOwnerId) && !(ItemManager.IsMaterialRackOwner(request.DstOwnerId) && request.SrcOwnerId == request.DstOwnerId));
        var isStation = Stations.IsStation(items, request.DstOwnerId);

        // Only while the station rule is in does the game's move put one unit in; without it a stack would go in whole.
        var takesOneUnit = StationGuard.IsInstalled
            && StationRule.Entry(isStation, request.SrcOwnerId == request.DstOwnerId, source.ItemCount, isGameSingle, source.InstanceWeight != 0) == StationEntry.OneUnit;

        return new BagGrid(size.x, size.y, stacks, hasOwnRules, isStation || Stations.IsOpenCraftingBench(request.DstOwnerId), takesOneUnit);
    }

    internal static StackFacts Facts(ItemData item) =>
        new(item.ItemConfigId, item.Polluted, item.IsMapPreset, item.InstanceWeight != 0, StackGuard.Read(item), item.Soaked, item.AnimalState);

    /// <summary>The game's merge compares quality values twice, the shown values and when their effects end; so does this.</summary>
    internal static bool IsSameQuality(ItemData a, ItemData b) =>
        ItemValueDisplayHelper.AreVdEqual(a.InstanceVD, b.InstanceVD) && ItemValueDisplayHelper.AreVdEqual(a.InstanceEffectEnd, b.InstanceEffectEnd);

    /// <summary>The game's move test: a bag with a carry limit refuses a move that would end above it.</summary>
    private static int UnitsWeightAllows(ItemManager items, SplitRequest request, int unitWeight)
    {
        var hasBagConfig = items.TryGetTargetBagConfig(request.DstOwnerId, out _, out var maxWeight, out var checksBurden);

        return Splitting.UnitsWeightAllows(request.SrcOwnerId == request.DstOwnerId, hasBagConfig && checksBurden, maxWeight,
            items.GetBagCurrentWeight(request.DstOwnerId), unitWeight);
    }

    /// <summary>Benches, compost, racks, crafting slots, robot molds and hot pots run their own code on every change.</summary>
    internal static bool HasOwnRules(ItemManager items, long ownerId) =>
        items.IsCookingFurnitureBag(ownerId)
        || items.IsInCompostBin(ownerId)
        || ItemManager.IsMaterialRackOwner(ownerId)
        || ItemManager.IsSyntheticBagOwner(ownerId)
        || ItemManager.GetRobotMoldCells(ownerId) is { Count: > 0 }
        || ItemManager.IsNoMergeCookingBench(ownerId);
}
