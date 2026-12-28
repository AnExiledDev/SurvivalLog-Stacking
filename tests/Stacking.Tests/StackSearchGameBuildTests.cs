using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Xunit;

namespace Stacking.Tests;

/// <summary>
/// The stack search reads the item being placed out of the check the game passes in. The compiler numbers the classes
/// that hold those checks, so a game update can renumber them; then a stack is matched against no item at all.
/// </summary>
[Trait("Category", "GameBuild")]
public class StackSearchGameBuildTests
{
    [Theory]
    [InlineData("__c__DisplayClass104_0", "ExecuteMoveBag", "item")]
    [InlineData("__c__DisplayClass97_0", "TryQuickMoveItem", "item")]
    [InlineData("__c__DisplayClass151_1", "CanBagAcceptStacks", "target")]
    [InlineData("__c__DisplayClass161_0", "HasPlaceFor", "item")]
    [InlineData("__c__DisplayClass472_0", "TrySplitStackTo", "src")]
    public void The_check_the_game_makes_there_still_holds_the_item_the_mod_reads(string closure, string method, string item)
    {
        using var file = File.OpenRead(HotUpdate());
        using var pe = new PEReader(file);
        var reader = pe.GetMetadataReader();

        var type = reader.TypeDefinitions.Select(reader.GetTypeDefinition).Single(t =>
            reader.GetString(t.Name) == closure && !t.GetDeclaringType().IsNil && reader.GetString(reader.GetTypeDefinition(t.GetDeclaringType()).Name) == "ItemManager");

        Assert.Contains(type.GetMethods().Select(m => reader.GetString(reader.GetMethodDefinition(m).Name)), name => name.StartsWith($"_{method}_b__", StringComparison.Ordinal));
        Assert.Contains(type.GetProperties().Select(p => reader.GetString(reader.GetPropertyDefinition(p).Name)), name => name == item);
    }

    private static string HotUpdate()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var file = Path.Combine(dir.FullName, "game-ref", "BepInEx", "interop", "HotUpdate.dll");

            if (File.Exists(file)) return file;
        }

        throw new FileNotFoundException("no game-ref above the tests; run tools/refresh-game-ref.sh");
    }
}
