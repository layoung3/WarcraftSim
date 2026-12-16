using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMagePreparationTests
{
    [Fact]
    public void BuffsResolveChronologicallyBeforeOpenerAndDoNotRepeatAtPull()
    {
        var r = MageSimRequest.CreatePreset("fire");
        r.DurationSeconds = 8;
        r.BaseSpellHitPercent = 100;
        r.UseMageArmor = true;
        r.PrePullSpell = "fireball";
        r.PrePullActions = [new("mana-shield", -5m), new("mage-armor", -10m)];
        var runner = new MageSimRunner();
        var result = runner.Run(r);
        var casts = result.Run.Timeline.Where(e => e.Type == CombatEventType.AbilityCastCompleted).ToList();
        Assert.Equal(-10m, Assert.Single(casts, e => e.AbilityKey == "mage-armor").TimeSeconds);
        Assert.Equal(-5m, Assert.Single(casts, e => e.AbilityKey == "mana-shield").TimeSeconds);
        Assert.Contains(result.Run.Timeline, e => e.AbilityKey == "fireball" && e.TimeSeconds == 1.097m &&
            e.Type == CombatEventType.Damage);
        Assert.DoesNotContain(result.Run.Timeline, e => e.Type == CombatEventType.Damage && e.TimeSeconds < 0m);
        Assert.True(result.Run.CustomMetrics["mage-armor-arcane-resistance"] >= 15m);
        r.CaptureTimeline = false;
        var again = runner.Run(r);
        Assert.Equal(result.DamageDone, again.DamageDone);
        Assert.Equal(result.EndingMana, again.EndingMana);
    }

    [Fact]
    public void PartialGlobalCooldownCarriesIntoCombat()
    {
        var r = MageSimRequest.CreatePreset("fire");
        r.DurationSeconds = 5;
        r.CustomPriority = ["fireball"];
        r.PrePullActions = [new("mage-armor", -0.5m)];
        var result = new MageSimRunner().Run(r);
        Assert.Equal(1m, result.Run.Timeline.First(e => e.AbilityKey == "fireball" &&
            e.Type == CombatEventType.AbilityCastStarted).TimeSeconds);
    }

    [Fact]
    public void InvalidOrImpossiblePreparationFails()
    {
        var r = MageSimRequest.CreatePreset("fire");
        var runner = new MageSimRunner();
        void Reject(params MagePreparationAction[] steps)
        {
            r.PrePullActions = [..steps];
            Assert.Throws<ArgumentException>(() => runner.Run(r));
        }
        Reject(new MagePreparationAction("mage-armor",0));
        Reject(new MagePreparationAction("fireball",-6));
        Reject(new MagePreparationAction("ice-barrier",-6));
        Reject(new("mage-armor",-6),new("mage-armor",-10));
        Reject(new("mage-armor",-6),new("mana-shield",-5));
        r.PrePullSpell = "fireball";
        Reject(new MagePreparationAction("mage-armor",-3));
        r.StartingManaPercent = 0;
        Reject(new MagePreparationAction("mage-armor",-10));
    }
}
