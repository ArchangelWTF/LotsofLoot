using SPTarkov.Server.Core.Models.Common;

namespace LotsofLoot.Models.Preset;

public sealed class TarcoinPresetConfig
{
    public const double DefaultMarkedRoomShare = 0.05;
    public const double DefaultLooseMoneyShare = 0;
    public const double DefaultSafeShare = 0.03;
    public const double DefaultRegisterShare = 0.005;
    public const int DefaultMaxInRaid = 2500;

    /// <summary>
    /// Spawns TarCoins in raid. They only spawn on maps with a TarCoin limit, and never more stacks than it allows
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Most TarCoin stacks per raid by map id, in place of the map's own limit. 0 keeps a map free of TarCoins
    /// </summary>
    public Dictionary<string, int> MapLimits { get; set; } = [];

    /// <summary>
    /// Multiplier on the safe, register and loose money chances by map id, 1 for maps not listed. Marked rooms keep their chance
    /// </summary>
    // Tuned to about 250 coins per raid outside the marked room, from the safes and registers each map has
    public Dictionary<string, double> MapShareMultipliers { get; set; } =
        new()
        {
            ["bigmap"] = 1.25,
            ["factory4_day"] = 2.3,
            ["factory4_night"] = 2.3,
            ["woods"] = 12,
            ["interchange"] = 0.95,
            ["laboratory"] = 2.6,
            ["rezervbase"] = 2.2,
            ["shoreline"] = 1,
            ["tarkovstreets"] = 0.45,
            ["lighthouse"] = 8,
            ["sandbox_high"] = 1.7,
            ["end_of_line"] = 2.5,
            ["laboratory_dark"] = 2.4,
            ["factory_event"] = 15,
            ["laboratory_event"] = 2.7,
        };

    /// <summary>
    /// Most TarCoins a player can carry in raid, in place of the game's 100
    /// </summary>
    public int MaxInRaid { get; set; } = DefaultMaxInRaid;

    /// <summary>
    /// Share of each marked room spawn point's pool that is a TarCoin stack, 0.05 means one draw in twenty
    /// </summary>
    public double MarkedRoomShare { get; set; } = DefaultMarkedRoomShare;

    /// <summary>
    /// Share of the pool of every loose spawn point that can hold roubles, dollars or euros. Off by default
    /// </summary>
    public double LooseMoneyShare { get; set; } = DefaultLooseMoneyShare;

    /// <summary>
    /// Coins in one TarCoin stack spawned in a marked room
    /// </summary>
    public TarcoinStackSize MarkedRoomStack { get; set; } = new() { Min = 200, Max = 500 };

    /// <summary>
    /// Coins in one TarCoin stack spawned in a container such as a safe
    /// </summary>
    public TarcoinStackSize ContainerStack { get; set; } = new() { Min = 100, Max = 200 };

    /// <summary>
    /// Coins in one TarCoin stack spawned loose on a money spot
    /// </summary>
    public TarcoinStackSize LooseStack { get; set; } = new() { Min = 10, Max = 30 };

    /// <summary>
    /// Share of a container's item pool that is a TarCoin stack, keyed by container template
    /// </summary>
    public Dictionary<MongoId, double> Containers { get; set; } =
        new()
        {
            [new MongoId("578f8782245977354405a1e3")] = DefaultSafeShare,
            [new MongoId("6a6a4c751cac0620b20ad5fb")] = DefaultSafeShare,
            [new MongoId("64d11702dd0cd96ab82c3280")] = DefaultSafeShare,
            [new MongoId("66acff0a1d8e1083b303f5af")] = DefaultSafeShare,
            [new MongoId("578f879c24597735401e6bc6")] = DefaultRegisterShare,
            [new MongoId("5ad74cf586f774391278f6f0")] = DefaultRegisterShare,
            [new MongoId("6ab0ec1bf193bffd360d9d10")] = DefaultRegisterShare,
            [new MongoId("64d116f41a9c6143a956127d")] = DefaultRegisterShare,
        };
}

public sealed class TarcoinStackSize
{
    /// <summary>
    /// Fewest coins in one stack
    /// </summary>
    public int Min { get; set; }

    /// <summary>
    /// Most coins in one stack. The TarCoin stack size grows to fit it while TarCoins are on
    /// </summary>
    public int Max { get; set; }
}
