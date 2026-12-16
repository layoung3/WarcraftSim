using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageElementalPurgingTests
{
    private static MageSimRequest Setup(decimal seconds)
    {
        var r = MageSimRequest.CreatePreset("arcane");
        r.DurationSeconds = 12m;
        r.InputLatencyMs = 0;
        r.BaseSpellHitPercent = 100m;
        r.SpellCritPercent = 0m;
        foreach (var talent in new[] { "arcane-meditation", "arcane-concentration", "arcane-mind", "arcane-instability", "arcane-impact" })
            r.Talents.Ranks[talent] = 0;
        r.Character.BaseStats.Set("intellect", 447m);
        r.Character.BaseStats.Set("spell-power", 656m);
        r.ExternalModifiers.Consumables = ["scroll-of-cat-familiar"];
        r.CustomPriority = ["arcane-blast"];
        r.ElementalPurgingPrePullSeconds = seconds;
        r.UseEvocation = false;
        r.UseMajorManaPotion = false;
        return r;
    }

    [Theory]
    [InlineData("elemental", 105)]
    [InlineData("humanoid", 0)]
    public void BlastCountsItsOwnChargeAndChecksPotionAtLaunch(string enemy, int power)
    {
        var r = Setup(295m);
        r.Character.Equipment.EnemyType = enemy;
        var run = new MageSimRunner().Run(r).Run;
        var hits = run.Timeline.Where(e => e.Type == CombatEventType.Damage &&
            e.AbilityKey == "arcane-blast").Take(5).ToArray();
        Assert.Equal(5, hits.Length);
        for (var i = 0; i < hits.Length; i++)
        {
            var bonus = 459m * .12m * Math.Min(4, i + 1);
            var expected = 236m + .429m * (656m + bonus + (i < 3 ? power : 0));
            Assert.Equal(expected, hits[i].Amount);
        }
        Assert.Equal(220.32m, run.CustomMetrics["mage-arcane-peak-bonus-spell-power"]);
    }

    [Theory]
    [InlineData(115, 5)]
    [InlineData(120, 0)]
    public void ManaPotionWaitsForSharedCooldown(int seconds, int lockout)
    {
        var r = Setup(seconds);
        r.Character.BaseStats.Set("intellect", 1000m);
        r.StartingManaPercent = 30m;
        r.CombatItems = new() { MajorManaPotionCharges = 1, ManaItemTimings = [new("major-mana-potion", 0m)] };
        var run = new MageSimRunner().Run(r).Run;
        var potion = Assert.Single(run.Timeline, e => e.Type == CombatEventType.ResourceChanged &&
            e.AbilityKey == "major-mana-potion" && e.Amount > 0m);
        Assert.InRange(potion.TimeSeconds, lockout, lockout + 1.5m);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(.5)]
    [InlineData(301)]
    public void InvalidTimingIsRejected(double seconds) =>
        Assert.Throws<ArgumentException>(() => new MageSimRunner().Run(Setup((decimal)seconds)));
}
