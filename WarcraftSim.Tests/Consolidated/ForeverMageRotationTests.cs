using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Items;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageRotationTests
{
    private static MageSimRequest Setup(string spec)
    {
        var request=MageSimRequest.CreatePreset(spec);
        request.BaseSpellHitPercent=100m;
        request.SpellCritPercent=0m;
        request.DurationSeconds=30m;
        request.UseEvocation=request.UseMajorManaPotion=false;
        request.CombatItems.ManaRubyCharges=0;
        return request;
    }

    [Fact]
    public void AdaptiveFrostSpendsColdSnapOnASecondFrozenLance()
    {
        var r=Setup("frost");
        // Isolate the two-charge reset from procs arriving during another hardcast.
        r.ProjectileMode="instant";
        r.Tuning.FingersOfFrostChancePercentPerRank=50m;
        var sim=new MageSimRunner().Run(r);
        var snap=Assert.Single(sim.Run.Timeline,e=>e.Type==CombatEventType.AbilityCastCompleted &&
            e.AbilityKey=="cold-snap");
        var casts=sim.Run.Timeline.Where(e=>e.Type==CombatEventType.AbilityCastStarted &&
            e.AbilityKey=="ice-lance").Select(e=>e.TimeSeconds).ToArray();
        Assert.True(casts.Length>=2 && casts[0]<=snap.TimeSeconds && casts[1]>=snap.TimeSeconds);
        Assert.True(casts[1]-casts[0]<8m);
        r.Tuning.FingersOfFrostChancePercentPerRank=0m;
        Assert.DoesNotContain(new MageSimRunner().Run(r).Run.Timeline,e=>e.AbilityKey=="cold-snap");
    }

    [Fact]
    public void FrostfireGetsTheFrostBarrierBonusOnce()
    {
        decimal Impact(bool barrier)
        {
            var r=Setup("frost");
            if(barrier)r.Talents.Ranks["ice-barrier"]=1;
            r.CustomPriority=barrier?["ice-barrier","frostfire-bolt"]:["frostfire-bolt"];
            return new MageSimRunner().Run(r).Run.Timeline.First(e=>e.Type==CombatEventType.Damage &&
                e.AbilityKey=="frostfire-bolt" && !e.IsPeriodic).Amount!.Value;
        }
        Assert.Equal(Impact(false)*1.2m,Impact(true));
    }

    [Theory]
    [InlineData("arcane-blast")]
    [InlineData("arcane-missiles")]
    public void ZeroManaTuningHasNoCostEntryAndStillCasts(string key)
    {
        var r=Setup("arcane");
        r.Tuning.ArcaneBlastMana=r.Tuning.ArcaneMissilesMana=0m;
        r.StartingManaPercent=0;
        r.CustomPriority=[key];
        var sim=new MageSimRunner().Run(r);
        Assert.True(sim.DamageByAbility[key]>0);
        Assert.DoesNotContain(sim.Run.Timeline,e=>e.Type==CombatEventType.ResourceChanged &&
            e.AbilityKey==key && e.Amount<0);
    }

    [Fact]
    public void TrainerSpellWorksInFireAndCaseCannotBypassTalentCheck()
    {
        var r=Setup("fire");
        r.CustomPriority=["FROST-BLAST"];
        Assert.True(new MageSimRunner().Run(r).DamageByAbility["frost-blast"]>0);
        r.CustomPriority=["ICE-LANCE"];
        Assert.Throws<ArgumentException>(()=>MageAdaptiveRotation.Build(r));
    }

    [Fact]
    public void ItemDamageCannotTriggerArcaneConcentration()
    {
        var r=Setup("arcane");
        r.CombatItems.EngineeringSkill=300;
        r.CombatItems.DenseDynamiteCharges=1;
        r.CustomPriority=["mage-armor"];
        r.DurationSeconds=5m;
        Assert.Equal(5,r.Talents.Rank("arcane-concentration"));
        foreach(var seed in Enumerable.Range(1,32))
        {
            r.Seed=seed;
            var sim=new MageSimRunner().Run(r);
            Assert.True(sim.DamageByAbility[ForeverCombatItemCatalog.DenseDynamite]>0);
            Assert.Equal(0,sim.ClearcastingProcs);
        }
    }

    [Fact]
    public void AdaptiveAreaSpellsWaitForAddsAndReturnToSingleTarget()
    {
        var r=Setup("arcane");
        r.AdditionalTargets=1;
        r.UseArcaneExplosion=true;
        r.SoloEncounter=new() {
            Enabled=true,StartingHealthPercent=100m,
            AddWindows=[new() {TargetKey="target-1",SpawnTimeSeconds=4m,
                DespawnTimeSeconds=10m,StartingHealthPercent=100m}]
        };
        var casts=new MageSimRunner().Run(r).Run.Timeline
            .Where(e=>e.Type==CombatEventType.AbilityCastStarted).ToList();
        var explosions=casts.Where(e=>e.AbilityKey=="arcane-explosion").ToList();
        Assert.NotEmpty(explosions);
        Assert.All(explosions,e=>Assert.True(e.TimeSeconds>=4m && e.TimeSeconds<10m));
        Assert.Contains(casts,e=>e.TimeSeconds<4m && e.AbilityKey=="arcane-wrath");
        Assert.Contains(casts,e=>e.TimeSeconds>=10m && e.AbilityKey=="arcane-wrath");
    }

    [Fact]
    public void AdaptiveFireMaintainsScorchWithoutReplacingFireball()
    {
        var r=Setup("fire");
        r.DurationSeconds=56m;
        r.Character.BaseStats.Values["intellect"]=2000m;
        r.Talents.Ranks["improved-scorch"]=3;
        r.UseScorch=true;
        var sim=new MageSimRunner().Run(r);
        var hits=sim.Run.Timeline.Where(e=>e.Type==CombatEventType.Damage &&
            e.AbilityKey=="scorch").ToArray();
        Assert.InRange(hits.Length,6,7);
        Assert.Contains(sim.Run.Timeline,e=>e.Type==CombatEventType.Damage &&
            e.AbilityKey=="fireball" && e.TimeSeconds>hits[4].TimeSeconds &&
            e.TimeSeconds<hits[5].TimeSeconds);
        Assert.InRange(hits[5].TimeSeconds-hits[4].TimeSeconds,24m,30m);
    }

    [Fact]
    public void EnemyConditionsAndConsumablesFollowTheSameGearAcrossReplays()
    {
        var r=Setup("frost");
        r.DurationSeconds=12;
        r.CustomPriority=["frostbolt"];
        r.ExternalModifiers.Consumables=["elixir-of-frost-power"];
        r.CombatItems.StratholmeHolyWaterCharges=1;
        var gear=r.Character.Equipment;
        gear.Items=[new(){ItemId=6695,SlotKey=ForeverEquipmentCatalog.FindItem(6695).AllowedSlots.First()}];
        gear.Biome="cave";
        gear.Modifiers=["night"];
        gear.ConditionalStats=[new(){ItemId=6695,EnemyType="undead",Biome="cave",Modifier="night",
            Stats=new(){["spell-power"]=50m}}];
        MageSimResponse Against(string type)
        {
            gear.EnemyType=type;
            return new MageSimRunner().Run(r);
        }
        var living=Against("humanoid");
        var undead=Against("undead");
        Assert.Equal(living.SpellPower+62m,undead.SpellPower);
        Assert.DoesNotContain(ForeverCombatItemCatalog.StratholmeHolyWater,living.CombatItemUses.Keys);
        Assert.Equal(1,undead.CombatItemUses[ForeverCombatItemCatalog.StratholmeHolyWater]);
        Assert.Equal(living.DamageDone,Against("humanoid").DamageDone);
    }

    [Fact]
    public void HeatingUpRequiresFifteenEarlierPointsAndPyroblast()
    {
        var r=Setup("arcane");
        r.Talents=new() {FirePointsSpent=16,Ranks=new() {
            ["incineration"]=5,["accelerant"]=2,["ignite"]=5,["pyroblast"]=1,
            ["improved-fire-blast"]=2,["heating-up"]=1
        }};
        r.Talents.Validate("arcane");
        r.Talents.Ranks["improved-fire-blast"]=1;
        r.Talents.FirePointsSpent=15;
        Assert.Throws<ArgumentException>(()=>r.Talents.Validate("arcane"));
        r.Talents.FirePointsSpent=16;
        r.Talents.Ranks.Remove("pyroblast");
        Assert.Throws<ArgumentException>(()=>r.Talents.Validate("arcane"));
    }
}
