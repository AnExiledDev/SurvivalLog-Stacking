using Stacking.Core;
using Xunit;

namespace Stacking.Tests;

/// <summary>
/// The split ticker's steps. The split picker holds the game's keys and clicks while it is open, and only its own step
/// gives them back, so a step before it that fails every frame must not stop it, or the player is stuck until they quit.
/// </summary>
public class FrameStepsTests
{
    [Fact]
    public void a_failing_step_does_not_stop_the_steps_after_it()
    {
        var ran = new List<string>();
        Action<float>[] steps =
        [
            _ => ran.Add("first"),
            _ => throw new InvalidOperationException("broken"),
            _ => ran.Add("picker"),
        ];

        Assert.Throws<InvalidOperationException>(() => FrameSteps.RunAll(1f, steps));
        Assert.Equal(new[] { "first", "picker" }, ran);
    }

    [Fact]
    public void the_first_failure_is_the_one_passed_on()
    {
        Action<float>[] steps =
        [
            _ => throw new InvalidOperationException("first"),
            _ => throw new ArgumentException("second"),
        ];

        var thrown = Assert.Throws<InvalidOperationException>(() => FrameSteps.RunAll(1f, steps));

        Assert.Equal("first", thrown.Message);
    }

    [Fact]
    public void every_step_gets_the_frame_time_and_nothing_is_thrown_when_all_work()
    {
        var times = new List<float>();
        var steps = new Action<float>[] { times.Add, times.Add };

        FrameSteps.RunAll(2.5f, steps);

        Assert.Equal(new[] { 2.5f, 2.5f }, times);
    }
}
