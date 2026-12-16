using WarcraftSim.Core.Simulation;
using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverShadowApplicationTests
{
    [Fact]
    public void PainAndPlagueGrantWeavingOnApplicationWithoutFurtherTickStacks()
    {
        var result = new ShadowPriestSimRunner().Run(new() {
            BaseSpellHitPercent = 100m, DurationSeconds = 10m, UseVampiricEmbrace = false,
            UseMindBlast = false, UseMindFlay = false
        });
        Assert.Equal(2, result.MaximumShadowWeavingStacks);
        Assert.Equal(new[]{0m, 1.5m}, result.Run.Timeline.Where(e =>
            e.Type == CombatEventType.AuraApplied && e.EffectKey == "shadow-weaving-personal").Select(e => e.TimeSeconds));
    }

    [Fact]
    public void MissedChannelHasOneMissNoWeavingAndNoTicks()
    {
        var request = new ShadowPriestSimRequest {
            BaseSpellHitPercent = 0m, DurationSeconds = 1.4m, UseVampiricEmbrace = false,
            UseMindBlast = false, UseShadowWordPain = false, UseDevouringPlague = false
        };
        request.Talents.Ranks["shadow-focus"] = 0;
        var result = new ShadowPriestSimRunner().Run(request);
        Assert.Equal(0, result.MaximumShadowWeavingStacks);
        Assert.Equal(CombatResultTypes.Miss, Assert.Single(result.Run.Timeline,
            e => e.Type == CombatEventType.Damage).ResultKey);
        Assert.Contains(result.Run.Timeline, e => e.Type == CombatEventType.AbilityChannelCancelled && e.TimeSeconds == 0m);
    }

    [Fact]
    public void DeathCanBeCastBeforeExecuteWithOneMaintainedCurseFactor()
    {
        var request = new ShadowPriestSimRequest {
            BaseSpellHitPercent = 100m, SpellCritOverridePercent = 0m, DurationSeconds = 19m,
            UseVampiricEmbrace = false, UseMindBlast = false, UseMindFlay = false,
            UseShadowWordPain = false, UseDevouringPlague = false, UseShadowWordDeathOnCooldown = true
        };
        var runner = new ShadowPriestSimRunner();
        var plain = runner.Run(request);
        request.MaintainCurseOfElements = true;
        var cursed = runner.Run(request);
        Assert.Equal(new[]{0m,18m}, cursed.Run.Timeline.Where(e => e.Type == CombatEventType.Damage &&
            e.AbilityKey == "shadow-word-death").Select(e => e.TimeSeconds));
        Assert.Equal(plain.DamageDone * 1.10m, cursed.DamageDone);
        Assert.Equal(plain.EndingHealth, cursed.EndingHealth);
    }
}
