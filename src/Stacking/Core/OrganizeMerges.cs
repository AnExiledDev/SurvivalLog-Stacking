using System;
using System.Collections.Generic;
using System.Linq;

namespace Stacking.Core;

/// <summary>One stack in a bag, as the organize merge sees it. Locked is the player's lock.</summary>
public readonly record struct BagStack(long Id, int ConfigId, int Count, bool IsLocked);

/// <summary>Move this many units from one stack onto another. Taking all of a stack's units removes it.</summary>
public readonly record struct StackMerge(long FromId, long IntoId, int Units);

/// <summary>
/// The game adds an item to a stack only as it goes into a bag, and its Organize button only moves stacks around. So
/// stacks that were split while the limit was lower stay split after the limit goes up. This plans the merges that
/// put them back together before the game sorts the bag: the fullest stack of each item is topped up first, from the
/// smallest, and units only move between stacks that may share one.
/// </summary>
public static class OrganizeMerges
{
    /// <param name="stacks">Every stack in the bag, in the bag's order.</param>
    /// <param name="limitOf">The stack limit of an item now. A limit of 1 or less never merges.</param>
    /// <param name="canJoin">Whether the units of the second stack may join the first: same condition, quality and freshness.</param>
    public static IReadOnlyList<StackMerge> Plan(IReadOnlyList<BagStack> stacks, Func<int, int> limitOf, Func<BagStack, BagStack, bool> canJoin)
    {
        var merges = new List<StackMerge>();

        foreach (var kind in stacks.Where(stack => !stack.IsLocked).GroupBy(stack => stack.ConfigId))
        {
            var limit = limitOf(kind.Key);

            if (limit <= 1) continue;

            // A stack at or over the limit has no room and is left as it is, even one left over from a higher limit.
            var group = kind.Where(stack => stack.Count > 0 && stack.Count < limit)
                .Select((stack, order) => (Stack: stack, Order: order))
                .OrderByDescending(entry => entry.Stack.Count)
                .ThenBy(entry => entry.Order)
                .Select(entry => entry.Stack)
                .ToList();

            if (group.Count < 2) continue;

            var counts = group.Select(stack => stack.Count).ToArray();

            for (var into = 0; into < group.Count; into++)
            {
                for (var from = group.Count - 1; from > into && counts[into] > 0 && counts[into] < limit; from--)
                {
                    if (counts[from] == 0 || !canJoin(group[into], group[from])) continue;

                    var units = Math.Min(limit - counts[into], counts[from]);

                    merges.Add(new StackMerge(group[from].Id, group[into].Id, units));
                    counts[into] += units;
                    counts[from] -= units;
                }
            }
        }

        return merges;
    }
}
