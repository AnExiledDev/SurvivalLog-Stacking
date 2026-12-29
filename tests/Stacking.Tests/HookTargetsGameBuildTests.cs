using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Xunit;

namespace Stacking.Tests;

/// <summary>
/// The hooks that take one item where the game would take a stack, and the ones around crafting and cutting. Each
/// needs its game method to exist under that name, with the parameters the hook reads by name, and needs the mod to
/// put it in at start.
/// </summary>
[Trait("Category", "GameBuild")]
public class HookTargetsGameBuildTests
{
    [Theory]
    [InlineData("ItemManager", "ForceRemoveItem", "itemId")]
    [InlineData("RobotComponent", "TryInstallModule", null)]
    [InlineData("Furniture", "TryInsertTVGameCart", null)]
    [InlineData("Furniture", "OnCompressorStart", null)]
    [InlineData("DropItemManager", "CutGroundItem", "dropInstanceId")]
    [InlineData("Reducer_Web_ToolTable", "VerifyWorkbenchExactlyHolds", "filledItemIds")]
    [InlineData("ItemManager", "LoadItemsFromSave", null)]
    [InlineData("ItemManager", "FindStackableItem", "ownerId")]
    [InlineData("ItemManager", "OnQuickMoveItem", null)]
    [InlineData("ItemManager", "TryAddItemToBag", "timeScale")]
    [InlineData("ItemManager", "TryQuickMoveItem", null)]
    [InlineData("ItemManager", "ExecuteMoveBag", null)]
    [InlineData("ItemManager", "AddItem", "useTimes")]
    [InlineData("ItemManager", "ExecuteSwap", "dragId")]
    [InlineData("Reducer_Web_TradeUI", "DragItemCore", null)]
    [InlineData("Reducer_Web_TradeUI", "ClickItemCore", null)]
    public void The_game_still_has_the_method_with_the_parameter_the_hook_reads(string type, string method, string? parameter)
    {
        using var file = File.OpenRead(Path.Combine(Above("game-ref"), "BepInEx", "interop", "HotUpdate.dll"));
        using var pe = new PEReader(file);
        var reader = pe.GetMetadataReader();

        var found = reader.TypeDefinitions.Select(reader.GetTypeDefinition)
            .Where(t => reader.GetString(t.Name) == type)
            .SelectMany(t => t.GetMethods()).Select(reader.GetMethodDefinition)
            .Where(m => reader.GetString(m.Name) == method)
            .ToList();

        Assert.NotEmpty(found);

        if (parameter != null) Assert.Contains(found, m => m.GetParameters().Select(reader.GetParameter).Any(p => reader.GetString(p.Name) == parameter));
    }

    [Theory]
    [InlineData("OneUnitUse")]
    [InlineData("CutMeat")]
    [InlineData("BatchCrafting")]
    [InlineData("LoadLimits")]
    [InlineData("MixedMerges")]
    public void The_mod_puts_the_hooks_in_at_start(string hooks)
    {
        var plugin = File.ReadAllText(Path.Combine(Above("src"), "Stacking", "Plugin.cs"));

        Assert.Matches($@"(?m)^\s*{hooks}\.Apply\(hooks", plugin);
    }

    private static string Above(string folder)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, folder);

            if (Directory.Exists(path)) return path;
        }

        throw new DirectoryNotFoundException($"no {folder} above the tests");
    }
}
