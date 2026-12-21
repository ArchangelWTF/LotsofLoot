using LotsofLoot.OnPresetUpdate;
using LotsofLoot.Services;
using LotsofLoot.Utilities;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;

namespace LotsofLoot.Helpers;

[Injectable]
public class LootRoomHelper(
    ConfigService configService,
    PoolMultipliers poolMultipliers,
    ItemHelper itemHelper,
    LotsOfLootLogger logger
)
{
    public void AdjustLootRooms(string locationId, Spawnpoint spawnpoint)
    {
        var location = locationId.ToLowerInvariant();

        if (spawnpoint.IsMarkedRoomSpawnpoint(location))
        {
            if (logger.IsDebug())
            {
                logger.Debug($"Marked room ({locationId}) {spawnpoint.Template.Id}");
            }

            AddExtraItemsToMarkedRoom(spawnpoint);

            AdjustMarkedRoomItemGroups(spawnpoint);
        }

        if (spawnpoint.IsRefKeySpawnpoint(location))
        {
            if (logger.IsDebug())
            {
                logger.Debug($"Ref room ({locationId}) {spawnpoint.Template.Id}");
            }

            AdjustRefRoomItemGroups(spawnpoint);
        }
    }

    private void AddExtraItemsToMarkedRoom(Spawnpoint spawnpoint)
    {
        var spawnpointTemplateItems = spawnpoint.Template.Items.ToList();
        var spawnpointItemDistribution = spawnpoint.ItemDistribution.ToList();

        var preset = configService.LotsofLootPresetConfig;

        foreach ((MongoId templateId, double extraProbability) in preset.MarkedRoomConfig.ExtraItems)
        {
            // The pool multipliers already ran, so the extras need them too. Otherwise an item set to 0 still spawns in the marked room.
            double relativeProbability = extraProbability * poolMultipliers.RelativeProbability.GetValueOrDefault(templateId, 1);
            if (!double.IsFinite(relativeProbability) || relativeProbability <= 0)
            {
                continue;
            }

            var existingItemDistribution = spawnpointTemplateItems
                .Where(item => item.Template == templateId && item.ComposedKey != null)
                .Select(item => spawnpointItemDistribution.FirstOrDefault(distrib => distrib.ComposedKey?.Key == item.ComposedKey))
                .FirstOrDefault(distrib => distrib != null);

            // If the item already exists, add the new probability up on top of the already existing one
            if (existingItemDistribution != null)
            {
                existingItemDistribution.RelativeProbability += relativeProbability;

                if (logger.IsDebug())
                {
                    logger.Debug($"Modified {templateId} to new probability {existingItemDistribution.RelativeProbability}");
                }

                // Continue the loop here, we don't need to add a new one
                continue;
            }

            MongoId mongoId = new();

            spawnpointTemplateItems.Add(
                new()
                {
                    Id = mongoId,
                    Template = templateId,
                    ComposedKey = mongoId,
                }
            );

            spawnpointItemDistribution.Add(
                new()
                {
                    ComposedKey = new() { Key = mongoId },
                    RelativeProbability = relativeProbability,
                }
            );

            if (logger.IsDebug())
            {
                logger.Debug($"Added {templateId} to {spawnpoint.Template.Id}");
            }
        }

        spawnpoint.Template.Items = spawnpointTemplateItems;
        spawnpoint.ItemDistribution = spawnpointItemDistribution;
    }

    private void AdjustMarkedRoomItemGroups(Spawnpoint spawnpoint)
    {
        if (spawnpoint?.Template?.Items is null)
        {
            logger.Warning("Spawnpoint template is null?");
            return;
        }

        // Delicious bracket slop, my favorite
        foreach (SptLootItem item in spawnpoint.Template.Items)
        {
            foreach ((MongoId templateId, double relativeProbability) in configService.LotsofLootPresetConfig.MarkedRoomConfig.ItemGroups)
            {
                if (itemHelper.IsOfBaseclass(item.Template, templateId))
                {
                    foreach (LooseLootItemDistribution itemDistribution in spawnpoint.ItemDistribution ?? [])
                    {
                        if (itemDistribution.ComposedKey is null)
                        {
                            continue;
                        }

                        if (itemDistribution.ComposedKey.Key == item.ComposedKey)
                        {
                            itemDistribution.RelativeProbability *= relativeProbability;

                            if (logger.IsDebug())
                            {
                                logger.Debug($"markedItemGroups: Changed {item.Template} to {itemDistribution.RelativeProbability}");
                            }
                        }
                    }
                }
            }
        }
    }

    private void AdjustRefRoomItemGroups(Spawnpoint spawnpoint)
    {
        if (spawnpoint?.Template?.Items is null)
        {
            logger.Warning("Spawnpoint template is null?");
            return;
        }

        // Delicious bracket slop, my favorite
        foreach (SptLootItem item in spawnpoint.Template.Items)
        {
            foreach ((MongoId templateId, double relativeProbability) in configService.LotsofLootPresetConfig.RefRoomConfig.ItemGroups)
            {
                if (itemHelper.IsOfBaseclass(item.Template, templateId))
                {
                    foreach (LooseLootItemDistribution itemDistribution in spawnpoint.ItemDistribution ?? [])
                    {
                        if (itemDistribution.ComposedKey is null)
                        {
                            continue;
                        }

                        if (itemDistribution.ComposedKey.Key == item.ComposedKey)
                        {
                            itemDistribution.RelativeProbability *= relativeProbability;

                            if (logger.IsDebug())
                            {
                                logger.Debug($"Ref key room: Changed {item.Template} to {itemDistribution.RelativeProbability}");
                            }
                        }
                    }
                }
            }
        }
    }
}
