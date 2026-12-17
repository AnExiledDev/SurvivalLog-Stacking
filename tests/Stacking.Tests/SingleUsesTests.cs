using System;
using System.Collections.Generic;
using System.Linq;
using Stacking.Core;
using Xunit;

namespace Stacking.Tests;

/// <summary>
/// The player's rule: a stack of bait or drink ingredients loses one item each time the game uses one, and the rest of
/// the stack stays as good as new. The game takes an item's one use before it takes the item, and never gives the next
/// item of the stack its use back, so without the mod a trap gets the end of a stack of bait for free forever, and the
/// bar counter stops seeing the rest of a stack of cola after one drink.
/// </summary>
public class SingleUsesTests
{
    private const int Cola = 2130;

    private sealed class Item
    {
        public int ConfigId = Cola;
        public int Count;
        public int Uses;
    }

    /// <summary>TrapManager.ConsumeOneBaitPortion as the game runs it.</summary>
    private static bool GameBaitUse(Item item)
    {
        if (item.Count <= 0) return false;
        if (item.Uses == -1) return true; // IsInfiniteUse: the trap gets it for free.

        item.Uses -= 1; // SetUseTimes(UseTimes - 1)
        if (item.Uses <= 0) item.Count -= 1; // CostItem(owner, id, 1), which leaves UseTimes as it is.

        return true;
    }

    /// <summary>ItemManager.ConsumeUseTimesByConfigId as the game runs it: RemoveItem(instanceId) takes one item.</summary>
    private static int GameTakeUses(List<Item> bag, int configId, int times)
    {
        var done = 0;
        foreach (var item in bag.Where(item => item.ConfigId == configId && item.Count > 0 && item.Uses != -1 && item.Uses > 0).ToList())
        {
            if (done >= times) break;

            var taken = Math.Min(item.Uses, times - done);
            item.Uses -= taken;
            done += taken;
            if (item.Uses <= 0) item.Count -= 1;
        }

        return done;
    }

    /// <summary>Furniture.CollectBartendStock: the uses left on each item in the counter.</summary>
    private static int BarStock(List<Item> bag, int configId) =>
        bag.Where(item => item.ConfigId == configId && item.Count > 0).Sum(item => item.Uses == -1 ? 99 : Math.Max(0, item.Uses));

    private static void Repair(Item item, int gameUses, bool isGameSingle = true)
    {
        if (item.Count > 0 && SingleUses.Repaired(isGameSingle, gameUses, item.Uses) is { } uses) item.Uses = uses;
    }

    /// <summary>The bait hook: put the use back before the game takes it, and on what is left after.</summary>
    private static bool BaitUse(Item item, int gameUses)
    {
        Repair(item, gameUses);
        var isUsed = GameBaitUse(item);
        Repair(item, gameUses);

        return isUsed;
    }

    /// <summary>One drink at the bar counter: the game takes the uses, then the hook puts them back on what is left.</summary>
    private static void MixDrink(List<Item> bar, int configId, int gameUses)
    {
        GameTakeUses(bar, configId, 1);
        foreach (var item in bar.Where(item => item.ConfigId == configId)) Repair(item, gameUses);
    }

    [Fact]
    public void A_stack_of_three_bait_feeds_a_trap_three_times_then_runs_out()
    {
        var bait = new Item { Count = 3, Uses = 1 };

        Assert.True(BaitUse(bait, gameUses: 1));
        Assert.Equal(2, bait.Count);
        Assert.True(BaitUse(bait, gameUses: 1));
        Assert.Equal(1, bait.Count);
        Assert.True(BaitUse(bait, gameUses: 1));
        Assert.Equal(0, bait.Count);
        Assert.False(BaitUse(bait, gameUses: 1));
    }

    [Fact]
    public void The_rest_of_a_bait_stack_keeps_its_use_so_the_trap_never_gets_it_for_free()
    {
        var bait = new Item { Count = 3, Uses = 1 };

        BaitUse(bait, gameUses: 1);
        BaitUse(bait, gameUses: 1);

        Assert.Equal(1, bait.Uses);
    }

    [Fact]
    public void Bait_the_game_lists_with_no_uses_is_used_up_one_item_at_a_time_too()
    {
        var bait = new Item { Count = 2, Uses = 0 };

        Assert.True(BaitUse(bait, gameUses: 0));
        Assert.Equal(1, bait.Count);
        Assert.Equal(0, bait.Uses);
        Assert.True(BaitUse(bait, gameUses: 0));
        Assert.Equal(0, bait.Count);
    }

    [Fact]
    public void Bait_an_earlier_version_left_never_running_out_is_used_up_by_one_use()
    {
        var bait = new Item { Count = 1, Uses = -1 };

        Assert.True(BaitUse(bait, gameUses: 1));
        Assert.Equal(0, bait.Count);
    }

    [Fact]
    public void Every_drink_takes_one_cola_from_a_stack_and_the_rest_still_count()
    {
        var bar = new List<Item> { new() { Count = 5, Uses = 1 } };

        MixDrink(bar, Cola, gameUses: 1);

        Assert.Equal(4, bar[0].Count);
        Assert.Equal(1, BarStock(bar, Cola));
    }

    [Fact]
    public void A_stack_of_five_colas_makes_five_drinks()
    {
        var bar = new List<Item> { new() { Count = 5, Uses = 1 } };
        var drinks = 0;

        while (BarStock(bar, Cola) > 0 && drinks < 10)
        {
            MixDrink(bar, Cola, gameUses: 1);
            drinks++;
        }

        Assert.Equal(5, drinks);
        Assert.Equal(0, bar[0].Count);
    }

    [Fact]
    public void A_stack_an_earlier_version_left_with_no_use_gets_its_use_back()
    {
        Assert.Equal(1, SingleUses.Repaired(isGameSingle: true, gameUses: 1, uses: 0));
        Assert.Equal(1, SingleUses.Repaired(isGameSingle: true, gameUses: 1, uses: -1));
        Assert.Equal(0, SingleUses.Repaired(isGameSingle: true, gameUses: 0, uses: -1));
    }

    [Fact]
    public void An_item_with_its_use_is_left_alone()
    {
        Assert.Null(SingleUses.Repaired(isGameSingle: true, gameUses: 1, uses: 1));
        Assert.Null(SingleUses.Repaired(isGameSingle: true, gameUses: 0, uses: 0));
    }

    [Fact]
    public void A_part_used_item_with_several_uses_keeps_what_it_has_left()
    {
        Assert.Null(SingleUses.Repaired(isGameSingle: true, gameUses: 6, uses: 3));
    }

    [Fact]
    public void An_item_that_never_runs_out_is_left_alone()
    {
        Assert.Null(SingleUses.Repaired(isGameSingle: true, gameUses: -1, uses: -1));
    }

    [Fact]
    public void An_item_the_game_stacks_itself_is_left_to_the_game()
    {
        Assert.Null(SingleUses.Repaired(isGameSingle: false, gameUses: 1, uses: 0));
    }
}
