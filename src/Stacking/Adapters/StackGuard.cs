using System;
using System.Collections.Generic;
using System.Linq;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Stacking.Core;
using ItemPredicate = Il2CppSystem.Func<GameCore.HotUpdate.Battle.Logic.ItemData, bool>;

namespace Stacking.Adapters;

/// <summary>
/// Keeps items the game never stacked from joining a stack of different freshness or uses. The game's stack search
/// only compares quality values, so without this a fresh meal would merge into a rotting one and take its age.
/// The search is narrowed to matching stacks; if that cannot be done, a mismatched find is refused and the item
/// starts a new stack, which is what the game did before the limit was raised. While a hooked add runs with
/// Freshness/MixedStacks on, any freshness may match, and MixedMerges sets the stack's freshness after. Static because
/// Harmony patches are.
/// </summary>
internal static class StackGuard
{
    private const float SecondsPerHour = 3600f;
    private const int MaxLoggedDecisions = 10;

    /// <summary>Set by the limit writer on each sweep.</summary>
    internal static IReadOnlySet<int> NewlyStackable = new HashSet<int>();

    /// <summary>
    /// Items the game never stacks. The station rule handles their stacks whatever the limits are now; set by
    /// the limit writer on each sweep.
    /// </summary>
    internal static IReadOnlySet<int> GameSingles = new HashSet<int>();

    /// <summary>
    /// Items whose kind never spoils, in any category, which join a stack whatever their freshness and whether or not
    /// they were found on the map; set by the limit writer on each sweep.
    /// </summary>
    internal static IReadOnlySet<int> NeverSpoils = new HashSet<int>();

    /// <summary>
    /// Items whose limit is raised only so the stacks there are get used by the unit, and which start no bigger stack;
    /// set by the limit writer on each sweep.
    /// </summary>
    internal static IReadOnlySet<int> NoJoins = new HashSet<int>();

    /// <summary>How high a stack of the item may be built, given the limit in the game's table.</summary>
    internal static int JoinLimit(int itemConfigId, int tableLimit) => NoJoins.Contains(itemConfigId) ? 1 : tableLimit;

    /// <summary>The item being added, for adds that give the game its values instead of an item to copy.</summary>
    [ThreadStatic] private static Freshness? _adding;

    /// <summary>True while the search runs a second time for the other map flag; its check is already narrowed.</summary>
    [ThreadStatic] private static bool _isSearchingOtherMapFlag;

    private static Action<string> _log = _ => { };
    private static Action<string> _logFileOnly = _ => { };
    private static PatchKit? _hooks;
    private static bool _canNarrowSearch = true;
    private static int _decisionsLogged;

    /// <summary>True when the stack search is guarded; without it no new item may become stackable.</summary>
    public static bool Apply(PatchKit hooks, Action<string> log, Action<string> logFileOnly)
    {
        _hooks = hooks;
        _log = log;
        _logFileOnly = logFileOnly;

        var isGuarded = Patch(hooks, "the stack search", nameof(ItemManager.FindStackableItem), null, nameof(OnlyMatchingFreshness), nameof(RefuseOtherFreshness));

        if (!isGuarded)
        {
            log("could not guard the stack search, so items the game never stacked keep a limit of 1");

            return false;
        }

        // Without these an add's freshness is unknown, and unknown always starts a new stack: safe, just less stacking.
        hooks.PatchScope(typeof(StackGuard), typeof(ItemManager), nameof(ItemManager.TryAddItemToBag), "adding to a bag", nameof(RememberAdd), nameof(ForgetAdd));
        PatchAddItem(hooks, "adding an item", hasUses: true, nameof(RememberAdd));
        PatchAddItem(hooks, "adding a plain item", hasUses: false, nameof(RememberPlainAdd));
        log("items that are newly stackable only join stacks of the same freshness and uses");

        return true;
    }

    private static bool Patch(PatchKit hooks, string what, string method, Type[]? parameters, string prefix, string postfix) =>
        hooks.Patch(typeof(StackGuard), typeof(ItemManager), method, parameters, prefix: prefix, postfix: postfix, consequence: what);

    /// <summary>
    /// The game has two AddItem overloads, told apart by whether they take a use count. Unless exactly one matches,
    /// the hook is left out and logged as a failure.
    /// </summary>
    private static void PatchAddItem(PatchKit hooks, string what, bool hasUses, string prefix)
    {
        var overloads = AccessTools.GetDeclaredMethods(typeof(ItemManager))
            .Where(method => method.Name == nameof(ItemManager.AddItem) && method.GetParameters().Any(p => p.Name == "useTimes") == hasUses)
            .ToArray();

        hooks.Patch(overloads.Length == 1 ? overloads[0] : null, $"{nameof(ItemManager)}.{nameof(ItemManager.AddItem)}", typeof(StackGuard),
            prefix: prefix, finalizer: nameof(ForgetAdd), consequence: what);
    }

    private static void RememberAdd(int startTime, int timeLeft, int useTimes, float timeScale, int maxUseTimes, out Freshness? __state)
    {
        __state = _adding;
        _adding = new Freshness(startTime, timeLeft, 0f, timeScale, useTimes, maxUseTimes);
    }

    private static void RememberPlainAdd(int startTime, int timeLeft, out Freshness? __state)
    {
        __state = _adding;
        _adding = new Freshness(startTime, timeLeft, 0f, 1f, 0, 0);
    }

    /// <summary>A finalizer, so an add that throws doesn't leave its freshness behind for the next one.</summary>
    private static void ForgetAdd(Freshness? __state) => _adding = __state;

    /// <summary>What one search looks for: the item being added, the clock, and whether it may mix freshness.</summary>
    internal sealed record Search(Freshness? Incoming, float? Now, FreshnessMix Mix);

    private static void OnlyMatchingFreshness(int itemConfigId, ref ItemPredicate? extraPredicate, out Search? __state)
    {
        __state = null;

        if (_isSearchingOtherMapFlag || !NewlyStackable.Contains(itemConfigId)) return;

        try
        {
            var gameCheck = extraPredicate;
            var search = new Search(Incoming(gameCheck), NowHours(), NeverSpoils.Contains(itemConfigId) ? FreshnessMix.Off : MixedMerges.ForSearch());

            __state = search;

            if (!_canNarrowSearch) return;

            extraPredicate = DelegateSupport.ConvertDelegate<ItemPredicate>(
                new Func<ItemData, bool>(stack => CanJoin(itemConfigId, gameCheck, search, stack)));
        }
        catch (Exception ex)
        {
            _canNarrowSearch = false;
            _log("could not narrow the stack search, mismatched stacks are refused instead: " + ex.Message);
        }
    }

    private static void RefuseOtherFreshness(ItemManager __instance, long ownerId, int itemConfigId, ItemPredicate? extraPredicate, bool polluted, bool isMapPreset, int animalState, bool soaked, ref ItemData? __result,
        Search? __state)
    {
        if (NoJoins.Contains(itemConfigId))
        {
            __result = null;

            return;
        }

        if (!NewlyStackable.Contains(itemConfigId)) return;

        RefuseMismatch(itemConfigId, __state ?? new Search(Incoming(extraPredicate), NowHours(), FreshnessMix.Off), ref __result);

        var mix = __state?.Mix ?? FreshnessMix.Off;

        if (__result == null && MixedStacks.IgnoresMapFlag(isNewlyStackable: true, NeverSpoils.Contains(itemConfigId), mix))
        {
            __result = SearchOtherMapFlag(__instance, ownerId, itemConfigId, extraPredicate, polluted, isMapPreset, animalState, soaked);
        }

        if (__state is { Mix: not FreshnessMix.Off, Incoming: { } incoming, Now: { } now }) NoteMixing(incoming, now, __state.Mix, ref __result);
    }

    /// <summary>Only does anything once narrowing the search has failed; until then every find already matches.</summary>
    private static void RefuseMismatch(int itemConfigId, Search search, ref ItemData? found)
    {
        if (_canNarrowSearch || found == null) return;

        try
        {
            if (!Matches(itemConfigId, search, found)) found = null;
        }
        catch (Exception ex)
        {
            Fail("refusing a stack", ex);
            found = null;
        }
    }

    /// <summary>A stack found for an add that may mix is noted, so its freshness can be combined once the add ends.</summary>
    private static void NoteMixing(Freshness incoming, float now, FreshnessMix mix, ref ItemData? found)
    {
        if (found is not { } stack) return;

        try
        {
            if (!MixedMerges.Note(stack, incoming, now, mix)) found = null;
        }
        catch (Exception ex)
        {
            _hooks?.Fail("noting a stack of different freshness, so it does not mix", ex);

            // Unnoted, a stack only food of the same freshness may join is safe; any other would take the add's age.
            if (!StackIdentity.CanShareStack(incoming, Read(stack), now)) found = null;
        }
    }

    /// <summary>
    /// The game keeps items the map came with apart from the rest only because they can spoil at their own rate. An
    /// item that never spoils loses nothing by joining either, and food that may mix gets its freshness worked out
    /// again, so when no stack matched, the search runs again for stacks with the other flag. Same check as the first
    /// search, already narrowed to the stacks the item may join.
    /// </summary>
    private static ItemData? SearchOtherMapFlag(ItemManager items, long ownerId, int itemConfigId, ItemPredicate? extraPredicate, bool polluted, bool isMapPreset, int animalState, bool soaked)
    {
        if (_isSearchingOtherMapFlag) return null;

        _isSearchingOtherMapFlag = true;

        try
        {
            return items.FindStackableItem(ownerId, itemConfigId, extraPredicate, polluted, !isMapPreset, animalState, soaked);
        }
        catch (Exception ex)
        {
            Fail("searching stacks found on the map", ex);

            return null;
        }
        finally
        {
            _isSearchingOtherMapFlag = false;
        }
    }

    /// <summary>Called by the game for each candidate stack; an escaping exception would reach native code.</summary>
    private static bool CanJoin(int itemConfigId, ItemPredicate? gameCheck, Search search, ItemData stack)
    {
        try
        {
            return (gameCheck == null || gameCheck.Invoke(stack)) && Matches(itemConfigId, search, stack);
        }
        catch (Exception ex)
        {
            Fail("checking a stack", ex);

            return false;
        }
    }

    private static bool Matches(int itemConfigId, Search search, ItemData stack)
    {
        var isMatch = StackIdentity.CanJoin(search.Incoming, Read(stack), search.Now, NeverSpoils.Contains(itemConfigId), search.Mix);

        if (_decisionsLogged < MaxLoggedDecisions)
        {
            _decisionsLogged++;
            _logFileOnly($"item {itemConfigId}: {(isMatch ? "joins" : "does not join")} a stack (incoming {Describe(search.Incoming)}, stack {Describe(Read(stack))}, now {search.Now?.ToString("0.0") ?? "unknown"}h, mixing {search.Mix})");
        }

        return isMatch;
    }

    /// <summary>
    /// Moving an item hands the game a check that closes over the item itself (moving a whole bag, moving one item, asking whether a bag has room for one item or several, cutting a stack); any
    /// other add was remembered from its arguments.
    /// </summary>
    private static Freshness? Incoming(ItemPredicate? gameCheck)
    {
        var closure = gameCheck?.Target;
        var moving = closure?.TryCast<ItemManager.__c__DisplayClass104_0>()?.item
                     ?? closure?.TryCast<ItemManager.__c__DisplayClass97_0>()?.item
                     ?? closure?.TryCast<ItemManager.__c__DisplayClass151_1>()?.target
                     ?? closure?.TryCast<ItemManager.__c__DisplayClass161_0>()?.item
                     ?? closure?.TryCast<ItemManager.__c__DisplayClass472_0>()?.src;

        return moving != null ? Read(moving) : _adding;
    }

    internal static float? NowHours()
    {
        var time = GameSingleton.Existing<BattleLogicWorld>()?._GameTimeManager;

        return time == null ? null : time.GetTotalSeconds() / SecondsPerHour;
    }

    internal static Freshness Read(ItemData item) =>
        new(item.StartTime, item.TimeLeft, item.TimeLeftFrac, item.TimeScale, item.UseTimes, item.MaxUseTimes);

    private static string Describe(Freshness? item) =>
        item is { } f ? $"expires {f.ExpiresAt:0.0}h x{f.TimeScale:0.##}, uses {f.UseTimes}/{f.MaxUseTimes}" : "unknown";

    private static void Fail(string what, Exception ex) => _hooks?.Fail($"{what}, the item starts a new stack", ex);
}
