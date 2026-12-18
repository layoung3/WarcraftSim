namespace WarcraftSim.Api.Simulation;

/// <summary>WoWSims Forever 7f10bcf, sim/hunter/ammo_auto_gen.go and sim/core/attack.go.
/// The item IDs select one ammunition DPS or quiver speed tier. With neither
/// selected, the request still describes a bare ranged weapon.</summary>
internal static class HunterRangedSupplies
{
    public static (decimal Damage, decimal Haste) Resolve(int ammunition, int quiver,
        decimal swingSeconds, bool rangedRaid)
    {
        if (ammunition == 0 && quiver == 0) return (0m, 0m);
        if (!rangedRaid)
            throw new ArgumentException("Ammunition and quivers require a ranged Hunter raid rotation.");
        var dps = ammunition switch
        {
            0 => 0m,
            2512 or 2516 => 1.5m,
            8067 or 4960 => 2m,
            2515 or 2519 => 3.5m,
            5568 => 4m,
            8068 => 4.5m,
            3030 or 3033 => 7.5m,
            8069 => 8.5m,
            3464 or 3465 => 9.5m,
            9399 => 11.5m,
            10512 => 12.5m,
            11285 or 11284 => 13m,
            10579 => 14.5m,
            10513 => 15m,
            19316 or 19317 => 16.5m,
            18042 or 15997 => 17.5m,
            11630 => 18m,
            12654 => 20m,
            13377 => 20.5m,
            274387 or 274388 => 24.5m,
            _ => throw new ArgumentException("Unsupported Hunter ammunition item.")
        };
        var haste = quiver switch
        {
            0 => 0m, 3573 => 10m, 3605 => 11m, 7371 => 12m,
            8217 => 13m, 2662 => 14m, 18714 => 15m,
            _ => throw new ArgumentException("Unsupported Hunter quiver item.")
        };
        // Scale the weapon roll by its unhasted speed before shot normalization.
        return (dps * swingSeconds, haste);
    }
}
