using System;
using System.Collections.Generic;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using GameCore.HotUpdate.ReduxUI;
using Stacking.Core;

namespace Stacking.Adapters;

/// <summary>
/// Makes the bag's Organize button merge stacks that were split while a limit was lower (<see cref="OrganizeMerges"/>).
/// The game sorts inside its UI reducer, where changing items is unsafe, so when there is something to merge the hook
/// holds that sort back, the ticker merges on the next frame, and sends Organize again on the frame after that so the
/// game sorts the merged bag (<see cref="OrganizeTurns"/>). With nothing to merge, or with MergeStacks off, the game
/// sorts at once as it always did. Static because Harmony patches are.
/// </summary>
internal static class OrganizeMerge
{
    private static readonly OrganizeTurns Turns = new();
    private static PatchKit? _hooks;
    private static Func<bool> _isMergeOn = () => false;
    private static Action<string> _log = _ => { };
    private static Action<string> _logFileOnly = _ => { };

    /// <param name="isMergeOn">Read on every Organize press, so the setting applies live.</param>
    public static void Apply(PatchKit hooks, Func<bool> isMergeOn, Action<string> log, Action<string> logFileOnly)
    {
        _hooks = hooks;
        _isMergeOn = isMergeOn;
        _log = log;
        _logFileOnly = logFileOnly;

        hooks.Patch(typeof(OrganizeMerge), typeof(Reducer_Web_BackpackUI), nameof(Reducer_Web_BackpackUI.RA_Sort), prefix: nameof(MergeFirst),
            consequence: "Organize does not merge stacks that were split while a limit was lower");
    }

    /// <summary>Called by the ticker on the main thread, every frame; does nothing unless an Organize is waiting.</summary>
    public static void RunDue()
    {
        // The sort first, so a bag merged on this frame is sorted on the next one.
        if (Turns.NextSort() is { } sort) Turns.Resend(sort, () => Ac_BackpackUI_Sort.SendAction(sort.Side));

        if (Turns.NextMerge() is not { } turn || SplitScene.LiveItems() is not { } items) return;

        try
        {
            Merge(items, turn.OwnerId);
            items.SyncBothBags(turn.OwnerId, turn.OwnerId);
        }
        catch (Exception ex)
        {
            _log($"merging stacks for Organize in container {turn.OwnerId} failed, the bag is sorted as it is: {ex}");
        }

        Turns.Merged(turn);
    }

    /// <summary>Only reads the bag; an exception here lets the game sort as it always did.</summary>
    private static bool MergeFirst(Ac_BackpackUI_Sort ac, State_Web_BackpackUI state, ref State_Web_BackpackUI __result)
    {
        try
        {
            var isMergeOn = _isMergeOn();

            if (ac == null || state == null || SplitScene.LiveItems() is not { } items) return true;

            var side = ac.Side;
            var isSideB = side == "B";

            if (isSideB && !state.IsDualBag) return true;

            var ownerId = isSideB ? state.OwnerId_B : state.OwnerId_A;

            if (Turns.SortsNow(new OrganizeTurn(ownerId, side), isMergeOn, () => CanMergeIn(items, ownerId) && Plan(items, ownerId).Count > 0)) return true;
        }
        catch (Exception ex)
        {
            _hooks?.Fail("looking for stacks to merge before Organize, the bag sorts without merging", ex);

            return true;
        }

        __result = state;

        return false;
    }

    /// <summary>Stations, racks and the other containers with their own rules keep their stacks as they are, and the shopping bags take nothing in.</summary>
    private static bool CanMergeIn(ItemManager items, long ownerId) =>
        ownerId != 0
        && !Stations.IsStation(items, ownerId)
        && !SplitScene.HasOwnRules(items, ownerId)
        && !VehicleConfig.IsBoxOwner(ownerId);

    private static IReadOnlyList<StackMerge> Plan(ItemManager items, long ownerId)
    {
        var inBag = items.GetItemDataList(ownerId);
        var byId = new Dictionary<long, ItemData>();
        var stacks = new List<BagStack>();

        for (var i = 0; inBag != null && i < inBag.Count; i++)
        {
            if (inBag[i] is not { } item) continue;

            byId[item.InstanceId] = item;
            stacks.Add(new BagStack(item.InstanceId, item.ItemConfigId, item.ItemCount, item.Locked));
        }

        var config = GameSingleton.Existing<ConfigManager>();
        var nowHours = StackGuard.NowHours();

        return OrganizeMerges.Plan(stacks, configId => StackGuard.JoinLimit(configId, config?.Get_Config_Item(configId)?.StackLimit ?? 0),
            (into, from) => CanJoin(byId[into.Id], byId[from.Id], nowHours));
    }

    /// <summary>The same test a drag onto another stack uses: the game's stacking rules, and for items this mod made
    /// stackable, freshness and uses too, with Freshness/MixedStacks. A stack in a running craft stays as it is.</summary>
    private static bool CanJoin(ItemData into, ItemData from, float? nowHours)
    {
        if (Stations.IsBeingCrafted(into.InstanceId) || Stations.IsBeingCrafted(from.InstanceId)) return false;

        var configId = from.ItemConfigId;
        var isSameQuality = SplitScene.IsSameQuality(from, into);

        return Splitting.MatchOf(SplitScene.Facts(from), SplitScene.Facts(into), isSameQuality, StackGuard.NewlyStackable.Contains(configId),
            StackGuard.NeverSpoils.Contains(configId), nowHours, MixedMerges.Setting()) == StackMatch.Same;
    }

    /// <summary>Planned again from the live bag, since a frame has passed. A merge that fails is undone, and the merges after it are left out.</summary>
    private static void Merge(ItemManager items, long ownerId)
    {
        var merged = 0;

        foreach (var merge in Plan(items, ownerId))
        {
            if (!TryMerge(items, ownerId, merge)) break;

            merged++;
        }

        _logFileOnly($"Organize merged {merged} stacks in container {ownerId}");
    }

    private static bool TryMerge(ItemManager items, long ownerId, StackMerge merge)
    {
        var from = items.GetItemData(merge.FromId);
        var into = items.GetItemData(merge.IntoId);

        if (from == null || into == null || from.OwnerId != ownerId || into.OwnerId != ownerId || from.ItemCount < merge.Units) return false;

        var (canJoin, mixed) = MixedMerges.Join(from, into, merge.Units);

        if (!canJoin) return false;

        var (fromBefore, intoBefore) = (from.ItemCount, into.ItemCount);
        var intoFreshness = StackGuard.Read(into);

        try
        {
            items.IncreaseItemCount(into, merge.Units);
            StackCounts.Expect(into, intoBefore + merge.Units);

            // Written before the other stack can be removed: once its units are in, they share this stack's freshness.
            if (mixed is { } freshness) MixedMerges.Write(into, freshness);

            // Removing a whole stack pools its object, so `from` must not be read after this.
            if (merge.Units == fromBefore) items.ForceRemoveItem(merge.FromId);
            else
            {
                items.DecreaseItemCount(from, merge.Units);
                StackCounts.Expect(from, fromBefore - merge.Units);
            }

            return true;
        }
        catch (Exception ex)
        {
            Undo(items, merge, from, into, fromBefore, intoBefore, mixed == null ? null : intoFreshness, ex);

            return false;
        }
    }

    /// <summary>Once the emptied stack is gone its units are in the other one, which is where they were going.</summary>
    private static void Undo(ItemManager items, StackMerge merge, ItemData from, ItemData into, int fromBefore, int intoBefore, Freshness? intoFreshness,
        Exception cause)
    {
        try
        {
            if (items.GetItemData(merge.FromId) == null) return;

            StackCounts.Restore(items, into, intoBefore);
            StackCounts.Restore(items, from, fromBefore);

            if (intoFreshness is { } freshness) MixedMerges.Write(into, freshness);

            _log($"merging stacks for Organize failed and was undone, nothing moved: {cause}");
        }
        catch (Exception ex)
        {
            _log($"merging stacks for Organize failed and could not be undone; check this bag's counts. First failure: {cause}. Undoing: {ex}");
        }
    }
}
