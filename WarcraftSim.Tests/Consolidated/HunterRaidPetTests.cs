using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Hunter;

namespace WarcraftSim.Tests.Consolidated;

public sealed class HunterRaidPetTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PetUsesDashAndAutocastsOnItsOwnDecisionGrid(bool cat)
    {
        var events = cat
            ? new BeastMasteryHunterSimRunner().Run(HunterRaidBuilds.BeastMastery()).Run.Timeline
            : new MarksmanshipHunterSimRunner().Run(HunterRaidBuilds.Marksmanship()).Run.Timeline;
        var actions = events.Where(e => e.SourceActorKey == "hunter-pet").ToArray();
        var dash = Assert.Single(actions, e => e.Type == CombatEventType.AbilityCastCompleted &&
            e.AbilityKey == "pet-dash");
        Assert.Equal(0m, dash.TimeSeconds);
        Assert.Equal(-20m, Assert.Single(actions, e => e.AbilityKey == "pet-dash" &&
            e.ResourceKey == "focus").Amount);
        var engage = actions.First(e => e.Type == CombatEventType.Damage &&
            e.AbilityKey == "pet-melee").TimeSeconds;
        Assert.Equal(.49m, engage);
        var casts = actions.Where(e => e.Type == CombatEventType.AbilityCastCompleted &&
            e.AbilityKey != "pet-dash").ToArray();
        Assert.Equal(2.09m, casts.First().TimeSeconds);
        Assert.True(casts.Last().TimeSeconds > 170m);
        Assert.All(casts, e =>
        {
            Assert.True(e.AbilityKey is "pet-claw" or "pet-bite");
            Assert.Equal(0m, (e.TimeSeconds - engage) % .8m);
        });
        foreach (var (before, after) in casts.Zip(casts.Skip(1)))
            Assert.True(after.TimeSeconds - before.TimeSeconds >= 1.6m);
        Assert.All(actions.Where(e => e.ResourceKey == "focus" && e.Amount < 0m),
            e => Assert.Equal(e.AbilityKey switch
            {
                "pet-bite" => -35m, "pet-claw" => -25m, _ => -20m
            }, e.Amount));
    }

    [Fact]
    public void FasterAttackNormalizesCatWeaponRollAndApTogether()
    {
        var family = ForeverHunterPetFamilies.Get("cat");
        var tuning = HunterRaidBuilds.BeastMastery().Tuning;
        var fast = HunterCompanionComposition.Melee(family, tuning, raid: true);
        tuning.PetSwingSeconds = 2m;
        var normal = HunterCompanionComposition.Melee(family, tuning, raid: true);
        Assert.Equal(1.6m, fast.SwingIntervalSeconds);
        Assert.Equal(normal.DamageEffect.MinimumValue * .8m, fast.DamageEffect.MinimumValue);
        Assert.Equal(normal.DamageEffect.MaximumValue * .8m, fast.DamageEffect.MaximumValue);
        Assert.Equal(normal.DamageEffect.ScalingCoefficient * .8m, fast.DamageEffect.ScalingCoefficient, 12);
    }

    [Fact]
    public void ManualAutocastOverrideStillRestrictsTheRaptorToBite()
    {
        var r = HunterRaidBuilds.Marksmanship();
        r.PetAbilityPriority = ["pet-bite"];
        var result = new MarksmanshipHunterSimRunner().Run(r);
        var events = result.Run.Timeline;
        Assert.DoesNotContain(events, e => e.AbilityKey is "pet-savage-rend" or "pet-claw");
        var bites = events.Where(e => e.Type == CombatEventType.AbilityCastCompleted &&
            e.AbilityKey == "pet-bite").ToArray();
        Assert.True(bites.Length > 10);
        Assert.Equal(10.4m, bites[1].TimeSeconds - bites[0].TimeSeconds);
    }
}
