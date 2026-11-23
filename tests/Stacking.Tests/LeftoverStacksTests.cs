using Stacking.Core;
using Xunit;

namespace Stacking.Tests;

/// <summary>
/// A stack made while a limit was raised stays a stack when the limit goes back down. The game's fill only takes whole
/// items that fit what a recipe still needs, so a stack of 19 scrap metal never fills a need of 4. Those stacks still
/// need the bench's unit fill and the station rule, whatever the limits are now.
/// </summary>
public class LeftoverStacksTests
{
    private const int ScrapMetal = 20004;
    private const int Material = 9;
    private const long Rack = 50;

    private static readonly IReadOnlyDictionary<int, int> NoLimits = new Dictionary<int, int>();

    [Fact]
    public void A_stack_left_from_a_raised_limit_still_fills_a_recipe_one_unit_at_a_time()
    {
        var rows = new[] { new ItemRow(ScrapMetal, Material, StackLimit: 1, Uses: 0) };
        var plan = StackLimits.Plan(rows, NoLimits, canGuardFreshness: true);
        var singles = StackLimits.GameSingles(rows);
        var stack = new PickCandidate(7, Rack, ScrapMetal, 19, IsCut: StationRule.UnitsToSendBack(19, singles.Contains(ScrapMetal), hasOwnWeight: false) > 0);

        var fill = CraftingPick.Plan(new Dictionary<int, int> { [ScrapMetal] = 4 }, new[] { stack });

        Assert.Empty(plan.NewlyStackable);
        var filled = Assert.IsType<PickPlan.Filled>(fill);
        Assert.Equal(new[] { new UnitTake(7, Rack, 4) }, filled.Units);
    }

    [Fact]
    public void A_stack_left_from_a_raised_limit_goes_into_a_station_one_unit_at_a_time()
    {
        var singles = StackLimits.GameSingles(new[] { new ItemRow(ScrapMetal, Material, StackLimit: 1, Uses: 0) });

        Assert.Equal(StationEntry.OneUnit, StationRule.Entry(isIntoStation: true, isWithinOneBag: false, 19, singles.Contains(ScrapMetal), hasOwnWeight: false));
    }

    [Fact]
    public void Only_items_the_game_never_stacks_count_as_singles()
    {
        var singles = StackLimits.GameSingles(new[] { new ItemRow(1, Material, 1, 0), new ItemRow(2, Material, 0, 0), new ItemRow(3, Material, 10, 0) });

        Assert.Equal(new[] { 1, 2 }, singles.OrderBy(id => id));
    }
}
