using System.Text.Json.Serialization;
using SPTarkov.Server.Core.Models.Common;

namespace LotsofLoot.Models.Preset;

public sealed class LotsofLootPresetConfig
{
    [JsonPropertyName("General")]
    public required GeneralPresetConfig General { get; set; }

    /// <summary>
    /// Loose loot multiplier, higher number = more
    /// </summary>
    public required Dictionary<string, double> LooseLootMultiplier { get; set; }

    /// <summary>
    /// Static loot multiplier, higher number = more
    /// </summary>
    public required Dictionary<string, double> StaticLootMultiplier { get; set; }

    /// <summary>
    /// Maximum loot generation limits, higher number = higher limit (Would recommend leaving this as is)
    /// </summary>
    public required Dictionary<string, int> Limits { get; set; }

    public required MarkedRoomPresetConfig MarkedRoomConfig { get; set; }
    public required RefRoomPresetConfig RefRoomConfig { get; set; }
    public required LootInLooseContainerPresetConfig LootinLooseContainer { get; set; }

    // Optional so existing presets acquire the new settings without changing their loot behavior.
    public NormalizedLootPresetConfig NormalizedLooseLootConfig { get; set; } = new();
    public NormalizedLootPresetConfig NormalizedStaticLootConfig { get; set; } = new();

    /// <summary>
    /// Multiplies an item's relative probability in loose loot pools and loose container/backpack contents. Zero excludes it.
    /// </summary>
    public required Dictionary<MongoId, double> ChangeRelativeProbabilityInPool { get; set; }

    /// <summary>
    /// Multiplies the spawn chance of a specific item in its loose loot pool, giving this item a higher chance of spawning.
    /// </summary>
    public required Dictionary<MongoId, double> ChangeProbabilityOfPool { get; set; }

    /// <summary>
    /// Multiplies an item's relative probability in one kind of static container, keyed by container and then by item or
    /// item group. Zero excludes it. Optional so presets without it keep loading.
    /// </summary>
    public Dictionary<MongoId, Dictionary<MongoId, double>> ChangeRelativeProbabilityInContainers { get; set; } = [];

    /// <summary>
    /// Relative chance multiplier that no items spawn in this container, values: 0 = items every time, 1 = no change
    /// </summary>
    public required Dictionary<MongoId, double> Containers { get; set; }

#if SPT_5_0
    // Optional so presets saved before TarCoin spawns existed load with them off
    public TarcoinPresetConfig Tarcoins { get; set; } = new();
#endif
}
