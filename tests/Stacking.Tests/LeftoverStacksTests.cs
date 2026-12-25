using Stacking.Core;
using Xunit;

namespace Stacking.Tests;

/// <summary>
/// Stacks the player's limits no longer allow: made while a limit was higher, or left when a stack of food spoiled into
/// something with a limit of 1. At a limit of 1 the game takes a use from the whole stack, so it never runs out.
/// </summary>
public class LeftoverStacksTests
{
    private const int ScrapMetal = 20004;
    private const int Material = 9;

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

    private const int Bread = 2001;
    private const int Compost = 15501;
    private const int RottenMeat = 30052;
    private const int Food = 1;
    private const int Fertilizer = 11;

    private static StackPlan Plan(ItemRow[] rows, Dictionary<int, int> wanted, params int[] leftovers) =>
        StackLimits.Plan(rows, wanted, canGuardFreshness: true, leftovers.ToHashSet());

    [Fact]
    public void A_leftover_stack_is_used_by_the_unit_and_never_grows()
    {
        var plan = Plan([new ItemRow(Bread, Food, 1, 1)], [], Bread);

        Assert.Equal(2, plan.Limits[Bread]);
        Assert.Contains(Bread, plan.NoJoins);
        Assert.DoesNotContain(Bread, plan.NewlyStackable);
    }

    [Fact]
    public void An_item_with_no_stack_left_goes_back_to_the_games_limit()
    {
        var plan = Plan([new ItemRow(Bread, Food, 1, 1)], []);

        Assert.Empty(plan.Limits);
        Assert.Empty(plan.NoJoins);
    }

    [Fact]
    public void A_held_stack_still_allowed_by_its_limit_is_no_leftover()
    {
        var plan = Plan([new ItemRow(Bread, Food, 1, 1)], new() { [Food] = 50 }, Bread);

        Assert.Equal(50, plan.Limits[Bread]);
        Assert.Empty(plan.NoJoins);
    }

    [Fact]
    public void An_item_with_several_uses_keeps_its_limit_even_when_a_stack_is_held()
    {
        var plan = Plan([new ItemRow(Bread, Food, 1, Uses: 5)], [], Bread);

        Assert.Empty(plan.Limits);
    }

    [Fact]
    public void What_a_stack_rots_into_can_hold_that_stack_but_joins_nothing()
    {
        var plan = Plan([new ItemRow(Bread, Food, 1, 1, RotsInto: [Compost]), new ItemRow(Compost, Fertilizer, 1, 0)], new() { [Food] = 100 });

        Assert.Equal(100, plan.Limits[Compost]);
        Assert.Contains(Compost, plan.NoJoins);
    }

    [Fact]
    public void What_a_stack_rots_into_keeps_the_players_own_limit()
    {
        var plan = Plan([new ItemRow(Bread, Food, 1, 1, RotsInto: [Compost]), new ItemRow(Compost, Fertilizer, 1, 0)], new() { [Food] = 100, [Fertilizer] = 20 });

        Assert.Equal(20, plan.Limits[Compost]);
        Assert.Empty(plan.NoJoins);
    }

    [Fact]
    public void Every_fertilizer_a_compost_bin_makes_can_hold_the_stack_that_spoiled_in_it()
    {
        const int betterCompost = 15502;

        var rows = new[] { new ItemRow(Bread, Food, 1, 1, RotsInto: [Compost]), new ItemRow(Compost, Fertilizer, 1, 0), new ItemRow(betterCompost, Fertilizer, 1, 0) };
        var plan = StackLimits.Plan(rows, new Dictionary<int, int> { [Food] = 100 }, canGuardFreshness: true, compostProducts: [Compost, betterCompost]);

        Assert.Equal(100, plan.Limits[betterCompost]);
        Assert.Contains(betterCompost, plan.NoJoins);
    }

    [Fact]
    public void Items_that_never_spoil_leave_the_compost_products_alone()
    {
        var rows = new[] { new ItemRow(ScrapMetal, Material, 1, 0), new ItemRow(Compost, Fertilizer, 1, 0) };
        var plan = StackLimits.Plan(rows, new Dictionary<int, int> { [Material] = 100 }, canGuardFreshness: true, compostProducts: [Compost]);

        Assert.False(plan.Limits.ContainsKey(Compost));
    }

    [Theory]
    [InlineData("7;8;9", new[] { 7, 8, 9 })]
    [InlineData(null, new[] { 15501, 15502, 15503 })]
    [InlineData("", new[] { 15501, 15502, 15503 })]
    [InlineData("7;x;9", new[] { 15501, 15502, 15503 })]
    public void The_compost_products_come_from_the_games_setting_or_its_built_in_list(string? setting, int[] expected)
    {
        Assert.Equal(expected, StackLimits.CompostProducts(setting));
    }

    [Fact]
    public void Something_that_rots_twice_raises_both_products()
    {
        // The compost comes first, so one pass over the rows is not enough.
        var plan = Plan([new ItemRow(Compost, Fertilizer, 1, 0), new ItemRow(RottenMeat, 3, 1, 1, RotsInto: [Compost]), new ItemRow(Bread, Food, 1, 1, RotsInto: [RottenMeat])],
            new() { [Food] = 100 });

        Assert.Equal(100, plan.Limits[RottenMeat]);
        Assert.Equal(100, plan.Limits[Compost]);
    }

    [Fact]
    public void Food_that_rots_into_something_with_several_uses_is_not_raised()
    {
        var plan = Plan([new ItemRow(Bread, Food, 1, 1, RotsInto: [RottenMeat]), new ItemRow(RottenMeat, Food, 1, Uses: 3)], new() { [Food] = 100 });

        Assert.Empty(plan.Limits);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(50, false)]
    public void A_loaded_stack_needs_the_limits_written_again_only_when_its_limit_is_1(int limit, bool isLeftover)
    {
        Assert.Equal(isLeftover, StackLimits.HasLeftovers([Bread], new HashSet<int> { Bread }, _ => limit));
    }

    [Fact]
    public void A_loaded_stack_of_an_item_the_game_stacks_itself_is_no_leftover()
    {
        Assert.False(StackLimits.HasLeftovers([Bread], new HashSet<int>(), _ => 1));
    }
}
