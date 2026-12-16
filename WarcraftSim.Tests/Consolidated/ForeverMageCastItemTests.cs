using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageCastItemTests
{
    private static MageSimRequest Build(int id,string spell="scorch")
    {
        var r=MageSimRequest.CreatePreset("arcane");
        var item=ForeverEquipmentCatalog.FindItem(id);
        r.Character.Equipment.Items=[new(){ItemId=id,SlotKey=item.AllowedSlots.First()}];
        r.DurationSeconds=24;
        r.TargetMaximumHealth=5000000;
        r.BaseSpellHitPercent=100;
        r.SpellCritPercent=0;
        r.UseMissileBarrage=false;
        r.UseEvocation=false;
        r.Talents.Ranks["arcane-meditation"]=0;
        r.Talents.Ranks["arcane-concentration"]=0;
        r.Talents.Ranks["arcane-instability"]=0;
        r.Character.BaseStats.Set("intellect",5000);
        r.CustomPriority=[spell];
        return r;
    }

    [Theory]
    [InlineData(19950,204,187,170,102)]
    [InlineData(22678,0,40,80,0)]
    public void TemporaryPowerChangesAfterTheTriggerAndCompletelyExpires(
        int item,int first,int second,int third,int seventh)
    {
        var request=Build(item);
        var result=new MageSimRunner().Run(request);
        var hits=result.Run.Timeline.Where(e=>e.Type==CombatEventType.Damage && e.AbilityKey=="scorch")
            .Select(e=>(e.Amount!.Value/(e.IsCritical?1.5m:1m)-request.Tuning.ScorchDamage)/.429m-result.SpellPower).ToArray();
        Assert.Equal(new decimal[]{first,second,third},hits.Take(3));
        Assert.Equal(seventh,hits[6]);
        Assert.Equal(0m,hits.Last());
    }

    [Theory]
    [InlineData(940,210)]
    [InlineData(11832,260)]
    public void FlatDiscountExpiresAndCannotGenerateMana(int item,int discounted)
    {
        var r=Build(item,"fireball");
        var payments=new MageSimRunner().Run(r).Run.Timeline
            .Where(e=>e.Type==CombatEventType.ResourceChanged && e.ResourceKey=="mana" && e.AbilityKey=="fireball").ToList();
        Assert.Equal(-discounted,payments.First().Amount);
        Assert.Equal(-410m,payments.Last().Amount);
        Assert.DoesNotContain(new MageSimRunner().Run(Build(item)).Run.Timeline,
            e=>e.AbilityKey=="scorch" && e.Type==CombatEventType.ResourceChanged && e.TimeSeconds<10 && e.Amount!=0);
    }

    [Fact]
    public void DeliveryBotOnlyExplodesOnceAndSnowHalvesTheThreshold()
    {
        int Count(string biome)
        {
            var r=Build(274760);
            r.Character.Equipment.Biome=biome;
            var hits=new MageSimRunner().Run(r).Run.Timeline.Where(e=>e.Type==CombatEventType.Damage).ToList();
            var explosion=Assert.Single(hits,e=>e.AbilityKey=="equipment-everlook-delivery-bot@trinket1");
            Assert.Equal(467m*(explosion.IsCritical?1.5m:1m),explosion.Amount);
            return hits.Count(e=>e.AbilityKey=="scorch" && e.TimeSeconds<=explosion.TimeSeconds);
        }
        var ordinary=Count("forest");
        Assert.InRange(ordinary,6,8);
        Assert.Equal(ordinary/2,Count("snowy"));
    }

    [Theory]
    [InlineData(17780,"arcane-missiles","blade-of-eternal-darkness@main-hand")]
    [InlineData(11750,"arcane-missiles","kindling-stave@main-hand")]
    [InlineData(20035,"frostbolt","glacial-spike@main-hand")]
    [InlineData(21190,"scorch","wrath-of-cenarius@finger1")]
    [InlineData(19288,"scorch","blue-dragon@trinket1")]
    public void EquippedEffectsTriggerAndReportActualContributions(int item,string spell,string key)
    {
        var r=Build(item,spell);
        r.DurationSeconds=360;
        r.StartingManaPercent=90;
        var run=new MageSimRunner().Run(r).Run;
        var prefix="equipment-"+key;
        var count=run.CustomMetrics[prefix+"-activations"];
        Assert.True(count>0);
        if(item is 17780 or 20035)
            Assert.Equal(count*(item==17780?104m:50m),run.CustomMetrics[prefix+"-resource"]);
        if(item is 11750 or 17780)
            Assert.True(run.CustomMetrics[prefix+"-damage"]>0m);
        if(item is 19288 or 21190)
            Assert.True(run.CustomMetrics[prefix+"-uptime-seconds"]>0m);
    }

    [Fact]
    public void GlacialSpikeIgnoresOtherSpells()
    {
        var r=Build(20035);
        r.DurationSeconds=180;
        Assert.DoesNotContain(new MageSimRunner().Run(r).Run.Timeline,
            e=>e.AbilityKey=="equipment-glacial-spike@main-hand");
    }
}
