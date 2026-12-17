namespace Stacking.Core;

/// <summary>
/// Items the game never stacks that have one use, like bait and drink ingredients. When the game uses one, it takes
/// the use first and then the item, and leaves the rest of a stack with the use count it set on the item it took. So
/// the rest of a stack is left with none: a trap reads bait at -1 as bait that never runs out, and the bar counter
/// counts an ingredient with none left as nothing. Each item left in such a stack gets its use back.
/// </summary>
public static class SingleUses
{
    /// <summary>
    /// The use count to give back to an item, or null when it has what it should. Only items the game never stacks with
    /// one use (or none, for a few kinds of bait) are put right; a part used item with several uses keeps what it has.
    /// </summary>
    public static int? Repaired(bool isGameSingle, int gameUses, int uses) =>
        isGameSingle && (gameUses is 0 or 1) && uses < gameUses ? gameUses : null;
}
