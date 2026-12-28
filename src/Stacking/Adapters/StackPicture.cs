using System;
using ExiledToolkit.Game;
using ExiledToolkit.Web;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Stacking.Core;

namespace Stacking.Adapters;

/// <summary>The name, picture and size of the stack the split picker asks about.</summary>
internal static class StackPicture
{
    /// <summary>Lets the Toolkit find the game's pictures ahead of the first split. Call it on the main thread.</summary>
    public static void Prepare() => WebIcons.StartScan();

    /// <summary>Never throws: the picker works without a name or a picture, so a failed read only leaves them out.</summary>
    public static PickedStack Of(ItemData source)
    {
        var count = source.ItemCount;

        try
        {
            var config = GameSingleton.Existing<ConfigManager>();
            var row = config?.Get_Config_Item(source.ItemConfigId);

            if (config == null || row == null) return new PickedStack(Name: null, Icon: null, count);

            var icon = WebIcons.Icons.Resolve(row.WebIcon) ?? WebIcons.Icons.Resolve(row.Icon);

            return new PickedStack(GameNames.ItemName(config, row), icon, count);
        }
        catch (Exception)
        {
            return new PickedStack(Name: null, Icon: null, count);
        }
    }
}
