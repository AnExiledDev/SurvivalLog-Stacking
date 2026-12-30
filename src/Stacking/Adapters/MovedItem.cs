using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using GameCore.HotUpdate.Battle.Logic;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;

namespace Stacking.Adapters;

/// <summary>
/// Finds the item being moved inside the check the game hands to its stack search. The compiler makes a class for each
/// of those checks and puts a number in its name, and the number changes when the game adds or removes code. So this
/// never names the class. It looks for the one field that holds an ItemData.
/// </summary>
internal static class MovedItem
{
    private const int StaticField = 0x10;
    private const int NoItem = -1;

    /// <summary>Where the item is, for each class of check seen so far. The game searches from more than one thread.</summary>
    private static readonly ConcurrentDictionary<IntPtr, int> Offsets = new();

    /// <summary>The item the check holds, or null when it holds none, or more than one.</summary>
    public static ItemData? In(Il2CppObjectBase? closure)
    {
        if (closure == null || closure.Pointer == IntPtr.Zero) return null;

        var offset = Offsets.GetOrAdd(IL2CPP.il2cpp_object_get_class(closure.Pointer), FindOffset);

        if (offset == NoItem) return null;

        var item = Marshal.ReadIntPtr(closure.Pointer, offset);

        return item == IntPtr.Zero ? null : new ItemData(item);
    }

    private static int FindOffset(IntPtr checkClass)
    {
        var itemClass = Il2CppClassPointerStore<ItemData>.NativeClassPtr;
        var found = NoItem;
        var next = IntPtr.Zero;

        while (IL2CPP.il2cpp_class_get_fields(checkClass, ref next) is var field && field != IntPtr.Zero)
        {
            if ((IL2CPP.il2cpp_field_get_flags(field) & StaticField) != 0) continue;
            if (IL2CPP.il2cpp_class_from_type(IL2CPP.il2cpp_field_get_type(field)) != itemClass) continue;
            if (found != NoItem) return NoItem;

            found = (int)IL2CPP.il2cpp_field_get_offset(field);
        }

        return found;
    }
}
