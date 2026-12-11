using LotsofLoot.Models.Preset;
using LotsofLoot.Services;
using LotsofLoot.Utilities;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Utils;

namespace LotsofLoot.Helpers;

[Injectable]
public class TarcoinHelper(ConfigService configService, ItemHelper itemHelper, RandomUtil randomUtil, LotsOfLootLogger logger)
{
    private const double MaxShare = 0.95;
    private static readonly HashSet<MongoId> _money = [ItemTpl.MONEY_ROUBLES, ItemTpl.MONEY_DOLLARS, ItemTpl.MONEY_EUROS];

    /// <summary>
    /// Get the TarCoin limit the map's own data sets
    /// </summary>
    /// <param name="locationBase">Base data of the map</param>
    /// <returns>Most TarCoin stacks per raid, 0 when the map allows none</returns>
    public static int GetMapLimit(LocationBase locationBase)
    {
        var limit = locationBase.MaxItemCountInLocation?.FirstOrDefault(entry => entry.TemplateId == ItemTpl.MONEY_TARCOIN);

        return limit?.Value ?? 0;
    }

    /// <summary>
    /// Get how many TarCoin stacks a raid on a map may spawn
    /// </summary>
    /// <param name="locationBase">Base data of the map</param>
    /// <param name="tarcoins">TarCoin settings of the preset</param>
    /// <returns>The preset's limit for the map, else the map's own, 0 when none may spawn</returns>
    public static int GetLocationLimit(LocationBase locationBase, TarcoinPresetConfig tarcoins)
    {
        return tarcoins.MapLimits.TryGetValue(locationBase.Id.ToLowerInvariant(), out var limit) ? limit : GetMapLimit(locationBase);
    }

    /// <summary>
    /// Add a TarCoin stack to a loose spawn point's pool when it is in a marked room or can hold money
    /// </summary>
    /// <param name="locationBase">Base data of the map</param>
    /// <param name="spawnpoint">Spawn point whose pool is final apart from TarCoins</param>
    public void AddToLooseSpawnpoint(LocationBase locationBase, Spawnpoint spawnpoint)
    {
        var tarcoins = configService.LotsofLootPresetConfig.Tarcoins;
        if (
            !tarcoins.Enabled
            || GetLocationLimit(locationBase, tarcoins) <= 0
            || spawnpoint.Template?.Items is null
            || spawnpoint.ItemDistribution is null
        )
        {
            return;
        }

        var mapId = locationBase.Id.ToLowerInvariant();
        var share = spawnpoint.IsMarkedRoomSpawnpoint(mapId)
            ? tarcoins.MarkedRoomShare
            : spawnpoint.Template.Items.Any(item => _money.Contains(item.Template))
                ? tarcoins.LooseMoneyShare * GetMapMultiplier(mapId, tarcoins)
                : 0;

        var distribution = spawnpoint.ItemDistribution.ToList();
        var weight = WeightForShare(share, distribution.Sum(entry => entry.RelativeProbability ?? 0));
        if (weight <= 0)
        {
            return;
        }

        MongoId id = new();
        spawnpoint.Template.Items = [.. spawnpoint.Template.Items, new() { Id = id, Template = ItemTpl.MONEY_TARCOIN, ComposedKey = id }];
        distribution.Add(new() { ComposedKey = new() { Key = id }, RelativeProbability = weight });
        spawnpoint.ItemDistribution = distribution;
    }

    /// <summary>
    /// Add a TarCoin stack to a container's item pool when the preset lists the container
    /// </summary>
    /// <param name="locationBase">Base data of the map</param>
    /// <param name="containerId">Container template</param>
    /// <param name="lootDetails">Container's loot data, final apart from TarCoins</param>
    public void AddToStaticLoot(LocationBase locationBase, MongoId containerId, StaticLootDetails lootDetails)
    {
        var tarcoins = configService.LotsofLootPresetConfig.Tarcoins;
        if (
            !tarcoins.Enabled
            || GetLocationLimit(locationBase, tarcoins) <= 0
            || !tarcoins.Containers.TryGetValue(containerId, out var share)
            || lootDetails.ItemDistribution is null
        )
        {
            return;
        }

        share *= GetMapMultiplier(locationBase.Id.ToLowerInvariant(), tarcoins);
        var distribution = lootDetails.ItemDistribution.ToList();
        var weight = WeightForShare(share, distribution.Sum(entry => entry.RelativeProbability ?? 0));
        if (weight <= 0)
        {
            return;
        }

        distribution.Add(new() { Tpl = ItemTpl.MONEY_TARCOIN, RelativeProbability = (float)weight });
        lootDetails.ItemDistribution = distribution;

        if (logger.IsDebug())
        {
            logger.Debug($"TarCoins added to container {containerId} on {locationBase.Id} with weight {weight}");
        }
    }

    /// <summary>
    /// Give every TarCoin stack in a raid's loot the size the preset sets for where it spawned
    /// </summary>
    /// <param name="locationId">Map id</param>
    /// <param name="loot">Loose items and filled containers of the raid</param>
    public void ResizeStacks(string locationId, IEnumerable<SpawnpointTemplate> loot)
    {
        var tarcoins = configService.LotsofLootPresetConfig.Tarcoins;
        if (!tarcoins.Enabled)
        {
            return;
        }

        var mapId = locationId.ToLowerInvariant();
        var stackMax = itemHelper.GetItem(ItemTpl.MONEY_TARCOIN).Value?.Properties?.StackMaxSize ?? 1;

        foreach (var point in loot)
        {
            var size = point.IsContainer ? tarcoins.ContainerStack
                : point.IsMarkedRoomSpawnpoint(mapId) ? tarcoins.MarkedRoomStack
                : tarcoins.LooseStack;
            var max = Math.Clamp(size.Max, 1, stackMax);
            var min = Math.Clamp(size.Min, 1, max);

            foreach (var item in point.Items.Where(item => item.Template == ItemTpl.MONEY_TARCOIN))
            {
                item.Upd ??= new Upd();
                item.Upd.StackObjectsCount = randomUtil.GetInt(min, max);
            }
        }
    }

    /// <summary>
    /// Get the multiplier a map applies to its safe, register and loose money chances
    /// </summary>
    /// <param name="mapId">Map id in lower case</param>
    /// <param name="tarcoins">TarCoin settings of the preset</param>
    /// <returns>The preset's multiplier for the map, 1 when it sets none</returns>
    public static double GetMapMultiplier(string mapId, TarcoinPresetConfig tarcoins)
    {
        return tarcoins.MapShareMultipliers.GetValueOrDefault(mapId, 1);
    }

    // The weight that makes a TarCoin this share of the pool once it is added
    private static double WeightForShare(double share, double poolWeight)
    {
        if (!double.IsFinite(share) || share <= 0 || poolWeight <= 0)
        {
            return 0;
        }

        // A share of 1 or more would leave no room for the rest of the pool
        share = Math.Min(share, MaxShare);
        return poolWeight * share / (1 - share);
    }
}
