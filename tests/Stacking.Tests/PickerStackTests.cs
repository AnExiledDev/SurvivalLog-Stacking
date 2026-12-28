using Jint;
using Xunit;

namespace Stacking.Tests;

/// <summary>What the split picker shows about the stack it splits, and the amount it answers with. picker.js run in Jint on PickerFake.js.</summary>
public class PickerStackTests
{
    private const string Words = "{title:'Split stack',hint:'1 to {0}',half:'Half',max:'Max',cancel:'Cancel',split:'Split',left:'Left: {0}'}";

    [Fact]
    public void The_picker_shows_the_stack_and_how_many_stay_in_it()
    {
        var page = Open(max: 19, suggested: 10);

        Assert.Equal("Carrot x20", page.Text("one('sls-item').textContent"));
        Assert.Equal("Res/Food/carrot.png", page.Text("one('sls-ic').children[0].src"));
        Assert.Equal("Left: 10", page.Text("one('sls-left').textContent"));
    }

    /// <summary>The place it goes to may take fewer than the stack holds, so what stays is counted from the whole stack.</summary>
    [Fact]
    public void What_stays_is_counted_from_the_whole_stack_when_only_a_few_can_move()
    {
        var page = Open(max: 5, suggested: 5);

        Assert.Equal("Left: 15", page.Text("one('sls-left').textContent"));
    }

    [Theory]
    [InlineData("less", 9)]
    [InlineData("more", 11)]
    [InlineData("one", 1)]
    [InlineData("half", 10)]
    [InlineData("max", 19)]
    public void The_buttons_change_the_amount_the_picker_answers_with(string act, int units)
    {
        var page = Open(max: 19, suggested: 10);

        page.Run($"press('{act}'); press('split')");

        Assert.Equal($"slmod|stacking|split|7|{units}", page.Text("sent[sent.length - 1]"));
    }

    [Theory]
    [InlineData("less", 1)]
    [InlineData("more", 19)]
    public void The_step_buttons_stop_at_the_ends(string act, int units)
    {
        var page = Open(max: 19, suggested: units);

        page.Run($"press('{act}'); press('split')");

        Assert.Equal($"slmod|stacking|split|7|{units}", page.Text("sent[sent.length - 1]"));
    }

    [Fact]
    public void A_stack_without_a_picture_shows_no_empty_frame()
    {
        var page = Open(max: 19, suggested: 10, stack: "{name:'Carrot',icon:null,count:20}");

        Assert.True(page.Bool("one('sls-ic').hidden"));
    }

    [Fact]
    public void A_picture_that_will_not_load_shows_no_empty_frame_the_next_time_either()
    {
        const string Stack = "{name:'Carrot',icon:'Res/Food/gone.png',count:20}";
        var page = new Page();
        page.Run("broken.push('Res/Food/gone.png')");

        page.Run($"__slstacking.open(7, 19, 10, {Words}, {Stack})");
        Assert.True(page.Bool("one('sls-ic').hidden"));

        page.Run($"press('cancel'); __slstacking.open(8, 19, 10, {Words}, {Stack})");
        Assert.True(page.Bool("one('sls-ic').hidden"));
    }

    private static Page Open(int max, int suggested, string stack = "{name:'Carrot',icon:'Res/Food/carrot.png',count:20}")
    {
        var page = new Page();
        page.Run($"__slstacking.open(7, {max}, {suggested}, {Words}, {stack})");

        return page;
    }

    private sealed class Page
    {
        // The fake page has no selectors or clicks of its own: "one" finds an element by class, "press" clicks a button.
        private const string Helpers = @"
            var sent = [];
            window.vuplex = { postMessage: function (m) { sent.push(m); } };
            function find(node, test) {
              if (test(node)) return node;
              for (var i = 0; i < node.children.length; i++) {
                var found = find(node.children[i], test);
                if (found) return found;
              }
              return null;
            }
            function one(name) { return find(pickerRoot(), function (n) { return n.className === name; }); }
            function press(act) {
              var target = find(pickerRoot(), function (n) { return n.getAttribute('data-act') === act; });
              target.closest = function () { return target; };
              pickerRoot().listeners.click[0]({ target: target, stopPropagation: function () {} });
            }";

        private readonly Engine _engine = new();

        public Page()
        {
            _engine.Execute(Resource("Stacking.Tests.PickerFake.js"));
            _engine.Execute(Helpers);
            _engine.Execute(Resource("Stacking.picker.js"));
        }

        public void Run(string statements) => _engine.Execute(statements);

        public string Text(string expression) => _engine.Evaluate($"String({expression})").AsString();

        public bool Bool(string expression) => _engine.Evaluate($"!!({expression})").AsBoolean();

        private static string Resource(string name)
        {
            using var stream = typeof(PickerStackTests).Assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException(name + " is not embedded in the test assembly");
            using var reader = new StreamReader(stream);

            return reader.ReadToEnd();
        }
    }
}
