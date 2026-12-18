using WarcraftSim.Core.Abilities;
using WarcraftSim.Data.Forever.Shaman;

namespace WarcraftSim.Api.Simulation;

/// <summary>Two-handed 17/33/1 from WoWSims Forever 7f10bcf, enhancement/defaults.siml.</summary>
public static class EnhancementRaidBuild
{
    public static EnhancementShamanSimRequest Create()
    {
        var request = new EnhancementShamanSimRequest
        {
            UseClassWideTalents = true, UseRaidRotation = true, ClassWideRotationPolicy = "automatic",
            Tuning = ForeverEnhancementShamanTuning.Current(),
            DurationSeconds = 180m, TargetMaximumHealth = 10_000_000m, TargetDistanceYards = 0m,
            ProvisionalGlancingChancePercent = 40m, UseWindfuryTotem = false, MainHandImbue = "windfury",
            Talents = new()
            {
                ElementalPointsSpent = 17, EnhancementPointsSpent = 33, RestorationPointsSpent = 1,
                Ranks = new(StringComparer.OrdinalIgnoreCase)
                {
                    ["concussion"] = 5, ["elemental-devastation"] = 3, ["reverberation"] = 3,
                    ["call-of-flame"] = 3, ["elemental-focus"] = 1, ["trial-by-fire"] = 2,
                    ["thundering-strikes"] = 5, ["ancestral-knowledge"] = 5, ["mental-dexterity"] = 3,
                    ["elemental-weapons"] = 1, ["shamanistic-focus"] = 1, ["flurry"] = 5,
                    ["stormstrike"] = 1, ["improved-ghost-wolf"] = 2, ["spirit-weapons"] = 1,
                    ["mental-quickness"] = 2, ["improved-stormstrike"] = 1, ["maelstrom-weapon"] = 5,
                    ["rage-of-the-farseer"] = 1, ["tidal-focus"] = 1
                }
            }
        };
        return request;
    }

    // Trainer ranks at 60. Flame Shock V (10448) and Nova V (408428) gain
    // five levels of scaling, Lightning Bolt X (15208) gains four.
    internal static void ConfigureSpells(List<AbilityDefinition> abilities, ForeverEnhancementShamanTalents talents)
    {
        var book = abilities.ToDictionary(a => a.Key);
        if (book.TryGetValue("rage-of-the-farseer", out var rage)) rage.GlobalCooldownSeconds = 0m;
        var fire = 1m + .05m * talents.Rank("call-of-flame");
        var nature = 1m + .01m * talents.Rank("concussion");
        var flame = book["flame-shock"];
        flame.ResourceCosts.Single().Amount = 345m * (1m - .02m * talents.Rank("convection")) *
            (talents.Rank("shamanistic-focus") > 0 ? .55m : 1m);
        flame.Effects[0].MinimumValue = flame.Effects[0].MaximumValue = 253.5m * fire;
        flame.Effects[1].MinimumValue = flame.Effects[1].MaximumValue = 64m * fire;
        var nova = book["fire-nova"].Effects.Single();
        var bonus = fire * (1m + .1m * talents.Rank("trial-by-fire"));
        nova.MinimumValue = (245.5m - 13m) * bonus;
        nova.MaximumValue = (245.5m + 13m) * bonus;
        var earth = book["earth-shock"].Effects.Single();
        earth.MinimumValue = 517m * nature;
        earth.MaximumValue = 545m * nature;
        foreach (var key in new[] { "lightning-bolt", "maelstrom-lightning-bolt" })
        {
            if (!book.TryGetValue(key, out var spell)) continue;
            var bolt = spell.Effects.Single();
            bolt.MinimumValue = 342.4m * nature;
            bolt.MaximumValue = 380.4m * nature;
            // Maelstrom Weapon effect 5 applies to the entire five-stack hit, including spell power.
            if (key == "maelstrom-lightning-bolt") bolt.DamageMultiplier *= 1.75m;
        }
    }
}
