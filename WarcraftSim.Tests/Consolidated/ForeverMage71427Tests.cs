using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Mage;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMage71427Tests
{
    [Theory]
    [InlineData("arcane-blast",429)]
    [InlineData("arcane-missiles",286)]
    [InlineData("arcane-wrath",1000)]
    [InlineData("fireball",1000)]
    [InlineData("pyroblast",1000)]
    [InlineData("frostfire-bolt",814)]
    [InlineData("ice-lance",115)]
    public void DirectImpactScalesWithSpellPower(string key, int additionalDamage)
    {
        var talents=new ForeverMageTalentBuild();
        talents.Ranks[key]=1;
        decimal Impact(decimal power) => ForeverMageDpsSpellbook.Create(talents,new(),power)
            .Single(a=>a.Key==key).Effects.First().MinimumValue;
        Assert.Equal(additionalDamage, Impact(1000m)-Impact(0m));
    }

    [Theory]
    [InlineData(7,595,174.6)]
    [InlineData(8,655,209)]
    public void MissilesUseTrainedOrTomeDamageAndCostWithoutChangingSavedTuning(int rank,int mana,double damage)
    {
        var r=MageSimRequest.CreatePreset("fire");
        r.ArcaneMissilesRank=rank;
        r.CustomPriority=["arcane-missiles"];
        r.SpellCritPercent=0;
        r.BaseSpellHitPercent=100;
        r.UseEvocation=false;
        r.DurationSeconds=5.1m;
        r.ProjectileMode="instant";
        var run=new MageSimRunner().Run(r);
        var hits=run.Run.Timeline.Where(e=>e.Type==CombatEventType.Damage &&
            e.AbilityKey=="arcane-missiles" && e.IsChannelTick).ToArray();
        Assert.Equal(5,hits.Length);
        Assert.All(hits,e=>Assert.Equal((decimal)damage+.286m*run.SpellPower,e.Amount));
        Assert.Contains(run.Run.Timeline,e=>e.Type==CombatEventType.ResourceChanged &&
            e.AbilityKey=="arcane-missiles" && e.Amount==-mana);
        Assert.Equal(655m,r.Tuning.ArcaneMissilesMana);
        Assert.Equal(209m,r.Tuning.ArcaneMissilesTick);
        r.ArcaneMissilesRank=6;
        Assert.Throws<ArgumentException>(()=>new MageSimRunner().Run(r));
    }

    [Fact]
    public void MissilesRollClearcastingAtChannelStartAndEachLandedTick()
    {
        var r=MageSimRequest.CreatePreset("arcane");
        r.CustomPriority=["arcane-missiles"];
        r.BaseSpellHitPercent=100;
        r.Talents.Ranks["arcane-meditation"]=0;
        r.Talents.Ranks["arcane-concentration"]=1;
        r.ProjectileMode="distance";
        r.ProjectileDistanceYards=10m;
        r.DurationSeconds=4.75m;
        var result=new MageSimRunner().Run(r);
        Assert.Equal(4,result.Run.Timeline.Count(e=>e.Type==CombatEventType.Damage && e.IsChannelTick));
        Assert.Equal(5,result.Run.CustomMetrics["mage-clearcasting-rolls"]);
    }

    [Fact]
    public void MagusGlovesIncreaseAbsorptionAtApplication()
    {
        var r=MageSimRequest.CreatePreset("arcane");
        r.Character.Equipment.Items=[new(){ItemId=272455,SlotKey="hands"}];
        r.CustomPriority=["mana-shield","fireball"];
        r.DurationSeconds=3m;
        var result=new MageSimRunner().Run(r);
        Assert.Contains(result.Run.Timeline,e=>e.Type==CombatEventType.AbsorbApplied &&
            e.AbilityKey=="mana-shield" && e.Amount==855m);
    }

    [Theory]
    [InlineData("arcane-blast",true)]
    [InlineData("arcane-wrath",false)]
    public void SilkGauntletsProtectOnlyArcaneBlast(string spell,bool protectedCast)
    {
        var r=MageSimRequest.CreatePreset("arcane");
        r.Character.Race="human";
        r.Character.Equipment.Items=[new(){ItemId=231608,SlotKey="hands"}];
        r.Talents.Ranks["improved-channeling"]=0;
        r.IncomingDamageAtSeconds=.5m;
        r.IncomingDamageAmount=50m;
        r.CustomPriority=[spell];
        r.DurationSeconds=4m;
        var resisted=Enumerable.Range(1,16).Count(seed=>{
            r.Seed=seed;
            return new MageSimRunner().Run(r).Run.CustomMetrics["mage-improved-channeling-resisted"]>0m;
        });
        Assert.InRange(resisted,protectedCast ? 1 : 0,protectedCast ? 15 : 0);
    }

    private static CombatEvent[] CastWith(int item,string enemy,bool mana=false)
    {
        var r=MageSimRequest.CreatePreset("fire");
        r.Character.Equipment.Items=[new(){ItemId=item,SlotKey=item==278304?"trinket1":"main-hand"}];
        r.Character.Equipment.EnemyType=enemy;
        r.TargetHasMana=mana;
        r.CustomPriority=["scorch"];
        r.Character.BaseStats.Values["intellect"]=3000m;
        r.DurationSeconds=360m;
        r.TargetMaximumHealth=5000000;
        r.BaseSpellHitPercent=100;
        r.SpellCritPercent=0;
        return new MageSimRunner().Run(r).Run.Timeline
            .Where(e=>e.AbilityKey?.StartsWith("equipment-")==true).ToArray();
    }

    [Theory]
    [InlineData(278304,"elf",123,185)]
    [InlineData(278229,"undead",82,114)]
    public void ProcsTripleOnlyAgainstMatchingTargets(int item,string enemy,int min,int max)
    {
        var normal=CastWith(item,"beast").Where(e=>e.Type==CombatEventType.Damage).ToArray();
        var boosted=CastWith(item,enemy).Where(e=>e.Type==CombatEventType.Damage).ToArray();
        Assert.NotEmpty(normal);
        Assert.All(normal,e=>Assert.InRange(e.Amount!.Value/(e.IsCritical?1.5m:1m),min,max));
        Assert.Equal(normal.Select(e=>3*e.Amount),boosted.Select(e=>e.Amount));
        if(item==278304)
        {
            Assert.Contains(normal,e=>e.SchoolKey=="nature");
            Assert.Contains(normal,e=>e.SchoolKey=="arcane");
        }
    }

    [Fact]
    public void SoulripReturnsManaOnlyWhenTheTargetHasIt()
    {
        Assert.DoesNotContain(CastWith(278229,"undead"),e=>e.Type==CombatEventType.ResourceChanged);
        var events=CastWith(278229,"beast",true);
        var gains=events.Where(e=>e.Type==CombatEventType.ResourceChanged).ToArray();
        Assert.NotEmpty(gains);
        Assert.Equal(events.Count(e=>e.Type==CombatEventType.Damage && e.Amount>0m),gains.Length);
        Assert.All(gains,e=>Assert.Equal(98m,e.Amount));
    }
}
