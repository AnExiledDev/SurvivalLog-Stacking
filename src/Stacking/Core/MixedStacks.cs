using System;
using System.Collections.Generic;

namespace Stacking.Core;

// text-rules: this file holds the config description Plugin binds, which keeps both languages.

/// <summary>How a stack's freshness is set when food of a different freshness joins it.</summary>
public enum FreshnessMix
{
    /// <summary>Only food within an hour of the same freshness shares a stack.</summary>
    Off,

    /// <summary>The whole stack takes the longer time left.</summary>
    Longest,

    /// <summary>The whole stack takes the average time left, weighted by how many items each part had.</summary>
    Average,

    /// <summary>The whole stack takes the shorter time left.</summary>
    Shortest,
}

/// <summary>
/// The Freshness/MixedStacks setting: when items of different freshness may share a stack, and the freshness the
/// stack takes when they do. Time left is compared and combined as shelf hours, (expiry - now) times the speed of
/// decay where the item sits, so a fridge item and a bag item are on the same footing.
/// </summary>
public static class MixedStacks
{
    public const string Section = "Freshness";
    public const string Key = "MixedStacks";

    /// <summary>More shelf hours than this is a broken value, not food, and never mixes.</summary>
    public const double MostShelfHours = 1_000_000;

    /// <summary>
    /// The longest time left a mixed stack may have on the game's clock, which runs slower than shelf hours where food
    /// keeps well. The game's longest food (3650 days) at its slowest speed of decay (0.002) is 43.8 million hours.
    /// </summary>
    public const double MostClockHours = 100_000_000;

    public static readonly string[] Choices = { nameof(FreshnessMix.Off), nameof(FreshnessMix.Longest), nameof(FreshnessMix.Average), nameof(FreshnessMix.Shortest) };

    /// <summary>The Chinese names Mod Manager shows for the choices.</summary>
    public static readonly string[] ChoiceTags =
    {
        "ModManager.ChoiceZh=Off=关闭",
        "ModManager.ChoiceZh=Longest=最长",
        "ModManager.ChoiceZh=Average=平均",
        "ModManager.ChoiceZh=Shortest=最短",
    };

    public const string Description =
        "Lets food with different freshness share a stack. Off: only food within an hour of the same freshness shares a stack. Longest: when food joins a stack, the whole stack gets the longer time left of the two. Average: the whole stack gets the average time left, counting every item. Shortest: the whole stack gets the shorter time left. With Longest or Average, a stack never spoils if you keep adding fresh food to it. Meds and Rotten Meat Strips that spoil work the same way. This doesn't raise any stack limit, so set Food, Drug, Throwable or Global too. Turning it back to Off leaves stacks that already mixed as they are. Stacks already in your bag or a storage don't join by themselves: press Auto Organize there, or drag one onto the other. Default Off.\n"
        + "让剩余保质期不同的食物堆叠在一起。「关闭」：只有剩余保质期相差不到 1 小时的食物才会堆叠在一起。「最长」：食物加入堆叠时，整堆取两者中较长的剩余保质期。「平均」：整堆取平均剩余保质期，每一件都算在内。「最短」：整堆取两者中较短的剩余保质期。选「最长」或「平均」时，只要一直往堆里加新鲜食物，这堆食物就永远不会变质。会变质的药物和腐肉条也一样。这个设置不会提高堆叠上限，还需要设置 Food、Drug、Throwable 或 Global。改回「关闭」后，已经合在一起的堆叠保持原样。背包或储物空间里原有的堆叠不会自动合并：请在那里点击「一键整理」，或把一堆拖到另一堆上。默认「关闭」。";

    /// <summary>The setting's value; anything it does not know reads as Off.</summary>
    public static FreshnessMix Parse(string? value)
    {
        foreach (var mix in new[] { FreshnessMix.Longest, FreshnessMix.Average, FreshnessMix.Shortest })
        {
            if (string.Equals(value?.Trim(), mix.ToString(), StringComparison.OrdinalIgnoreCase)) return mix;
        }

        return FreshnessMix.Off;
    }

    /// <summary>
    /// Whether two items of any freshness may share a stack once mixing is on. Uses must match, both must spoil and
    /// have time left, and both must sit somewhere that ages them: an item with a speed of decay of 0 or less has no
    /// shelf hours to combine, so it keeps the strict rule. The result must also fit on the stack's clock.
    /// </summary>
    public static bool CanMix(Freshness incoming, Freshness stack, float nowHours) =>
        StackIdentity.HaveSameUses(incoming, stack) && HasShelfHours(incoming, nowHours) && HasShelfHours(stack, nowHours)
        && Math.Max(ShelfHours(incoming, nowHours), ShelfHours(stack, nowHours)) / stack.TimeScale <= MostClockHours;

    /// <summary>
    /// Whether an item the map came with may share a stack with one that was bought, found or made. The game keeps the
    /// two apart when they spoil, which leaves the food a home starts with out of every later stack. Food that may mix
    /// joins anyway, since the stack's freshness is worked out again.
    /// </summary>
    public static bool IgnoresMapFlag(bool isNewlyStackable, bool neverSpoils, FreshnessMix mix) =>
        neverSpoils || (isNewlyStackable && mix != FreshnessMix.Off);

    /// <summary>
    /// For a join the mod makes itself: whether <paramref name="units"/> of <paramref name="incoming"/> may join the
    /// stack, and the freshness to write on it when they do (null to leave it as it is, as the strict rule always
    /// does). A join the strict rule allows always goes ahead.
    /// </summary>
    public static (bool CanJoin, Freshness? Write) Join(FreshnessMix mix, Freshness stack, int stackUnits, Freshness incoming, int units, float nowHours)
    {
        var write = Combined(mix, stack, stackUnits, incoming, units, stack, nowHours);

        return (write != null || StackIdentity.CanShareStack(incoming, stack, nowHours), write);
    }

    /// <summary>
    /// The shelf hours the whole stack takes when <paramref name="addedUnits"/> items join
    /// <paramref name="stackUnits"/>, or null when there is nothing to combine.
    /// </summary>
    public static double? CombinedShelfHours(FreshnessMix mix, double stackHours, int stackUnits, double addedHours, int addedUnits)
    {
        if (stackUnits <= 0 || addedUnits <= 0) return null;

        return mix switch
        {
            FreshnessMix.Longest => Math.Max(stackHours, addedHours),
            FreshnessMix.Shortest => Math.Min(stackHours, addedHours),
            FreshnessMix.Average => (stackHours * stackUnits + addedHours * addedUnits) / ((double)stackUnits + addedUnits),
            _ => null,
        };
    }

    /// <summary>
    /// The stack's freshness after <paramref name="addedUnits"/> items of <paramref name="added"/> joined
    /// <paramref name="stackUnits"/> items of <paramref name="before"/>. Written for the speed of decay
    /// <paramref name="stackNow"/> has, keeping its uses; null when the two cannot mix or nothing joined.
    /// </summary>
    public static Freshness? Combined(FreshnessMix mix, Freshness before, int stackUnits, Freshness added, int addedUnits, Freshness stackNow, float nowHours)
    {
        if (mix == FreshnessMix.Off || !CanMix(added, before, nowHours)) return null;

        var hours = CombinedShelfHours(mix, ShelfHours(before, nowHours), stackUnits, ShelfHours(added, nowHours), addedUnits);

        return hours is { } shelf ? Written(stackNow, shelf, nowHours) : null;
    }

    /// <summary>
    /// The item with its clock set so it has <paramref name="shelfHours"/> left at its own speed of decay, the way
    /// the game writes a change of speed: the clock starts at the current whole hour and the fraction of an hour goes
    /// in TimeLeftFrac. Never writes a TimeLeft of 0, which the game reads as never spoiling. Null when the item's
    /// speed of decay is 0 or less or the hours are out of range.
    /// </summary>
    public static Freshness? Written(Freshness item, double shelfHours, float nowHours)
    {
        if (!(item.TimeScale > 0f) || !(shelfHours > 0) || shelfHours > MostShelfHours || float.IsNaN(nowHours) || float.IsInfinity(nowHours)) return null;

        var start = Math.Floor((double)nowHours);
        var exact = shelfHours / item.TimeScale + (nowHours - start);

        if (start < int.MinValue + 1 || start > int.MaxValue || exact >= int.MaxValue - start) return null;

        var whole = Math.Floor(exact);
        var fraction = (float)(exact - whole);

        // Rounding to a float can reach a whole hour.
        if (fraction >= 1f)
        {
            whole += 1;
            fraction = 0f;
        }

        // Less than an hour from the start of this hour: start an hour earlier, so the clock keeps a whole hour.
        if (whole < 1)
        {
            start -= 1;
            whole += 1;
        }

        return item with { StartTime = (int)start, TimeLeft = (int)whole, TimeLeftFrac = fraction };
    }

    /// <summary>Shelf hours left, as <see cref="StackIdentity"/> compares them, in double.</summary>
    public static double ShelfHours(Freshness item, float nowHours) => ((double)item.StartTime + item.TimeLeft + item.TimeLeftFrac - nowHours) * item.TimeScale;

    private static bool HasShelfHours(Freshness item, float nowHours)
    {
        if (!item.Spoils || !(item.TimeScale > 0f) || float.IsInfinity(item.TimeScale) || float.IsNaN(item.TimeLeftFrac)) return false;

        var hours = ShelfHours(item, nowHours);

        return hours > 0 && hours <= MostShelfHours;
    }
}

/// <summary>A stack an add found while mixing was on, as it was before the add put anything in.</summary>
public readonly record struct MixedJoin(long StackId, Freshness Before, int CountBefore, Freshness Added, FreshnessMix Mix, float NowHours)
{
    /// <summary>
    /// The freshness to write now that the stack holds <paramref name="countNow"/> items and reads
    /// <paramref name="stackNow"/>, or null when the add put nothing in or the two cannot mix. Only the units this add
    /// put in count.
    /// </summary>
    public Freshness? Settle(Freshness stackNow, int countNow) =>
        MixedStacks.Combined(Mix, Before, CountBefore, Added, countNow - CountBefore, stackNow, NowHours);
}

/// <summary>
/// The stacks the adds running on one thread found while mixing was on, waiting for the add to end. A stack found
/// again settles its earlier entry first, so each entry only counts the units of one add.
/// </summary>
public sealed class MixLedger
{
    /// <summary>One move tops up at most a few dozen stacks; past this, further finds don't mix.</summary>
    public const int MostPending = 64;

    private readonly List<MixedJoin> _pending = new();

    public int Count => _pending.Count;

    public bool IsFull => _pending.Count >= MostPending;

    public bool IsPending(long stackId) => _pending.Exists(join => join.StackId == stackId);

    /// <summary>The entry for the stack, taken out, or null when there is none.</summary>
    public MixedJoin? Take(long stackId)
    {
        var at = _pending.FindIndex(join => join.StackId == stackId);

        if (at < 0) return null;

        var join = _pending[at];

        _pending.RemoveAt(at);

        return join;
    }

    /// <summary>False when the ledger is full or already holds the stack.</summary>
    public bool Add(MixedJoin join)
    {
        if (IsFull || IsPending(join.StackId)) return false;

        _pending.Add(join);

        return true;
    }

    /// <summary>Every entry, in the order found, and the ledger emptied.</summary>
    public IReadOnlyList<MixedJoin> TakeAll()
    {
        var all = _pending.ToArray();

        _pending.Clear();

        return all;
    }
}
