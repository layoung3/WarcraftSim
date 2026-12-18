using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Rulesets;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Shaman;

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

    [Fact]
    public void TimedRaidManaClipsAndDoesNotDoubleCountOrChangeTheRequest()
    {
        var r = EnhancementRaidBuild.Create();
        r.DurationSeconds = 10m;
        r.RaidEvents = new() { ManaReturns = [new(.1m, "judgement-of-wisdom", 59m),
            new(2.1m, "mana-spring", 10000m)] };
        var result = new EnhancementShamanSimRunner().Run(r);
        var returns = result.Run.Timeline.Where(e => e.Type == CombatEventType.ResourceChanged &&
            e.AbilityKey is "judgement-of-wisdom" or "mana-spring").ToArray();
        Assert.Equal(2, returns.Length);
        Assert.Equal(.1m, returns[0].TimeSeconds);
        Assert.InRange(returns[0].Amount!.Value, 0m, 59m);
        Assert.Equal(result.MaximumMana, returns[1].ResourceTotalAfter);
        Assert.Equal(10000m, r.RaidEvents.ManaReturns[1].Amount);
    }

    [Fact]
    public void PrepullShieldReadsLiveFuriousStormAndHonorsChargeLimit()
    {
        var r = EnhancementRaidBuild.Create();
        r.RaidEvents = new() { FuriousStormAtSeconds = [5m], PrepullShieldDischargesAtSeconds = [1m, 6m, 16m] };
        var runner = new EnhancementShamanSimRunner();
        var result = runner.Run(r);
        Assert.Equal(3m, result.Run.CustomMetrics["shaman-lightning-shield-triggers"]);
        var hits = result.Run.Timeline.Where(e => e.Type == CombatEventType.Damage &&
            e.AbilityKey == "lightning-shield").ToArray();
        Assert.Equal(3, hits.Length);
        Assert.Equal(65m * .267m, hits[1].Amount - hits[0].Amount);
        Assert.Equal(hits[0].Amount, hits[2].Amount);
        r.RaidEvents.PrepullShieldDischargesAtSeconds.Add(30m);
        Assert.Throws<ArgumentException>(() => runner.Run(r));
    }

    [Fact]
    public void RaidDelaysMagmaUntilInRangeAndAppliesMeasuredFlightToInstantBolts()
    {
        var r = EnhancementRaidBuild.Create();
        r.RaidEvents = new() { BoltTravelSeconds = .387m, Movement = [new(0m, .5m, 2.5m)] };
        r.Character.BaseStats.Set("mana", 20000m);
        var runner = new EnhancementShamanSimRunner();
        var events = runner.Run(r).Run.Timeline;
        Assert.True(events.First(e => e.Type == CombatEventType.AbilityCastStarted &&
            e.AbilityKey == "magma-totem").TimeSeconds >= 2.5m);
        var bolt = events.Where(e => e.AbilityKey == "maelstrom-lightning-bolt").ToArray();
        Assert.Equal(.387m, bolt.First(e => e.Type == CombatEventType.Damage).TimeSeconds -
            bolt.First(e => e.Type == CombatEventType.AbilityCastStarted).TimeSeconds);
        r.RaidEvents = new() { BoltTravelSeconds = 3m };
        Assert.Throws<ArgumentException>(() => runner.Run(r));
    }

    [Fact]
    public void RaidTotemExtraAttacksCannotGlance()
    {
        var r = EnhancementRaidBuild.Create();
        r.RaidWindfuryTotem = true;
        r.WindfuryTotemProcChancePercent = 100m;
        r.ProvisionalGlancingChancePercent = 100m;
        r.BaseMeleeHitPercent = 100m;
        var hits = new EnhancementShamanSimRunner().Run(r).Run.Timeline
            .Where(e => e.Type == CombatEventType.Damage).ToArray();
        Assert.Contains(hits, e => e.AbilityKey == "main-hand-auto" && e.ResultKey == "glancing");
        Assert.Contains(hits, e => e.AbilityKey == "windfury-totem-extra");
        Assert.DoesNotContain(hits, e => e.AbilityKey == "windfury-totem-extra" && e.ResultKey == "glancing");
    }

    [Fact]
    public void OnlyWeaponWindfuryGrantsMaelstrom()
    {
        var r = EnhancementRaidBuild.Create();
        var ctx = new SimulationContext(new SimulationRunOptions {
            Seed = 1, DurationSeconds = 40m, PrimaryActorKey = "shaman"
        });
        var actor = new SimulationActorState { Key = "shaman", Name = "Shaman", Level = 60, TeamKey = "raid" };
        actor.InitializeHealth(3000m);
        ctx.AddActor(actor);
        var auras = new AuraManager();
        var executor = new AbilityExecutor(auras, new SimpleCombatRollResolver(100m, 0m),
            new RulesetDamageMitigationResolver(new CombatRulesetDefinition { RulesetKey = "test", Version = "1" }));
        var reactive = new ForeverEnhancementShamanReactiveProcessor(actor.Key,
            new AutoAttackProcessor(executor), auras, r.Talents, r.Tuning, classWide: true,
            mainHandSpeed: 10m, raidRotation: true);
        void Hit(string key) => reactive.Process(ctx, new CombatEvent {
            Type = CombatEventType.Damage, SourceActorKey = actor.Key, AbilityKey = key,
            WeaponHandKey = "main-hand", Amount = 1m
        });
        Hit("windfury-totem-extra");
        Assert.Equal(0, reactive.CurrentMaelstromStacks);
        Hit("windfury-weapon-extra");
        Assert.Equal(1, reactive.CurrentMaelstromStacks);
    }
}
