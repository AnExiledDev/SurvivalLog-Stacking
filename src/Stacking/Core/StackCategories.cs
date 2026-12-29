using System.Collections.Generic;
using System.Linq;

namespace Stacking.Core;

// text-rules: this file builds the config descriptions Plugin binds, which keep both languages.

/// <summary>The lowest and highest stack limit the game's item table gives the items of one category.</summary>
public readonly record struct GameLimit(int Lowest, int Highest)
{
    public string Text(string between) => Lowest == Highest ? $"{Lowest}" : $"{Lowest}{between}{Highest}";
}

/// <summary>
/// One of the game's item categories as its config entry shows it: the limit this mod suggests (0 for none), the game's
/// own limit (none for a category the game has no items in), and what the category holds, in English and in Chinese.
/// Every entry defaults to <see cref="StackLimits.KeepGame"/>; the suggestion is only shown.
/// </summary>
public sealed record StackCategory(int Id, int Suggested, GameLimit? Game, string Holds, string HoldsChinese);

public static class StackCategories
{
    private static readonly GameLimit One = new(1, 1);

    /// <summary>
    /// Every category of the game's ItemCategory, by its number. The game limits and example items were taken from the
    /// item table of game version 1.1.18317, and for Pets and Feed from 1.2.24311. Furniture, story, quest and other one-off items get no suggestion;
    /// materials, seeds and everyday consumables get a suggested limit above the game's.
    /// </summary>
    public static readonly IReadOnlyList<StackCategory> All = new StackCategory[]
    {
        new(1, 20, One,
            "Stack size for Food, such as Cookies, Bread and Canned Luncheon Meat. Only food with the same freshness shares a stack, unless Freshness MixedStacks is on.",
            "食物的堆叠数量，如饼干、面包、午餐肉罐头。只有剩余保质期相同的食物才会堆叠在一起，除非打开了 Freshness MixedStacks。"),
        new(2, 10, One,
            "Stack size for Meds, such as Vitamins, Bandage and Adhesive Bandage. Vitamins and some other meds spoil like food, so only meds with the same freshness share a stack, unless Freshness MixedStacks is on.",
            "药物的堆叠数量，如维生素、急救绷带、创可贴。维生素、治疗药等药物和食物一样有保质期，只有剩余保质期相同的才会堆叠在一起，除非打开了 Freshness MixedStacks。"),
        new(3, 0, One,
            "Stack size for Books, such as Woodworking Basics and Gardening Manual.",
            "书籍的堆叠数量，如木工入门、园艺手册。"),
        new(4, 0, One,
            "Stack size for Electronics, such as the Game Console.",
            "电器的堆叠数量，如游戏机。"),
        new(5, 10, One,
            "Stack size for Household items, such as Cigarettes, Paper Crane and Paper Airplane.",
            "日用品的堆叠数量，如卷烟、千纸鹤、纸飞机。"),
        new(6, 0, One,
            "Stack size for Tools, such as Lockpick, Crowbar and Pliers.",
            "工具的堆叠数量，如开锁器、撬棍、工具钳。"),
        new(7, 0, new GameLimit(1, 10),
            "Stack size for Pets, such as Pet Food, Dog Food and Cat Litter.",
            "宠物的堆叠数量，如宠物粮、狗粮、猫砂。"),
        new(8, 0, One,
            "Stack size for Packaging, such as the Random Materials Pack (x8).",
            "包裹的堆叠数量，如随机材料包X8。"),
        new(9, 99, One,
            "Stack size for Materials, such as Wood Chips, Scrap Metal and Wire.",
            "材料的堆叠数量，如木片、铁皮、铁丝。"),
        new(10, 99, One,
            "Stack size for Seeds, such as Carrot Seeds, Potato Seeds and Tomato Seeds. Seeds of one kind usually share a stack.",
            "种子的堆叠数量，如胡萝卜种子、土豆种子、西红柿种子。同一种种子通常会堆叠在一起。"),
        new(11, 20, One,
            "Stack size for Fertilizer, such as Basic Fertilizer and Compound Fertilizer.",
            "肥料的堆叠数量，如基础肥料、复合肥料。"),
        new(12, 0, One,
            "Stack size for Traps, such as Simple Mousetrap and Iron Animal Trap. Traps can be used again and again, so they keep the game's limit.",
            "陷阱的堆叠数量，如简易捕鼠夹、铁制捕兽夹。陷阱可以反复使用，所以保持游戏上限。"),
        new(13, 20, One,
            "Stack size for Fuel, such as Gas Canister, Diesel and Common Alcohol.",
            "燃料的堆叠数量，如卡式气瓶、柴油、普通酒精。"),
        new(14, 0, One,
            "Stack size for Furniture Packages, such as Old Guitar Package and Shredder Package.",
            "家具包裹的堆叠数量，如老吉他包裹、粉碎机包裹。"),
        new(15, 10, One,
            "Stack size for Plants, such as Daisy, Pansy and Rose.",
            "花卉的堆叠数量，如雏菊、三色堇、蔷薇。"),
        new(16, 10, One,
            "Stack size for Throwables, such as Molotov Cocktail and Rotten Meat Strip. Rotten meat spoils like food, so only pieces with the same freshness share a stack, unless Freshness MixedStacks is on.",
            "投掷物的堆叠数量，如燃烧瓶、腐肉条。腐肉和食物一样有保质期，只有剩余保质期相同的才会堆叠在一起，除非打开了 Freshness MixedStacks。"),
        new(17, 0, One,
            "Stack size for Robot Modules, such as Compact Battery Pack and Harvest Module.",
            "机器人模块的堆叠数量，如轻便电池组、收获模块。"),
        new(18, 0, One,
            "Stack size for Story Items, such as Mysterious Envelope and Note.",
            "剧情道具的堆叠数量，如神秘信封、纸条。"),
        new(19, 0, One,
            "Stack size for Collectibles, such as Gold Bar, Diamond Ring and Artistic Sculpture.",
            "收藏品的堆叠数量，如金条、钻石戒指、艺术雕塑。"),
        new(20, 0, One,
            "Stack size for Records, such as \"The Long Night\" and \"The Way Home\".",
            "唱片的堆叠数量，如唱片《长夜》、唱片《归途》。"),
        new(21, 30, new GameLimit(1, 10),
            "Stack size for Renovation Materials, such as wallpaper and flooring. Dyes can be used again and again, so they keep the game's limit.",
            "装修材料的堆叠数量，如墙纸、地板。染料可以反复使用，所以保持游戏上限。"),
        new(22, 0, One,
            "Stack size for Quest Items, such as Garage Key and Cold Storage Key.",
            "任务道具的堆叠数量，如车库钥匙、冷库钥匙。"),
        new(23, 0, One,
            "Stack size for Feed, such as Poultry Feed, Rabbit Grass Cake and Fish Feed.",
            "饲料的堆叠数量，如禽粮、兔草饼、鱼饲料。"),
    };

    /// <summary>
    /// The categories the Global setting raises: the everyday ones this mod suggests a limit for. Furniture, tools,
    /// books, story items and other one-offs only go up when their own setting is set.
    /// </summary>
    public static IReadOnlySet<int> GlobalCategories { get; } = All.Where(category => category.Suggested > 0).Select(category => category.Id).ToHashSet();

    public const string GlobalDescription =
        "One stack size for Food, Meds, Household, Materials, Seeds, Fertilizer, Fuel, Plants, Throwables and Renovation Materials at once. A category you set to a number above 0 uses its own number instead. Tools, books, furniture and other one-off items only change through their own setting. Default 0, which changes nothing, highest 999.\n"
        + "一次设置食物、药物、日用品、材料、种子、肥料、燃料、花卉、投掷物和装修材料的堆叠数量。单独设为大于 0 的类别使用它自己的数值。工具、书籍、家具等一次性物品只按它们自己的设置。默认 0，不做任何改变，最高 999。";

    /// <summary>
    /// The limit to use per category: the Global limit for every everyday category, then each category's own number
    /// above 0 on top, higher or lower than Global. Categories left at 0 with no Global limit are left out, so they
    /// keep the game's limit.
    /// </summary>
    public static Dictionary<int, int> Wanted(IReadOnlyDictionary<int, int> setByCategory, int global)
    {
        var wanted = new Dictionary<int, int>();
        var globalLimit = StackLimits.Clamp(global);

        if (globalLimit > 0)
        {
            foreach (var id in GlobalCategories) wanted[id] = globalLimit;
        }

        foreach (var (id, value) in setByCategory)
        {
            var limit = StackLimits.Clamp(value);

            if (limit > 0) wanted[id] = limit;
        }

        return wanted;
    }

    /// <summary>
    /// The category with this number, or, for one the game adds later, a plain entry under its key name that keeps the
    /// game's limit.
    /// </summary>
    public static StackCategory For(int id, string key) =>
        All.FirstOrDefault(category => category.Id == id)
        ?? new StackCategory(id, 0, null, $"Stack size for {key} items.", $"{key} 类物品的堆叠数量。");

    /// <summary>The config text: what the category holds, the game's limit, the default and this mod's suggestion, in English then Chinese.</summary>
    public static string Describe(StackCategory category)
    {
        var game = category.Game;
        var suggested = category.Suggested > 0 ? $", suggested {category.Suggested}" : "";
        var suggestedChinese = category.Suggested > 0 ? $"，建议 {category.Suggested}" : "";
        var limits = game is null
            ? $"Default {StackLimits.KeepGame}{suggested}, highest {StackLimits.Highest}"
            : $"Game limit {game.Value.Text(" to ")}, default {StackLimits.KeepGame}{suggested}, highest {StackLimits.Highest}";
        var limitsChinese = game is null
            ? $"默认 {StackLimits.KeepGame}{suggestedChinese}，最高 {StackLimits.Highest}"
            : $"游戏上限 {game.Value.Text(" 至 ")}，默认 {StackLimits.KeepGame}{suggestedChinese}，最高 {StackLimits.Highest}";

        var takesGlobal = GlobalCategories.Contains(category.Id);
        var zero = takesGlobal ? "0 uses the Global setting, or the game's limit while Global is 0." : "0 keeps the game's limit.";
        var zeroChinese = takesGlobal ? "设为 0 时使用 Global 设置，Global 也为 0 时保持游戏上限。" : "设为 0 保持游戏上限。";

        return $"{category.Holds} {limits}. {zero} Dishes from cooking recipes and items with more than one use always keep the game's limit.\n"
            + $"{category.HoldsChinese}{limitsChinese}。{zeroChinese}烹饪配方做出的菜品和可多次使用的物品始终保持游戏上限。";
    }
}
