using WarcraftSim.Data.Forever.Hunter;
using WarcraftSim.Data.Forever.Warlock;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverHunterWarlockTuningTests
{
    [Fact]
    public void ArcaneShotUsesBaseManaAndLiveRangedPowerAcrossAllTrees()
    {
        var mm=new ForeverMarksmanshipHunterTalents();
        mm.Ranks["efficiency"]=0;
        mm.Ranks["lone-wolf"]=0;
        var tuning=new ForeverMarksmanshipHunterTuning { BaseMana=2000m, MaximumMana=7400m };
        var shots=new[] {
            ForeverMarksmanshipHunterSpellbook.Create(mm,tuning,0m),
            ForeverBeastMasteryHunterSpellbook.Hunter(new(),new() { HunterBaseMana=2000m }),
            ForeverSurvivalHunterSpellbook.Create(new(),new() { BaseMana=2000m })
        };
        foreach(var book in shots)
        {
            var shot=book.Single(x=>x.Key=="arcane-shot");
            Assert.Equal(220m,shot.ResourceCosts.Single().Amount);
            var hit=shot.Effects.Single();
            Assert.Equal(335.125m,hit.MinimumValue+1325m*hit.ScalingCoefficient);
        }
        tuning.ArcaneShotMana=190m;
        var custom=ForeverMarksmanshipHunterSpellbook.Create(mm,tuning,0m);
        Assert.Equal(190m,custom.Single(x=>x.Key=="arcane-shot").ResourceCosts.Single().Amount);
    }

    [Theory]
    [InlineData("shadow-bolt","shadow-bolt-impact",380,353.7)]
    [InlineData("corruption","corruption-tick",340,93)]
    [InlineData("immolate","immolate-impact",380,178)]
    [InlineData("immolate","immolate-tick",380,68)]
    [InlineData("incinerate","incinerate-impact",325,288.4)]
    [InlineData("searing-pain","searing-pain-impact",168,159.3)]
    [InlineData("shadowburn","shadowburn-impact",365,316.1)]
    [InlineData("soul-fire","soul-fire-impact",335,538.6)]
    [InlineData("wrack","wrack-tick",200,80.22)]
    public void LevelSixtyWarlockRanksAtOneHundredSpellPower(
        string key,string effect,int mana,double amount)
    {
        var talents=new ForeverWarlockTalentBuild();
        talents.Ranks[key]=1;
        var spell=ForeverWarlockDpsSpellbook.Create("destruction",talents,new(),100m,0m)
            .Single(s=>s.Key==key);
        Assert.Equal((decimal)mana,spell.ResourceCosts.Single(c=>c.ResourceKey=="mana").Amount);
        Assert.Equal((decimal)amount,spell.Effects.Single(e=>e.Key==effect).MinimumValue);
    }

    [Theory]
    [InlineData(0,100)]
    [InlineData(1,106)]
    [InlineData(2,113)]
    [InlineData(3,120)]
    public void MarksmanshipPassivesAffectAllThreeHunterSpellbooksOnce(int rank,int percent)
    {
        var mm=new ForeverMarksmanshipHunterTalents();
        mm.Ranks["lone-wolf"]=0;
        mm.Ranks["rapid-killing"]=2;
        mm.Ranks["improved-stings"]=rank;
        var marksmanship=ForeverMarksmanshipHunterSpellbook.Create(mm,new(),0m);
        var beast=ForeverBeastMasteryHunterSpellbook.Hunter(new(),new());
        var survival=ForeverSurvivalHunterSpellbook.Create(new(),new());
        foreach(var spell in beast.Concat(survival))
            ForeverHunterSharedAbilities.ApplyShotTalents(spell,mm);
        foreach(var book in new[]{marksmanship,beast,survival})
        {
            var sting=book.Single(a=>a.Key=="serpent-sting");
            var tick=sting.Effects.Single(e=>e.AuraKey=="serpent-sting");
            Assert.Equal(135m*percent/100m,tick.MinimumValue);
            Assert.Equal(.05m*percent/100m,tick.ScalingCoefficient);
            Assert.Equal(212.5m,sting.ResourceCosts.Single().Amount);
            Assert.Equal(416.5m,book.Single(a=>a.Key=="volley").ResourceCosts.Single().Amount);
            Assert.Equal(4.5m,book.Single(a=>a.Key=="arcane-shot").CooldownSeconds);
            var rapid=book.Single(a=>a.Key=="rapid-fire");
            Assert.Equal(180m,rapid.CooldownSeconds);
            Assert.Equal(100m,rapid.ResourceCosts.Single().Amount);
        }
        var hawk=beast.Single(a=>a.Key=="summon-hawk");
        Assert.Equal(160.65m,hawk.ResourceCosts.Single().Amount);
        Assert.Equal(6m,hawk.SharedCooldownSeconds);
        Assert.Equal(4.5m,beast.Single(a=>a.Key=="arcane-shot").SharedCooldownSeconds);
    }

    [Theory]
    [InlineData(0,100)]
    [InlineData(1,97)]
    [InlineData(2,94)]
    [InlineData(3,90)]
    public void CataclysmUsesRankCurveOnlyForDestructionMana(int rank,int percent)
    {
        var talents=ForeverWarlockTalentBuild.Default("destruction");
        talents.Ranks["cataclysm"]=rank;
        var book=ForeverWarlockDpsSpellbook.Create("destruction",talents,new(),0m,0m);
        decimal Cost(string key)=>book.Single(a=>a.Key==key).ResourceCosts.Single(c=>c.ResourceKey=="mana").Amount;
        Assert.Equal(380m*percent/100m,Cost("shadow-bolt"));
        Assert.Equal(325m*percent/100m,Cost("incinerate"));
        Assert.Equal(340m,Cost("corruption"));
    }
}
