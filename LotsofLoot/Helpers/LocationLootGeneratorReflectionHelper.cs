using System.Reflection;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Generators;
using SPTarkov.Server.Core.Generators.Loot;
using SPTarkov.Server.Core.Helpers.InRaid;
using SPTarkov.Server.Core.Models.Eft.Common;

namespace LotsofLoot.Helpers;

[Injectable]
public class LocationLootGeneratorReflectionHelper
{
    private static MethodInfo? _forcedDynamicLootMethod = null;
    private static MethodInfo? _looseLootMultiplierForLocationMethod = null;
    private static FieldInfo? _counterTrackerField = null;
    private static MethodInfo? _chooseAlwaysSpawnPointsMethod = null;

    public List<SpawnpointTemplate> GetForcedDynamicLoot(
        LocationLootGenerator locationLootGenerator,
        IEnumerable<Spawnpoint> forcedSpawnPoints,
        string locationName,
        Dictionary<string, IEnumerable<StaticAmmoDetails>> staticAmmoDist
    )
    {
        if (_forcedDynamicLootMethod is null)
        {
            var type = locationLootGenerator.GetType();
            var method = type.GetMethod("GetForcedDynamicLoot", BindingFlags.Instance | BindingFlags.NonPublic);

            if (method == null)
            {
                throw new MissingMethodException($"Could not find 'GetForcedDynamicLoot' on {type.FullName}");
            }

            _forcedDynamicLootMethod = method;
        }

        if (
            _forcedDynamicLootMethod.Invoke(locationLootGenerator, [forcedSpawnPoints, locationName, staticAmmoDist])
            is not List<SpawnpointTemplate> result
        )
        {
            throw new NullReferenceException("SpawnpointTemplate List is null");
        }

        return result;
    }

    public double GetLooseLootMultiplierForLocation(LocationLootGenerator locationLootGenerator, string location)
    {
        if (_looseLootMultiplierForLocationMethod is null)
        {
            var type = locationLootGenerator.GetType();
            var method = type.GetMethod("GetLooseLootMultiplierForLocation", BindingFlags.Instance | BindingFlags.NonPublic);

            if (method == null)
            {
                throw new MissingMethodException($"Could not find 'GetLooseLootMultiplierForLocation' on {type.FullName}");
            }

            _looseLootMultiplierForLocationMethod = method;
        }

        if (_looseLootMultiplierForLocationMethod.Invoke(locationLootGenerator, [location]) is not double result)
        {
            throw new NullReferenceException("Double is null");
        }

        return result;
    }

    /// <summary>
    /// Get the spawn counter of the generator that is building a raid's loot
    /// </summary>
    /// <param name="locationLootGenerator">Generator whose GenerateLocationLoot call is running</param>
    /// <returns>Counter holding the map's spawn limits and what the static containers already used of them</returns>
    public CounterTrackerHelper GetCounterTracker(LocationLootGenerator locationLootGenerator)
    {
        // The counter is a captured constructor parameter, so it is found by type rather than by its generated name.
        // Private fields of a base class only show on the declaring type, which covers mods that subclass the generator
        _counterTrackerField ??=
            typeof(LocationLootGenerator)
                .GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
                .FirstOrDefault(field => field.FieldType == typeof(CounterTrackerHelper))
            ?? throw new MissingFieldException($"Could not find a CounterTrackerHelper on {nameof(LocationLootGenerator)}");

        return (CounterTrackerHelper)_counterTrackerField.GetValue(locationLootGenerator)!;
    }

    /// <summary>
    /// Roll the chance of each point marked IsAlwaysSpawn. SPT 4.1 has no such roll
    /// </summary>
    /// <param name="locationLootGenerator">Generator that is building the raid's loot</param>
    /// <param name="spawnPoints">Spawn points to roll</param>
    /// <returns>Points marked IsAlwaysSpawn that hold loot this raid</returns>
    public List<Spawnpoint> ChooseAlwaysSpawnPoints(LocationLootGenerator locationLootGenerator, IEnumerable<Spawnpoint> spawnPoints)
    {
        _chooseAlwaysSpawnPointsMethod ??=
            typeof(LocationLootGenerator).GetMethod("ChooseAlwaysSpawnPoints", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingMethodException($"Could not find 'ChooseAlwaysSpawnPoints' on {nameof(LocationLootGenerator)}");

        return (List<Spawnpoint>)_chooseAlwaysSpawnPointsMethod.Invoke(locationLootGenerator, [spawnPoints])!;
    }
}
