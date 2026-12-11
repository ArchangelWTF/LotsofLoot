using LotsofLoot.Helpers;
using LotsofLoot.Models.Preset;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace LotsofLoot.OnPresetUpdate;

[Injectable(InjectionType.Singleton)]
public sealed class TarcoinLimits(LocationConfig locationConfig, LocationTable locationTable) : IOnPresetUpdate
{
    private readonly Dictionary<string, int?> _previous = [];

    public void Apply(LotsofLootPresetConfig preset)
    {
        if (!preset.Tarcoins.Enabled)
        {
            return;
        }

        foreach (var location in locationTable.GetDictionary().Values)
        {
            var limit = location?.Base is null ? 0 : TarcoinHelper.GetLocationLimit(location.Base, preset.Tarcoins);
            if (limit <= 0)
            {
                continue;
            }

            // SPT counts every stack it places against these limits, in containers and in loose loot
            var mapId = location!.Base.Id.ToLowerInvariant();
            if (!locationConfig.LootMaxSpawnLimits.TryGetValue(mapId, out var limits))
            {
                limits = [];
                locationConfig.LootMaxSpawnLimits[mapId] = limits;
            }

            _previous[mapId] = limits.TryGetValue(ItemTpl.MONEY_TARCOIN, out var previous) ? previous : null;
            limits[ItemTpl.MONEY_TARCOIN] = limit;
        }
    }

    public void Revert()
    {
        foreach ((string mapId, int? previous) in _previous)
        {
            var limits = locationConfig.LootMaxSpawnLimits[mapId];
            if (previous is null)
            {
                limits.Remove(ItemTpl.MONEY_TARCOIN);
            }
            else
            {
                limits[ItemTpl.MONEY_TARCOIN] = previous.Value;
            }
        }

        _previous.Clear();
    }
}
