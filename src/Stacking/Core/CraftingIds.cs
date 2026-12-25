using System;
using System.Collections.Generic;

namespace Stacking.Core;

public static class CraftingIds
{
    /// <summary>
    /// The places in the list of ids whose item is gone, last first so they can be taken out one by one. A material put on
    /// the bench joins a matching stack there and its own id goes away, but the game's list still names it.
    /// </summary>
    public static IReadOnlyList<int> Gone(IReadOnlyList<long> ids, Func<long, bool> exists)
    {
        var gone = new List<int>();

        for (var i = ids.Count - 1; i >= 0; i--)
        {
            if (!exists(ids[i])) gone.Add(i);
        }

        return gone;
    }
}
