using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class RogueRaidRotationTests
{
    private static RogueSimRequest Profile(string spec)
    {
        var r = RogueRaidBuilds.Create(spec);
        r.UseProvisionalLevel60Baseline = false;
        r.Character.BaseStats.Values = new()
        {
            ["attack-power"] = 812m, ["spell-hit-chance-percent"] = 30m,
            ["spell-critical-chance-percent"] = 10m
        };
        r.MainHandWeaponType = r.OffHandWeaponType = "dagger";
        r.Tuning.MainHandSpeedSeconds = r.Tuning.OffHandSpeedSeconds = 1.5m;
        r.Tuning.MainHandWeaponDamage = r.Tuning.OffHandWeaponDamage = 5m;
        r.Tuning.PhysicalCritPercent = 9.8575m;
        r.Tuning.MainHandHitPercent = r.Tuning.OffHandHitPercent = 100m;
        r.CaptureTimeline = true;
        r.Seed = 41001;
        return r;
    }

    [Theory]
    [InlineData("assassination", "mutilate slice-and-dice shank mutilate", "mutilate rupture eviscerate cold-blood", 105)]
    [InlineData("combat", "blade-flurry sinister-strike sinister-strike shank slice-and-dice",
        "sinister-strike adrenaline-rush eviscerate cold-blood", 110)]
    [InlineData("subtlety", "premeditation slice-and-dice ghostly-strike garrote preparation shank death-mark",
        "hemorrhage rupture ghostly-strike death-mark", 100)]
    public void FullFightUsesLearnedCooldownsAndAccountsForEnergy(string spec, string opener,
        string required, int cap)
    {
        var request = Profile(spec);
        var result = new RogueSimRunner().Run(request);
        var events = result.Run.Timeline;
        var casts = events.Where(e => e.Type == CombatEventType.AbilityCastCompleted).ToArray();
        var names = casts.Select(e => e.AbilityKey).ToArray();
        Assert.Equal(opener.Split(' '), names.Take(opener.Split(' ').Length));
        foreach (var key in required.Split(' ')) Assert.Contains(key, names);
        Assert.True(casts.Last().TimeSeconds > 174m);
        Assert.Equal(cap, result.MaximumEnergy);
        Assert.InRange(result.EndingEnergy, 0m, cap);
        Assert.InRange(result.EndingComboPoints, 0, 5);
        Assert.InRange(result.Run.CustomMetrics["rogue-combo-points-spent"],
            result.FinishersUsed * 2m, result.FinishersUsed * 5m);
        Assert.True(result.DamageByAbility["instant-poison"] > 0m);
        var shank = events.Where(e => e.AbilityKey == "shank" && e.ResourceKey == "energy").ToArray();
        Assert.Equal(names.Count(k => k == "shank"), shank.Count(e => e.Amount == -5m));
        Assert.Equal(names.Count(k => k == "shank"), shank.Count(e => e.Amount == (spec == "combat" ? 40m : 25m)));
        if (spec == "subtlety")
        {
            Assert.Equal(3, names.Count(k => k == "premeditation"));
            Assert.Equal(11m, events.First(e => e.AbilityKey == "death-mark-damage" && e.Type == CombatEventType.Damage).TimeSeconds);
        }
    }

    [Fact]
    public void AvoidedMarkKeepsPointsAndRefundsDiscountedPayment()
    {
        var r = Profile("subtlety");
        r.StartingEnergyPercent = 50;
        r.TargetDodgePercent = 100;
        r.CustomPriority = ["premeditation", "shank", "death-mark"];
        r.DurationSeconds = 4;
        var result = new RogueSimRunner().Run(r);
        Assert.Equal(4, result.EndingComboPoints);
        Assert.Equal(0, result.FinishersUsed);
        Assert.Equal(12m, Assert.Single(result.Run.Timeline, e => e.AbilityKey == "death-mark-refund").Amount);
    }

    [Fact]
    public void CombatRescalesPendingSwingsAndStacksFlurryWithSlice()
    {
        var events = new RogueSimRunner().Run(Profile("combat")).Run.Timeline;
        var off = events.Where(e => e.Type == CombatEventType.Damage && e.AbilityKey == "rogue-off-hand")
            .Select(e => e.TimeSeconds).ToArray();
        Assert.Equal(.75m / 1.2m, off[0]);
        Assert.Equal(1.5m / 1.2m / 1.3m, off[4] - off[3], 6);
    }
}
