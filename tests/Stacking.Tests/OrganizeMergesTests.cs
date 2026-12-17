using Stacking.Core;
using Xunit;

namespace Stacking.Tests;

/// <summary>
/// The player raised a stack limit with items already split into small stacks, then pressed Organize. The game's
/// Organize only moves stacks around, so the mod has to merge them first, without mixing items that may not share a
/// stack and without going over the limit.
/// </summary>
public class OrganizeMergesTests
{
    private const int Seeds = 101;
    private const int Bread = 202;

    private static readonly Func<BagStack, BagStack, bool> AnyJoin = (_, _) => true;

    private static Func<int, int> Limit(int limit) => _ => limit;

    [Fact]
    public void Single_items_left_from_the_old_limit_merge_into_one_stack()
    {
        var stacks = Enumerable.Range(1, 5).Select(id => new BagStack(id, Seeds, 1, IsLocked: false)).ToArray();

        var merges = OrganizeMerges.Plan(stacks, Limit(100), AnyJoin);

        Assert.Equal(new[] { new StackMerge(5, 1, 1), new StackMerge(4, 1, 1), new StackMerge(3, 1, 1), new StackMerge(2, 1, 1) }, merges);
    }

    [Fact]
    public void The_fullest_stack_is_topped_up_from_the_smallest()
    {
        var stacks = new[] { new BagStack(1, Seeds, 30, false), new BagStack(2, Seeds, 60, false) };

        var merges = OrganizeMerges.Plan(stacks, Limit(100), AnyJoin);

        Assert.Equal(new[] { new StackMerge(1, 2, 30) }, merges);
    }

    [Fact]
    public void A_merge_stops_at_the_limit_and_the_rest_stays_in_its_stack()
    {
        var stacks = new[] { new BagStack(1, Seeds, 80, false), new BagStack(2, Seeds, 70, false) };

        var merges = OrganizeMerges.Plan(stacks, Limit(100), AnyJoin);

        Assert.Equal(new[] { new StackMerge(2, 1, 20) }, merges);
    }

    [Fact]
    public void A_full_stack_is_left_alone_and_the_others_merge_with_each_other()
    {
        var stacks = new[] { new BagStack(1, Seeds, 100, false), new BagStack(2, Seeds, 5, false), new BagStack(3, Seeds, 5, false) };

        var merges = OrganizeMerges.Plan(stacks, Limit(100), AnyJoin);

        Assert.Equal(new[] { new StackMerge(3, 2, 5) }, merges);
    }

    [Fact]
    public void A_locked_stack_neither_gives_nor_takes_units()
    {
        var stacks = new[] { new BagStack(1, Seeds, 50, IsLocked: true), new BagStack(2, Seeds, 5, false), new BagStack(3, Seeds, 3, false) };

        var merges = OrganizeMerges.Plan(stacks, Limit(100), AnyJoin);

        Assert.Equal(new[] { new StackMerge(3, 2, 3) }, merges);
    }

    [Fact]
    public void Stacks_that_may_not_share_a_stack_stay_apart()
    {
        // Stack 3 is the stale one: it may join neither of the others.
        var stacks = new[] { new BagStack(1, Bread, 4, false), new BagStack(2, Bread, 2, false), new BagStack(3, Bread, 1, false) };

        var merges = OrganizeMerges.Plan(stacks, Limit(10), (into, from) => into.Id != 3 && from.Id != 3);

        Assert.Equal(new[] { new StackMerge(2, 1, 2) }, merges);
    }

    [Fact]
    public void Different_items_never_merge()
    {
        var stacks = new[] { new BagStack(1, Seeds, 4, false), new BagStack(2, Bread, 2, false) };

        Assert.Empty(OrganizeMerges.Plan(stacks, Limit(100), AnyJoin));
    }

    [Fact]
    public void Items_whose_limit_is_one_never_merge()
    {
        var stacks = new[] { new BagStack(1, Seeds, 1, false), new BagStack(2, Seeds, 1, false) };

        Assert.Empty(OrganizeMerges.Plan(stacks, Limit(1), AnyJoin));
    }

    [Fact]
    public void Each_item_uses_its_own_limit()
    {
        var stacks = new[] { new BagStack(1, Seeds, 3, false), new BagStack(2, Seeds, 3, false), new BagStack(3, Bread, 3, false), new BagStack(4, Bread, 3, false) };

        var merges = OrganizeMerges.Plan(stacks, id => id == Seeds ? 100 : 4, AnyJoin);

        Assert.Equal(new[] { new StackMerge(2, 1, 3), new StackMerge(4, 3, 1) }, merges);
    }
}
