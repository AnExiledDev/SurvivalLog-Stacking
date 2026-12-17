using Stacking.Core;
using Xunit;

namespace Stacking.Tests;

public class UninstallPrepTests
{
    private const int Food = 1;
    private const int Material = 9;

    [Fact]
    public void While_on_every_limit_goes_back_to_the_game_so_the_next_load_splits_big_stacks()
    {
        var wanted = StackCategories.Wanted(new Dictionary<int, int> { [Material] = 99 }, 50);

        Assert.Empty(UninstallPrep.Limits(wanted, isOn: true));
    }

    [Fact]
    public void While_off_the_set_limits_stand()
    {
        var wanted = StackCategories.Wanted(new Dictionary<int, int> { [Material] = 99 }, 50);
        var limits = UninstallPrep.Limits(wanted, isOn: false);

        Assert.Equal(99, limits[Material]);
        Assert.Equal(50, limits[Food]);
    }
}
