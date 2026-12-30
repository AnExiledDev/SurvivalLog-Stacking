using System;
using System.Collections.Generic;
using System.Linq;
using ExiledToolkit.Kit;

namespace Stacking.Core;

/// <summary>
/// What the held modifier keys ask of a drag: Shift half, Ctrl one, Ctrl+Shift a chosen amount. A drop with no key
/// held is a Join: dropped on a matching stack it tops that stack up, which the game never does for a stackable item.
/// </summary>
public enum SplitKind
{
    None,
    Half,
    One,
    Choose,
    Join,
}

public readonly record struct Cell(int X, int Y);

/// <summary>The cells an item covers, from its top-left cell. The game never rotates items.</summary>
public readonly record struct Footprint(int X, int Y, int Width, int Height)
{
    public bool Contains(Cell cell) => cell.X >= X && cell.X < X + Width && cell.Y >= Y && cell.Y < Y + Height;

    public bool Overlaps(Footprint other) =>
        X < other.X + other.Width && other.X < X + Width && Y < other.Y + other.Height && other.Y < Y + Height;
}

/// <summary>Whether a stack already in the bag could take units of the dragged one.</summary>
public enum StackMatch
{
    OtherItem,
    OtherCondition,
    Same,
}

/// <summary>What decides whether two stacks of an item may become one: the game's stack rules, plus freshness.</summary>
public readonly record struct StackFacts(int ConfigId, bool IsPolluted, bool IsMapPreset, bool HasOwnWeight, Freshness Freshness, bool IsSoaked, int AnimalState);

public sealed record GridItem(long Id, Footprint Cells, int Count, StackMatch Match);

/// <summary>
/// The bag a stack is dropped into. When it is the bag the stack came from, the stack itself is one of the items.
/// HasOwnRules marks a bag the game treats specially (a cooking bench, compost bin, rack or robot mold) on either end of the drag.
/// IsStation marks a cooking station. TakesOneUnit marks a station the station rule holds this stack to:
/// the game's move into it is cut to one unit (see StationRule). Blocked cells hold nothing but take nothing either,
/// as mold takes no food.
/// </summary>
public sealed record BagGrid(
    int Columns,
    int Rows,
    IReadOnlyList<GridItem> Items,
    bool HasOwnRules = false,
    bool IsStation = false,
    bool TakesOneUnit = false,
    IReadOnlyCollection<Cell>? Blocked = null)
{
    public bool Fits(Footprint cells) => cells.X >= 0 && cells.Y >= 0 && cells.X + cells.Width <= Columns && cells.Y + cells.Height <= Rows;

    public bool IsFree(Footprint cells) =>
        Fits(cells) && !Items.Any(item => item.Cells.Overlaps(cells)) && (Blocked == null || !Blocked.Any(cells.Contains));
}

/// <summary>A dragged stack: how many units it holds, its size, the top-left cell it was dropped at, and the cell under the cursor.</summary>
public sealed record StackDrag(long ItemId, int Count, int Width, int Height, Cell DropAt, Cell? Cursor);

public enum Refusal
{
    NoRoom,
    StackFull,
    TooHeavy,
    OtherCondition,
    OwnRules,
    Unreadable,
}

/// <summary>Where the game put a new stack: the game's add places it elsewhere when the cell is taken, and drops it when the container is full.</summary>
public enum Landing
{
    WhereDropped,
    ElsewhereInBag,
    OnTheGround,
}

public abstract record SplitPlan
{
    private SplitPlan()
    {
    }

    /// <summary>The game carries out the drag as it would without this mod.</summary>
    public sealed record Default : SplitPlan;

    public sealed record Refused(Refusal Reason) : SplitPlan;

    /// <summary>Units leave the dragged stack and start a new one at a free spot.</summary>
    public sealed record NewStack(Cell At, int Units) : SplitPlan;

    /// <summary>Units leave the dragged stack and top up a matching one; all of them merges the two.</summary>
    public sealed record JoinStack(long StackId, int Units) : SplitPlan;

    /// <summary>Ask the player how many, up to Max; carried out by planning again with their answer.</summary>
    public sealed record Choose(int Max, int Suggested) : SplitPlan;
}

public static class Splitting
{
    public static SplitKind KindFor(bool isShiftHeld, bool isCtrlHeld) => (isShiftHeld, isCtrlHeld) switch
    {
        (true, true) => SplitKind.Choose,
        (true, false) => SplitKind.Half,
        (false, true) => SplitKind.One,
        _ => SplitKind.None,
    };

    /// <summary>A drop with no key held joins a matching stack it lands on.</summary>
    public static SplitKind ForDrop(SplitKind heldKeys) => heldKeys == SplitKind.None ? SplitKind.Join : heldKeys;

    /// <summary>A split leaves at least one unit behind; a join can take a single item.</summary>
    public static int SmallestStack(SplitKind kind) => kind == SplitKind.Join ? 1 : 2;

    /// <summary>
    /// A drop that touches nothing starts a new stack, which must leave at least one unit behind; a drop on a matching
    /// stack tops it up, up to the stack limit. Anything else is refused rather than handed to the game, because the
    /// player asked for a split and a plain move would surprise them.
    /// </summary>
    public static SplitPlan Plan(SplitKind kind, StackDrag drag, BagGrid? destination, int stackLimit, int unitsWeightAllows, int? chosenUnits = null)
    {
        if (kind == SplitKind.None || destination == null) return new SplitPlan.Default();

        if (kind == SplitKind.Join) return PlanJoin(drag, destination, stackLimit, unitsWeightAllows);

        if (drag.Count < 2) return new SplitPlan.Default();

        // The game's move into a station is cut to one unit by the station rule, which is what every split kind asks for at most.
        if (destination.TakesOneUnit) return new SplitPlan.Default();

        if (destination.IsStation || destination.HasOwnRules) return new SplitPlan.Refused(Refusal.OwnRules);

        var dropCells = new Footprint(drag.DropAt.X, drag.DropAt.Y, drag.Width, drag.Height);

        if (!destination.Fits(dropCells)) return new SplitPlan.Refused(Refusal.NoRoom);

        var touched = destination.Items.Where(item => item.Cells.Overlaps(dropCells)).ToList();

        if (touched.Count == 0)
        {
            return Units(kind, drag.Count, Math.Min(drag.Count - 1, unitsWeightAllows), chosenUnits, units => new SplitPlan.NewStack(drag.DropAt, units));
        }

        return Target(drag, touched) switch
        {
            null or { Match: StackMatch.OtherItem } => new SplitPlan.Refused(Refusal.NoRoom),
            { Match: StackMatch.OtherCondition } => new SplitPlan.Refused(Refusal.OtherCondition),
            var target when target.Count >= stackLimit => new SplitPlan.Refused(Refusal.StackFull),
            var target => Units(kind, drag.Count, Math.Min(Math.Min(drag.Count, stackLimit - target.Count), unitsWeightAllows), chosenUnits,
                units => new SplitPlan.JoinStack(target.Id, units)),
        };
    }

    /// <summary>
    /// A plain drop onto a matching stack tops it up with as many units as it and the bag's weight limit take, and the
    /// rest stays where it was. Any other plain drop is the game's, so it never shows a refusal. The stack under
    /// the cursor counts even when the dragged item's cells would not fit there.
    /// </summary>
    private static SplitPlan PlanJoin(StackDrag drag, BagGrid destination, int stackLimit, int unitsWeightAllows)
    {
        if (destination.IsStation || destination.HasOwnRules || destination.TakesOneUnit) return new SplitPlan.Default();

        var dropCells = new Footprint(drag.DropAt.X, drag.DropAt.Y, drag.Width, drag.Height);
        var touched = destination.Items.Where(item => item.Cells.Overlaps(dropCells) || (drag.Cursor is { } cursor && item.Cells.Contains(cursor))).ToList();

        if (Target(drag, touched) is not { Match: StackMatch.Same } target) return new SplitPlan.Default();

        var units = Math.Min(Math.Min(drag.Count, stackLimit - target.Count), unitsWeightAllows);

        return units > 0 ? new SplitPlan.JoinStack(target.Id, units) : new SplitPlan.Default();
    }

    /// <summary>
    /// A split started by right-clicking a stack: the split-off units start a new stack at the free spot in the same
    /// container nearest the stack. What a station holds is never split, nor is anything in a container with its own rules.
    /// </summary>
    public static SplitPlan PlanRightClick(SplitKind kind, StackDrag stack, BagGrid bag, int? chosenUnits = null)
    {
        if (kind == SplitKind.None || stack.Count < 2) return new SplitPlan.Default();

        if (bag.IsStation || bag.HasOwnRules) return new SplitPlan.Refused(Refusal.OwnRules);

        if (NearestFreeCell(bag, stack.Width, stack.Height, stack.DropAt) is not { } cell) return new SplitPlan.Refused(Refusal.NoRoom);

        return Units(kind, stack.Count, stack.Count - 1, chosenUnits, units => new SplitPlan.NewStack(cell, units));
    }

    /// <summary>
    /// The top-left cell of the free spot for an item of this size closest to a cell, by straight-line distance;
    /// ties go to the higher row, then the column further left. A spot touching a blocked cell is not free. Null when
    /// no spot is free.
    /// </summary>
    public static Cell? NearestFreeCell(BagGrid bag, int width, int height, Cell near)
    {
        Cell? nearest = null;
        var nearestDistance = int.MaxValue;

        for (var y = 0; y + height <= bag.Rows; y++)
        {
            for (var x = 0; x + width <= bag.Columns; x++)
            {
                var distance = (x - near.X) * (x - near.X) + (y - near.Y) * (y - near.Y);

                if (distance >= nearestDistance || !bag.IsFree(new Footprint(x, y, width, height))) continue;

                nearest = new Cell(x, y);
                nearestDistance = distance;
            }
        }

        return nearest;
    }

    /// <summary>
    /// The game stacks one item only with the same pollution, soaked and map-preset flags, animal state and quality
    /// values, and never stacks an item that carries its own weight. Since 1.3.25706 it ignores the map-preset flag on
    /// items that never spoil, and <see cref="MixedStacks.IgnoresMapFlag"/> does on food that may mix.
    /// Items this mod made stackable must also match in freshness and uses, as the stack guard demands of every other
    /// add, unless the item never spoils or the Freshness/MixedStacks setting lets it mix.
    /// </summary>
    public static StackMatch MatchOf(StackFacts dragged, StackFacts other, bool isSameQuality, bool isNewlyStackable, bool neverSpoils, float? nowHours, FreshnessMix mix = FreshnessMix.Off)
    {
        if (dragged.ConfigId != other.ConfigId) return StackMatch.OtherItem;

        var isSameCondition = !dragged.HasOwnWeight && !other.HasOwnWeight && isSameQuality
            && dragged.IsPolluted == other.IsPolluted && (dragged.IsMapPreset == other.IsMapPreset || MixedStacks.IgnoresMapFlag(isNewlyStackable, neverSpoils, mix))
            && dragged.IsSoaked == other.IsSoaked && dragged.AnimalState == other.AnimalState;

        if (!isSameCondition) return StackMatch.OtherCondition;

        if (!isNewlyStackable) return StackMatch.Same;

        return StackIdentity.CanJoin(dragged.Freshness, other.Freshness, nowHours, neverSpoils, mix) ? StackMatch.Same : StackMatch.OtherCondition;
    }

    /// <summary>
    /// How many units a bag can take before it is over its weight limit, by the game's test (weight after the move
    /// above the limit is refused). Moving within one bag changes nothing.
    /// </summary>
    public static int UnitsWeightAllows(bool isSameBag, bool checksWeight, float maxWeight, float currentWeight, float unitWeight)
    {
        const float Rounding = 1e-4f;

        if (isSameBag || !checksWeight || unitWeight <= 0f) return int.MaxValue;

        var spare = maxWeight - currentWeight;

        if (spare <= 0f) return 0;

        return (int)Math.Min(int.MaxValue - 1, Math.Floor((spare + Rounding) / unitWeight));
    }

    public static Phrase Explain(Refusal reason) => reason switch
    {
        Refusal.NoRoom => Texts.NoRoom,
        Refusal.StackFull => Texts.StackFull,
        Refusal.TooHeavy => Texts.TooHeavy,
        Refusal.OtherCondition => Texts.OtherCondition,
        Refusal.OwnRules => Texts.OwnRules,
        Refusal.Unreadable => Texts.Unreadable,
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "every refusal needs words for the player"),
    };

    /// <summary>A stack that left the container it was dropped in went to the ground; the add has nowhere else to put it.</summary>
    public static Landing LandingOf(long ownerId, Cell at, long droppedOwnerId, Cell droppedAt) =>
        ownerId != droppedOwnerId ? Landing.OnTheGround
        : at != droppedAt ? Landing.ElsewhereInBag
        : Landing.WhereDropped;

    /// <summary>What to tell the player about where the split-off units went; nothing when they went where they were dropped.</summary>
    public static Phrase? Explain(Landing landing) => landing switch
    {
        Landing.WhereDropped => null,
        Landing.ElsewhereInBag => Texts.ElsewhereInBag,
        Landing.OnTheGround => Texts.OnTheGround,
        _ => throw new ArgumentOutOfRangeException(nameof(landing), landing, "every landing needs words for the player"),
    };

    /// <summary>The stack under the cursor, or else the only stack the drop touches; never the dragged stack itself.</summary>
    private static GridItem? Target(StackDrag drag, List<GridItem> touched)
    {
        var others = touched.Where(item => item.Id != drag.ItemId).ToList();
        var underCursor = drag.Cursor is { } cursor ? others.Find(item => item.Cells.Contains(cursor)) : null;

        if (underCursor != null) return underCursor;

        return others.Count == 1 && touched.Count == 1 ? others[0] : null;
    }

    private static SplitPlan Units(SplitKind kind, int count, int max, int? chosenUnits, Func<int, SplitPlan> carryOut)
    {
        if (max <= 0) return new SplitPlan.Refused(Refusal.TooHeavy);

        if (chosenUnits is { } chosen) return carryOut(Math.Clamp(chosen, 1, max));

        var half = Math.Clamp(count / 2, 1, max);

        return kind switch
        {
            SplitKind.One => carryOut(1),
            SplitKind.Half => carryOut(half),
            SplitKind.Choose when max == 1 => carryOut(1),
            SplitKind.Choose => new SplitPlan.Choose(max, half),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "a drag without a modifier is never planned as a split"),
        };
    }
}
