using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class HunterRaidBeastMasteryTests
{
    private static BeastMasteryHunterSimRequest Profile()
    {
        var request = HunterRaidBuilds.BeastMastery();
        request.Seed = 41001;
        request.CaptureTimeline = true;
        request.UseMendPet = false;
        var tuning = request.Tuning;
        tuning.Agility = 130;
        tuning.HunterMana = 6026;
        tuning.HunterSpiritRegenPerSecond = 15;
        tuning.HunterMp5 = 100;
        tuning.HunterWeaponMin = 42;
        tuning.HunterWeaponMax = 79;
        tuning.HunterWeaponSpeed = 3;
        tuning.HunterHitPercent = 100;
        tuning.HunterCriticalPercent = 7.657m;
        tuning.PetHitPercent = 100;
        return request;
    }

    [Fact]
    public void OpeningStacksOffGcdBuffsAndPaysEachCostOnce()
    {
        var result = new BeastMasteryHunterSimRunner().Run(Profile());
        var timeline = result.Run.Timeline;
        var casts = timeline.Where(e => e.SourceActorKey == "hunter" &&
            e.Type == CombatEventType.AbilityCastStarted).ToList();
        Assert.Equal(new (decimal, string)[]
        {
            (0m, "aspect-of-the-hawk"), (1.5m, "bestial-wrath"), (1.5m, "rapid-fire"),
            (1.5m, "serpent-sting"), (3m, "summon-hawk"), (4.5m, "aimed-shot")
        }, casts.Take(6).Select(e => (e.TimeSeconds, e.AbilityKey!)));
        Assert.Equal(new decimal[] { -110, -206, -100, -250, -189, -310 },
            timeline.Where(e => e.Type == CombatEventType.ResourceChanged &&
                e.ResourceKey == "mana" && e.Amount < 0).Take(6).Select(e => e.Amount!.Value));
        var cycle = casts.Where(e => e.AbilityKey is "summon-hawk" or "arcane-shot").ToArray();
        Assert.Equal(new decimal[] { 3m, 9m, 15m, 20.4m }, cycle.Take(4).Select(e => e.TimeSeconds));
        for (var i = 0; i < cycle.Length; i++)
            Assert.Equal(i % 3 == 2 ? "arcane-shot" : "summon-hawk", cycle[i].AbilityKey);
    }

    [Fact]
    public void HawkAutosInheritMainHandDpsInAdditionToOwnerStats()
    {
        var equipped = Profile();
        equipped.Equipment.Items.Add(new() { SlotKey = "main-hand", ItemId = 279259 });
        var statsOnly = ForeverEquipmentStatBridge.Resolve(equipped);
        statsOnly.Equipment = new();
        var runner = new BeastMasteryHunterSimRunner();
        var armed = runner.Run(equipped);
        var unarmed = runner.Run(statsOnly);
        Assert.True(armed.HawkDamage > unarmed.HawkDamage);
    }

    [Fact]
    public void DiveUsesOwnerRangedPowerThenHawksAttackIndependently()
    {
        var result = new BeastMasteryHunterSimRunner().Run(Profile());
        var damage = result.Run.Timeline.Where(e => e.Type == CombatEventType.Damage).ToList();
        var dive = damage.First(e => e.AbilityKey == "summon-hawk");
        Assert.Equal(4m, dive.TimeSeconds);
        Assert.Equal("hunter", dive.SourceActorKey);
        // RAP = 1000 + 65 Careful Aim + 90 Trueshot + 110 Aspect + 90 Mark.
        const decimal normal = (106m + .04m * 1355m) * 1.02m * 5500m / 9000m;
        Assert.Equal(normal, dive.Amount);
        Assert.Equal(4m, damage.First(e => e.AbilityKey == "hawk-auto").TimeSeconds);
        Assert.Equal(result.HawkDamage, damage.Where(e => e.AbilityKey == "hawk-auto").Sum(e => e.Amount ?? 0m), 6);
        Assert.Equal(result.DamageDone, result.HunterDamage + result.PetDamage + result.HawkDamage);
        Assert.Equal(.49m, damage.First(e => e.AbilityKey == "pet-melee").TimeSeconds);
    }
}
