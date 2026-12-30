using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Xunit;

namespace Stacking.Tests;

/// <summary>
/// The stack search reads the item being placed out of the check the game passes in, by looking for the one ItemData it
/// holds. These are the places in the game that pass such a check. They're found by the method that makes the check,
/// because the compiler numbers the class and the number changes between game versions.
/// </summary>
[Trait("Category", "GameBuild")]
public class StackSearchGameBuildTests
{
    [Theory]
    [InlineData("ExecuteMoveBag")]
    [InlineData("TryQuickMoveItem")]
    [InlineData("CanBagAcceptStacks")]
    [InlineData("HasPlaceFor")]
    [InlineData("TrySplitStackTo")]
    public void The_check_the_game_makes_there_holds_exactly_one_item(string method)
    {
        using var file = File.OpenRead(HotUpdate());
        using var pe = new PEReader(file);
        var reader = pe.GetMetadataReader();

        var checks = reader.TypeDefinitions.Select(reader.GetTypeDefinition)
            .Where(type => IsInItemManager(reader, type) && ChecksAnItem(reader, type, method))
            .ToArray();

        Assert.Single(checks);
        Assert.Equal(1, checks[0].GetProperties().Count(property => IsItem(reader, reader.GetPropertyDefinition(property))));
    }

    private static bool IsInItemManager(MetadataReader reader, TypeDefinition type) =>
        !type.GetDeclaringType().IsNil && reader.GetString(reader.GetTypeDefinition(type.GetDeclaringType()).Name) == "ItemManager";

    /// <summary>True when the class has a check made inside the method that takes one item and answers yes or no.</summary>
    private static bool ChecksAnItem(MetadataReader reader, TypeDefinition type, string method) =>
        type.GetMethods().Select(reader.GetMethodDefinition).Any(check =>
        {
            if (!reader.GetString(check.Name).StartsWith($"_{method}_b__", StringComparison.Ordinal)) return false;

            var signature = reader.GetBlobReader(check.Signature);

            signature.ReadSignatureHeader();

            return signature.ReadCompressedInteger() == 1 && signature.ReadSignatureTypeCode() == SignatureTypeCode.Boolean && IsItem(reader, ref signature);
        });

    private static bool IsItem(MetadataReader reader, PropertyDefinition property)
    {
        var signature = reader.GetBlobReader(property.Signature);

        signature.ReadSignatureHeader();
        signature.ReadCompressedInteger();

        return IsItem(reader, ref signature);
    }

    private static bool IsItem(MetadataReader reader, ref BlobReader signature)
    {
        if (signature.ReadSignatureTypeCode() != SignatureTypeCode.TypeHandle) return false;

        var type = signature.ReadTypeHandle();

        return type.Kind == HandleKind.TypeDefinition && reader.GetString(reader.GetTypeDefinition((TypeDefinitionHandle)type).Name) == "ItemData";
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
