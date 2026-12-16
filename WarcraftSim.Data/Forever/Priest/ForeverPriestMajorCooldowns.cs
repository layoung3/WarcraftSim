using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Simulation;

namespace WarcraftSim.Data.Forever.Priest;

/// <summary>Current Forever talent abilities; only configured eligible Priests receive these.</summary>
public static class ForeverPriestMajorCooldowns
{
    public static AbilityDefinition InnerFocus() => new()
    {
        Key = "inner-focus", Name = "Inner Focus", ClassKey = "priest",
        CooldownSeconds = 180m, GlobalCooldownSeconds = 0m, IsOffGlobalCooldown = true,
        Effects = [new AbilityEffectDefinition {
            Key = "inner-focus-buff", EffectType = AbilityEffectTypes.ApplyAura,
            TargetType = AbilityTargetTypes.Self, AuraKey = "priest-inner-focus",
            DurationSeconds = 1201m, ResolutionType = CombatResolutionTypes.AlwaysHits,
            CanMiss = false, CanCrit = false
        }],
        ForbiddenSourceAuraKeys = ["priest-inner-focus"]
    };

    // 10060 buffs both the caster and a chosen friendly actor. Self casts apply it once.
    public static AbilityDefinition PowerInfusion(decimal baseMana = 1376m, bool includeAlly = false)
    {
        if (baseMana <= 0m) throw new ArgumentOutOfRangeException(nameof(baseMana));
        static AbilityEffectDefinition Buff(string key, string target) => new()
        {
            Key = key, EffectType = AbilityEffectTypes.ApplyAura,
            TargetType = target, AuraKey = "priest-power-infusion",
            DurationSeconds = 15m, ResolutionType = CombatResolutionTypes.AlwaysHits,
            CanMiss = false, CanCrit = false
        };
        var effects = new List<AbilityEffectDefinition> { Buff("power-infusion-buff", AbilityTargetTypes.Self) };
        if (includeAlly) effects.Add(Buff("power-infusion-ally", AbilityTargetTypes.Friendly));
        return new AbilityDefinition {
            Key = "power-infusion", Name = "Power Infusion", ClassKey = "priest",
            CooldownSeconds = 180m, GlobalCooldownSeconds = 1.5m,
            ResourceCosts = [new AbilityResourceCost {ResourceKey="mana",Amount=baseMana*.2m}],
            Effects = effects,
            ForbiddenSourceAuraKeys = ["priest-power-infusion"]
        };
    }
}
