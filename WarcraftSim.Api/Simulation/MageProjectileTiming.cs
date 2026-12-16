using WarcraftSim.Core.Abilities;

namespace WarcraftSim.Api.Simulation;

/// <summary>Measured completion-to-hit delays and 71427 missile speeds.
/// See docs/audits/Forever-Mage-logs.md for rank IDs and sample sizes.</summary>
internal static class MageProjectileTiming
{
    private sealed record Medians(decimal Frostbolt, decimal IceLance, decimal Pyroblast, decimal ArcaneWrath);

    private static readonly Medians Pooled = new(731m, 432.5m, 1069m, 1099.5m);
    private static readonly Dictionary<string,Medians> Encounters = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Bandalar"] = new(337m, 271m, 568m, 585m),
        ["Elder Tangleclaw"] = new(486.5m, 360m, 941.5m, 1089m),
        ["Elder Minderel"] = new(746m, 440m, 878m, 953.5m),
        ["Onyxia"] = new(1076m, 697m, 1447m, 1250m)
    };

    public static void Configure(MageSimRequest request, IEnumerable<AbilityDefinition> spells)
    {
        if (request.ProjectileMode is not ("logs" or "distance" or "instant"))
            throw new ArgumentException("Choose logs, distance or instant for Mage projectile timing.");
        if (request.ProjectileMode == "instant") return;
        if (request.ProjectileMode == "distance" && request.ProjectileDistanceYards is < 0m or > 60m)
            throw new ArgumentException("Choose a projectile distance between 0 and 60 yards.");

        var profile = request.SoloEncounter is { Enabled: true } script ? script.Profile : null;
        var times = Encounters.GetValueOrDefault(profile?.Trim() ?? "", Pooled);
        foreach (var spell in spells)
        {
            var speed = spell.Key switch
            {
                "arcane-missiles" => 20m,
                "fireball" or "pyroblast" or "arcane-wrath" or "frostfire-bolt" => 24m,
                "frostbolt" => 28m,
                "ice-lance" => 38m,
                _ => 0m
            };
            if (speed == 0m) continue;
            // No reliable per-missile samples. Infer a representative distance
            // from Frostbolt. Frostfire and Fireball share a missile speed.
            var delay = request.ProjectileMode == "distance" ? request.ProjectileDistanceYards / speed :
                (spell.Key switch
                {
                    "frostbolt" => times.Frostbolt,
                    "ice-lance" => times.IceLance,
                    "pyroblast" => times.Pyroblast,
                    "arcane-wrath" => times.ArcaneWrath,
                    "arcane-missiles" => times.Frostbolt * 28m / speed,
                    _ => 1097m
                }) / 1000m;
            foreach (var effect in spell.Effects)
            {
                effect.TravelTimeSeconds = delay;
                effect.SnapshotAtLaunch = delay > 0m;
            }
        }
    }
}
