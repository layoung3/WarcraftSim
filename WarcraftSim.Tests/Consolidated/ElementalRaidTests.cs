using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ElementalRaidTests
{
    private static ElementalShamanSimRequest Profile()
    {
        var request = ElementalRaidBuild.Create();
        request.Seed = 41001;
        request.Character.Equipment.Items.Clear();
        request.Character.BaseStats.Values = new() { ["intellect"] = 330, ["spirit"] = 200, ["spell-power"] = 700 };
        request.BaseSpellHitPercent = 100;
        return request;
    }

    [Fact]
    public void CurrentBuildChecksNamedRanksAndRows()
    {
        var profile = Profile();
        Assert.Equal(51, profile.Talents.Ranks.Values.Sum());
        profile.Talents.Ranks.Remove("earthbound");
        Assert.Throws<ArgumentException>(() => new ElementalShamanSimRunner().Run(profile));
        profile.Talents.Ranks["earthbound"] = 1;
        profile.Talents.Ranks["tidal-focus"] = 4;
        profile.Talents.Ranks["natural-grace"] = 2;
        Assert.Throws<ArgumentException>(() => new ElementalShamanSimRunner().Run(profile));
    }

    [Fact]
    public void TotemsUseOneSecondGcdAndMasteryFollowsShock()
    {
        var result = new ElementalShamanSimRunner().Run(Profile());
        var events = result.Run.Timeline;
        Assert.Equal(new (decimal, string)[] {
            (0m, "water-shield"), (1.5m, "strength-of-earth-totem"), (2.5m, "searing-totem"),
            (3.5m, "mana-spring-totem"), (4.5m, "windfury-totem"), (5.5m, "chain-lightning"),
            (7.5m, "flame-shock"), (9m, "elemental-mastery"), (9m, "lightning-bolt"),
            (10.5m, "lightning-bolt")
        }, events.Where(e => e.Type == CombatEventType.AbilityCastStarted)
            .Take(10).Select(e => (e.TimeSeconds, e.AbilityKey!)));
        Assert.Equal(new decimal[] {4.7m, 7.125m}, events.Where(e =>
            e.Type == CombatEventType.Damage && e.AbilityKey == "searing-totem").Take(2).Select(e => e.TimeSeconds));
        Assert.Equal(new decimal[] {168.75m, 127.5m, 75m, 187.5m}, events.Where(e =>
            e.Type == CombatEventType.ResourceChanged && e.Amount < 0m).Take(4).Select(e => -e.Amount!.Value));
    }

    [Fact]
    public void ManaTideReplacesSpringAndShieldReturnsThreeGlobes()
    {
        var profile = Profile();
        profile.SpellCritPercent = 100;
        var events = new ElementalShamanSimRunner().Run(profile).Run.Timeline;
        var refunds = events.Where(e => e.Type == CombatEventType.ResourceChanged && e.EffectKey == "water-shield-globe").ToList();
        Assert.Equal(3, refunds.Count);
        Assert.All(refunds, e => Assert.Equal(120.52m, e.Amount));
        var tide = events.Single(e => e.Type == CombatEventType.AbilityCastStarted && e.AbilityKey == "mana-tide-totem");
        var springs = events.Where(e => e.Type == CombatEventType.AbilityCastStarted && e.AbilityKey == "mana-spring-totem").ToList();
        Assert.Equal(2, springs.Count);
        Assert.True(springs[1].TimeSeconds >= tide.TimeSeconds + 13m);
        Assert.Contains(events, e => e.AbilityKey == "lightning-bolt-rank8" && e.Amount == -75.2m);
    }

    [Fact]
    public void TriggeredBoltsIgnoreTheNextCastsInputLock()
    {
        var request = Profile();
        request.Tuning.LightningOverloadChancePercentRank3 = 100;
        var events = new ElementalShamanSimRunner().Run(request).Run.Timeline;
        foreach (var suffix in new[] { "", "-rank8" })
        {
            decimal[] Hits(string key) => events.Where(e => e.Type == CombatEventType.Damage &&
                e.AbilityKey == key + suffix).Select(e => e.TimeSeconds).ToArray();
            var originals = Hits("lightning-bolt");
            Assert.NotEmpty(originals);
            Assert.Equal(originals, Hits("lightning-overload-bolt"));
        }
    }
}
