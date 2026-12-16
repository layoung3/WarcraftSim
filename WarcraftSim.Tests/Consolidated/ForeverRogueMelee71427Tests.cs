using WarcraftSim.Data.Forever.Rogue;
using Xunit;

namespace WarcraftSim.Tests.Consolidated;

public sealed partial class Cp175RogueClassWideExecution
{
    [Theory]
    [InlineData(1, 110, 130)]
    [InlineData(2, 120, 140)]
    [InlineData(3, 130, 150)]
    public void AggressionStacksWithCoupDeGraceAndExcludesBackstab(int rank, int sinister, int eviscerate)
    {
        var ranks = Combat15();
        ranks["aggression"] = rank;
        var request = Request(ranks);
        request.Tuning.SinisterStrikeBonusDamage = 0;
        request.Tuning.EviscerateDamagePerPoint = 100;
        var book = Book(request);
        decimal Damage(string key) => book.Single(a => a.Key == key).Effects.Single().MinimumValue;
        Assert.Equal((decimal)sinister, Damage("sinister-strike"));
        Assert.Equal((decimal)eviscerate, Damage("eviscerate"));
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
}
