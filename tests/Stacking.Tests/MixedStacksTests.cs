using System.Linq;
using Stacking.Core;
using Xunit;

namespace Stacking.Tests;

public class MixedStacksTests
{
    private const float Now = 120f;

    /// <summary>Food with <paramref name="hoursLeft"/> clock hours left from now, at the given speed of decay.</summary>
    private static Freshness Food(int hoursLeft, float scale = 1f, int uses = 1, int maxUses = 1) =>
        new((int)Now, hoursLeft, 0f, scale, uses, maxUses);

    private static double ShelfOf(Freshness? written, float now = Now) => MixedStacks.ShelfHours(Assert.NotNull(written), now);

    [Theory]
    [InlineData(FreshnessMix.Longest, 60)]
    [InlineData(FreshnessMix.Average, 15)]
    [InlineData(FreshnessMix.Shortest, 10)]
    public void Each_choice_gives_the_whole_stack_its_time_left(FreshnessMix mix, double expected)
    {
        // 18 items with 10 hours left, joined by 2 with 60 hours left.
        var written = MixedStacks.Combined(mix, Food(10), 18, Food(60), 2, Food(10), Now);

        Assert.Equal(expected, ShelfOf(written), 3);
    }

    [Fact]
    public void Average_counts_every_item_on_both_sides()
    {
        Assert.Equal(15.0, MixedStacks.CombinedShelfHours(FreshnessMix.Average, 10, 18, 60, 2));
        Assert.Equal(35.0, MixedStacks.CombinedShelfHours(FreshnessMix.Average, 10, 1, 60, 1));
    }

    [Fact]
    public void Off_combines_nothing()
    {
        Assert.Null(MixedStacks.CombinedShelfHours(FreshnessMix.Off, 10, 18, 60, 2));
        Assert.Null(MixedStacks.Combined(FreshnessMix.Off, Food(10), 18, Food(60), 2, Food(10), Now));
    }

    [Fact]
    public void A_fridge_stack_and_a_bag_item_compare_by_shelf_hours_and_the_result_is_written_for_the_fridge()
    {
        // The fridge spoils at half speed: 56 clock hours there is 28 hours of shelf life.
        var fridge = Food(56, scale: 0.5f);
        var bag = Food(60);

        var written = Assert.NotNull(MixedStacks.Combined(FreshnessMix.Longest, fridge, 4, bag, 1, fridge, Now));

        Assert.Equal(0.5f, written.TimeScale);
        Assert.Equal(120, written.TimeLeft);
        Assert.Equal(60.0, MixedStacks.ShelfHours(written, Now), 3);
    }

    [Theory]
    [InlineData(90)]
    [InlineData(360)]
    [InlineData(3650)]
    public void Long_lasting_food_still_mixes_at_the_slowest_speed_the_game_allows(int lifeDays)
    {
        // The game never sets a speed of decay below 0.002, so its longest food lasts 43.8 million clock hours there.
        const float Slowest = 0.002f;
        var fresh = Food((int)(lifeDays * 24 / 0.002), Slowest);
        var old = Food((int)(lifeDays * 12 / 0.002), Slowest);

        var written = MixedStacks.Combined(FreshnessMix.Average, old, 1, fresh, 1, old, Now);

        Assert.Equal(lifeDays * 18, ShelfOf(written), 0);
    }

    [Fact]
    public void The_fraction_of_an_hour_is_written_too()
    {
        // At 120.25 a stack at half speed needs 29.5 clock hours for 14.75 shelf hours: the clock starts at 120 and runs 29.75.
        var written = Assert.NotNull(MixedStacks.Written(Food(1, scale: 0.5f), 14.75, 120.25f));

        Assert.Equal(120, written.StartTime);
        Assert.Equal(29, written.TimeLeft);
        Assert.Equal(0.75f, written.TimeLeftFrac, 4);
        Assert.Equal(14.75, MixedStacks.ShelfHours(written, 120.25f), 3);
    }

    [Fact]
    public void Less_than_an_hour_left_never_writes_a_time_left_of_zero_which_reads_as_never_spoiling()
    {
        var written = Assert.NotNull(MixedStacks.Written(Food(1), 0.2, 120.1f));

        Assert.True(written.Spoils);
        Assert.Equal(0.2, MixedStacks.ShelfHours(written, 120.1f), 3);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    public void A_stack_that_does_not_age_has_no_shelf_hours_so_it_keeps_the_strict_rule(float scale)
    {
        var stopped = Food(30, scale: scale);

        Assert.False(MixedStacks.CanMix(Food(60), stopped, Now));
        Assert.False(MixedStacks.CanMix(stopped, Food(60), Now));
        Assert.Null(MixedStacks.Written(stopped, 10, Now));
        Assert.Equal((false, (Freshness?)null), MixedStacks.Join(FreshnessMix.Longest, stopped, 5, Food(60), 1, Now));
    }

    [Fact]
    public void Unknown_freshness_or_an_unknown_clock_never_joins()
    {
        Assert.False(StackIdentity.CanJoin(null, Food(10), Now, neverSpoils: false, FreshnessMix.Longest));
        Assert.False(StackIdentity.CanJoin(Food(60), Food(10), null, neverSpoils: false, FreshnessMix.Longest));
    }

    [Fact]
    public void Items_holding_different_uses_never_mix()
    {
        var twoLeft = Food(60, uses: 2, maxUses: 3);
        var threeLeft = Food(10, uses: 3, maxUses: 3);

        Assert.False(MixedStacks.CanMix(twoLeft, threeLeft, Now));
        Assert.False(StackIdentity.CanJoin(twoLeft, threeLeft, Now, neverSpoils: false, FreshnessMix.Longest));
        Assert.Equal((false, (Freshness?)null), MixedStacks.Join(FreshnessMix.Average, threeLeft, 5, twoLeft, 1, Now));
    }

    [Fact]
    public void Food_that_spoils_never_mixes_with_food_that_does_not()
    {
        var neverSpoils = Food(0);

        Assert.False(MixedStacks.CanMix(Food(10), neverSpoils, Now));
        Assert.False(MixedStacks.CanMix(neverSpoils, Food(10), Now));
        Assert.False(StackIdentity.CanJoin(Food(10), neverSpoils, Now, neverSpoils: false, FreshnessMix.Longest));
    }

    [Fact]
    public void Food_that_already_ran_out_does_not_mix()
    {
        var ranOut = new Freshness(50, 48, 0f, 1f, 1, 1);

        Assert.False(MixedStacks.CanMix(Food(10), ranOut, Now));
        Assert.False(MixedStacks.CanMix(ranOut, Food(10), Now));
    }

    [Fact]
    public void An_item_that_never_spoils_keeps_today_s_rule_whatever_the_setting()
    {
        var pickedLater = new Freshness(90, 0, 0f, 1f, 1, 1);
        var pickedEarlier = new Freshness(10, 0, 0f, 1f, 1, 1);

        foreach (var mix in new[] { FreshnessMix.Off, FreshnessMix.Longest, FreshnessMix.Average, FreshnessMix.Shortest })
        {
            Assert.True(StackIdentity.CanJoin(pickedLater, pickedEarlier, Now, neverSpoils: true, mix));
            Assert.True(StackIdentity.CanJoin(null, pickedEarlier, null, neverSpoils: true, mix));
        }
    }

    [Fact]
    public void Off_matches_the_strict_rule_for_every_pair()
    {
        var items = new[] { Food(10), Food(60), Food(10, scale: 0.5f), Food(20, scale: 0.5f), Food(0), Food(10, uses: 2, maxUses: 3), Food(10, scale: 0f) };

        foreach (var (incoming, stack) in items.SelectMany(a => items.Select(b => (a, b))))
        {
            Assert.Equal(StackIdentity.CanShareStack(incoming, stack, Now), StackIdentity.CanJoin(incoming, stack, Now, neverSpoils: false));
            Assert.Equal(StackIdentity.CanShareStack(incoming, stack, Now), StackIdentity.CanJoin(incoming, stack, Now, neverSpoils: false, FreshnessMix.Off));
            Assert.Equal((StackIdentity.CanShareStack(incoming, stack, Now), (Freshness?)null), MixedStacks.Join(FreshnessMix.Off, stack, 5, incoming, 1, Now));
        }
    }

    [Fact]
    public void With_mixing_on_food_of_any_freshness_may_join()
    {
        Assert.False(StackIdentity.CanJoin(Food(60), Food(10), Now, neverSpoils: false));
        Assert.True(StackIdentity.CanJoin(Food(60), Food(10), Now, neverSpoils: false, FreshnessMix.Shortest));
    }

    [Fact]
    public void A_join_the_mod_makes_writes_the_combined_freshness()
    {
        var (canJoin, write) = MixedStacks.Join(FreshnessMix.Average, Food(10), 18, Food(60), 2, Now);

        Assert.True(canJoin);
        Assert.Equal(15.0, ShelfOf(write), 3);
    }

    [Fact]
    public void Two_stacks_filled_by_one_add_each_count_only_the_units_they_got()
    {
        var ledger = new MixLedger();
        var added = Food(60);

        Assert.True(ledger.Add(new MixedJoin(1, Food(10), 18, added, FreshnessMix.Average, Now)));
        Assert.True(ledger.Add(new MixedJoin(2, Food(30), 5, added, FreshnessMix.Average, Now)));

        // The add puts 2 in the first stack and 3 in the second; the game has written the added item's values on both.
        var settled = ledger.TakeAll().ToDictionary(join => join.StackId, join => join.Settle(added, join.StackId == 1 ? 20 : 8));

        Assert.Equal(15.0, ShelfOf(settled[1]), 3);
        Assert.Equal(41.25, ShelfOf(settled[2]), 3);
        Assert.Equal(0, ledger.Count);
    }

    [Fact]
    public void A_stack_the_search_found_but_the_add_did_not_fill_is_left_as_it_was()
    {
        var join = new MixedJoin(1, Food(10), 18, Food(60), FreshnessMix.Longest, Now);

        Assert.Null(join.Settle(Food(10), 18));
    }

    [Fact]
    public void A_stack_found_again_is_taken_out_so_its_next_entry_counts_only_the_next_add()
    {
        var ledger = new MixLedger();
        var first = new MixedJoin(1, Food(10), 18, Food(60), FreshnessMix.Average, Now);

        ledger.Add(first);

        Assert.True(ledger.IsPending(1));
        Assert.False(ledger.Add(first with { CountBefore = 19 }));
        Assert.Equal(first, ledger.Take(1));
        Assert.False(ledger.IsPending(1));
        Assert.Null(ledger.Take(1));
    }

    [Fact]
    public void A_full_ledger_notes_no_more_stacks()
    {
        var ledger = new MixLedger();

        for (var id = 0; id < MixLedger.MostPending; id++) Assert.True(ledger.Add(new MixedJoin(id, Food(10), 1, Food(60), FreshnessMix.Longest, Now)));

        Assert.True(ledger.IsFull);
        Assert.False(ledger.Add(new MixedJoin(MixLedger.MostPending, Food(10), 1, Food(60), FreshnessMix.Longest, Now)));
    }

    [Theory]
    [InlineData("Longest", FreshnessMix.Longest)]
    [InlineData("average", FreshnessMix.Average)]
    [InlineData(" Shortest ", FreshnessMix.Shortest)]
    [InlineData("Off", FreshnessMix.Off)]
    [InlineData("Newest", FreshnessMix.Off)]
    [InlineData(null, FreshnessMix.Off)]
    public void The_setting_reads_as_off_unless_it_names_a_choice(string? value, FreshnessMix expected)
    {
        Assert.Equal(expected, MixedStacks.Parse(value));
    }

    [Fact]
    public void Every_choice_has_a_chinese_name()
    {
        Assert.All(MixedStacks.Choices, choice => Assert.Contains(MixedStacks.ChoiceTags, tag => tag.StartsWith($"ModManager.ChoiceZh={choice}=")));
    }
}
