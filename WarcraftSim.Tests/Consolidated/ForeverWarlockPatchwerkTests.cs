using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Combat;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverWarlockPatchwerkTests
{
    [Theory]
    [InlineData(10, 1383)]
    [InlineData(20, 1393)]
    [InlineData(311, 5758)]
    [InlineData(368, 6613)]
    public void ManaUsesWarlockBaseAndFirstTwentyIntellect(int intellect, int pool)
    {
        var request = WarlockSimRequest.CreatePreset("affliction");
        request.Character.BaseStats.Set("intellect", intellect);
        request.DurationSeconds = 6;
        var result = new WarlockSimRunner().Run(request);
        Assert.Equal(pool * (1m + .05m * request.Talents.Rank("fel-vitality")), result.MaximumMana);
    }

    [Theory]
    [InlineData(200, 120)]
    [InlineData(0, 307.5)]
    public void PaidWrackSuppressesSpiritUntilTheSixthSecond(int cost, double gain)
    {
        var request = WarlockSimRequest.CreatePreset("affliction");
        request.Character.BaseStats.Set("spirit", 200);
        request.Character.BaseStats.Set("mp5", 100);
        request.Tuning.WrackMana = cost;
        request.UseLifeTap = request.EnablePet = false;
        request.DurationSeconds = 6;
        request.StartingManaPercent = 50;
        request.BaseSpellHitPercent = 100;
        request.CustomPriority = ["wrack"];
        var result = new WarlockSimRunner().Run(request);
        Assert.Equal(result.MaximumMana / 2 - cost + (decimal)gain, result.EndingMana);
    }

    [Fact]
    public void DemonsInheritSpellHitWithoutAddingTheSameRatingsMeleeResult()
    {
        var owner = new SimulationActorState();
        owner.Stats.Set(ForeverCombatStatKeys.SpellHitChancePercent, 10);
        owner.Stats.Set(ForeverCombatStatKeys.HitChancePercent, 10);
        Assert.Equal(10m, ForeverCompanionHitInheritance.OwnerSpellHitBonus(owner));
    }

    [Fact]
    public void ImpBrandUsesFirePowerCommandAndIndependentPetCriticalRoll()
    {
        decimal Brand(string race, decimal fire, decimal shadow, decimal crit)
        {
            var request = WarlockSimRequest.CreatePreset("demonology");
            request.PrePullSacrificedDemon = null;
            request.Character.Race = race;
            request.Character.BaseStats.Set("fire-spell-power", fire);
            request.Character.BaseStats.Set("shadow-spell-power", shadow);
            request.PetType = "imp";
            request.DurationSeconds = 9;
            request.BaseSpellHitPercent = 100;
            request.DemonTuning.DemonSpellHitPercent = 100;
            request.DemonTuning.DemonSpellCritPercent = crit;
            request.CustomPriority = ["searing-pain"];
            return new WarlockSimRunner().Run(request).Run.Timeline.First(e =>
                e.Type == CombatEventType.Damage && e.AbilityKey == "demonic-brand-fire").Amount!.Value;
        }
        var normal = Brand("human", 0, 0, 0);
        Assert.Equal(normal, Brand("human", 0, 100, 0));
        Assert.True(Brand("human", 100, 0, 0) > normal);
        Assert.Equal(normal * 1.05m, Brand("orc", 0, 0, 0));
        Assert.Equal(normal * 1.5m, Brand("human", 0, 0, 100));
    }

    [Fact]
    public void SimultaneousDecisionNeverDoubleCastsLandedImmolate()
    {
        var request = WarlockSimRequest.CreatePreset("destruction");
        request.EnablePet = false;
        request.DurationSeconds = 180;
        request.TargetMaximumHealth = 10000000;
        request.BaseSpellHitPercent = 100;
        request.Character.BaseStats.Set("mp5", 1000);
        request.Talents.Ranks["shadow-and-flame"] = 5;
        request.CustomPriority = ["immolate", "conflagrate", "incinerate"];
        var times = new WarlockSimRunner().Run(request).Run.Timeline
            .Where(e => e.Type == CombatEventType.AbilityCastStarted && e.AbilityKey == "immolate")
            .Select(e => e.TimeSeconds).ToArray();
        Assert.True(times.Length > 5);
        Assert.All(times.Zip(times.Skip(1)), pair => Assert.True(pair.Second - pair.First >= 15m));
    }
}
