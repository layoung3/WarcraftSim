using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Simulation.Healing;
using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Priest;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverPriestTuningTests
{
    [Fact]
    public void PenanceUsesTheHealingBoltAndOnlyTheApplicableCostModifier()
    {
        var tuning = new ForeverPriestHealingTuning {
            BonusHealingPower = 500m, MentalAgilityRanks = 3, ImprovedHealingRanks = 3,
            SoulWarding = true
        };
        var spells = ForeverPriestHealingSpellbook.Create(tuning);
        var penance = spells.Single(s => s.Key == "penance");
        Assert.Equal(945m, penance.Effects.Single().MinimumValue);
        Assert.Equal(385m * .85m, penance.ResourceCosts.Single().Amount);
        var shield = spells.Single(s => s.Key == "power-word-shield");
        Assert.Equal(180m, shield.ResourceCosts.Single().Amount);
        Assert.Equal(0m, shield.CooldownSeconds);
        Assert.Contains("weakened-soul", shield.ForbiddenTargetAuraKeys);
        tuning.PenanceTickAmount = 280m;
        Assert.Equal(375m, ForeverPriestHealingSpellbook.Create(tuning)
            .Single(s => s.Key == "penance").Effects.Single().MinimumValue);
    }

    [Fact]
    public void ExtendedDefaultsKeepExplicitCalibration()
    {
        var r = new HolyPriestPreviewRequest();
        Assert.Equal(180m, r.FlashHealManaCost);
        r.GreaterHealAmount = 777m;
        r.EnableExtendedPriest = true;
        Assert.Equal(380m, r.FlashHealManaCost);
        Assert.Equal(710m, r.GreaterHealManaCost);
        Assert.Equal(777m, r.GreaterHealAmount);
        Assert.Equal(850m, r.PenanceTickAmount);
        var spells = ForeverPriestHealingSpellbook.Create(new() { BonusHealingPower = 100m });
        Assert.Equal(673.5m + .857m * 55m, spells.Single(s => s.Key == "heal").Effects.Single().MinimumValue);
        Assert.Equal(1070m, spells.Single(s => s.Key == "prayer-of-healing").ResourceCosts.Single().Amount);
        Assert.Equal(390m, spells.Single(s => s.Key == "prayer-of-mending").ResourceCosts.Single().Amount);
        Assert.Equal(410m, spells.Single(s => s.Key == "renew").ResourceCosts.Single().Amount);
    }

    [Theory]
    [InlineData("priest")]
    [InlineData("tank")]
    [InlineData("raid-1")]
    public void PowerInfusionCoversEachRecipientOnce(string target)
    {
        var r = new HolyPriestPreviewRequest {
            DurationSeconds = 10m, EnableExtendedPriest = true, UsePriestTalentBuild = true,
            UseMajorCooldowns = true, PowerInfusionTargetKey = target,
            PriestTalents = new() { DisciplinePointsSpent = 41, HolyPointsSpent = 10,
                Ranks = new() { ["inner-focus"] = 1, ["penance"] = 1, ["power-infusion"] = 1 } }
        };
        var runner = new HolyPriestPreviewRunner();
        var events = runner.Run(r).Run.Timeline.Where(e => e.AbilityKey == "power-infusion").ToArray();
        Assert.Single(events, e => e.Type == CombatEventType.AbilityCastCompleted);
        var applied = events.Where(e => e.Type == CombatEventType.AuraApplied).Select(e => e.TargetActorKey).ToArray();
        Assert.Equal(target == "priest" ? 1 : 2, applied.Length);
        Assert.Contains("priest", applied);
        Assert.Contains(target, applied);
        r.PowerInfusionTargetKey = "boss";
        Assert.Throws<ArgumentException>(() => runner.Run(r));
    }

    [Fact]
    public void ShadowLevelSixtyCostsBeforeFormOrContagion()
    {
        var talents = new ForeverPriestShadowTalentBuild();
        talents.Ranks["shadowform"] = talents.Ranks["devouring-contagion"] = 0;
        var spells = ForeverPriestShadowSpellbook.Create(new(), talents, 0m);
        decimal Cost(string key) => spells.Single(s => s.Key == key).ResourceCosts.Single().Amount;
        Assert.Equal(470m, Cost("shadow-word-pain"));
        Assert.Equal(985m, Cost("devouring-plague"));
        Assert.Equal(340m, Cost("shadow-word-death"));
    }

    [Theory]
    [InlineData(0, 12, 12)]
    [InlineData(3, 12, 15)]
    [InlineData(5, 98, 100)]
    public void HolySpecializationAddsHealingCritPoints(int rank, int baseline, int expected)
    {
        var request = new HolyPriestPreviewRequest {
            EnableExtendedPriest = true, UsePriestTalentBuild = true, DurationSeconds = 10m,
            PriestHealingCritPercent = baseline,
            PriestTalents = new() { HolyPointsSpent = 6, Ranks = new() { ["holy-specialization"] = rank } }
        };
        var runner = new HolyPriestPreviewRunner();
        Assert.Equal((decimal)expected, runner.Run(request).PriestHealingCritPercentUsed);
        request.PriestTalents.Ranks["holy-specialization"] = 6;
        Assert.Throws<ArgumentException>(() => runner.Run(request));
    }

    [Fact]
    public void DivineAegisAddsToUnspentAbsorbAndReportsOnlyTheGain()
    {
        var ctx = new SimulationContext(new SimulationRunOptions {
            Seed = 1, DurationSeconds = 30m, PrimaryActorKey = "priest", CaptureTimeline = true
        });
        var priest = new SimulationActorState { Key = "priest", Name = "Priest", Level = 60, TeamKey = "raid" };
        priest.InitializeHealth(3000m);
        ctx.AddActor(priest);
        var absorbs = new AbsorbManager();
        var aegis = new DivineAegisProcessor(priest.Key, .15m, absorbs);
        void Crit() => aegis.Process(ctx, new CombatEvent {
            Type = CombatEventType.Healing, IsCritical = true, RawAmount = 4000m,
            SourceActorKey = priest.Key, TargetActorKey = priest.Key
        });
        Crit();
        absorbs.ApplyDamage(ctx, priest, 200m);
        Crit();
        Assert.Equal(1000m, Assert.Single(priest.ActiveAbsorbs).RemainingAmount);
        Crit();
        Crit();
        Assert.Equal(1200m, Assert.Single(priest.ActiveAbsorbs).RemainingAmount);
        var run = new SimulationEngine([absorbs]).Run(ctx);
        Assert.Equal(1400m, run.Timeline.Where(e => e.Type == CombatEventType.AbsorbApplied).Sum(e => e.Amount));
    }
}
