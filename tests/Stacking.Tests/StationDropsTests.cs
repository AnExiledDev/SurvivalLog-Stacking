using Stacking.Core;
using Xunit;

namespace Stacking.Tests;

/// <summary>
/// A stack let go over a matching one in a station page with Shift or Ctrl held split twice: the page reported the
/// drop, and the game was sent a move of its own for it. One drop is one split, whichever arrives first.
/// </summary>
public class StationDropsTests
{
    private const float Frame = 1f / 60;
    private static readonly StationDrop Drop = new(12, 34, SplitKind.Half);

    private readonly StationDrops _drops = new();
    private float _now = 100f;

    private List<StationDrop> Run(int frames, float frame = Frame)
    {
        var settled = new List<StationDrop>();

        for (var i = 0; i < frames; i++)
        {
            _now += frame;
            settled.AddRange(_drops.Settled(_now));
        }

        return settled;
    }

    [Fact]
    public void A_drop_the_game_got_no_move_for_is_carried_out_once_with_the_keys_held_then()
    {
        _drops.Reported(Drop, _now);

        Assert.Equal(new[] { Drop }, Run(60));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void A_move_that_follows_the_report_takes_its_place(int framesBetween)
    {
        _drops.Reported(Drop, _now);
        var early = Run(framesBetween);
        _drops.Moved(Drop.ItemId, _now);

        Assert.Empty(early);
        Assert.Empty(Run(60));
    }

    [Fact]
    public void A_report_that_follows_the_move_is_dropped()
    {
        _drops.Moved(Drop.ItemId, _now);
        Run(1);
        _drops.Reported(Drop, _now);

        Assert.Empty(Run(60));
    }

    [Fact]
    public void At_a_low_frame_rate_the_wait_still_spans_a_few_frames()
    {
        _drops.Reported(Drop, _now);

        Assert.Empty(Run(2, frame: 0.2f));
        _drops.Moved(Drop.ItemId, _now);

        Assert.Empty(Run(10, frame: 0.2f));
    }

    [Fact]
    public void A_move_of_another_item_leaves_the_drop_alone()
    {
        _drops.Moved(99, _now);
        _drops.Reported(Drop, _now);
        _drops.Moved(98, _now);

        Assert.Equal(new[] { Drop }, Run(60));
    }

    [Fact]
    public void An_earlier_move_of_the_same_stack_does_not_swallow_a_later_drop()
    {
        _drops.Moved(Drop.ItemId, _now);
        Run(60);
        _drops.Reported(Drop, _now);

        Assert.Equal(new[] { Drop }, Run(60));
    }

    [Fact]
    public void Two_drops_are_carried_out_in_the_order_they_were_made()
    {
        var second = new StationDrop(56, 34, SplitKind.One);

        _drops.Reported(Drop, _now);
        Run(1);
        _drops.Reported(second, _now);

        Assert.Equal(new[] { Drop, second }, Run(60));
    }
}

/// <summary>The station pages put a drop back when a container is busy or only gives items out, and so does the mod.</summary>
public class DropPlaceTests
{
    private static readonly DropPlace Bag = new(IsSwappable: true, IsRack: false, IsOutputOnly: false);
    private static readonly DropPlace Busy = new(IsSwappable: false, IsRack: false, IsOutputOnly: false);
    private static readonly DropPlace Rack = new(IsSwappable: false, IsRack: true, IsOutputOnly: false);
    private static readonly DropPlace Tray = new(IsSwappable: false, IsRack: false, IsOutputOnly: true);

    [Fact]
    public void Nothing_goes_into_or_out_of_a_busy_container()
    {
        Assert.True(DropPlace.Refuses(Bag, Busy, isSameContainer: false));
        Assert.True(DropPlace.Refuses(Busy, Bag, isSameContainer: false));
        Assert.True(DropPlace.Refuses(Busy, Busy, isSameContainer: true));
    }

    [Fact]
    public void A_material_rack_takes_and_gives_items()
    {
        Assert.False(DropPlace.Refuses(Bag, Rack, isSameContainer: false));
        Assert.False(DropPlace.Refuses(Rack, Bag, isSameContainer: false));
    }

    [Fact]
    public void An_output_tray_only_gives_items_out()
    {
        Assert.True(DropPlace.Refuses(Bag, Tray, isSameContainer: false));
        Assert.False(DropPlace.Refuses(Tray, Bag, isSameContainer: false));
        Assert.False(DropPlace.Refuses(Tray, Tray, isSameContainer: true));
    }

    [Fact]
    public void Two_open_containers_take_the_drop() => Assert.False(DropPlace.Refuses(Bag, Bag, isSameContainer: false));
}
