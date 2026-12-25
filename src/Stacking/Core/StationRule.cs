using System;

namespace Stacking.Core;

/// <summary>What happens when a stack goes into a cooking station.</summary>
public enum StationEntry
{
    /// <summary>The game's move, unchanged.</summary>
    Default,

    /// <summary>One unit goes in; the rest stays where it was.</summary>
    OneUnit,
}

/// <summary>
/// A station counts what sits in each of its slots, and a stack in one slot counted as one ingredient, so a stack
/// never enters a station: moving a stack in moves one unit, and each further unit takes a slot of its own. Only
/// items the game never stacks are held to it, a stack left over after a limit was lowered included; the game
/// already stacks the rest in its stations itself.
/// </summary>
public static class StationRule
{
    public static StationEntry Entry(bool isIntoStation, bool isWithinOneBag, int count, bool isGameSingle, bool hasOwnWeight) =>
        isIntoStation && !isWithinOneBag && count > 1 && isGameSingle && !hasOwnWeight ? StationEntry.OneUnit : StationEntry.Default;

    /// <summary>
    /// A click on a stack in a station view feeds a container one unit at a time: the shredder hopper, the compressor
    /// bin and the dye vat take one unit per click whatever the item, the game's stacks too, so the player chooses
    /// how much goes in. A drag still moves what it carries.
    /// </summary>
    public static StationEntry ClickEntry(bool isIntoFeeder, bool isWithinOneBag, int count, bool hasOwnWeight) =>
        isIntoFeeder && !isWithinOneBag && count > 1 && !hasOwnWeight ? StationEntry.OneUnit : StationEntry.Default;

    /// <summary>
    /// True when an item may not join the stack the game found. A craft ends by using up every stack it started
    /// with, whole, so whatever joins one of those is lost, items the game stacks itself included. In a station only
    /// the items this mod made stackable start a slot of their own. The station is looked at last, since it costs most.
    /// </summary>
    public static bool StartsOwnSlot(bool isStackBeingCrafted, bool isNewlyStackable, Func<bool> isStation) =>
        isStackBeingCrafted || (isNewlyStackable && isStation());

    /// <summary>
    /// The game uses up the whole item when it takes one it never stacks, so a stack of such items gives up one unit
    /// and keeps the rest. Items the game stacks itself are left to the game.
    /// </summary>
    public static bool KeepsRest(bool isGameSingle, int count) => isGameSingle && count > 1;

    /// <summary>
    /// How many units of a stack that arrived whole in a station go back where it came from. Moves that carry a whole
    /// bag at once go around the single-item move, so they are put right after the fact.
    /// </summary>
    public static int UnitsToSendBack(int count, bool isGameSingle, bool hasOwnWeight) =>
        isGameSingle && !hasOwnWeight && count > 1 ? count - 1 : 0;
}
