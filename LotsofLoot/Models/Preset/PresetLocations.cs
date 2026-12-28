namespace LotsofLoot.Models.Preset;

/// <summary>
/// A map the presets set loot values for
/// </summary>
/// <param name="Key">Segment of the pending-change key, e.g. "Customs" in "Loot.Locations.CustomsLooseLootMultiplier"</param>
/// <param name="MapId">The location id the preset dictionaries are keyed on</param>
/// <param name="Name">Name shown on the settings page</param>
/// <param name="DefaultLimit">Loot generator limit the map starts with</param>
/// <param name="HasMarkedRoom">Whether the map has a marked room</param>
/// <param name="HasRefRoom">Whether the map has a Ref key room</param>
public sealed record LootLocation(
    string Key,
    string MapId,
    string Name,
    int DefaultLimit,
    bool HasMarkedRoom = false,
    bool HasRefRoom = false
);

public static class PresetLocations
{
#if SPT_4_1
    public const double DefaultLooseLootMultiplier = 7.5;
#else
    public const double DefaultLooseLootMultiplier = 4;
#endif
    public const double DefaultStaticLootMultiplier = 2;

    public static readonly LootLocation[] All =
    [
        new("Customs", "bigmap", "Customs", 10000, HasMarkedRoom: true),
        new("FactoryDay", "factory4_day", "Factory (Day)", 2000),
        new("FactoryNight", "factory4_night", "Factory (Night)", 2000),
        new("Woods", "woods", "Woods", 10000, HasRefRoom: true),
        new("Interchange", "interchange", "Interchange", 30000, HasRefRoom: true),
        new("Laboratory", "laboratory", "Laboratory", 10000),
        new("Reserve", "rezervbase", "Reserve", 30000, HasMarkedRoom: true),
        new("Shoreline", "shoreline", "Shoreline", 20000, HasRefRoom: true),
        new("StreetsOfTarkov", "tarkovstreets", "Streets of Tarkov", 30000, HasMarkedRoom: true),
        new("Lighthouse", "lighthouse", "Lighthouse", 20000, HasMarkedRoom: true, HasRefRoom: true),
        new("GroundZero", "sandbox", "Ground Zero", 10000),
        new("GroundZeroHigh", "sandbox_high", "Ground Zero (High)", 10000),
        new("Labyrinth", "labyrinth", "Labyrinth", 3000),
#if SPT_5_0
        new("Icebreaker", "icebreaker", "Icebreaker", 3000),
        new("EndOfTheLine", "end_of_line", "End of the Line", 10000),
        new("LaboratoryDark", "laboratory_dark", "Laboratory (Dark)", 10000),
        new("InfectedFactory", "factory_event", "Infected Factory", 2000),
        new("InfectedLab", "laboratory_event", "Infected Lab", 10000),
#endif
    ];

    /// <summary>
    /// Give a preset the default values for every map it has none for
    /// </summary>
    /// <param name="preset">Preset to complete</param>
    /// <returns>Ids of the maps that were added</returns>
    public static List<string> AddMissing(LotsofLootPresetConfig preset)
    {
        List<string> added = [];

        foreach (var location in All)
        {
            // A preset saved before the map existed has none of its values, the settings page needs all three
            if (preset.Limits.ContainsKey(location.MapId))
            {
                continue;
            }

            preset.LooseLootMultiplier.TryAdd(location.MapId, DefaultLooseLootMultiplier);
            preset.StaticLootMultiplier.TryAdd(location.MapId, DefaultStaticLootMultiplier);
            preset.Limits[location.MapId] = location.DefaultLimit;
            added.Add(location.MapId);
        }

        return added;
    }
}
