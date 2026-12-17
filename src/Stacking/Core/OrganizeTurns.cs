using System;

namespace Stacking.Core;

/// <summary>An Organize press: the bag it sorts, and which side of the screen that bag is on.</summary>
public readonly record struct OrganizeTurn(long OwnerId, string Side);

/// <summary>
/// The order of an Organize that merges: the press is held back, the next tick merges, and the tick after that sends
/// Organize again. The extra frame lets the bag screen take in the merged items before the game sorts its list.
/// The resend sorts straight away, so a merge that failed can't hold the bag back for good.
/// </summary>
public sealed class OrganizeTurns
{
    private readonly object _gate = new();
    private OrganizeTurn? _toMerge;
    private OrganizeTurn? _toSort;
    private long? _resending;

    /// <summary>Called as the game is about to sort a bag. False means hold the sort back until the merge is done.</summary>
    /// <param name="hasMerges">Reads the whole bag, so it is only asked when merging is on.</param>
    public bool SortsNow(OrganizeTurn turn, bool isMergeOn, Func<bool> hasMerges)
    {
        if (!isMergeOn) return true;

        lock (_gate)
        {
            if (_resending == turn.OwnerId) return true;
        }

        if (!hasMerges()) return true;

        lock (_gate) _toMerge = turn;

        return false;
    }

    /// <summary>The press waiting for its merge, handed out once.</summary>
    public OrganizeTurn? NextMerge()
    {
        lock (_gate)
        {
            var turn = _toMerge;
            _toMerge = null;

            return turn;
        }
    }

    /// <summary>The player pressed Organize, so the bag is sorted on the next tick whether or not the merge worked.</summary>
    public void Merged(OrganizeTurn turn)
    {
        lock (_gate) _toSort = turn;
    }

    /// <summary>The merged bag waiting for its sort, handed out once.</summary>
    public OrganizeTurn? NextSort()
    {
        lock (_gate)
        {
            var turn = _toSort;
            _toSort = null;

            return turn;
        }
    }

    /// <summary>
    /// Sends Organize again for a merged bag. The game sorts while the send runs, and that sort goes ahead without
    /// another look. Once the send returns, the next press looks again, even if the bag closed and nothing sorted.
    /// </summary>
    public void Resend(OrganizeTurn turn, Action send)
    {
        lock (_gate) _resending = turn.OwnerId;

        try
        {
            send();
        }
        finally
        {
            lock (_gate) _resending = null;
        }
    }
}
