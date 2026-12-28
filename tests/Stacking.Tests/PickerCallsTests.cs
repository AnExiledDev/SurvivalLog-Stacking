using System.Text.Json;
using Stacking.Core;
using Xunit;

namespace Stacking.Tests;

public class PickerCallsTests
{
    private static readonly PickedStack Carrots = new("Farmer's \"Best\" Carrot", "Res/Food/carrot.png", 20);

    [Fact]
    public void The_picker_opens_with_its_token_the_most_it_may_split_and_the_amount_it_suggests()
    {
        Assert.StartsWith("window.__slstacking.open(4,19,10,{", PickerCalls.Open(4, 19, 10, isChinese: false, Carrots));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_picker_words_are_in_the_games_language(bool isChinese)
    {
        var words = Arguments(PickerCalls.Open(4, 19, 10, isChinese, Carrots))[3];

        Assert.Equal(Texts.PickerTitle.Pick(isChinese), words.GetProperty("title").GetString());
        Assert.Equal(Texts.PickerHint.Pick(isChinese), words.GetProperty("hint").GetString());
        Assert.Equal(Texts.PickerHalf.Pick(isChinese), words.GetProperty("half").GetString());
        Assert.Equal(Texts.PickerMax.Pick(isChinese), words.GetProperty("max").GetString());
        Assert.Equal(Texts.PickerCancel.Pick(isChinese), words.GetProperty("cancel").GetString());
        Assert.Equal(Texts.PickerSplit.Pick(isChinese), words.GetProperty("split").GetString());
        Assert.Equal(Texts.PickerLeft.Pick(isChinese), words.GetProperty("left").GetString());
    }

    [Fact]
    public void The_picker_is_told_which_stack_it_splits()
    {
        var stack = Arguments(PickerCalls.Open(4, 19, 10, isChinese: false, Carrots))[4];

        Assert.Equal("Farmer's \"Best\" Carrot", stack.GetProperty("name").GetString());
        Assert.Equal("Res/Food/carrot.png", stack.GetProperty("icon").GetString());
        Assert.Equal(20, stack.GetProperty("count").GetInt32());
    }

    [Fact]
    public void A_stack_the_game_has_no_name_or_picture_for_still_opens_the_picker()
    {
        var stack = Arguments(PickerCalls.Open(4, 19, 10, isChinese: false, new PickedStack(Name: null, Icon: null, 20)))[4];

        Assert.Equal((JsonValueKind.Null, JsonValueKind.Null), (stack.GetProperty("name").ValueKind, stack.GetProperty("icon").ValueKind));
    }

    /// <summary>A page that reloaded has no picker script, so the call itself must answer gone for it.</summary>
    [Fact]
    public void A_check_asks_the_picker_and_answers_gone_itself_when_the_page_lost_the_script()
    {
        Assert.Equal("window.__slstacking?window.__slstacking.check(4):window.vuplex&&window.vuplex.postMessage(\"slmod|stacking|gone|4\")",
            PickerCalls.Check(4));
    }

    /// <summary>What an open call hands the page, read as JSON.</summary>
    private static JsonElement Arguments(string call) =>
        JsonDocument.Parse("[" + call["window.__slstacking.open(".Length..^1] + "]").RootElement;
}
