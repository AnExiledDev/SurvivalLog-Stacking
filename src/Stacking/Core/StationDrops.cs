using System.Collections.Generic;

namespace Stacking.Core;

/// <summary>A stack the page says was let go over another, with the keys held as it was.</summary>
public readonly record struct StationDrop(long ItemId, long TargetId, SplitKind Kind);

/// <summary>
/// Drops the station pages report, held for a moment. The page reports every stack let go over another item, and for
/// some of them it also sends the game a move of its own. The game's move is then the one that counts, so a reported
/// drop is acted on only when no move of the same item came with it. Either can arrive first.
/// </summary>
public sealed class StationDrops
{
    /// <summary>Both leave the page on the same mouse-up, so they arrive within a few frames of each other.</summary>
    public const float WaitSeconds = 0.1f;
    public const int WaitFrames = 3;

    private readonly List<Waiting> _waiting = new();
    private (long ItemId, float At, int Frame)? _moved;
    private int _frame;

    /// <summary>Notes a drop the page reported.</summary>
    public void Reported(StationDrop drop, float now)
    {
        if (_moved is { } moved && moved.ItemId == drop.ItemId && !HasSettled(moved.At, moved.Frame, now)) return;

        _waiting.Add(new Waiting(drop, now, _frame));
    }

    /// <summary>The game was sent a move of this item, which takes the place of a reported drop of it.</summary>
    public void Moved(long itemId, float now)
    {
        _moved = (itemId, now, _frame);
        _waiting.RemoveAll(waiting => waiting.Drop.ItemId == itemId);
    }

    /// <summary>Once a frame: the drops no move came for, oldest first.</summary>
    public IReadOnlyList<StationDrop> Settled(float now)
    {
        _frame++;

        if (_waiting.Count == 0) return System.Array.Empty<StationDrop>();

        var settled = new List<StationDrop>();

        while (_waiting.Count > 0 && HasSettled(_waiting[0].At, _waiting[0].Frame, now))
        {
            settled.Add(_waiting[0].Drop);
            _waiting.RemoveAt(0);
        }

        return settled;
    }

    private bool HasSettled(float at, int frame, float now) => now - at >= WaitSeconds && _frame - frame >= WaitFrames;

    private readonly record struct Waiting(StationDrop Drop, float At, int Frame);
}

/// <summary>What the game allows in a container a stack is dragged out of or into.</summary>
/// <param name="IsSwappable">The game lets items trade places here. It never does in a busy container, a rack or one that only gives items out.</param>
/// <param name="IsRack">A material rack, which has no places to trade but takes items.</param>
/// <param name="IsOutputOnly">A container the player only takes items out of, such as a station's output tray.</param>
public readonly record struct DropPlace(bool IsSwappable, bool IsRack, bool IsOutputOnly)
{
    private bool IsBusy => !IsSwappable && !IsRack && !IsOutputOnly;

    /// <summary>
    /// True when the page would refuse this drop: one end is busy (a running cooker, a locked dye vat or barrel), or
    /// the stack would go into a container that only gives items out.
    /// </summary>
    public static bool Refuses(DropPlace from, DropPlace to, bool isSameContainer) => from.IsBusy || to.IsBusy || (to.IsOutputOnly && !isSameContainer);
}
