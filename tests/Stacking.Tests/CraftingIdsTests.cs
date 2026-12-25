using Stacking.Core;
using Xunit;

namespace Stacking.Tests;

public class CraftingIdsTests
{
    [Fact]
    public void A_material_that_joined_a_stack_on_the_bench_leaves_the_list_and_the_rest_stays()
    {
        var ids = new List<long> { 10, 11, 12, 13 };
        var onBench = new HashSet<long> { 10, 13 };

        foreach (var index in CraftingIds.Gone(ids, onBench.Contains)) ids.RemoveAt(index);

        Assert.Equal([10, 13], ids);
    }

    [Fact]
    public void Nothing_leaves_the_list_when_every_material_kept_its_own_place()
    {
        Assert.Empty(CraftingIds.Gone([10, 11], _ => true));
    }
}
