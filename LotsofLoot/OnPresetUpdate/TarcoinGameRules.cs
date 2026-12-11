using LotsofLoot.Models.Preset;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace LotsofLoot.OnPresetUpdate;

[Injectable(InjectionType.Singleton)]
public sealed class TarcoinGameRules(GlobalTable globalTable, TemplateTable templateTable) : IOnPresetUpdate
{
    private double? _originalMaxInRaid;
    private int? _originalStackMaxSize;

    public void Apply(LotsofLootPresetConfig preset)
    {
        var tarcoins = preset.Tarcoins;
        if (!tarcoins.Enabled)
        {
            return;
        }

        var largest = new[] { tarcoins.MarkedRoomStack.Max, tarcoins.ContainerStack.Max, tarcoins.LooseStack.Max }.Max();

        // The client refuses to pick up TarCoins past this many, so it is never below the largest stack.
        // It reads the value when it logs in
        var restriction = FindRestriction();
        if (restriction is not null)
        {
            _originalMaxInRaid ??= restriction.MaxInRaid;
            restriction.MaxInRaid = Math.Max(tarcoins.MaxInRaid, largest);
        }

        // A stack can never hold more than this, so bigger stacks from the preset need a bigger stack size
        var properties = templateTable.Items.GetValueOrDefault(ItemTpl.MONEY_TARCOIN)?.Properties;
        if (properties is not null)
        {
            _originalStackMaxSize ??= properties.StackMaxSize;
            properties.StackMaxSize = Math.Max(_originalStackMaxSize.Value, largest);
        }
    }

    public void Revert()
    {
        var restriction = FindRestriction();
        if (_originalMaxInRaid is not null && restriction is not null)
        {
            restriction.MaxInRaid = _originalMaxInRaid.Value;
        }

        var properties = templateTable.Items.GetValueOrDefault(ItemTpl.MONEY_TARCOIN)?.Properties;
        if (_originalStackMaxSize is not null && properties is not null)
        {
            properties.StackMaxSize = _originalStackMaxSize.Value;
        }

        _originalMaxInRaid = null;
        _originalStackMaxSize = null;
    }

    private RestrictionsInRaid? FindRestriction()
    {
        return globalTable.Configuration.RestrictionsInRaid.FirstOrDefault(entry => entry.TemplateId == ItemTpl.MONEY_TARCOIN);
    }
}
