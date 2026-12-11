using System.Reflection;
using LotsofLoot.Helpers;
using SPTarkov.DI.Annotations;
using SPTarkov.Reflection.Patching;
using SPTarkov.Server.Core.Generators.Loot;
using SPTarkov.Server.Core.Models.Eft.Common;

namespace LotsofLoot.Overrides.Generators;

/// <summary>
/// Sizes TarCoin stacks once a raid's loot exists. A stack is created without knowing whether it lands in a container,
/// a marked room or a loose spot, and only the finished loot says where it is
/// </summary>
[Injectable]
public sealed class TarcoinStackSizePatch : AbstractPatch
{
    private static TarcoinHelper _tarcoinHelper = default!;

    public TarcoinStackSizePatch(TarcoinHelper tarcoinHelper)
    {
        _tarcoinHelper = tarcoinHelper;
    }

    protected override MethodBase GetTargetMethod()
    {
        return typeof(LocationLootGenerator).GetMethod(nameof(LocationLootGenerator.GenerateLocationLoot))
            ?? throw new InvalidOperationException("Could not find LocationLootGenerator.GenerateLocationLoot!");
    }

    [PatchPostfix]
    public static void Postfix(string locationId, List<SpawnpointTemplate> __result)
    {
        _tarcoinHelper.ResizeStacks(locationId, __result);
    }
}
