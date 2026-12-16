using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Mage;

namespace WarcraftSim.Tests.Consolidated;

public sealed class MageIceBarrierTests
{
    private static MageSimRequest Frost(bool barrier, decimal incoming = 0m)
    {
        var request = MageSimRequest.CreatePreset("frost");
        request.DurationSeconds = 10m;
        request.CaptureTimeline = true;
        request.BaseSpellHitPercent = 100m;
        request.SpellCritPercent = 0m;
        request.UseFingersOfFrost = false;
        request.UseWintersChill = false;
        request.UseEvocation = false;
        request.UseMajorManaPotion = false;
        request.CombatItems.ManaRubyCharges = 0;
        request.CustomPriority = barrier ? ["ice-barrier", "frostbolt"] : ["frostbolt"];
        if (barrier)
            request.Talents.Ranks["ice-barrier"] = 1;
        if (incoming > 0m)
        {
            request.IncomingDamageAtSeconds = 1m;
            request.IncomingDamageAmount = incoming;
        }
        return request;
    }

    private static decimal FirstFrostbolt(MageSimResponse run) =>
        run.Run.Timeline.First(e => e.Type == CombatEventType.Damage &&
            e.AbilityKey == "frostbolt" && e.Amount is > 0m).Amount!.Value;

    [Fact]
    public void IntactBarrierGrantsTwentyPercentFrostDamage()
    {
        var baseline = new MageSimRunner().Run(Frost(false));
        var intact = new MageSimRunner().Run(Frost(true));
        Assert.Equal(FirstFrostbolt(baseline) * 1.20m, FirstFrostbolt(intact));
        Assert.Contains(intact.Run.Timeline, e => e.Type == CombatEventType.AuraApplied &&
            e.AbilityKey == "ice-barrier" &&
            e.EffectKey == "ice-barrier-frost-offense" && e.TargetActorKey == "mage");
        Assert.Contains(intact.Run.Timeline, e => e.Type == CombatEventType.AbsorbApplied &&
            e.AbilityKey == "ice-barrier" && e.TargetActorKey == "mage");
    }

    [Fact]
    public void FrostWardingPreservesTheShieldBonusThroughAnOtherwiseDepletingHit()
    {
        var baseline = new MageSimRunner().Run(Frost(false));
        var depleted = new MageSimRunner().Run(Frost(true, 900m));
        Assert.Contains(depleted.Run.Timeline, e => e.Type == CombatEventType.AbsorbRemoved &&
            e.AbilityKey == "ice-barrier");
        Assert.Contains(depleted.Run.Timeline, e => e.Type == CombatEventType.AuraApplied &&
            e.EffectKey == "ice-barrier-frost-offense");
        Assert.Equal(FirstFrostbolt(baseline) * 1.15m, FirstFrostbolt(depleted));
        Assert.InRange(Math.Abs(depleted.DamageDone - depleted.DamageByAbility.Values.Sum()),
            0m, .000001m);

        var warded = Frost(true, 900m);
        warded.Talents.Ranks["frost-warding"] = 2;
        var improved = new MageSimRunner().Run(warded);
        Assert.DoesNotContain(improved.Run.Timeline, e => e.Type == CombatEventType.AbsorbRemoved &&
            e.AbilityKey == "ice-barrier");
        Assert.Contains(improved.Run.Timeline, e => e.Type == CombatEventType.AbsorbApplied &&
            e.AbilityKey == "ice-barrier" && e.Amount == (819m + 20m) * 1.2m);
        Assert.Equal(FirstFrostbolt(baseline) * 1.20m, FirstFrostbolt(improved));
    }

    [Fact]
    public void IceBarrierScalesWithSpellPowerAndCapsFrostWardingAtTwoRanks()
    {
        var request = Frost(true);
        request.Talents.Ranks["frost-warding"] = 2;
        var book = ForeverMageDpsSpellbook.Create(request.Talents, request.Tuning, 200m);
        var ability = Assert.Single(book, a => a.Key == "ice-barrier");
        var absorb = Assert.Single(ability.Effects, e => e.AbsorbKey == "mage-ice-barrier");
        Assert.Equal((819m + 20m) * 1.2m, absorb.MinimumValue);
        Assert.Equal(480m, ability.ResourceCosts.Single().Amount);
        Assert.Equal(30m, ability.CooldownSeconds);

        request.Talents.Ranks["frost-warding"] = 3;
        Assert.Throws<ArgumentException>(() => request.Talents.Validate("frost"));
    }

    [Fact]
    public void UntalentedMageReceivesNoUnearnedBarrierOffense()
    {
        var request = Frost(false);
        Assert.DoesNotContain(new MageSimRunner().Run(request).Run.Timeline,
            e => e.AbilityKey == "ice-barrier");
        request.CustomPriority = ["ice-barrier", "frostbolt"];
        Assert.Throws<ArgumentException>(() => new MageSimRunner().Run(request));
    }
}
