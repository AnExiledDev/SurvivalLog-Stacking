using System.Collections.Generic;

namespace Stacking.Core;

/// <summary>
/// The setting a player turns on before removing the mod. While it is on, every limit goes back to the game's, so the
/// next save load has the game split every bigger stack while the mod is still there to see it.
/// </summary>
public static class UninstallPrep
{
    public const string Description =
        "On: every stack limit goes back to the game's limit while this is on, whatever the settings above say. Use it before you remove the mod: turn it on, save, then load that save. The game splits every stack over its limit into new stacks where there is room and drops the rest on the ground. Put those away, save, quit, then delete Stacking.dll. Default off.\n"
        + "开启：开启期间所有堆叠上限恢复为游戏上限，不管上面的设置是多少。移除模组前使用：开启后存档，再读取这个存档。游戏会把超过上限的堆叠拆成新的堆叠放到空位里，放不下的掉在地上。把这些收好后存档，退出游戏，再删除 Stacking.dll。默认关闭。";

    /// <summary>The limits to write: none while the setting is on, so every item keeps the game's limit.</summary>
    public static Dictionary<int, int> Limits(Dictionary<int, int> wanted, bool isOn) => isOn ? new Dictionary<int, int>() : wanted;
}
