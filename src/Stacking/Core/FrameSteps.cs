using System;
using System.Runtime.ExceptionServices;

namespace Stacking.Core;

/// <summary>
/// Runs a frame's steps in order, so one that throws does not stop the ones after it. The split picker holds the
/// game's keys and clicks while it is open, and only its own step gives them back, so a step before it that failed
/// every frame would leave the game without input until the player quit. The first failure is thrown at the end, so
/// it is still logged. Pass delegates kept in fields, so nothing is made each frame.
/// </summary>
public static class FrameSteps
{
    public static void RunAll(float now, Action<float>[] steps)
    {
        Exception? first = null;

        foreach (var step in steps)
        {
            try
            {
                step(now);
            }
            catch (Exception ex)
            {
                first ??= ex;
            }
        }

        if (first != null) ExceptionDispatchInfo.Capture(first).Throw();
    }
}
