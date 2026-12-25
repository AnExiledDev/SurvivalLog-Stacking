using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;
using ExiledToolkit.Game;
using ExiledToolkit.Kit;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using Stacking.Core;
using ItemTable = Il2CppSystem.Collections.Generic.Dictionary<int, GameCore.HotUpdate.Config_Item>;
using RecipeTable = Il2CppSystem.Collections.Generic.Dictionary<int, GameCore.HotUpdate.Config_CookingRecipe>;

namespace Stacking.Adapters;

/// <summary>
/// Writes the chosen stack limits onto the game's item table. The table only exists once the game has loaded it, so
/// the sweep tries every few seconds until it is there. The game builds its tables once, at start, so after one full
/// write nothing is swept again until the limits change. New limits from the settings land at the next sweep, and an
/// item no longer raised gets the game's limit back.
/// A full write reads and writes every item, so it runs a slice of about two milliseconds a frame until it is done.
/// </summary>
internal sealed class LimitWriter
{
    private const double SliceMilliseconds = 2;

    private IReadOnlyDictionary<int, int> _wantedByCategory = new Dictionary<int, int>();
    private readonly bool _canGuardFreshness;
    private readonly Action<string> _log;
    private readonly Action<string> _logFileOnly;

    /// <summary>Each item's limit as the game first defined it, before this mod wrote over it.</summary>
    private readonly Dictionary<int, int> _gameLimits = new();

    private readonly Dictionary<int, int[]> _singleProducts = new();

    /// <summary>True while the write runs for a save about to load, when the stacks still in memory belong to the old game.</summary>
    private bool _isLoading;

    /// <summary>The tables the last full write went to; null until one is done, and again once the limits change.</summary>
    private TableStamp? _lastStamp;

    /// <summary>The full write in progress, and the tables it reads.</summary>
    private SlicedJob? _job;
    private TableStamp _jobStamp;
    private readonly Stopwatch _slice = new();
    private readonly Func<bool> _isSliceSpent;

    /// <summary>True when the limits written were raised for stacks the loaded game holds, which the next save load must not see.</summary>
    private bool _hasLeftovers;

    private bool _hasApplied;
    private bool _hasReportedWaiting;

    public LimitWriter(bool canGuardFreshness, Action<string> log, Action<string> logFileOnly)
    {
        _canGuardFreshness = canGuardFreshness;
        _log = log;
        _logFileOnly = logFileOnly;
        _isSliceSpent = () => _slice.Elapsed.TotalMilliseconds >= SliceMilliseconds;
    }

    /// <summary>True while a full write is spread over frames; the ticker then calls <see cref="Continue"/> every frame.</summary>
    public bool IsWriting => _job != null;

    /// <summary>True once a full write of the current limits is done; the ticker then stops sweeping until the limits change.</summary>
    public bool IsWritten => _job == null && _lastStamp != null;

    /// <summary>True when the next sweep should not wait its turn: a loaded stack could be used for free until then.</summary>
    public bool IsDue { get; private set; }

    /// <summary>
    /// Set on the main thread, where the sweep runs. The next sweep writes them and reports them in full; a write in
    /// progress stops, since it was planned for the old limits.
    /// </summary>
    public void UseLimits(IReadOnlyDictionary<int, int> wantedByCategory)
    {
        _wantedByCategory = wantedByCategory;
        _hasApplied = false;
        _lastStamp = null;
        _job = null;
    }

    /// <summary>Starts a full write once the tables are loaded, unless the current limits are already written, and runs its first slice.</summary>
    public void Sweep()
    {
        IsDue = false;

        if (IsWritten || !TryTables(out var config, out var table)) return;

        var stamp = Stamp(config, table);

        if (config._Config_CookingRecipe_Dict is not { Count: > 0 } recipes)
        {
            // Writing before then would raise every dish.
            ReportWaitingForRecipes();

            return;
        }

        _jobStamp = stamp;
        _job = new SlicedJob(Steps(config, table, recipes, stamp));
        Continue();
    }

    /// <summary>
    /// The next slice of the full write. A table replaced since the write began starts it over on the new one, so no
    /// write lands on a table the game no longer reads.
    /// </summary>
    public void Continue()
    {
        if (_job is not { } job) return;

        if (!TryTables(out var config, out var table))
        {
            _job = null;

            return;
        }

        if (Stamp(config, table) != _jobStamp)
        {
            _job = null;
            Sweep();

            return;
        }

        _slice.Restart();

        try
        {
            if (job.Advance(_isSliceSpent)) _job = null;
        }
        catch
        {
            _job = null;

            throw;
        }
    }

    /// <summary>
    /// Runs the whole write now, in this frame. The game reads the limits while a save loads and splits any stack above
    /// them, so the write must be done by then, even when the player loads a save the moment the game starts. Limits
    /// raised for stacks left over in the game being closed are taken back first, so the load splits those stacks.
    /// </summary>
    public void WriteBeforeLoad()
    {
        if (_hasLeftovers)
        {
            _hasLeftovers = false;
            _lastStamp = null;
            _job = null;
        }

        _isLoading = true;

        try
        {
            WriteNow();
        }
        finally
        {
            _isLoading = false;
        }
    }

    /// <summary>
    /// A stack the load left above a limit of 1 needs the same help as one left over when a limit is lowered, so the
    /// next frame writes the limits again with the loaded stacks in view.
    /// </summary>
    public void CheckAfterLoad(ItemManager items)
    {
        if (!IsWritten || !TryTables(out var config, out _)) return;

        if (!StackLimits.HasLeftovers(HeldStacks(items), StackGuard.GameSingles, id => config.Get_Config_Item(id)?._StackLimit_k__BackingField ?? 0)) return;

        _lastStamp = null;
        IsDue = true;
    }

    private void WriteNow()
    {
        if (IsWriting) Continue();
        else Sweep();

        if (_job is not { } job) return;

        try
        {
            if (job.Advance(Never)) _job = null;
        }
        catch
        {
            _job = null;

            throw;
        }
    }

    private static readonly Func<bool> Never = () => false;

    private static bool TryTables([NotNullWhen(true)] out ConfigManager? config, [NotNullWhen(true)] out ItemTable? table)
    {
        config = GameSingleton.Existing<ConfigManager>();
        table = config?._Config_Item_Dict;

        return config != null && table != null && table.Count > 0;
    }

    private static TableStamp Stamp(ConfigManager config, ItemTable table)
    {
        var recipes = config._Config_CookingRecipe_Dict;

        return new TableStamp(table.Pointer.ToInt64(), table.Count, recipes?.Pointer.ToInt64() ?? 0, recipes?.Count ?? 0);
    }

    /// <summary>
    /// The full write, one item a step: the dishes the recipes make, every item's row, the plan, then each limit. The
    /// guard learns of every item about to be raised before the first limit is written.
    /// </summary>
    private IEnumerable<bool> Steps(ConfigManager config, ItemTable table, RecipeTable recipes, TableStamp stamp)
    {
        var outputs = new List<RecipeOutputs>(recipes.Count);

        foreach (var recipe in recipes.Values)
        {
            if (recipe == null) continue;

            outputs.Add(new RecipeOutputs(recipe._PerfectItemID_k__BackingField, recipe._GoodItemID_k__BackingField, recipe._NormalItemID_k__BackingField, recipe._FailItemID_k__BackingField));

            yield return true;
        }

        var cookedItems = StackLimits.CookedItems(outputs);
        var items = new List<Config_Item>(table.Count);
        var rows = new List<ItemRow>(table.Count);

        foreach (var item in table.Values)
        {
            if (item == null) continue;

            items.Add(item);
            rows.Add(GameRow(item, cookedItems));

            yield return true;
        }

        var leftovers = _isLoading ? new HashSet<int>() : HeldStacks(SplitScene.LiveItems());
        var compostProducts = StackLimits.CompostProducts(config.TryGet_Config_GlobalSetting("Compost_TierProducts")?.Params3);
        var plan = StackLimits.Plan(rows, _wantedByCategory, _canGuardFreshness, leftovers, compostProducts);

        _hasLeftovers = plan.NoJoins.Count > 0;

        yield return true;

        var neverSpoils = StackLimits.NeverSpoiling(rows);

        yield return true;

        StackGuard.NewlyStackable = StackLimits.GuardedWhileWriting(StackGuard.NewlyStackable, plan.NewlyStackable);
        StackGuard.NoJoins = plan.NoJoins;
        StackGuard.NeverSpoils = neverSpoils;
        StackGuard.GameSingles = StackLimits.GameSingles(rows);

        yield return true;

        var written = 0;

        for (var i = 0; i < items.Count; i++)
        {
            if (Write(items[i], StackLimits.LimitFor(plan, rows[i]))) written++;

            yield return true;
        }

        StackGuard.NewlyStackable = plan.NewlyStackable;

        yield return true;

        Report(rows, plan, written, neverSpoils);
        _lastStamp = stamp;
    }

    /// <summary>Each value read straight from the row's fields, which is what its properties return.</summary>
    private ItemRow GameRow(Config_Item item, IReadOnlySet<int> cookedItems)
    {
        var id = item._ID_k__BackingField;

        if (!_gameLimits.TryGetValue(id, out var gameLimit)) _gameLimits[id] = gameLimit = item._StackLimit_k__BackingField;

        return new ItemRow(id, item._Category_k__BackingField, gameLimit, item._UseTimes_k__BackingField, item._Life_k__BackingField, cookedItems.Contains(id), !item._CantUse_k__BackingField,
            RotsInto: RotProducts(item));
    }

    /// <summary>Most items share one product, so the common lists are kept instead of made again for each of them.</summary>
    private IReadOnlyList<int>? RotProducts(Config_Item item)
    {
        if (item._It_Rot_Product_Id_k__BackingField is not { Count: > 0 } products) return null;

        if (products.Count == 1)
        {
            var id = products[0];

            return _singleProducts.TryGetValue(id, out var single) ? single : _singleProducts[id] = new[] { id };
        }

        var all = new int[products.Count];

        for (var i = 0; i < all.Length; i++) all[i] = products[i];

        return all;
    }

    /// <summary>The items the loaded game holds a stack of. None before a save is loaded.</summary>
    private static IReadOnlySet<int> HeldStacks(ItemManager? items)
    {
        var held = new HashSet<int>();

        if (items?.Cache is not { } cache) return held;

        foreach (var item in cache.Values)
        {
            if (item != null && item.ItemCount > 1) held.Add(item.ItemConfigId);
        }

        return held;
    }

    private static bool Write(Config_Item item, int limit)
    {
        if (item._StackLimit_k__BackingField == limit) return false;

        item._StackLimit_k__BackingField = limit;

        return true;
    }

    private void ReportWaitingForRecipes()
    {
        if (_hasReportedWaiting) return;

        _hasReportedWaiting = true;
        _log("the item table is loaded but the cooking recipe table is not; stack limits wait for it, so no limit is raised until then");
    }

    private void Report(List<ItemRow> rows, StackPlan plan, int written, IReadOnlySet<int> neverSpoils)
    {
        if (_hasApplied)
        {
            if (written > 0) _log($"{written} stack limits written again, for a reloaded item table or for stacks above their limit");

            return;
        }

        _hasApplied = true;
        _log($"stack limits written for {written} items, {plan.Limits.Count} raised, {plan.NewlyStackable.Count} of which the game never stacked");
        _log($"{plan.NewlyStackable.Count(neverSpoils.Contains)} of the newly stackable items never spoil, so when they were picked up does not keep them apart");

        // Grouping every item by category is the costliest part of the report and only feeds the log file, so it runs
        // off the main thread; the rows and the plan are not changed after the write.
        Task.Run(() =>
        {
            try
            {
                foreach (var line in StackLimits.Describe(rows, plan, CategoryName)) _logFileOnly(line);
            }
            catch (Exception)
            {
                // The per-category lines are only for the log file; the limits are already written.
            }
        });
    }

    private static string CategoryName(int category) =>
        Enum.IsDefined(typeof(ItemCategory), category) ? ((ItemCategory)category).ToString() : $"category {category}";
}
