using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class MageRaidLogTests
{
    [Fact]
    public void EarlyBarrageNeedsCloseRangeAndAVisibleProc()
    {
        var r=MageSimRequest.CreatePreset("frost");
        r.DurationSeconds=14;
        r.Character.BaseStats.Set("intellect",1000);
        r.Talents.Ranks["missile-barrage"]=2;
        r.Talents.Ranks["winters-chill"]=5;
        r.Tuning.MissileBarrageOtherChancePercent=100;
        r.BaseSpellHitPercent=100;
        r.UseConeOfCold=true;
        r.FavorWintersChill=true;
        r.ProjectileMode="distance";
        r.ProjectileDistanceYards=10;
        var runner=new MageSimRunner();
        bool Fires() => runner.Run(r).Run.Timeline.Any(e=>
            e.Type==CombatEventType.AbilityChannelStarted && e.AbilityKey=="arcane-missiles");
        Assert.False(Fires());
        r.UseEarlyFrostBarrage=true;
        Assert.True(Fires());
        r.Tuning.MissileBarrageOtherChancePercent=0;
        r.Tuning.MissileBarrageArcaneBlastChancePercent=0;
        Assert.False(Fires());
        r.ProjectileDistanceYards=30;
        r.Tuning.MissileBarrageOtherChancePercent=100;
        var ranged=runner.Run(r).Dps;
        r.UseEarlyFrostBarrage=false;
        Assert.Equal(ranged,runner.Run(r).Dps);
    }

    [Fact]
    public void BerserkingCanBeginDuringACastWhilePowerWaitsForTheNextDecision()
    {
        var r=MageSimRequest.CreatePreset("arcane");
        r.Character.Race="troll";
        r.UseRacialActive=true;
        r.BerserkingAtSeconds=7.365m;
        r.UseArcanePower=true;
        r.ArcanePowerEarliestSeconds=6.152m;
        r.CustomPriority=["arcane-power","fireball"];
        r.DurationSeconds=24;
        var events=new MageSimRunner().Run(r).Run.Timeline;
        Assert.Contains(events,e=>e.AbilityKey==ForeverRacialActiveProcessor.BerserkingEffect &&
            e.Type==CombatEventType.AuraApplied && e.TimeSeconds==7.365m);
        var power=Assert.Single(events,e=>e.AbilityKey=="arcane-power" && e.Type==CombatEventType.AbilityCastStarted);
        Assert.InRange(power.TimeSeconds,6.152m,10m);
        r.BerserkingAtSeconds=-1;
        Assert.Throws<ArgumentException>(()=>new MageSimRunner().Run(r));
    }

    [Fact]
    public void ProjectileClearcastingPaysForTheHardcastAlreadyInProgress()
    {
        var r=MageSimRequest.CreatePreset("frost");
        r.Talents=new() { ArcanePointsSpent=5, Ranks=new() { ["arcane-concentration"]=5 } };
        r.CustomPriority=["frostbolt"];
        r.BaseSpellHitPercent=100;
        r.ProjectileMode="distance";
        r.ProjectileDistanceYards=10;
        r.DurationSeconds=12;
        r.InputLatencyMs=80;
        r.Seed=4;
        var events=new MageSimRunner().Run(r).Run.Timeline;
        var proc=Assert.Single(events,e=>e.AbilityKey=="arcane-concentration" && e.Type==CombatEventType.AuraApplied);
        var start=events.Last(e=>e.AbilityKey=="frostbolt" && e.Type==CombatEventType.AbilityCastStarted &&
            e.TimeSeconds<proc.TimeSeconds);
        var end=Assert.Single(events,e=>e.AbilityExecutionId==start.AbilityExecutionId &&
            e.Type==CombatEventType.AbilityCastCompleted);
        Assert.True(end.TimeSeconds>proc.TimeSeconds);
        Assert.Contains(events,e=>e.Type==CombatEventType.ResourceChanged && e.AbilityKey=="frostbolt" &&
            e.TimeSeconds==end.TimeSeconds && e.Amount==0);
        Assert.Contains(events,e=>e.AbilityKey=="arcane-concentration" && e.Type==CombatEventType.AuraRemoved &&
            e.TimeSeconds==end.TimeSeconds);
    }

    [Fact]
    public void LowRankFireballHasItsOwnCostCoefficientAndBurn()
    {
        var r=MageSimRequest.CreatePreset("arcane");
        r.Talents=new();
        r.CustomPriority=["fireball"];
        r.UseRankOneFireball=true;
        r.DurationSeconds=2;
        r.ProjectileMode="instant";
        r.BaseSpellHitPercent=100;
        r.SpellCritPercent=0;
        var result=new MageSimRunner().Run(r);
        Assert.Contains(result.Run.Timeline,e=>e.AbilityKey=="fireball" && e.Amount==-30m && e.TimeSeconds==1.5m);
        Assert.Contains(result.Run.Timeline,e=>e.Type==CombatEventType.Damage && e.AbilityKey=="fireball" &&
            e.Amount==18.8m+.429m*result.SpellPower);
        Assert.NotEqual(30m,r.Tuning.FireballMana);
    }

    [Fact]
    public void TimedRaidManaIsCappedAndCannotDuplicateTheSelectedBuff()
    {
        var r=MageSimRequest.CreatePreset("frost");
        r.CustomPriority=["frostbolt"];
        r.DurationSeconds=6;
        r.RaidManaReturns=[new(.1m,"blessing-of-wisdom",36),new(4m,"mana-spring",10)];
        var runner=new MageSimRunner();
        var ticks=runner.Run(r).Run.Timeline.Where(e=>e.Type==CombatEventType.ResourceChanged &&
            e.EffectKey=="mage-external-mana").ToArray();
        Assert.Equal(2,ticks.Length);
        Assert.Equal(0m,ticks[0].Amount);
        Assert.Equal(10m,ticks[1].Amount);
        Assert.Equal(4m,ticks[1].TimeSeconds);
        r.ExternalModifiers.Buffs=["greater-blessing-of-wisdom"];
        Assert.Throws<ArgumentException>(()=>runner.Run(r));
        r.ExternalModifiers.Buffs=[];
        r.RaidManaReturns=[new(1m,"judgement-of-wisdom",59)];
        r.ExternalModifiers.TargetDebuffs=["judgement-of-wisdom"];
        Assert.Throws<ArgumentException>(()=>runner.Run(r));
    }

    [Fact]
    public void ReadLeylineBoostsPassiveManaAndInnervateReplacesIt()
    {
        var r=MageSimRequest.CreatePreset("arcane");
        r.Character.Race="high-order-skyborne";
        r.ReadLeylineAtSeconds=0;
        r.DurationSeconds=5;
        r.Tuning.ManaRegenPerSecond=0;
        r.Character.BaseStats.Values["mp5"]=100m;
        r.CustomPriority=["frostbolt"];
        var runner=new MageSimRunner();
        var run=runner.Run(r);
        Assert.Single(run.Run.Timeline,e=>e.Type==CombatEventType.AbilityCastCompleted && e.AbilityKey=="read-leyline");
        Assert.Equal(30m,run.Run.CustomMetrics["mage-mana-regen-rate-end"]);
        r.InnervateAtSeconds=[2];
        var replaced=runner.Run(r);
        Assert.Contains(replaced.Run.Timeline,e=>e.Type==CombatEventType.AuraRemoved &&
            e.AbilityKey=="read-leyline" && e.TimeSeconds==2);
        r.InnervateAtSeconds=[];
        r.DurationSeconds=20;
        Assert.Equal(20m,runner.Run(r).Run.CustomMetrics["mage-mana-regen-rate-end"]);
        r.Character.Race="human";
        Assert.Throws<ArgumentException>(()=>runner.Run(r));
    }

    [Theory]
    [InlineData(10,260,397.6)]
    [InlineData(11,290,475)]
    public void FrostboltUsesSelectedRankWithoutChangingSavedTuning(int rank,int mana,double damage)
    {
        var r=MageSimRequest.CreatePreset("frost");
        r.Talents=new();
        r.FrostboltRank=rank;
        r.CustomPriority=["frostbolt"];
        r.SpellCritPercent=0;
        r.BaseSpellHitPercent=100;
        r.DurationSeconds=3.1m;
        r.ProjectileMode="instant";
        var run=new MageSimRunner().Run(r);
        var hit=Assert.Single(run.Run.Timeline,e=>e.Type==CombatEventType.Damage &&
            e.AbilityKey=="frostbolt");
        Assert.Equal((decimal)damage+.814m*run.SpellPower,hit.Amount);
        Assert.Contains(run.Run.Timeline,e=>e.Type==CombatEventType.ResourceChanged &&
            e.AbilityKey=="frostbolt" && e.Amount==-mana);
        Assert.Equal(290m,r.Tuning.FrostboltMana);
        Assert.Equal(475m,r.Tuning.FrostboltDamage);
        r.FrostboltRank=9;
        Assert.Throws<ArgumentException>(()=>new MageSimRunner().Run(r));
    }

    [Fact]
    public void FrostHybridRefreshesBlastBetweenFillersOnlyWhenAdaptive()
    {
        var r=MageSimRequest.CreatePreset("frost");
        r.Talents=new() { ArcanePointsSpent=17,FrostPointsSpent=34,
            Ranks=new() { ["arcane-blast"]=1,["improved-frostbolt"]=5 } };
        r.DurationSeconds=42;
        r.UseEvocation=false;
        r.BaseSpellHitPercent=100;
        var runner=new MageSimRunner();
        var run=runner.Run(r);
        Assert.InRange(run.ArcaneBlastCasts,2,3);
        Assert.True(run.DamageByAbility["frostbolt"]>run.DamageByAbility["arcane-blast"]);
        r.CustomPriority=["frostbolt"];
        Assert.Equal(0,runner.Run(r).ArcaneBlastCasts);
        r.CustomPriority=[];
        r.RotationPolicy="legacy";
        Assert.Equal(0,runner.Run(r).ArcaneBlastCasts);
    }

    [Fact]
    public void HeldBarrageRefreshesWithoutBankingAnotherChannel()
    {
        var r=MageSimRequest.CreatePreset("arcane");
        r.Talents=new() { ArcanePointsSpent=17, Ranks=new() { ["missile-barrage"]=2 } };
        r.BaseSpellHitPercent=100;
        r.Tuning.MissileBarrageOtherChancePercent=100;
        r.CustomPriority=["frostbolt"];
        r.ProjectileMode="instant";
        r.DurationSeconds=10;
        r.UseEvocation=false;
        var sim=new MageSimRunner().Run(r);
        Assert.True(sim.MissileBarrageProcs>=2);
        Assert.Equal(1m,sim.Run.CustomMetrics["mage-missile-barrage-active-at-end"]);
        Assert.DoesNotContain(sim.Run.Timeline,e=>e.AbilityKey=="arcane-missiles");
    }

    [Fact]
    public void BlinkRespectsCastLockGlobalCooldownAndMana()
    {
        var r=MageSimRequest.CreatePreset("arcane");
        r.DurationSeconds=28m;
        r.CustomPriority=["fireball"];
        r.UseEvocation=false;
        r.BlinkAtSeconds=[1m,17m];
        r.Character.BaseStats.Set("intellect",1000);
        var events=new MageSimRunner().Run(r).Run.Timeline;
        var casts=events.Where(e=>e.Type==CombatEventType.AbilityCastStarted).ToList();
        var blinks=casts.Where(e=>e.AbilityKey=="blink").ToList();
        Assert.Equal(2,blinks.Count);
        Assert.True(blinks[0].TimeSeconds>1m);
        Assert.True(blinks[1].TimeSeconds>=17m && blinks[1].TimeSeconds-blinks[0].TimeSeconds>=15m);
        foreach(var blink in blinks)
            Assert.True(casts[casts.IndexOf(blink)+1].TimeSeconds-blink.TimeSeconds>=1.5m);
        Assert.Equal(-850m,events.Where(e=>e.Type==CombatEventType.ResourceChanged &&
            e.AbilityKey=="blink" && e.ResourceKey=="mana").Sum(e=>e.Amount));
        r.BlinkAtSeconds=[2m,16m];
        Assert.Throws<ArgumentException>(()=>new MageSimRunner().Run(r));
    }

    [Fact]
    public void ClippedEvocationSettlesOnlyTheElapsedFractionAndOccupiesTheChannel()
    {
        var r=MageSimRequest.CreatePreset("frost");
        r.DurationSeconds=12;
        r.StartingManaPercent=20;
        r.Character.BaseStats.Set("intellect",1000);
        r.UseEvocation=true;
        r.EvocationAtSeconds=0;
        r.EvocationTicks=1;
        r.EvocationTailSeconds=.29m;
        r.CustomPriority=["frostbolt"];
        var runner=new MageSimRunner();
        var result=runner.Run(r);
        var gains=result.Run.Timeline.Where(e=>e.Type==CombatEventType.ResourceChanged &&
            e.AbilityKey=="evocation" && e.Amount>0).ToArray();
        Assert.Equal(2,gains.Length);
        Assert.Equal(2.29m,gains[1].TimeSeconds);
        Assert.Equal(gains[0].Amount*.145m,gains[1].Amount);
        Assert.Equal(gains.Sum(e=>e.Amount),result.ManaRestoredByEvocation);
        Assert.True(result.Run.Timeline.First(e=>e.AbilityKey=="frostbolt" &&
            e.Type==CombatEventType.AbilityCastStarted).TimeSeconds>=2.29m);
        r.EvocationTicks=4;
        Assert.Throws<ArgumentException>(()=>runner.Run(r));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void PlannedEvocationOnlyPaysForSelectedTicks(int ticks)
    {
        var r=MageSimRequest.CreatePreset("frost");
        r.DurationSeconds=16;
        r.StartingManaPercent=20;
        r.Character.BaseStats.Set("intellect",1000);
        r.UseEvocation=true;
        r.EvocationAtSeconds=0;
        r.EvocationTicks=ticks;
        r.CustomPriority=["frostbolt"];
        var sim=new MageSimRunner().Run(r);
        var gains=sim.Run.Timeline.Where(e=>e.Type==CombatEventType.ResourceChanged &&
            e.AbilityKey=="evocation" && e.Amount>0).ToList();
        Assert.Equal(ticks,gains.Count);
        Assert.Equal(ticks*2m,gains[^1].TimeSeconds);
        Assert.Contains(sim.Run.Timeline,e=>e.AbilityKey=="frostbolt" &&
            e.Type==CombatEventType.AbilityCastStarted && e.TimeSeconds>=ticks*2m && e.TimeSeconds<ticks*2m+1);
        r.EvocationTicks=0;
        Assert.Throws<ArgumentException>(()=>new MageSimRunner().Run(r));
    }

    [Fact]
    public void TimedRobeCanBeDelayedOrDisabled()
    {
        var r=MageSimRequest.CreatePreset("fire");
        r.Character.Equipment.Items.Add(new() { SlotKey="chest", ItemId=14152 });
        r.DurationSeconds=45;
        r.UseEvocation=false;
        r.CustomPriority=["fireball"];
        r.ArchmageRobeEarliestSeconds=15;
        const string key="equipment-robe-of-archmage-mana@chest";
        var runner=new MageSimRunner();
        var gain=Assert.Single(runner.Run(r).Run.Timeline,e=>e.AbilityKey==key && e.Amount>0m);
        Assert.True(gain.TimeSeconds>=15m);
        r.UseArchmageRobe=false;
        Assert.DoesNotContain(runner.Run(r).Run.Timeline,e=>e.AbilityKey==key && e.Amount>0m);
    }

    [Fact]
    public void TimedTrinketDefersUntilSharedLockoutEnds()
    {
        var r=MageSimRequest.CreatePreset("fire");
        r.DurationSeconds=65m;
        r.Character.Equipment.Items.Add(new() { SlotKey="trinket1",ItemId=13968 });
        r.Character.Equipment.Items.Add(new() { SlotKey="trinket2",ItemId=274615 });
        r.Trinket1EarliestSeconds=6.15m;
        r.Trinket2EarliestSeconds=9m;
        var events=new MageSimRunner().Run(r).Run.Timeline;
        Assert.Equal(6.15m,Assert.Single(events,e=>e.Type==CombatEventType.AuraApplied &&
            e.EffectKey=="eye-of-the-beast@trinket1").TimeSeconds);
        Assert.Equal(26.15m,Assert.Single(events,e=>e.Type==CombatEventType.AuraApplied &&
            e.EffectKey=="heart-of-the-primeval@trinket2").TimeSeconds);
    }

    [Fact]
    public void QueuedLanceCanShareTheLaunchBatchButSlowInputCannot()
    {
        var r=MageSimRequest.CreatePreset("frost");
        r.DurationSeconds=75m;
        r.BaseSpellHitPercent=100;
        r.ProjectileMode="distance";
        r.ProjectileDistanceYards=10;
        r.Tuning.FingersOfFrostChancePercentPerRank=50;
        r.Character.BaseStats.Set("intellect",1000);
        r.FavorWintersChill=true;
        r.UseConeOfCold=true;
        r.UseColdSnap=false;
        r.UseWintersChill=true;
        r.Talents.Ranks["winters-chill"]=5;
        r.Talents.Ranks["fingers-of-frost"]=2;
        r.Talents.Ranks["ice-lance"]=1;
        r.InputLatencyMs=1;
        var runner=new MageSimRunner();
        var fast=runner.Run(r);
        Assert.True(fast.Run.CustomMetrics["mage-queued-frozen-lances"]>0);
        var launches=fast.Run.Timeline.Where(e=>e.Type==CombatEventType.AbilityCastCompleted &&
            e.AbilityKey=="frostbolt").Select(e=>e.TimeSeconds).ToArray();
        Assert.Contains(fast.Run.Timeline,e=>e.Type==CombatEventType.AbilityCastStarted &&
            e.AbilityKey=="ice-lance" && launches.Any(t=>e.TimeSeconds-t is >=0m and <.010m));
        r.InputLatencyMs=15;
        Assert.Equal(0m,runner.Run(r).Run.CustomMetrics["mage-queued-frozen-lances"]);
    }
}
