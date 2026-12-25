using Stacking.Core;
using Xunit;

namespace Stacking.Tests;

/// <summary>
/// The player's rule: a stack never sits in a cooking or crafting station. Two eggs put in to cook take two slots,
/// because a station counts one stacked slot as one ingredient.
/// </summary>
public class StationRuleTests
{
    private static StationEntry Entry(bool isIntoStation = true, bool isWithinOneBag = false, int count = 5, bool isGameSingle = true, bool hasOwnWeight = false) =>
        StationRule.Entry(isIntoStation, isWithinOneBag, count, isGameSingle, hasOwnWeight);

    [Fact]
    public void A_stack_moved_into_a_station_puts_in_one_unit()
    {
        Assert.Equal(StationEntry.OneUnit, Entry());
    }

    [Fact]
    public void A_single_item_moves_into_a_station_as_the_game_moves_it()
    {
        Assert.Equal(StationEntry.Default, Entry(count: 1));
    }

    [Fact]
    public void Rearranging_inside_a_station_is_the_game_s_own_move()
    {
        Assert.Equal(StationEntry.Default, Entry(isWithinOneBag: true));
    }

    [Fact]
    public void An_item_the_game_already_stacks_goes_in_whole_as_the_game_s_stations_expect()
    {
        Assert.Equal(StationEntry.Default, Entry(isGameSingle: false));
    }

    [Fact]
    public void An_item_carrying_its_own_weight_is_never_a_stack_so_it_moves_as_the_game_moves_it()
    {
        Assert.Equal(StationEntry.Default, Entry(hasOwnWeight: true));
    }

    [Fact]
    public void A_stack_moved_anywhere_but_a_station_moves_whole()
    {
        Assert.Equal(StationEntry.Default, Entry(isIntoStation: false));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Nothing_joins_a_stack_a_running_craft_will_use_up(bool isNewlyStackable)
    {
        Assert.True(StationRule.StartsOwnSlot(isStackBeingCrafted: true, isNewlyStackable, isStation: () => false));
    }

    [Fact]
    public void An_item_only_the_mod_stacks_starts_its_own_slot_in_a_station()
    {
        Assert.True(StationRule.StartsOwnSlot(isStackBeingCrafted: false, isNewlyStackable: true, isStation: () => true));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Any_other_item_may_join_the_stack_the_game_picked(bool isNewlyStackable, bool isStation)
    {
        Assert.False(StationRule.StartsOwnSlot(isStackBeingCrafted: false, isNewlyStackable, () => isStation));
    }

    [Fact]
    public void A_stack_a_whole_bag_move_left_in_a_station_sends_all_but_one_back()
    {
        Assert.Equal(4, StationRule.UnitsToSendBack(5, isGameSingle: true, hasOwnWeight: false));
    }

    [Theory]
    [InlineData(1, true, false)]
    [InlineData(5, false, false)]
    [InlineData(5, true, true)]
    public void A_whole_bag_move_leaves_singles_and_the_game_s_own_stacks_where_they_landed(int count, bool isGameSingle, bool hasOwnWeight)
    {
        Assert.Equal(0, StationRule.UnitsToSendBack(count, isGameSingle, hasOwnWeight));
    }

    private static StationEntry ClickEntry(bool isIntoFeeder = true, bool isWithinOneBag = false, int count = 51, bool hasOwnWeight = false) =>
        StationRule.ClickEntry(isIntoFeeder, isWithinOneBag, count, hasOwnWeight);

    [Fact]
    public void A_click_on_a_rack_stack_feeds_the_shredder_one_unit_even_of_an_item_the_game_stacks_itself()
    {
        Assert.Equal(StationEntry.OneUnit, ClickEntry());
    }

    [Fact]
    public void A_click_moving_a_stack_anywhere_but_a_feeding_container_moves_it_whole()
    {
        Assert.Equal(StationEntry.Default, ClickEntry(isIntoFeeder: false));
    }

    [Theory]
    [InlineData(1, false, false)]
    [InlineData(5, true, false)]
    [InlineData(5, false, true)]
    public void A_click_on_a_single_a_move_inside_the_feeder_or_a_weighed_item_is_the_game_s_own(int count, bool isWithinOneBag, bool hasOwnWeight)
    {
        Assert.Equal(StationEntry.Default, ClickEntry(isWithinOneBag: isWithinOneBag, count: count, hasOwnWeight: hasOwnWeight));
    }

    /// <summary>A stack of robot modules, game carts or items in the compressor was used up by one use.</summary>
    [Theory]
    [InlineData(true, 5, true)]
    [InlineData(true, 2, true)]
    [InlineData(true, 1, false)]
    [InlineData(false, 5, false)]
    public void Using_one_of_a_stack_the_game_never_makes_keeps_the_rest(bool isGameSingle, int count, bool keepsRest)
    {
        Assert.Equal(keepsRest, StationRule.KeepsRest(isGameSingle, count));
    }
}
