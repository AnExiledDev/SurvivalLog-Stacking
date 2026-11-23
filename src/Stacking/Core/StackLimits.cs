using System;
using System.Collections.Generic;
using System.Linq;

namespace Stacking.Core;

/// <summary>
/// One item as the game's tables define it: its own stack limit, how many uses one item holds, its shelf life,
/// which is 0 or below for an item that never spoils, and whether a cooking recipe makes it.
/// </summary>
public readonly record struct ItemRow(int Id, int Category, int StackLimit, int Uses, int Life = 1, bool IsCooked = false, bool IsUsable = false);

/// <summary>The four dishes one cooking recipe can make, by how well the cook went; 0 where a tier makes nothing.</summary>
public readonly record struct RecipeOutputs(int Perfect, int Good, int Normal, int Fail);

/// <summary>The limit to write per item id, and which of those items the game never stacked before.</summary>
public sealed record StackPlan(IReadOnlyDictionary<int, int> Limits, IReadOnlySet<int> NewlyStackable);

public static class StackLimits
{
    public const int Highest = 999;

    /// <summary>Every category's default: 0 keeps the game's limit, so installing the mod changes no stack until the player sets one.</summary>
    public const int KeepGame = 0;

    public static int Clamp(int wanted) => Math.Clamp(wanted, 0, Highest);

    /// <summary>Every item a cook can make, as the game's codex collects them.</summary>
    public static IReadOnlySet<int> CookedItems(IEnumerable<RecipeOutputs> recipes) =>
        recipes.SelectMany(recipe => new[] { recipe.Perfect, recipe.Good, recipe.Normal, recipe.Fail }).Where(id => id > 0).ToHashSet();

    /// <summary>
    /// Items whose kind never spoils, in any category. Their freshness values still carry the hour they were picked up,
    /// which split one kind of item into a stack per pickup; with no shelf life to lose, only their uses keep them apart.
    /// </summary>
    public static IReadOnlySet<int> NeverSpoiling(IEnumerable<ItemRow> gameRows) =>
        gameRows.Where(row => row.Life <= 0).Select(row => row.Id).ToHashSet();

    /// <summary>
    /// Items the game never stacks, since its own limit for them is 1. Any stack of them was made by this mod, one left
    /// over after a limit was lowered included, so the bench's unit fill and the station rule handle all of them,
    /// whatever the limits are now.
    /// </summary>
    public static IReadOnlySet<int> GameSingles(IEnumerable<ItemRow> gameRows) =>
        gameRows.Where(row => row.StackLimit <= 1).Select(row => row.Id).ToHashSet();

    /// <summary>
    /// Raises each item to its category's limit. An item the game never stacked is only raised when the freshness
    /// guard is in place, because the game's stack search ignores freshness and would merge old food into new.
    /// </summary>
    public static StackPlan Plan(IEnumerable<ItemRow> gameRows, IReadOnlyDictionary<int, int> wantedByCategory, bool canGuardFreshness)
    {
        var limits = new Dictionary<int, int>();
        var newlyStackable = new HashSet<int>();

        foreach (var row in gameRows)
        {
            if (KeepsItsLimit(row) || !wantedByCategory.TryGetValue(row.Category, out var wanted) || wanted <= row.StackLimit) continue;

            var isNew = row.StackLimit <= 1;

            if (isNew && !canGuardFreshness) continue;

            limits[row.Id] = wanted;

            if (isNew) newlyStackable.Add(row.Id);
        }

        return new StackPlan(limits, newlyStackable);
    }

    /// <summary>
    /// The items the freshness guard watches while a new plan's limits are being written, a few at a time: those raised
    /// before and those about to be, so no item ever carries a raised limit the guard does not know about. The plan's
    /// own set replaces this once every limit is written.
    /// </summary>
    public static IReadOnlySet<int> GuardedWhileWriting(IReadOnlySet<int> guardedNow, IReadOnlySet<int> planned)
    {
        var guarded = new HashSet<int>(guardedNow);

        guarded.UnionWith(planned);

        return guarded;
    }

    /// <summary>
    /// The limit an item should carry now. One the plan does not raise goes back to the game's limit, so a category
    /// turned down or off during play gives its items the game's limit again.
    /// </summary>
    public static int LimitFor(StackPlan plan, ItemRow gameRow) =>
        plan.Limits.TryGetValue(gameRow.Id, out var limit) ? limit : gameRow.StackLimit;

    /// <summary>One line per category, so a player can see the game's limits before choosing theirs.</summary>
    public static IEnumerable<string> Describe(IEnumerable<ItemRow> gameRows, StackPlan plan, Func<int, string> categoryName)
    {
        foreach (var category in gameRows.GroupBy(row => row.Category).OrderBy(group => group.Key))
        {
            var lowest = category.Min(row => row.StackLimit);
            var highest = category.Max(row => row.StackLimit);
            var raised = category.Count(row => plan.Limits.ContainsKey(row.Id));
            var newlyStackable = category.Count(row => plan.NewlyStackable.Contains(row.Id));
            var keptForUses = category.Count(HasUses);
            var keptAsDishes = category.Count(row => row.IsCooked && !HasUses(row));
            var gameLimit = lowest == highest ? $"{lowest}" : $"{lowest}-{highest}";

            yield return $"{categoryName(category.Key)}: {category.Count()} items, game limit {gameLimit}, {raised} raised ({newlyStackable} newly stackable), {keptForUses} kept for having uses, {keptAsDishes} kept as cooked dishes";
        }
    }

    /// <summary>
    /// The game takes one use or serving at a time only while an item's limit is 1; above it, one use removes the whole
    /// item. A cooked dish holds as many servings as the cook split it into, whatever its table row says.
    /// </summary>
    private static bool KeepsItsLimit(ItemRow row) => HasUses(row) || row.IsCooked;

    /// <summary>
    /// A count above 1 is uses that run out; 0 and 1 are a single use. -1 marks a reusable item. One the player uses
    /// directly, such as a comb, dumbbells or dyes, keeps its limit, because above a limit of 1 the game removes one per
    /// use even from a reusable item. One that cannot be used directly, such as wire or iron rods, is only ever taken by
    /// the unit, so it stacks.
    /// </summary>
    private static bool HasUses(ItemRow row) => row.Uses > 1 || (row.Uses < 0 && row.IsUsable);
}
