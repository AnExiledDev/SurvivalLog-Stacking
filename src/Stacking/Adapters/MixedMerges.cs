using System;
using System.Collections.Generic;
using System.Linq;
using ExiledToolkit.Game;
using GameCore.HotUpdate.Battle.Logic;
using HarmonyLib;
using Stacking.Core;

namespace Stacking.Adapters;

/// <summary>
/// The Freshness/MixedStacks setting in the game's adds. Mixing is only on while one of the game's adds runs, so a
/// search that only asks whether there is room stays strict. Each stack an add's search finds is noted as it was
/// (<see cref="MixLedger"/>), and once the outermost add ends, each stack that got units takes the combined
/// freshness of what it had and what joined. If any add cannot be hooked, mixing stays off. Static because
/// Harmony patches are.
/// </summary>
internal static class MixedMerges
{
    private const int MaxLoggedWrites = 10;

    /// <summary>How deep this thread is in hooked adds; mixed stacks are written when the outermost one ends.</summary>
    [ThreadStatic] private static int _depth;

    [ThreadStatic] private static MixLedger? _ledger;

    /// <summary>The bags holding stacks written since the outermost add started.</summary>
    [ThreadStatic] private static HashSet<long>? _written;

    private static Func<FreshnessMix> _setting = () => FreshnessMix.Off;
    private static Action<string> _logFileOnly = _ => { };
    private static PatchKit? _hooks;
    private static int _writesLogged;

    /// <summary>The setting, once the stack search is guarded; Off before that.</summary>
    public static FreshnessMix Setting() => _setting();

    /// <summary>The setting while a hooked add runs on this thread, Off otherwise.</summary>
    public static FreshnessMix ForSearch() => _depth > 0 ? _setting() : FreshnessMix.Off;

    /// <summary>Whether an add running now found this stack and will write its freshness when it ends.</summary>
    public static bool IsPending(long stackId) => _ledger?.IsPending(stackId) == true;

    /// <summary>Only call once the stack search is guarded.</summary>
    public static void Apply(PatchKit hooks, Func<FreshnessMix> setting, Action<string> log, Action<string> logFileOnly)
    {
        _hooks = hooks;
        _logFileOnly = logFileOnly;

        var addItems = AccessTools.GetDeclaredMethods(typeof(ItemManager)).Where(method => method.Name == nameof(ItemManager.AddItem)).ToArray();
        var hooked = new[]
        {
            Scope(hooks, nameof(ItemManager.TryAddItemToBag), "adding to a bag (harvests, pickups, the shop)"),
            Scope(hooks, nameof(ItemManager.TryQuickMoveItem), "moving one item with a click"),
            Scope(hooks, nameof(ItemManager.ExecuteMoveBag), "moving a whole bag (take all, put all)"),
        }.Concat(addItems.Select(method => hooks.Patch(method, $"{nameof(ItemManager)}.{nameof(ItemManager.AddItem)}", typeof(MixedMerges),
            prefix: nameof(Open), finalizer: nameof(Close), consequence: "adding an item, for food of different freshness sharing a stack"))).ToArray();

        // One add calls another, so a missing hook could let an inner add mix and an outer one overwrite the result.
        // Mixing stays off everywhere unless every add is hooked.
        if (hooked.All(isHooked => isHooked) && addItems.Length > 0)
        {
            _setting = setting;
            log("food of different freshness can share a stack when Freshness/MixedStacks is on");
        }
        else
        {
            log("some adds could not be hooked, so food of different freshness never shares a stack, even with Freshness/MixedStacks on");
        }
    }

    private static bool Scope(PatchKit hooks, string method, string what) =>
        hooks.Patch(typeof(MixedMerges), typeof(ItemManager), method, prefix: nameof(Open), finalizer: nameof(Close),
            consequence: what + ", for food of different freshness sharing a stack");

    private static void Open(out bool __state)
    {
        _depth++;
        __state = true;
    }

    /// <summary>A finalizer, so an add that throws still writes what it put in.</summary>
    private static void Close(ItemManager __instance, bool __state)
    {
        if (!__state || _depth <= 0) return;

        _depth--;

        if (_depth == 0) SettleAll(__instance);
    }

    /// <summary>
    /// Called by the stack search with the stack it found for an add of <paramref name="incoming"/>. False when the
    /// find must be refused: the two could only share a stack by mixing, and this find cannot be noted. A stack that is
    /// not noted keeps whatever freshness the game gives it, so only the strict rule may let it through.
    /// </summary>
    public static bool Note(ItemData found, Freshness incoming, float nowHours, FreshnessMix mix)
    {
        if (mix == FreshnessMix.Off) return true;

        var ledger = _ledger ??= new MixLedger();

        // Found again: what the last add put in is written first, so this entry counts only what comes next.
        if (!NewStacks.IsStarting && ledger.Take(found.InstanceId) is { } earlier) Settle(found, earlier);

        var stack = StackGuard.Read(found);
        var isNoted = !NewStacks.IsStarting && MixedStacks.CanMix(incoming, stack, nowHours)
                      && ledger.Add(new MixedJoin(found.InstanceId, stack, found.ItemCount, incoming, mix, nowHours));

        return isNoted || StackIdentity.CanShareStack(incoming, stack, nowHours);
    }

    /// <summary>
    /// For a join the mod makes itself (a split drag, Organize): whether it may go ahead, and the freshness to write
    /// on <paramref name="into"/> once the units are in (null to leave it as it is).
    /// </summary>
    public static (bool CanJoin, Freshness? Write) Join(ItemData from, ItemData into, int units)
    {
        var mix = Setting();
        var configId = into.ItemConfigId;

        if (mix == FreshnessMix.Off || !StackGuard.NewlyStackable.Contains(configId) || StackGuard.NeverSpoils.Contains(configId)
            || StackGuard.NowHours() is not { } now) return (true, null);

        return MixedStacks.Join(mix, StackGuard.Read(into), into.ItemCount, StackGuard.Read(from), units, now);
    }

    /// <summary>Sets the stack's clock; its speed of decay and uses stay as they are.</summary>
    public static void Write(ItemData stack, Freshness freshness)
    {
        stack.StartTime = freshness.StartTime;
        stack.TimeLeft = freshness.TimeLeft;
        stack.TimeLeftFrac = freshness.TimeLeftFrac;

        if (_writesLogged >= MaxLoggedWrites) return;

        _writesLogged++;
        _logFileOnly($"item {stack.ItemConfigId}: a stack of {stack.ItemCount} with mixed freshness now expires at hour {freshness.ExpiresAt:0.0} at x{freshness.TimeScale:0.##}");
    }

    private static void SettleAll(ItemManager items)
    {
        foreach (var join in _ledger?.TakeAll() ?? Array.Empty<MixedJoin>())
        {
            try
            {
                if (items.GetItemData(join.StackId) is { } stack) Settle(stack, join);
            }
            catch (Exception ex)
            {
                Fail("setting a mixed stack's freshness", ex);
            }
        }

        ShowWritten(items);
    }

    /// <summary>Writes the stack's freshness when the add put units in it.</summary>
    private static void Settle(ItemData stack, MixedJoin join)
    {
        if (join.Settle(StackGuard.Read(stack), stack.ItemCount) is not { } freshness) return;

        Write(stack, freshness);
        (_written ??= new HashSet<long>()).Add(stack.OwnerId);
    }

    /// <summary>Sends each bag that holds a written stack to the screen again, so it shows the new freshness.</summary>
    private static void ShowWritten(ItemManager items)
    {
        var owners = _written;

        _written = null;

        foreach (var owner in owners?.Where(owner => owner > 0) ?? Enumerable.Empty<long>())
        {
            try
            {
                items.SyncSingleBag(owner);
            }
            catch (Exception ex)
            {
                Fail("showing a mixed stack's freshness", ex);
            }
        }
    }

    private static void Fail(string what, Exception ex) => _hooks?.Fail(what, ex);
}
