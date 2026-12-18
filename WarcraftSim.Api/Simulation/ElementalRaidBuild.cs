using WarcraftSim.Core.Rotations;
using WarcraftSim.Data.Forever.Shaman;

namespace WarcraftSim.Api.Simulation;

/// <summary>WoWSims Forever 7f10bcf, shaman/elemental/defaults.siml and trees/shaman.json.</summary>
public static class ElementalRaidBuild
{
    public static ElementalShamanSimRequest Create() => new()
    {
        UseRaidRotation = true, DurationSeconds = 180m, TargetMaximumHealth = 10_000_000m,
        AllowDownranking = true, UseSpiritManaRegen = true, UseLavaBurst = false,
        FlameShockPolicy = "always", MajorManaPotionCharges = 0,
        Tuning = new() { FlameShockDirectDamage = 253.5m, FlameShockTickDamage = 64m, FlameShockMana = 345m },
        Talents = new()
        {
            ElementalPointsSpent = 31, EnhancementPointsSpent = 4, RestorationPointsSpent = 16,
            Ranks = new(StringComparer.OrdinalIgnoreCase)
            {
                ["convection"] = 3, ["concussion"] = 5, ["elemental-alacrity"] = 3,
                ["call-of-flame"] = 3, ["elemental-focus"] = 1, ["trial-by-fire"] = 2,
                ["eye-of-the-storm"] = 3, ["earthbound"] = 1, ["call-of-thunder"] = 1,
                ["lightning-overload"] = 3, ["elemental-fury"] = 5, ["elemental-mastery"] = 1,
                ["thundering-strikes"] = 4, ["tidal-focus"] = 5, ["mindfulness"] = 3,
                ["natural-grace"] = 1, ["totemic-focus"] = 5, ["water-shield"] = 1, ["mana-tide-totem"] = 1
            }
        }
    };

    internal static void Validate(ForeverElementalShamanTalents talents)
    {
        // The legacy editor calls spell 16166 Elemental Mastery. The current
        // class catalog calls it Lightning Mastery and checks all tier gates.
        var ranks = talents.Ranks.ToDictionary(
            x => x.Key == "elemental-mastery" ? "lightning-mastery" : x.Key,
            x => x.Value, StringComparer.OrdinalIgnoreCase);
        ForeverShamanClassTalents.Validate(ranks, talents.ElementalPointsSpent,
            talents.EnhancementPointsSpent, talents.RestorationPointsSpent);
    }

    internal static void Priorities(ElementalShamanSimRequest request, List<string> keys)
    {
        var talents = request.Talents;
        if (talents.Rank("water-shield") > 0 && !request.UseLightningShield) keys.Add("water-shield");
        if (talents.Rank("mana-tide-totem") > 0) keys.Add("mana-tide-totem");
        keys.Add(request.UseStoneskinTotem ? "stoneskin-totem" : "strength-of-earth-totem");
        if (request.UseMagmaTotem) keys.Add("magma-totem");
        else if (request.UseSearingTotem) keys.Add("searing-totem");
        if (request.UseManaSpringTotem) keys.Add("mana-spring-totem");
        keys.Add("windfury-totem");
        if (request.UseLightningShield) keys.Add("lightning-shield");
        if (request.UseElementalMastery && talents.Rank("elemental-mastery") > 0) keys.Add("elemental-mastery");
        if (request.UseChainLightning) keys.Add("chain-lightning");
        if (request.HasCleaveTargets && request.UseFireNova) keys.Add("fire-nova");
        if (request.UseFlameShock && request.FlameShockPolicy != "never") keys.Add("flame-shock");
        if (request.UseEarthShock) keys.Add("earth-shock");
        if (request.AllowDownranking) keys.Add("lightning-bolt-rank8");
        keys.Add("lightning-bolt");
    }

    internal static void Conditions(RotationEntry entry, bool requireShock)
    {
        var condition = entry.AbilityKey switch
        {
            "water-shield" => new RotationConditionDefinition { ConditionType = RotationConditionTypes.CurrentTimeSeconds,
                ComparisonOperator = RotationComparisonOperators.Equal, Value = 0m },
            "strength-of-earth-totem" or "windfury-totem" => Missing("shaman-" + entry.AbilityKey),
            "elemental-mastery" when requireShock => new RotationConditionDefinition
                { ConditionType = RotationConditionTypes.TargetAuraActive, Key = "flame-shock" },
            "chain-lightning" => Missing("elemental-mastery"),
            "mana-spring-totem" => Missing("mana-tide-active"),
            "lightning-bolt-rank8" or "mana-tide-totem" => new RotationConditionDefinition
                { ConditionType = RotationConditionTypes.SourceResourcePercent, Key = "mana",
                    ComparisonOperator = RotationComparisonOperators.LessThan,
                    Value = entry.AbilityKey == "mana-tide-totem" ? 50m : 20m },
            _ => null
        };
        if (condition != null) entry.Conditions.Add(condition);

        static RotationConditionDefinition Missing(string key) =>
            new() { ConditionType = RotationConditionTypes.SourceAuraMissing, Key = key };
    }
}
