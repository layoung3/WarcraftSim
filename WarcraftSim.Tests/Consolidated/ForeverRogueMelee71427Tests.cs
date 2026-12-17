using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Rogue;
using Xunit;

namespace WarcraftSim.Tests.Consolidated;

public sealed partial class Cp175RogueClassWideExecution
{
    [Theory]
    [InlineData(1, 110, 132)]
    [InlineData(2, 120, 144)]
    [InlineData(3, 130, 156)]
    public void AggressionStacksWithCoupDeGraceAndExcludesBackstab(int rank, int sinister, int eviscerate)
    {
        var ranks = Combat15();
        ranks["aggression"] = rank;
        var request = Request(ranks);
        request.Tuning.SinisterStrikeBonusDamage = 0;
        request.Tuning.ClassWideEviscerateDamagePerPoint = 100;
        var book = Book(request);
        decimal Damage(string key) => book.Single(a => a.Key == key).Effects.Single().MinimumValue;
        Assert.Equal((decimal)sinister, Damage("sinister-strike"));
        Assert.Equal(eviscerate * 2.07m, Damage("eviscerate"));
        Assert.Equal(360m, Damage("backstab"));
    }

    [Fact]
    public void MutilateNormalizesBothDaggersAndSharesCastTimePoisonState()
    {
        var request = Request();
        request.Talents = ForeverRogueClassTalents.Starter("assassination");
        var h = new Harness(request);
        var effects = h.Actor.Abilities["mutilate"].Definition.Effects;
        Assert.Equal(1.7m / 14m, effects[0].ScalingCoefficient);
        Assert.Equal(.85m / 14m, effects[1].ScalingCoefficient);
        effects[1].TravelTimeSeconds = .1m;
        h.At(0, () => h.Cast("mutilate"));
        h.At(.05m, () => h.Auras.ApplyAura(h.Context, h.Target,
            new() { Key = "wound-poison", DurationSeconds = 10 }, "rogue", "wound-poison", "test", true));
        h.At(2, () => h.Cast("mutilate"));
        h.Run();
        Assert.Equal(new[] { 188m, 128m, 282m, 192m }, h.Damage("mutilate").Select(e => e.Amount!.Value));
    }

    [Fact]
    public void ColdBloodCoversBothMutilateStrikesForOneCastOnly()
    {
        var request = Request();
        request.Talents = ForeverRogueClassTalents.Starter("assassination");
        var h = new Harness(request);
        h.At(0, () => h.Auras.ApplyAura(h.Context, h.Actor,
            new() { Key = "cold-blood", DurationSeconds = 10 }, "rogue", "cold-blood", "test", true));
        h.At(.1m, () => h.Cast("mutilate"));
        h.At(2, () => h.Cast("mutilate"));
        h.Run();
        Assert.Equal(new[] { true, true, false, false }, h.Damage("mutilate").Select(e => e.IsCritical == true));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(5)]
    public void TrainedEviscerateUsesOneBaseRollAndLivePowerPerPoint(int points)
    {
        var h = new Harness(Request());
        h.Points(points);
        h.At(points, () =>
        {
            h.Actor.Stats.Set("attack-power", 812m);
            h.Cast("eviscerate");
        });
        h.Run();
        var expected = 107m + (168m + 812m * .029m * 1.113m) * points;
        Assert.Equal(expected, Assert.Single(h.Damage("eviscerate")).Amount!.Value, 6);
    }

    [Fact]
    public void CheaperHemorrhagePoolsForTheRequestedFinisherAndOnlyAutosGlance()
    {
        var ranks = Subtlety25();
        ranks["coup-de-grace"] = 3;
        ranks["efficient-strikes"] = 2;
        var request = Request(ranks);
        request.CustomPriority = ["eviscerate", "hemorrhage"];
        request.Tuning.EnergyPerSecond = 10;
        request.DurationSeconds = 180;
        request.Character.BaseStats.Set("attack-power", 812m);
        var result = new RogueSimRunner().Run(request);
        var hits = result.Run.Timeline.Where(e => e.Type == CombatEventType.Damage).ToArray();
        Assert.True(result.FinishersUsed >= 10);
        Assert.Contains(hits, e => e.ResultKey == "glancing");
        Assert.All(hits.Where(e => e.ResultKey == "glancing"),
            e => Assert.True(e.AbilityKey is "rogue-main-hand" or "rogue-off-hand"));
        Assert.All(hits.Where(e => e.AbilityKey == "hemorrhage"),
            e => Assert.Equal((100m + 812m * 1.7m / 14m) * 2.1m, e.Amount!.Value, 6));
    }
}
