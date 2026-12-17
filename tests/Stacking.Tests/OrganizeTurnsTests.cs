using Stacking.Core;
using Xunit;

namespace Stacking.Tests;

/// <summary>
/// An Organize press that has stacks to merge waits: one tick merges, the next sends Organize again, and the game sorts
/// the merged bag. The player can turn merging off, and a resend that never reached the bag must not stop the next
/// press from merging.
/// </summary>
public class OrganizeTurnsTests
{
    private static readonly OrganizeTurn Bag = new(OwnerId: 7, Side: "A");
    private static readonly OrganizeTurn Storage = new(OwnerId: 9, Side: "B");

    [Fact]
    public void With_MergeStacks_off_Organize_sorts_at_once_and_nothing_merges()
    {
        var turns = new OrganizeTurns();
        var wasBagRead = false;

        var sortsNow = turns.SortsNow(Bag, isMergeOn: false, () => wasBagRead = true);

        Assert.True(sortsNow);
        Assert.False(wasBagRead);
        Assert.Null(turns.NextMerge());
    }

    [Fact]
    public void With_stacks_to_merge_the_sort_waits_for_the_merge()
    {
        var turns = new OrganizeTurns();

        Assert.False(turns.SortsNow(Storage, isMergeOn: true, () => true));
        Assert.Equal(Storage, turns.NextMerge());
        Assert.Null(turns.NextMerge());
    }

    [Fact]
    public void With_nothing_to_merge_Organize_sorts_at_once()
    {
        var turns = new OrganizeTurns();

        Assert.True(turns.SortsNow(Bag, isMergeOn: true, () => false));
        Assert.Null(turns.NextMerge());
    }

    [Fact]
    public void The_sort_is_sent_on_the_tick_after_the_merge()
    {
        var turns = new OrganizeTurns();

        turns.SortsNow(Bag, isMergeOn: true, () => true);

        // The tick that merges finds no sort waiting yet, so the screen gets a frame to take in the merged items.
        Assert.Null(turns.NextSort());

        if (turns.NextMerge() is { } merge) turns.Merged(merge);

        Assert.Equal(Bag, turns.NextSort());
        Assert.Null(turns.NextSort());
    }

    [Fact]
    public void The_resent_Organize_sorts_even_if_the_merge_left_stacks_behind()
    {
        var turns = new OrganizeTurns();
        bool? sortsNow = null;

        turns.Resend(Bag, () => sortsNow = turns.SortsNow(Bag, isMergeOn: true, () => true));

        Assert.True(sortsNow);
        Assert.Null(turns.NextMerge());
    }

    [Fact]
    public void A_resend_that_never_reached_the_bag_does_not_stop_the_next_press_from_merging()
    {
        var turns = new OrganizeTurns();

        // The bag closed before the resend, so the game never sorted it.
        turns.Resend(Bag, () => { });

        Assert.False(turns.SortsNow(Bag, isMergeOn: true, () => true));
    }

    [Fact]
    public void A_resend_that_fails_does_not_stop_the_next_press_from_merging()
    {
        var turns = new OrganizeTurns();

        Assert.Throws<InvalidOperationException>(() => turns.Resend(Bag, () => throw new InvalidOperationException("no bag screen")));
        Assert.False(turns.SortsNow(Bag, isMergeOn: true, () => true));
    }

    [Fact]
    public void A_resend_for_one_bag_does_not_let_another_bag_skip_its_merge()
    {
        var turns = new OrganizeTurns();
        bool? storageSortsNow = null;

        turns.Resend(Bag, () => storageSortsNow = turns.SortsNow(Storage, isMergeOn: true, () => true));

        Assert.False(storageSortsNow);
    }
}
