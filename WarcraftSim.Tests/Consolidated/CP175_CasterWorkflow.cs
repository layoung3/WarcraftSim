using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using WarcraftSim.Api.Controllers;
using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class Cp175CasterWorkflow
{
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    [Theory]
    [InlineData(0,false,139.5,60)]
    [InlineData(100,false,154.5,73)]
    [InlineData(100,true,150,28)]
    public void MoonfireRankTenUsesPerTickBase(int power,bool custom,double impact,int tick)
    {
        var r=new BalanceDruidSimRequest {
            DurationSeconds=15m,TargetMaximumHealth=1000000m,BaseSpellHitPercent=100m,
            SpellCritPercent=0m,MajorManaPotionCharges=0,UseOmenOfClarity=false,UseInnervate=false,
            CustomPriority=["moonfire"],Talents=new(){BalancePointsSpent=0,RestorationPointsSpent=0,Ranks=new()}
        };
        r.Character.BaseStats.Values=new(){["intellect"]=1000m,["spell-power"]=power};
        if(custom){r.Tuning.MoonfireDirectDamage=135m;r.Tuning.MoonfireTickDamage=15m;}
        var damage=new BalanceDruidSimRunner().Run(r).Run.Timeline
            .Where(e=>e.Type==CombatEventType.Damage && e.AbilityKey=="moonfire").Take(5).ToArray();
        Assert.Equal(new decimal[]{1,4,7,10,13},damage.Select(e=>e.TimeSeconds));
        Assert.Equal((decimal)impact*(damage[0].IsCritical?1.5m:1m),damage[0].RawAmount);
        Assert.All(damage.Skip(1),e=>Assert.Equal(tick*(e.IsCritical?1.5m:1m),e.RawAmount));
    }

    private static ShadowPriestSimRequest Shadow()
    {
        var r=new ShadowPriestSimRequest {UseProvisionalLevel60Baseline=true,
            DurationSeconds=180m,TargetMaximumHealth=1000000m,BaseSpellHitPercent=100m};
        r.Character.Race="human";
        r.Talents.DisciplinePointsSpent=r.Talents.HolyPointsSpent=0;
        r.Talents.ShadowPointsSpent=r.Talents.Ranks.Values.Sum();
        return r;
    }

    [Fact]
    public void ShadowModifiersAndRecoveryAreIsolatedAndMatchedByPreview()
    {
        var r=Shadow();
        var runner=new ShadowPriestSimRunner();
        var control=runner.Run(r);
        r.ExternalModifiers=new(){Buffs=["arcane-intellect"],Consumables=["greater-arcane-elixir"]};
        r.CombatItems.MajorManaPotionCharges=1;
        var before=JsonSerializer.Serialize(r);
        var preview=ShadowPriestSimRunner.Preview(r);
        var result=runner.Run(r);
        Assert.Equal(control.MaximumMana+465m,result.MaximumMana);
        Assert.Equal(control.SpellPower+35m,result.SpellPower);
        Assert.Equal(preview.MaximumMana,result.MaximumMana);
        Assert.Equal(preview.SpellPower,result.SpellPower);
        Assert.Equal(1,result.CombatItemUses["major-mana-potion"]);
        Assert.Contains(result.Run.Timeline,e=>e.AbilityKey=="major-mana-potion" &&
            e.Type==CombatEventType.ResourceChanged && e.Amount>0);
        Assert.Equal(result.Dps,runner.Run(r).Dps);
        Assert.Equal(before,JsonSerializer.Serialize(r));
        r.CombatItems.DisabledItemKeys=["major-mana-potion"];
        Assert.Empty(runner.Run(r).CombatItemUses);
    }

    [Theory]
    [InlineData("target")]
    [InlineData("unprepared")]
    [InlineData("unknown")]
    [InlineData("gem")]
    [InlineData("explosive")]
    public void UnsupportedShadowInputsFailBothPaths(string setting)
    {
        var r=Shadow();
        r.ExternalModifiers=new(){Buffs=["arcane-intellect"]};
        switch(setting)
        {
            case "target":r.ExternalModifiers.TargetDebuffs=["curse-of-elements"];break;
            case "unprepared":r.UseProvisionalLevel60Baseline=false;break;
            case "unknown":r.ExternalModifiers.Buffs=["invalid"];break;
            case "gem":r.CombatItems.ManaRubyCharges=1;break;
            case "explosive":r.CombatItems.EngineeringSkill=300;r.CombatItems.DenseDynamiteCharges=1;break;
        }
        Assert.Throws<ArgumentException>(()=>ShadowPriestSimRunner.Preview(r));
        Assert.Throws<ArgumentException>(()=>new ShadowPriestSimRunner().Run(r));
    }

    [Theory]
    [InlineData("balance")]
    [InlineData("elemental")]
    [InlineData("shadow")]
    public async Task SamplesMatchDirectCastsAndRespectTimelineOptOut(string spec)
    {
        var config=new ForeverLevel60SimulationRequest {Specialization=spec,ItemizedTalentMode=true};
        if(spec=="shadow")
        {
            config.ClassKey="priest";
            var r=config.Shadow=Shadow();
            r.CaptureTimeline=false;r.CombatItems.MajorManaPotionCharges=1;
            config.ItemizedTalentRanks=new(r.Talents.Ranks);
        }
        else if(spec=="balance")
        {
            config.ClassKey="druid";
            config.ItemizedTalentRanks=new(){["improved-wrath"]=5};
            config.Balance=new(){UseProvisionalLevel60Baseline=true,MajorManaPotionCharges=0,
                CaptureTimeline=false,Talents=new(){BalancePointsSpent=5,RestorationPointsSpent=0,Ranks=new(config.ItemizedTalentRanks)}};
            config.Balance.Character.Race="tauren";
        }
        else
        {
            config.ClassKey="shaman";
            config.ItemizedTalentRanks=new(){["convection"]=5};
            config.Elemental=new(){UseProvisionalLevel60Baseline=true,MajorManaPotionCharges=0,
                CaptureTimeline=false,Talents=new(){ElementalPointsSpent=5,EnhancementPointsSpent=0,
                    RestorationPointsSpent=0,Ranks=new(config.ItemizedTalentRanks)}};
            config.Elemental.Character.Race="orc";
            config.Elemental.Character.Equipment.Items.Clear();
        }
        var before=JsonSerializer.Serialize(config);
        var action=await new ForeverSharedIterationsController().SimulateIterations(
            new(){Configuration=config,Iterations=3},default);
        var batch=JsonSerializer.SerializeToElement(Assert.IsType<OkObjectResult>(action).Value,Json);
        Assert.Equal(before,JsonSerializer.Serialize(config));
        Assert.Equal(0,batch.GetProperty("representative").GetProperty("sim").GetProperty("run").GetProperty("timeline").GetArrayLength());
        var samples=batch.GetProperty("samples");
        Assert.Equal(3,samples.GetArrayLength());
        foreach(var sample in samples.EnumerateArray())
        {
            var seed=sample.GetProperty("seed").GetInt32();
            decimal dps;
            if(config.Shadow is {} priest){priest.Seed=seed;dps=new ShadowPriestSimRunner().Run(priest).Dps;}
            else if(config.Elemental is {} shaman){shaman.Seed=seed;dps=new ElementalShamanSimRunner().Run(shaman).Dps;}
            else {config.Balance!.Seed=seed;dps=new BalanceDruidSimRunner().Run(config.Balance).Dps;}
            Assert.Equal(dps,sample.GetProperty("dps").GetDecimal());
        }
    }
}
