using System;
using ExiledToolkit.Game;
using GameCore.HotUpdate.ReduxUI;
using Stacking.Core;

namespace Stacking.Adapters;

/// <summary>
/// Before it crafts the next one of a batch, the game checks that the bench holds exactly the items it put there. A
/// loose material that joined a stack on the bench has no id any more, so the check fails and the batch stops. This
/// takes those ids out of the list first; the game then checks the rest, and crafts from the same list. Static
/// because Harmony patches are.
/// Checked in the asm of game build 1.2.25264: VerifyWorkbenchExactlyHolds (rva 0x41bc7f0) has no relative jump or
/// call in its first 14 bytes.
/// </summary>
internal static class BatchCrafting
{
    private static PatchKit? _hooks;

    public static void Apply(PatchKit hooks)
    {
        _hooks = hooks;

        hooks.Patch(typeof(BatchCrafting), typeof(Reducer_Web_ToolTable), "VerifyWorkbenchExactlyHolds", prefix: nameof(DropJoinedIds),
            consequence: "crafting several in a row can stop after the first when materials stack on the bench");
    }

    private static void DropJoinedIds(Il2CppSystem.Collections.Generic.List<long> filledItemIds)
    {
        try
        {
            if (filledItemIds == null || SplitScene.LiveItems() is not { } items) return;

            var ids = new long[filledItemIds.Count];

            for (var i = 0; i < ids.Length; i++) ids[i] = filledItemIds[i];

            foreach (var index in CraftingIds.Gone(ids, id => items.GetItemData(id) != null)) filledItemIds.RemoveAt(index);
        }
        catch (Exception ex)
        {
            _hooks?.Fail("checking the bench before the next craft", ex);
        }
    }
}
