using System;
using ExiledToolkit.Kit;
using UnityEngine;

namespace Stacking.Adapters;

/// <summary>Drives stack splitting once a frame: hears the picker, carries out split drops.</summary>
public sealed class SplitTicker : MonoBehaviour
{
    private const int MaxLoggedFailures = 3;

    internal static Action<string> Log = _ => { };
    private static readonly double LoadedAt = Clock.Now;

    /// <summary>
    /// Real seconds since the mod loaded, from the Toolkit clock. Counted from load so a float keeps its precision
    /// however long the computer has been on.
    /// </summary>
    internal static float Now => (float)(Clock.Now - LoadedAt);

    private int _failures;

    public SplitTicker(IntPtr pointer) : base(pointer)
    {
    }

    private void Update()
    {
        try
        {
            StackSplitting.Tick(Now);
        }
        catch (Exception ex)
        {
            _failures++;

            if (_failures <= MaxLoggedFailures) Log($"a stack split stopped part way, so check the counts of the stacks you moved (logged {_failures} of {MaxLoggedFailures}): {ex}");
        }
    }
}
