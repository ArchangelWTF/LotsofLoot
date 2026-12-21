using LotsofLoot.Models.Preset;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace LotsofLoot.OnPresetUpdate;

/// <summary>
///     Pool multipliers of the active preset, with a value for every item inside the listed item groups
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class PoolMultipliers(TemplateTable templateTable) : IOnPresetUpdate
{
    /// <summary>
    ///     Multipliers for an item's relative probability in its pool, keyed by item id
    /// </summary>
    public Dictionary<MongoId, double> RelativeProbability { get; private set; } = [];

    /// <summary>
    ///     Multipliers for the chance of a pool holding the item, keyed by item id
    /// </summary>
    public Dictionary<MongoId, double> PoolProbability { get; private set; } = [];

    /// <summary>
    ///     Multipliers for an item's relative probability in a static container, keyed by container id and then by item id
    /// </summary>
    public Dictionary<MongoId, Dictionary<MongoId, double>> ContainerProbability { get; private set; } = [];

    public void Apply(LotsofLootPresetConfig preset)
    {
        RelativeProbability = ExpandGroups(preset.ChangeRelativeProbabilityInPool);
        PoolProbability = ExpandGroups(preset.ChangeProbabilityOfPool);

        Dictionary<MongoId, Dictionary<MongoId, double>> containers = [];
        foreach ((MongoId containerId, Dictionary<MongoId, double> multipliers) in preset.ChangeRelativeProbabilityInContainers)
        {
            containers[containerId] = ExpandGroups(multipliers);
        }

        ContainerProbability = containers;
    }

    public void Revert()
    {
        // Empty, Apply replaces every dictionary
    }

    private Dictionary<MongoId, double> ExpandGroups(Dictionary<MongoId, double> multipliers)
    {
        Dictionary<MongoId, double> expanded = new(multipliers);

        if (multipliers.Count == 0)
        {
            return expanded;
        }

        foreach ((MongoId itemId, TemplateItem item) in templateTable.Items)
        {
            if (!multipliers.ContainsKey(itemId) && TryGetGroupMultiplier(item, multipliers, out double multiplier))
            {
                expanded[itemId] = multiplier;
            }
        }

        return expanded;
    }

    private bool TryGetGroupMultiplier(TemplateItem item, Dictionary<MongoId, double> multipliers, out double multiplier)
    {
        MongoId groupId = item.Parent;

        // Starts at the smallest group, so assault rifles can have another value than all weapons
        while (!multipliers.TryGetValue(groupId, out multiplier))
        {
            if (!templateTable.Items.TryGetValue(groupId, out TemplateItem? group))
            {
                return false;
            }

            groupId = group.Parent;
        }

        return true;
    }
}
