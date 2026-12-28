using System;
using ExiledToolkit.Game;
using Stacking.Core;

namespace Stacking.Adapters;

/// <summary>
/// Splitting a stack by dropping or right-clicking it with a modifier held: Shift moves half, Ctrl moves one,
/// Ctrl+Shift asks how many.
/// The hooks catch the drop, the ticker carries it out next frame through the executor, and the picker asks and
/// answers. In the station views the click hooks catch the right-click, and the drop watcher hears a drop onto another
/// item. Static because the ticker is made by Unity and finds its work here.
/// </summary>
internal static class StackSplitting
{
    private const int MaxLoggedUnknownAnswers = 3;

    private static Action<string> _log = _ => { };
    private static SplitPicker? _picker;
    private static SplitExecutor? _executor;
    private static DropWatch? _drops;
    private static int _unknownAnswers;

    /// <summary>
    /// The picker's own step gives the game back its keys and clicks (on Esc, on the backpack closing, or when the
    /// picker gives up), so it gets a step of its own and runs even when a step before it fails.
    /// </summary>
    private static readonly Action<float>[] Steps = new Action<float>[]
    {
        CloseWithBackpack,
        ExpireRightClick,
        WatchRightClick,
        HearPage,
        TickPicker,
        TickDrops,
        TickTrade,
        RunRequests,
    };

    /// <summary>True when drops can be split; the ticker only needs adding then.</summary>
    public static bool Apply(PatchKit hooks, Action<string> log, Action<string> logFileOnly)
    {
        _log = log;

        if (!SplitHooks.Apply(hooks, log))
        {
            log("stacks cannot be split this session: a drop could not be caught, so every drag moves the whole stack");

            return false;
        }

        var canAsk = PickerHooks.Apply();

        if (!canAsk) log("Ctrl+Shift cannot ask how many this session; Shift and Ctrl still split");

        RightClickSplit.Apply(hooks, log);
        ViewClickSplit.Apply(hooks, log);
        TradeSplit.Apply(hooks, log);
        WatchStationDrops(canAsk, log);
        StackPicture.Prepare();
        _picker = new SplitPicker(log);
        _executor = new SplitExecutor(log, logFileOnly, _picker, SplitHooks.CanStartStacks, canAsk);
        log("stacks split when dropped or right-clicked with Shift (half), Ctrl (one) or Ctrl+Shift (choose)");

        return true;
    }

    /// <summary>Once per frame, on the main thread.</summary>
    public static void Tick(float now)
    {
        if (_picker == null || _executor == null) return;

        FrameSteps.RunAll(now, Steps);
    }

    private static void CloseWithBackpack(float now)
    {
        if (!SplitHooks.TakeBackpackClosed()) return;

        _picker?.Close();
        RightClickSplit.Closed();
    }

    private static void ExpireRightClick(float now) => RightClickSplit.Expire();

    private static void WatchRightClick(float now) => RightClickSplit.Watch();

    private static void HearPage(float now)
    {
        while (PickerHooks.TryTakeAnswer(out var answer)) Answer(answer, now);
    }

    private static void TickPicker(float now) => _picker?.Tick(now);

    private static void TickDrops(float now) => _drops?.Tick(now);

    private static void TickTrade(float now) => TradeSplit.Tick(now);

    private static void RunRequests(float now)
    {
        while (SplitHooks.TryTakeRequest(out var request))
        {
            if (request != null) _executor?.Run(request, chosenUnits: null, now);
        }
    }

    /// <summary>The watcher's word on a drop comes the way the picker's answers do, so it is only worth sending while those are heard.</summary>
    private static void WatchStationDrops(bool canHearPage, Action<string> log)
    {
        if (!canHearPage)
        {
            log("a drag with Shift or Ctrl onto a stack does not split in the station views this session");

            return;
        }

        _drops = new DropWatch(log);
        log("a drag with Shift or Ctrl onto a matching stack also splits in the station views");
    }

    private static void Answer(PickerAnswer? answer, float now)
    {
        switch (answer)
        {
            case PickerAnswer.Split split:
                if (_picker?.Answered(split.Token) is { } request) _executor?.Run(request, split.Units, now);
                break;
            case PickerAnswer.Cancel cancel:
                _picker?.Cancelled(cancel.Token);
                break;
            case PickerAnswer.Shown shown:
                _picker?.Shown(shown.Token, now);
                break;
            case PickerAnswer.Gone gone:
                _picker?.Gone(gone.Token);
                break;
            case PickerAnswer.Ready:
                _picker?.Reloaded();
                break;
            case PickerAnswer.Onto onto:
                DropWatch.Reported(onto, now);
                break;
            case PickerAnswer.DropsMissing:
                _drops?.Missing();
                break;
            case PickerAnswer.Unknown unknown:
                _unknownAnswers++;

                if (_unknownAnswers <= MaxLoggedUnknownAnswers) _log($"the split picker sent something unexpected (logged {_unknownAnswers} of {MaxLoggedUnknownAnswers}): {unknown.Text}");

                break;
        }
    }
}
