using System.Text.Json;
using WarcraftSim.Api.Controllers;
using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Paladin;

namespace WarcraftSim.Tests.Consolidated;

public sealed class RetributionRaidTests
{
    private static PaladinSimRequest Profile()
    {
        var player = new RetributionPaladinSimController().Defaults(true).Character;
        var request = player.ClassSettings.Deserialize<PaladinSimRequest>(ForeverClassBuildJson.Options)!;
        request.Talents = ForeverPaladinClassTalents.FromRanks(player.ItemizedTalents);
        request.UseProvisionalLevel60Baseline = true;
        request.UseManualWeaponInputs = true;
        request.WeaponMinDamage = 92;
        request.WeaponMaxDamage = 139;
        request.WeaponSpeedSeconds = 3.7m;
        request.DurationSeconds = 180;
        request.TargetArmor = 240;
        request.TargetMaximumHealth = 10_000_000;
        request.AdditionalManaPerFiveSeconds = 600;
        request.Seed = 41001;
        return request;
    }

    [Fact]
    public void UnsealedWrathAllocationPreservesBaselineConsentAndChecksItsPrerequisites()
    {
        var build = new RetributionPaladinSimController().Defaults(true);
        Assert.Equal("strict-reviewed", build.Character.BaselineMode);
        var validation = ForeverClassBuildService.Validate(build, false);
        Assert.True(validation.IsLegal);
        Assert.Equal(12, validation.TreePoints["holy"]);
        Assert.Equal(8, validation.TreePoints["protection"]);
        Assert.Equal(31, validation.TreePoints["retribution"]);
        build.Character.ItemizedTalents.Remove("repentance");
        Assert.False(ForeverClassBuildService.Validate(build, false).IsLegal);
        var request = Profile();
        request.Talents.Ranks.Remove("unsealed-wrath");
        Assert.Throws<ArgumentException>(() => PaladinSimRunner.Preview(request));
    }

    [Fact]
    public void TwistsAfterThreeLandedSwingsAndJudgesCommandOffTheGlobalCooldown()
    {
        var result = new PaladinSimRunner().Run(Profile());
        var casts = result.Run.Timeline.Where(e => e.Type == CombatEventType.AbilityCastStarted).ToArray();
        Assert.Equal(new (decimal, string)[]
        {
            (0, "holy-strike"), (1.5m, "seal-of-command"), (1.5m, "judgement"), (3, "consecration"),
            (9.5m, "judgement"), (10, "holy-strike"), (11.5m, "seal-of-righteousness"),
            (13, "consecration"), (14.8m, "seal-of-command")
        }, casts.Take(9).Select(e => (e.TimeSeconds, e.AbilityKey!)));
        Assert.True(result.DamageByAbility["unsealed-righteousness"] > 0);
        Assert.True(result.DamageByAbility["unsealed-command"] > 0);
        Assert.Equal(23, casts.Count(e => e.AbilityKey == "judgement"));
    }

    [Fact]
    public void HammerUsesOneSecondGlobalCooldownAndHolyConduitButNoBenediction()
    {
        var timeline = new PaladinSimRunner().Run(Profile()).Run.Timeline;
        var payments = timeline.Where(e => e.Type == CombatEventType.ResourceChanged &&
            e.AbilityKey == "hammer-of-wrath" && e.Amount < 0).ToArray();
        Assert.Equal(6, payments.Length);
        Assert.All(payments, e => Assert.Equal(-255m, e.Amount));
        Assert.Equal(144m, payments.First().TimeSeconds);
        Assert.Contains(timeline, e => e.AbilityKey == "holy-strike" &&
            e.Type == CombatEventType.AbilityCastStarted && e.TimeSeconds == 145m);
    }

    [Fact]
    public void CriticalSwingDoesNotApplyItsNewVengeanceStackToTheSameSealHit()
    {
        var request = Profile();
        request.UseRaidRotation = false;
        request.Seal = "righteousness";
        request.SecondarySeal = null;
        request.UseManualCombatAssumptions = true;
        request.BaseMeleeHitPercent = request.CriticalChancePercent = 100;
        request.CustomPriority = ["holy-strike", "seal-of-righteousness"];
        request.DurationSeconds = 5;
        var result = new PaladinSimRunner().Run(request);
        // Opening auto and Holy Strike give two stacks before the second swing.
        var seal = 18.8m * 1.2m * 3.7m + result.SpellPower * .12m;
        Assert.Equal(seal * 1.06m * 1.15m * 1.06m * 2, result.DamageByAbility["seal-proc-righteousness"]);
    }

    [Theory]
    [InlineData(-.1, 0)]
    [InlineData(1.01, 0)]
    [InlineData(.2, -1)]
    public void RejectsInvalidEncounterBudgets(decimal execute, decimal mp5)
    {
        var request = Profile();
        request.ExecuteProportion = execute;
        request.AdditionalManaPerFiveSeconds = mp5;
        Assert.Throws<ArgumentException>(() => PaladinSimRunner.Preview(request));
    }

    [Fact]
    public void RaidOpenerJudgesPrecastCrusaderAndRespectsRecordedSwingWindows()
    {
        var r = Profile();
        r.RaidOptions = new() { PrepullCrusader=true, LibramOfFervor=true,
            FirstConsecrationSeconds=18m, FirstSwingSeconds=2.3m, SwingPauses=[new(10,20)] };
        var timeline = new PaladinSimRunner().Run(r).Run.Timeline;
        Assert.Contains(timeline, e => e.AbilityKey == "judgement-crusader" && e.Type == CombatEventType.AuraApplied);
        Assert.DoesNotContain(timeline, e => e.AbilityKey == "seal-of-crusader" && e.Amount < 0);
        var swings = timeline.Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == "main-hand-auto").ToList();
        Assert.Equal(2.3m, swings.First().TimeSeconds);
        Assert.DoesNotContain(swings, e => e.TimeSeconds is >= 10 and < 20);
        Assert.Contains(swings, e => e.TimeSeconds == 20);
        Assert.True(timeline.First(e => e.AbilityKey == "consecration" && e.Type == CombatEventType.AbilityCastStarted).TimeSeconds >= 18);
    }

    [Fact]
    public void RaidMagicVulnerabilityScalesHolyDamageOnceAndLeavesPhysicalDamageUnchanged()
    {
        var r = Profile();
        var basic = new PaladinSimRunner().Run(r).DamageByAbility;
        r.ExternalModifiers.TargetDebuffs = ["curse-of-elements"];
        var cursed = new PaladinSimRunner().Run(r).DamageByAbility;
        Assert.Equal(basic["main-hand-auto"], cursed["main-hand-auto"]);
        Assert.Equal(basic["judgement-command"] * 1.1m, cursed["judgement-command"], 4);
    }

    [Fact]
    public void OilAndChiliDamageRespectIndependentTenSecondCooldowns()
    {
        var r = Profile();
        r.RaidOptions = new() { ShadowOil=true, DragonbreathChili=true };
        var run = new PaladinSimRunner().Run(r).Run;
        foreach (var key in new[] { "equipment-shadow-oil", "equipment-dragonbreath-chili" })
        {
            var times = run.Timeline.Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == key)
                .Select(e => e.TimeSeconds).ToArray();
            Assert.True(times.Length >= 2);
            Assert.All(times.Zip(times.Skip(1)), pair => Assert.True(pair.Second - pair.First >= 10));
        }
    }

    [Fact]
    public void CommandJudgementCanTriggerWindfuryWithNoRecursiveStrikeInsideTheCooldown()
    {
        var r = Profile();
        r.UseWindfuryTotem = true;
        r.WindfuryTotemProcChancePercent = 100;
        r.UseManualCombatAssumptions = true;
        r.BaseMeleeHitPercent = 100;
        r.DurationSeconds = 12;
        var events = new PaladinSimRunner().Run(r).Run.Timeline;
        var windy = events.Where(e => e.AbilityKey == "windfury-totem-extra" && e.Type == CombatEventType.Damage)
            .Select(e => e.TimeSeconds).ToArray();
        Assert.Contains(1.5m, windy);
        Assert.All(windy.Zip(windy.Skip(1)), p => Assert.True(p.Second - p.First >= .1m));
    }

    [Fact]
    public void WisdomGainsAndJudgementRangeHaveIndependentWindows()
    {
        var r = Profile();
        r.InitialManaPercent = 50;
        r.DurationSeconds = 18;
        r.RaidOptions = new() { WisdomReturnSeconds=[.4m,1.35m,24m], JudgementPauses=[new(9,12)] };
        var events = new PaladinSimRunner().Run(r).Run.Timeline;
        var gains = events.Where(e => e.AbilityKey == "external-judgement-of-wisdom").ToArray();
        Assert.Equal(new[] {.4m,1.35m}, gains.Select(e => e.TimeSeconds));
        Assert.All(gains, gain => Assert.Equal(59m, gain.Amount));
        var casts = events.Where(e => e.AbilityKey == "judgement" && e.Type == CombatEventType.AbilityCastStarted);
        Assert.DoesNotContain(casts, e => e.TimeSeconds is >=9 and <12);
        Assert.Contains(casts, e => e.TimeSeconds >=12);
    }

    [Fact]
    public void TemporaryAttackPowerDoesNotLeakIntoLaterSwings()
    {
        var r = Profile();
        r.UseManualCombatAssumptions = true;
        r.BaseMeleeHitPercent = 100;
        r.DurationSeconds = 12;
        decimal[] SwingDamage() => new PaladinSimRunner().Run(r).Run.Timeline
            .Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == "main-hand-auto")
            .Select(e => e.Amount!.Value).ToArray();
        var bare = SwingDamage();
        r.RaidOptions = new() { BuffWindows=[new(3,6,242,0)] };
        var timed = SwingDamage();
        Assert.True(timed[1] > bare[1]);
        Assert.Equal(bare[2], timed[2]);
        r.RaidOptions.BuffWindows = [new(5, 4, 242, 0)];
        Assert.Throws<ArgumentException>(() => PaladinSimRunner.Preview(r));
    }

    [Fact]
    public void TimedPlanPreservesCastOrderAndPaysDiscountedCostsWithRealCooldowns()
    {
        var request = Profile();
        request.DurationSeconds = 20;
        request.RaidOptions = new()
        {
            PrepullCrusader = true,
            CastPlan = [new(.702m, "judgement"), new(1.037m, "seal-of-command"),
                        new(1.2m, "holy-strike"), new(8.7m, "judgement"),
                        new(10, "consecration"), new(17.9m, "consecration")]
        };
        var events = new PaladinSimRunner().Run(request).Run.Timeline;
        var casts = events.Where(e => e.Type == CombatEventType.AbilityCastStarted).ToArray();
        Assert.Equal(request.RaidOptions.CastPlan.Select(x => x.AbilityKey), casts.Select(e => e.AbilityKey));
        Assert.Equal(.702m, casts[0].TimeSeconds);
        Assert.Equal(1.037m, casts[1].TimeSeconds);
        Assert.True(casts[2].TimeSeconds >= 2.537m);
        Assert.True(casts[3].TimeSeconds >= 8.702m);
        Assert.True(casts[5].TimeSeconds >= casts[4].TimeSeconds + 8m);
        var spent = events.Where(e => e.Type == CombatEventType.ResourceChanged && e.ResourceKey == "mana" && e.Amount < 0)
            .Sum(e => -e.Amount);
        Assert.Equal(2*81.9m + 189 + 18 + 2*305.1m, spent);
    }

    [Fact]
    public void TimedPlanRejectsAmbiguousOrderAndTriggeredDamageKeys()
    {
        var request = Profile();
        request.RaidOptions = new() { CastPlan = [new(5, "judgement"), new(4, "seal-of-command")] };
        Assert.Throws<ArgumentException>(() => PaladinSimRunner.Preview(request));
        request.RaidOptions.CastPlan = [new(1, "seal-proc-command")];
        Assert.Throws<ArgumentException>(() => PaladinSimRunner.Preview(request));
        request.RaidOptions.CastPlan = [new(1, "seal-of-command")];
        request.CustomPriority = ["seal-of-command"];
        Assert.Throws<ArgumentException>(() => PaladinSimRunner.Preview(request));
    }
}
