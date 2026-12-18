using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public class EnhancementRaidEventsTests
{
    [Fact]
    public void MeleeRestartsAfterTravelAndUsesReplacementWeapon()
    {
        var r = EnhancementRaidBuild.Create();
        r.DurationSeconds = 70m;
        r.Character.BaseStats.Set("mana", 10000m);
        r.WeaponMinDamage = r.WeaponMaxDamage = 1m;
        r.WeaponSpeedSeconds = 2m;
        r.RaidEvents = new()
        {
            WeaponSwap = new(30m, 3.5m, 3000m, 3000m, 30m, 2m),
            Movement = [new(0m, 1m, 2m), new(40m, 43m, 45m, true)]
        };
        var result = new EnhancementShamanSimRunner().Run(r);
        var swings = result.Run.Timeline.Where(e => e.Type == CombatEventType.Damage &&
            e.AbilityKey == "main-hand-auto").ToList();
        Assert.Equal(2m, swings[0].TimeSeconds);
        Assert.DoesNotContain(swings, e => e.TimeSeconds >= 40m && e.TimeSeconds < 45m);
        Assert.Contains(swings, e => e.TimeSeconds == 45m);
        Assert.Contains(swings, e => e.TimeSeconds > 30m && e.Amount > 1500m);
        Assert.Contains(result.Run.Timeline, e => e.AbilityKey == "ghost-wolf" && e.Amount == -100m);
        Assert.Equal(1m, r.WeaponMaxDamage);
    }

    [Fact]
    public void RejectsOverlappingMovementOrActivePummelerSwap()
    {
        var r = EnhancementRaidBuild.Create();
        r.RaidEvents = new() { Movement = [new(0m, 1m, 3m), new(2m, 4m, 5m)] };
        var runner = new EnhancementShamanSimRunner();
        Assert.Throws<ArgumentException>(() => runner.Run(r));
        r.ManualCrowdPummelerAtSeconds = 1m;
        r.RaidEvents = new() { WeaponSwap = new(30m, 3.5m, 1m, 2m, 0m, 0m) };
        Assert.Throws<ArgumentException>(() => runner.Run(r));
    }

    [Fact]
    public void EquipmentProcsRequireTheirInputsAndRespectIndependentCooldowns()
    {
        var r = EnhancementRaidBuild.Create();
        var runner = new EnhancementShamanSimRunner();
        var control = runner.Run(r);
        r.RaidEvents = new() { ShadowOil = true, DragonbreathChili = true, HeartOfWyrmthalak = true };
        var raid = runner.Run(r);
        foreach (var key in new[] { "shadow-oil", "dragonbreath-chili", "flame-lash" })
        {
            Assert.DoesNotContain(key, control.DamageByAbility.Keys);
            var hits = raid.Run.Timeline.Where(e => e.Type == CombatEventType.Damage &&
                e.AbilityKey == key).Select(e => e.TimeSeconds).ToArray();
            Assert.NotEmpty(hits);
            if (key != "flame-lash") Assert.All(hits.Zip(hits.Skip(1)), pair => Assert.True(pair.Second - pair.First >= 10m));
        }
    }
}
