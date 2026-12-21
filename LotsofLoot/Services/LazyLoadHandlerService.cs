using System.Diagnostics;
using LotsofLoot.Helpers;
using LotsofLoot.OnPresetUpdate;
using LotsofLoot.Utilities;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services;

namespace LotsofLoot.Services;

[Injectable(InjectionType.Singleton)]
public class LazyLoadHandlerService(
    LocationTable locationTable,
    ConfigService configService,
    LootRoomHelper lootRoomHelper,
    PoolMultipliers poolMultipliers,
#if SPT_5_0
    TarcoinHelper tarcoinHelper,
#endif
    LotsOfLootLogger logger
)
{
    private readonly record struct PoolModifier(double Modifier, MongoId Template);

    public void OnPostDBLoad()
    {
        var locations = locationTable.GetDictionary();

        foreach ((string locationId, Location location) in locations)
        {
            if (location.StaticLoot is not null)
            {
                location.StaticLoot.AddTransformer(lazyloadedStaticLootData =>
                {
                    HandleStaticLootLazyLoad(location, lazyloadedStaticLootData);

                    return lazyloadedStaticLootData;
                });
            }

            if (location.LooseLoot is not null)
            {
                location.LooseLoot.AddTransformer(lazyLoadedLooseLootData =>
                {
                    HandleLooseLootLazyLoad(locationId, location, lazyLoadedLooseLootData);

                    return lazyLoadedLooseLootData;
                });
            }
        }
    }

    private void HandleStaticLootLazyLoad(Location location, Dictionary<MongoId, StaticLootDetails>? staticLootData)
    {
        //This should not be null, but just in case.
        if (staticLootData is null)
        {
            return;
        }

        Stopwatch sw = Stopwatch.StartNew();
        foreach ((MongoId containerId, StaticLootDetails lootDetails) in staticLootData)
        {
            foreach (ItemDistribution itemDistribution in lootDetails.ItemDistribution)
            {
                if (itemDistribution.RelativeProbability == 0)
                {
                    logger.Warning($"Relative probability is 0? For container {containerId}");
                }
            }

            ChangeEmptyChance(containerId, lootDetails);

            LotsofLootItemHelper.NormalizeLootProbabilities(
                lootDetails.ItemDistribution,
                configService.LotsofLootPresetConfig.NormalizedStaticLootConfig,
                item => item.RelativeProbability,
                (item, weight) => item.RelativeProbability = (float)weight
            );

            ChangeRelativeProbabilityInContainer(containerId, lootDetails);

#if SPT_5_0
            tarcoinHelper.AddToStaticLoot(location.Base, containerId, lootDetails);
#endif
        }

        sw.Stop();
        logger.Info($"HandleStaticLootLazyLoad finished, took {sw.ElapsedMilliseconds}ms");
    }

    private void ChangeEmptyChance(MongoId containerId, StaticLootDetails lootDetails)
    {
        if (!configService.LotsofLootPresetConfig.Containers.TryGetValue(containerId, out double multiplier))
        {
            return;
        }

        ItemCountDistribution? empty = null;
        bool canHoldItems = false;

        foreach (ItemCountDistribution itemCount in lootDetails.ItemCountDistribution)
        {
            if (itemCount.Count == 0)
            {
                empty = itemCount;
            }
            else if (itemCount.RelativeProbability > 0)
            {
                canHoldItems = true;
            }
        }

        // SPT throws when no item count has a chance left, so a container that is always empty stays that way
        if (empty is null || !canHoldItems)
        {
            return;
        }

        empty.RelativeProbability = (float)((empty.RelativeProbability ?? 0) * Math.Max(multiplier, 0));

        if (logger.IsDebug())
        {
            logger.Debug($"Changed the chance of an empty container {containerId} to {empty.RelativeProbability}");
        }
    }

    private void ChangeRelativeProbabilityInContainer(MongoId containerId, StaticLootDetails lootDetails)
    {
        if (!poolMultipliers.ContainerProbability.TryGetValue(containerId, out var multipliers) || multipliers.Count == 0)
        {
            return;
        }

        List<ItemDistribution> distribution = [];

        foreach (ItemDistribution itemDistribution in lootDetails.ItemDistribution)
        {
            if (multipliers.TryGetValue(itemDistribution.Tpl, out double multiplier))
            {
                // SPT can still draw an item with a probability of 0, so an excluded item has to leave the list
                if (multiplier <= 0)
                {
                    continue;
                }

                itemDistribution.RelativeProbability = (float)((itemDistribution.RelativeProbability ?? 0) * multiplier);
            }

            distribution.Add(itemDistribution);
        }

        lootDetails.ItemDistribution = distribution;
    }

    private void HandleLooseLootLazyLoad(string locationId, Location location, LooseLoot? looseLootData)
    {
        //This should not be null, but just in case.
        if (looseLootData is null || looseLootData.Spawnpoints is null)
        {
            return;
        }

        Stopwatch sw = Stopwatch.StartNew();
        foreach (var spawnpoint in looseLootData.Spawnpoints)
        {
            ChangeRelativeProbabilityInPool(locationId, spawnpoint);
            ChangeProbabilityOfPool(locationId, spawnpoint);

            lootRoomHelper.AdjustLootRooms(locationId, spawnpoint);

#if SPT_5_0
            tarcoinHelper.AddToLooseSpawnpoint(location.Base, spawnpoint);
#endif

            //Todo: This still needs AddToRustedKeyRoom for streets
        }

        sw.Stop();
        logger.Info($"HandleLooseLootLazyLoad finished, took {sw.ElapsedMilliseconds}ms");
    }

    private void ChangeRelativeProbabilityInPool(string locationId, Spawnpoint spawnpoint)
    {
        // Run independently of per-item overrides. Apply those overrides afterward so a zero
        // multiplier still excludes the item and explicit boosts retain their configured effect.
        LotsofLootItemHelper.NormalizeLootProbabilities(
            spawnpoint.ItemDistribution ?? [],
            configService.LotsofLootPresetConfig.NormalizedLooseLootConfig,
            item => item.RelativeProbability,
            (item, weight) => item.RelativeProbability = weight
        );

        var config = poolMultipliers.RelativeProbability;

        if (config.Count == 0)
        {
            return;
        }

        Dictionary<string, PoolModifier>? modifiers = null;

        foreach (var item in spawnpoint.Template?.Items ?? [])
        {
            if (item.ComposedKey is null || !config.TryGetValue(item.Template, out double modifier))
            {
                continue;
            }

            modifiers ??= [];

            // Mods can inject a composed key that already exists in the pool, so we just stack rather than override
            // Yes this looks disgusting, I dont care
            modifiers[item.ComposedKey] = modifiers.TryGetValue(item.ComposedKey, out PoolModifier existing)
                ? existing with
                {
                    Modifier = existing.Modifier * modifier,
                }
                : new PoolModifier(modifier, item.Template);
        }

        // Most pools contain none of the configured items, so the distribution pass is usually skipped entirely
        if (modifiers is null)
        {
            return;
        }

        foreach (LooseLootItemDistribution itemDistribution in spawnpoint.ItemDistribution ?? [])
        {
            if (
                itemDistribution.ComposedKey?.Key is null
                || !modifiers.TryGetValue(itemDistribution.ComposedKey.Key, out PoolModifier match)
            )
            {
                continue;
            }

            itemDistribution.RelativeProbability *= match.Modifier;

            if (logger.IsDebug())
            {
                logger.Debug($"{locationId}, {spawnpoint.Template?.Id}, {match.Template}, {itemDistribution.RelativeProbability}");
            }
        }
    }

    private void ChangeProbabilityOfPool(string locationId, Spawnpoint spawnpoint)
    {
        if (spawnpoint.Probability is null || !TryGetPoolMultiplier(spawnpoint, out double probabilityMultiplier))
        {
            return;
        }

        spawnpoint.Probability = Math.Min(spawnpoint.Probability.Value * probabilityMultiplier, 1);

        if (logger.IsDebug())
        {
            logger.Debug($"{locationId}, Pool:{spawnpoint.Template!.Id}, Chance:{spawnpoint.Probability}");
        }
    }

    private bool TryGetPoolMultiplier(Spawnpoint spawnpoint, out double multiplier)
    {
        multiplier = 1;

        if (poolMultipliers.PoolProbability.Count == 0)
        {
            return false;
        }

        // A listed item decides for the whole pool before any group does
        var listedItems = configService.LotsofLootPresetConfig.ChangeProbabilityOfPool;
        foreach (var item in spawnpoint.Template?.Items ?? [])
        {
            if (listedItems.TryGetValue(item.Template, out multiplier))
            {
                return true;
            }
        }

        foreach (var item in spawnpoint.Template?.Items ?? [])
        {
            // Parts and cartridges have no key. Counting them would let the ammo group match every loaded magazine
            if (item.ComposedKey is not null && poolMultipliers.PoolProbability.TryGetValue(item.Template, out multiplier))
            {
                return true;
            }
        }

        return false;
    }
}
