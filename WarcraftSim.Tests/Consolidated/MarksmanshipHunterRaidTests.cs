using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class MarksmanshipHunterRaidTests
{
    private static MarksmanshipHunterSimRequest Profile()
    {
        var r = HunterRaidBuilds.Marksmanship();
        r.Seed = 41001;
        r.CaptureTimeline = true;
        r.Tuning.HitChancePercent = 100;
        r.Tuning.CriticalChancePercent = 7.657m;
        r.Tuning.WeaponSpeedSeconds = 3m;
        r.Tuning.WeaponMinDamage = 42;
        r.Tuning.WeaponMaxDamage = 79;
        r.Tuning.MaximumMana = 6026;
        r.Tuning.SpiritRegenPerSecond = 15;
        r.Tuning.ManaPerFiveSeconds = 600;
        r.PetTuning.PetHitPercent = 100;
        r.PetTuning.HunterRangedHitBonusPercent = 10;
        return r;
    }

    [Fact]
    public void RaidSequenceUsesTrainerCostsAndMaintainsRaptorAndSniperShot()
    {
        var result = new MarksmanshipHunterSimRunner().Run(Profile());
        var events = result.Run.Timeline;
        var casts = events.Where(e => e.Type == CombatEventType.AbilityCastStarted &&
            e.SourceActorKey == "hunter").ToArray();
        Assert.Equal(new[] { "aspect-of-the-hawk", "rapid-fire", "serpent-sting", "arcane-shot",
            "aimed-shot", "sniper-shot" }, casts.Take(6).Select(e => e.AbilityKey));
        Assert.Equal(new decimal[] { 0, 1.5m, 1.5m, 3m, 4.5m, 6m }, casts.Take(6).Select(e => e.TimeSeconds));
        Assert.True(casts.Last().TimeSeconds >= 174m);
        Assert.DoesNotContain(casts, e => e.AbilityKey == "multi-shot");
        Assert.True(result.PetDamage > 0m);
        Assert.True(result.DamageByAbility["pet:pet-claw"] > 0m);
        var paid = events.Where(e => e.ResourceKey == "mana" && e.Amount < 0m).ToArray();
        Assert.Equal(new decimal?[] { -110m, -100m, -212.5m, -160.65m, -263.5m, -310.25m },
            paid.Take(6).Select(e => e.Amount));
        Assert.Equal(98m, Assert.Single(events, e =>
            e.Type == CombatEventType.AuraRemoved && e.AbilityKey == "hunters-mark").TimeSeconds);
        Assert.Equal(1265m, result.RangedAttackPower);
    }

    [Fact]
    public void MarkAddsOnlyRangedPowerAndRangedWeaponSpecializationAlsoBoostsMagic()
    {
        var r = Profile();
        var result = new MarksmanshipHunterSimRunner().Run(r);
        var hits = result.Run.Timeline.Where(e => e.Type == CombatEventType.Damage &&
            e.AbilityKey == "arcane-shot" && e.ResultKey == "hit").ToArray();
        const decimal focusAndSpecialization = 1.02m * 1.05m;
        Assert.Equal((196m + .105m * 1355m) * focusAndSpecialization, hits.First().Amount);
        Assert.Equal((196m + .105m * 1265m) * focusAndSpecialization, hits.Last().Amount);
    }

    [Fact]
    public void QueuedArcaneDelaysSniperAndAllowsAnEarlierStingRefresh()
    {
        var r = Profile();
        r.UseMultiShot = true;
        r.UseAimedShot = false;
        var events = new MarksmanshipHunterSimRunner().Run(r).Run.Timeline;
        // With this seed Sniper comes off cooldown at 99.415s. Arcane is
        // 385ms away, but Sting expires after 300ms and takes precedence.
        var sniperReady = events.Last(e => e.Type == CombatEventType.AbilityCastCompleted &&
            e.AbilityKey == "sniper-shot" && e.TimeSeconds < 99m).TimeSeconds + 15m;
        var arcaneReady = events.Last(e => e.Type == CombatEventType.AbilityCastCompleted &&
            e.AbilityKey == "arcane-shot" && e.TimeSeconds < sniperReady).TimeSeconds + 4.5m;
        Assert.InRange(arcaneReady - sniperReady, .38m, .4m);
        var next = events.First(e => e.Type == CombatEventType.AbilityCastStarted &&
            e.SourceActorKey == "hunter" && e.TimeSeconds >= sniperReady);
        Assert.Equal("serpent-sting", next.AbilityKey);
        Assert.InRange(next.TimeSeconds - sniperReady, .29m, .31m);
    }

    [Fact]
    public void ExplicitMultiShotCompetesWithAimedShotOnSharedCooldown()
    {
        var r = Profile();
        r.UseMultiShot = true;
        var result = new MarksmanshipHunterSimRunner().Run(r);
        Assert.True(result.DamageByAbility["multi-shot"] > 0m);
        Assert.False(result.DamageByAbility.ContainsKey("aimed-shot"));
    }
}
