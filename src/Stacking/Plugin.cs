using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using ExiledToolkit;
using ExiledToolkit.Game;
using ExiledToolkit.Kit;
using GameCore.HotUpdate;
using HarmonyLib;
using Stacking.Adapters;
using Stacking.Core;

namespace Stacking;

[BepInPlugin(Guid, "Stacking", Version)]
[BepInDependency(ToolkitGuid, ">=0.20.0")]
public sealed class Plugin : BasePlugin
{
    private const string Guid = "com.dev.survivallog.stacking";
    private const string Version = "0.10.1";
    private const string ToolkitGuid = "com.dev.survivallog.exiledtoolkit";
    private const int MaxLoggedFailures = 3;

    /// <summary>Stack decision lines add up over a long session, so past 1 MB the file starts again.</summary>
    private const long MaxLogFileBytes = 1024 * 1024;

    public override void Load()
    {
        // Bound before the categories so it shows first.
        var globalEntry = Config.Bind("StackLimits", "Global", StackLimits.KeepGame, StackCategories.GlobalDescription);
        var limitEntries = BindLimits();
        var isUninstallPrep = Config.Bind("Uninstall", "UninstallPrep", false, UninstallPrep.Description);

        // A cook already counted one way has to finish the same way, so the cooking rule waits for the next start.
        ModUiSize.Bind(Config, "Stacking");

        var isCountingWholeStacks = Config.Bind("Cooking", "CountWholeStacks", true, new ConfigDescription(
            "On: a cooking bench counts every item in a stack as an ingredient, the same as loose items, and uses up every item the dishes needed when the cooking finishes. Off: a whole stack counts as one ingredient, as it does without the mod. Takes effect at the next game start, so a cook already started finishes the same way it began.\n"
            + "开启：烹饪家具把堆叠里的每一件都算作食材，和散放的物品一样，烹饪完成时扣除菜品用掉的数量。关闭：一整堆只算一份食材，和没装模组时一样。下次启动游戏时生效，这样已经开始的烹饪会按开始时的方式完成。", null, "ModManager.Restart")).Value;

        // Off means the game's drags and right-clicks, which only an unpatched game gives, so this waits for the next start.
        var isSplitting = Config.Bind("Splitting", "Enabled", true, new ConfigDescription(
            "Hold Shift while you drop a stack to move half, Ctrl to move one, or Ctrl+Shift to choose how many. A right-click with the same keys splits the stack onto the nearest free spot in the same bag or storage. Off: drags and right-clicks work as they do without the mod. Takes effect at the next game start, because drags and right-clicks only work exactly as they do without the mod when the game starts with splitting off.\n"
            + "拖拽放下堆叠时按住 Shift 移动一半，按住 Ctrl 移动 1 件，按住 Ctrl+Shift 选择移动数量。按住同样的键右键点击，会把堆叠拆分到同一背包或储物空间里最近的空位。关闭：拖拽和右键和没装模组时一样。下次启动游戏时生效，因为只有在拆分关闭的状态下启动游戏，拖拽和右键才会和没装模组时完全一样。", null, "ModManager.Restart")).Value;

        var isMergingOnOrganize = Config.Bind("Organize", "MergeStacks", true,
            "On: Auto Organize in your bag or a storage first joins stacks of the same item up to the stack limit, then sorts. Off: Auto Organize only sorts, as it does without the mod.\n"
            + "开启：在背包或储物空间点击「一键整理」时，先把同种物品的堆叠合并到堆叠上限，再排序。关闭：「一键整理」只排序，和没装模组时一样。");

        var mixedStacks = Config.Bind(MixedStacks.Section, MixedStacks.Key, nameof(FreshnessMix.Off), new ConfigDescription(MixedStacks.Description,
            new AcceptableValueList<string>(MixedStacks.Choices), MixedStacks.ChoiceTags.Cast<object>().ToArray()));

        var log = new ModLog(Log, "stacking.log") { MaxFileBytes = MaxLogFileBytes };
        var hooks = new PatchKit(new Harmony(Guid), log.Write, MaxLoggedFailures);

        log.Write($"===== Stacking {Version} started");

        var canGuardFreshness = StackGuard.Apply(hooks, log.Write, log.WriteFileOnly);

        BagAddFreshness.Apply(hooks, log.Write, log.WriteFileOnly);
        OrganizeMerge.Apply(hooks, () => isMergingOnOrganize.Value, log.Write, log.WriteFileOnly);
        LiveSettings.Watch(isMergingOnOrganize, isOn => log.Write(isOn ? "Organize merges stacks before it sorts" : "Organize only sorts: Organize/MergeStacks is off"));

        if (canGuardFreshness)
        {
            MixedMerges.Apply(hooks, () => MixedStacks.Parse(mixedStacks.Value), log.Write, log.WriteFileOnly);
            LiveSettings.Watch(mixedStacks, value => log.Write($"food of different freshness: {MixedStacks.Parse(value)} (Freshness/MixedStacks)"));
        }
        else log.Write("food of different freshness never shares a stack, because the stack search could not be guarded");

        if (isCountingWholeStacks) Cooking.Apply(hooks, log.Write);
        else log.Write("cooking counts a stack as one ingredient: Cooking/CountWholeStacks is off");

        // A stack left over after a limit was lowered is still a stack, so the station rule doesn't wait on the guard.
        // The units kept out must start a stack of their own, so the station rule needs NewStacks, splitting or not.
        KeepStacksOutOfStations(hooks, log);

        StackTicker.Log = log.Write;
        var writer = new LimitWriter(canGuardFreshness, log.Write, log.WriteFileOnly);

        LiveSettings.Watch(() =>
        {
            var wanted = StackCategories.Wanted(limitEntries.ToDictionary(pair => pair.Key, pair => pair.Value.Value), globalEntry.Value);
            var wantedByCategory = UninstallPrep.Limits(wanted, isUninstallPrep.Value);

            writer.UseLimits(wantedByCategory);
            log.Write(isUninstallPrep.Value ? "Uninstall/UninstallPrep is on, so every stack limit is the game's until it is turned off" : $"stack limits: {Describe(wantedByCategory)}");
        }, limitEntries.Values.Append(globalEntry).Cast<ConfigEntryBase>().Append(isUninstallPrep).ToArray());
        StackTicker.Writer = writer;
        AddComponent<StackTicker>();
        LoadLimits.Apply(hooks, log.Write);
        SingleUseStacks.Apply(hooks, log.Write);
        OneUnitUse.Apply(hooks);
        CutMeat.Apply(hooks);
        BatchCrafting.Apply(hooks);

        if (ItemDetailHooks.Apply(hooks)) log.Write("a Ctrl-click on an item opens no item details");

        if (!isSplitting) log.Write("stacks are not split: Splitting/Enabled is off");
        else if (StackSplitting.Apply(hooks, log.Write, log.WriteFileOnly))
        {
            SplitTicker.Log = log.Write;
            AddComponent<SplitTicker>();
        }
    }

    private static void KeepStacksOutOfStations(PatchKit hooks, ModLog log)
    {
        if (!NewStacks.Apply(hooks))
        {
            log.Write("stacks can go into cooking stations whole this session: the units kept out could not start a stack of their own");

            return;
        }

        var mover = new StationMover(log.Write, log.WriteFileOnly);

        if (!StationGuard.Apply(hooks, mover, log.Write, log.WriteFileOnly)) return;

        StackTicker.Mover = mover;

        // Station moves hold the station screens' redraws to one per run of moves.
        ScreenRefresh.Apply(hooks, log.Write);
    }

    private Dictionary<int, ConfigEntry<int>> BindLimits()
    {
        var entries = new Dictionary<int, ConfigEntry<int>>();

        foreach (var category in Enum.GetValues(typeof(ItemCategory)).Cast<ItemCategory>().Where(c => c != ItemCategory.None))
        {
            var shown = StackCategories.For((int)category, category.ToString());

            entries[(int)category] = Config.Bind("StackLimits", category.ToString(), StackLimits.KeepGame, StackCategories.Describe(shown));
        }

        return entries;
    }

    private static string Describe(Dictionary<int, int> wantedByCategory) =>
        wantedByCategory.Count == 0
            ? "no limits set, the game's limits stand"
            : string.Join(", ", wantedByCategory.Select(pair => $"{(ItemCategory)pair.Key} {pair.Value}"));
}
