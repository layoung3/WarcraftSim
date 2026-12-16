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
}
