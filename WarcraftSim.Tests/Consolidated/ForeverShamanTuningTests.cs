using WarcraftSim.Api.Simulation;
using WarcraftSim.Data.Forever.Shaman;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverShamanTuningTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void HealingTalentMasksApplyToTheirOwnSpells(int rank)
    {
        var talents = new ForeverRestorationShamanTalents();
        talents.Ranks["tidal-focus"] = rank;
        talents.Ranks["purification"] = rank;
        var spells = ForeverRestorationShamanSpellbook.Create(talents, new() { HealingPower = 100m })
            .ToDictionary(s => s.Key);
        var cost = 1m - rank * .02m;
        Assert.Equal(620m * cost, spells["healing-wave"].ResourceCosts.Single().Amount);
        Assert.Equal(405m * cost, spells["chain-heal"].ResourceCosts.Single().Amount);
        Assert.Equal(380m * cost, spells["lesser-healing-wave"].ResourceCosts.Single().Amount);
        Assert.Equal(230m * cost, spells["riptide"].ResourceCosts.Single().Amount);
        Assert.Equal(60m, spells["mana-tide-totem"].ResourceCosts.Single().Amount);
        Assert.Equal(3m - rank * .1m, spells["healing-wave"].CastTimeSeconds);
        Assert.Equal(2.5m - rank * .1m, spells["chain-heal"].CastTimeSeconds);
        Assert.Equal(1.5m, spells["lesser-healing-wave"].CastTimeSeconds);
        Assert.Equal(181m * (1m + rank * .02m), Assert.Single(spells["riptide"].Effects).MinimumValue);

        talents.Ranks["improved-healing-wave"] = 5;
        var combined = ForeverRestorationShamanSpellbook.Create(talents, new(), classWide: true);
        Assert.Equal(2.5m - rank * .1m, combined.Single(s => s.Key == "healing-wave").CastTimeSeconds);
    }

    [Fact]
    public void ExplicitLegacyRiptideOverridesRemainAvailable()
    {
        var tuning = new ForeverRestorationShamanTuning {
            HealingPower = 0m, RiptideMana = 385m, RiptideDirectBase = 841m, RiptidePeriodicTick = 125m
        };
        var spell = ForeverRestorationShamanSpellbook.Create(new(), tuning).Single(s => s.Key == "riptide");
        Assert.Equal(346.5m, spell.ResourceCosts.Single().Amount);
        Assert.Equal(841m, spell.Effects.Single(e => e.Key == "riptide-initial").MinimumValue);
        Assert.Equal(125m, spell.Effects.Single(e => e.Key == "riptide-tick").MinimumValue);
    }

    [Fact]
    public void ElementalRankValuesScaleFromTheirLevelSixtyBases()
    {
        var spells = ForeverElementalShamanSpellbook.Create(new() { Ranks = new() }, new(), 100m)
            .ToDictionary(s => s.Key);
        Assert.Equal(594.6m, spells["chain-lightning"].Effects.Single().MinimumValue);
        Assert.Equal(313.4m, spells["flame-shock"].Effects.Single(e => e.Key == "flame-shock-impact").MinimumValue);
        Assert.Equal(90m, spells["flame-shock"].Effects.Single(e => e.Key == "flame-shock-tick").MinimumValue);
    }

    [Fact]
    public void StormstrikeScalesWithBaseManaAndIgnoresSpellPower()
    {
        var talents = new ForeverEnhancementShamanTalents { Ranks = new() { ["stormstrike"] = 1 } };
        decimal Cost(decimal mana, decimal power) =>
            ForeverEnhancementShamanSpellbook.Create(new(), talents, power, 2m, 50m, 60m, baseMana: mana)
                .Single(a => a.Key == "stormstrike").ResourceCosts.Single().Amount;
        Assert.Equal(122m, Cost(ForeverClientBaseManaCatalog.GetBaseMana("shaman", 60), 0m));
        Assert.Equal(122m, Cost(1520m, 700m));
        Assert.Equal(80m, Cost(1000m, 700m));
    }

    [Fact]
    public void UtilityPercentageCostsRoundBeforeDiscounts()
    {
        var talents = new ForeverEnhancementShamanTalents { Ranks = new() { ["totemic-focus"] = 5 } };
        var spells = ForeverShamanClassUtilityAbilities.Create(talents, 1522m).ToDictionary(a => a.Key);
        Assert.Equal(91m, spells["earthbind-totem"].ResourceCosts.Single().Amount);
        Assert.Equal(91m, spells["grounding-totem"].ResourceCosts.Single().Amount);
        Assert.Equal(381m * .75m, spells["totemic-call"].ResourceCosts.Single().Amount);
    }

    [Fact]
    public void TotemicFocusDiscountsBothWaterTotemsBeforeStandaloneExecution()
    {
        var talents = new ForeverRestorationShamanTalents();
        talents.Ranks["totemic-focus"] = 5;
        var spells = ForeverRestorationShamanSpellbook.Create(talents, new()).ToDictionary(a => a.Key);
        Assert.Equal(45m, spells["mana-tide-totem"].ResourceCosts.Single().Amount);
        Assert.Equal(60m, spells["healing-stream-totem"].ResourceCosts.Single().Amount);
    }

    [Fact]
    public void AdaptiveShockUsesTalentedCostsAndHonorsExplicitPriorities()
    {
        var request = ElementalPreRaidProfileCatalog.Setup("throughput", "lightning");
        request.Talents.Ranks["shamanistic-focus"] = 0;
        Assert.False(ElementalAdaptiveRotation.ShouldUseFlameShock(request, 700m));
        request.Talents.Ranks["shamanistic-focus"] = 1;
        Assert.True(ElementalAdaptiveRotation.ShouldUseFlameShock(request, 700m));
        request.Tuning.LightningBoltMana = 0m;
        Assert.False(ElementalAdaptiveRotation.ShouldUseFlameShock(request, 700m));
        request.CustomPriority = ["flame-shock", "lightning-bolt"];
        Assert.Equal("flame-shock", ElementalAdaptiveRotation.Build(request, 700m).Entries[0].AbilityKey);
    }
}
