using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using WarcraftSim.Api.Controllers;
using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Priest;
using WarcraftSim.Data.Forever.Shaman;

namespace WarcraftSim.Tests.Consolidated;

public sealed class Cp175CasterReconciliation
{
    [Fact]
    public void PartialOverridesRetainSharedRankDefaults()
    {
        var request=JsonSerializer.Deserialize<ElementalShamanSimRequest>(
            """{"Tuning":{"LightningBoltMana":99}}""")!;
        var t=request.Tuning;
        Assert.Equal(99m,t.LightningBoltMana);
        Assert.Equal((353m,510m,495m,531m),(t.LightningBoltDamage,t.ChainLightningDamage,t.ChainLightningMana,t.EarthShockDamage));
        Assert.Equal((292m,80m,410m),(t.FlameShockDirectDamage,t.FlameShockTickDamage,t.FlameShockMana));
        Assert.Equal((10m,20m,30m),(t.LightningOverloadChancePercentRank1,t.LightningOverloadChancePercentRank2,t.LightningOverloadChancePercentRank3));
        Assert.Equal(JsonSerializer.Serialize(ForeverShamanClassSpellbook.ReviewedElementalTuning()),
            JsonSerializer.Serialize(new ElementalShamanSimRequest().Tuning));
        var spells=ForeverElementalShamanSpellbook.Create(new(){Ranks=new()},t,100m);
        Assert.Equal(283.55m,spells.Single(x=>x.Key=="lightning-overload-chain").Effects.Single().MinimumValue);
        Assert.Equal(212.2m,spells.Single(x=>x.Key=="lightning-overload-bolt").Effects.Single().MinimumValue);
    }

    [Theory]
    [InlineData("wrath",false)]
    [InlineData("moonfire",false)]
    [InlineData("faerie-fire",true)]
    [InlineData("insect-swarm",true)]
    public void OmenRespectsCooldownRefreshAndExpiration(string key,bool aura)
    {
        var r=new BalanceDruidSimRequest();
        Assert.Equal(20m,r.OmenProcChancePercent);
        r.OmenProcChancePercent=100m;
        var actor=new SimulationActorState{Key="druid"};
        foreach(var spell in WarcraftSim.Data.Forever.Druid.ForeverBalanceDruidSpellbook.Create(r.Talents,r.Tuning,0m))
            actor.AddAbility(spell);
        var ctx=new SimulationContext(new SimulationRunOptions{DurationSeconds=40m});
        var type=typeof(BalanceDruidSimRunner).GetNestedType("BalanceState",System.Reflection.BindingFlags.NonPublic)!;
        var state=(ICombatEventProcessor)Activator.CreateInstance(type,r,BalanceAdaptiveRotation.Build(r),actor,0m,false)!;
        decimal Cost()=>actor.Abilities["starfire"].Definition.ResourceCosts.Single().Amount;
        var full=Cost();
        Assert.True(full>0m);
        void Event(decimal time,bool landed)
        {
            ctx.ScheduleEvent(new CombatEvent{TimeSeconds=time,SourceActorKey="druid",AbilityKey=key,
                Type=landed && aura ? CombatEventType.AuraApplied : CombatEventType.Damage,ResultKey=landed?"hit":"miss"});
            Assert.True(ctx.TryGetNextEvent(out var ev));
            state.Process(ctx,ev!);
        }
        Event(0,false);Assert.Equal(full,Cost());
        Event(1,true);Assert.Equal(0m,Cost());
        Event(10,true);Event(16,false);Assert.Equal(full,Cost());
        Event(17,true);Event(27,true);Event(39,false);Assert.Equal(0m,Cost());
    }

    private static ShadowPriestSimRequest Priest()=>new(){
        UseProvisionalLevel60Baseline=true,DurationSeconds=30m,Character={Race="human"},
        Talents={DisciplinePointsSpent=0,ShadowPointsSpent=36}
    };

    [Fact]
    public void PriestGearUsesSharedSlotAndEnchantRulesExactlyOnce()
    {
        var r=Priest();
        var before=ShadowPriestSimRunner.Preview(r);
        r.Character.Equipment.Items=[new(){ItemId=18263,SlotKey="wrist",EnchantSpellId=1220624},
            new(){ItemId=20539,SlotKey="waist"}];
        var input=JsonSerializer.Serialize(r);
        var preview=ShadowPriestSimRunner.Preview(r);
        Assert.Equal(before.MaximumMana+120m,preview.MaximumMana);
        Assert.Equal(before.SpellPower+27m,preview.SpellPower);
        Assert.Equal(before.ManaPerFiveSeconds+9m,preview.ManaPerFiveSeconds);
        var result=new ShadowPriestSimRunner().Run(r);
        Assert.Equal(preview.SpellPower,result.SpellPower);
        Assert.Equal(preview.MaximumMana,result.MaximumMana);
        Assert.Equal(input,JsonSerializer.Serialize(r));
        r.Character.Equipment.Items[0].ItemId=19830;
        Assert.Throws<ArgumentException>(()=>ShadowPriestSimRunner.Preview(r));
        r.Character.Equipment.Items[0].ItemId=18263;
        r.Character.ClassKey="shaman";
        Assert.Throws<ArgumentException>(()=>ShadowPriestSimRunner.Preview(r));
        Assert.Throws<ArgumentException>(()=>new ShadowPriestSimRunner().Run(r));
        r.Character.ClassKey="priest";
        r.Character.Equipment.Items[0].Stats.Set("spell-power",999m);
        Assert.Throws<ArgumentException>(()=>new ShadowPriestSimRunner().Run(r));
    }

    [Theory]
    [InlineData(1,1)]
    [InlineData(2,3)]
    [InlineData(3,5)]
    [InlineData(4,6)]
    [InlineData(5,8)]
    public void LegalHolyAllocationConvertsSpiritToSpellDamage(int rank,int percent)
    {
        var r=Priest();
        var t=r.Talents=new(){DisciplinePointsSpent=0,HolyPointsSpent=20+rank,ShadowPointsSpent=5,
            Ranks=new(){["shadow-focus"]=5,["holy-specialization"]=5,["spell-warding"]=5,
                ["divine-fury"]=5,["improved-healing"]=3,["holy-reach"]=2,["spiritual-guidance"]=rank}};
        Assert.IsType<OkObjectResult>(new ForeverSoloTalentController().ValidateItemized("priest","shadow",
            JsonSerializer.SerializeToElement(t,new JsonSerializerOptions(JsonSerializerDefaults.Web))));
        var preview=ShadowPriestSimRunner.Preview(r);
        Assert.Equal(preview.EffectiveStats.Get("spirit")*percent/100m,preview.SpellPower);
        Assert.Equal(preview.SpellPower,new ShadowPriestSimRunner().Run(r).SpellPower);
    }

    [Fact]
    public void DisciplineCostsAndDamageRespectSpellMasks()
    {
        var t=new ForeverPriestShadowTalentBuild{Ranks=new(){["twin-disciplines"]=5,["mental-strength"]=5,["mental-agility"]=3},
            DisciplinePointsSpent=13,ShadowPointsSpent=0};
        var v=new ForeverPriestShadowTuning();
        var spells=ForeverPriestShadowSpellbook.Create(v,t,0m).ToDictionary(s=>s.Key);
        Assert.Equal(v.ShadowWordPainMana*.9m,spells["shadow-word-pain"].ResourceCosts.Single().Amount);
        Assert.Equal(v.ShadowWordDeathMana,spells["shadow-word-death"].ResourceCosts.Single().Amount);
        Assert.Equal(v.ShadowWordDeathDamage*1.05m,spells["shadow-word-death"].Effects.Single().MinimumValue);
        Assert.Equal(v.MindBlastDamage,spells["mind-blast"].Effects.Single().MinimumValue);
    }

    [Fact]
    public async Task FullDisciplineBuildCastsLearnedCooldownsThroughStrictShadow()
    {
        var r=Priest();
        r.UseInnerFocus=r.UsePowerInfusion=true;
        r.Talents=new(){DisciplinePointsSpent=31,ShadowPointsSpent=20,Ranks=new(){
            ["twin-disciplines"]=5,["power-in-light"]=4,["silent-resolve"]=3,["mental-strength"]=5,
            ["inner-focus"]=1,["meditation"]=3,["mental-agility"]=3,["improved-inner-fire"]=3,
            ["penance"]=1,["improved-mana-burn"]=2,["power-infusion"]=1,
            ["shadow-focus"]=5,["spirit-tap"]=5,["mind-flay"]=1,["improved-mind-blast"]=5,
            ["shadow-weaving"]=3,["vampiric-embrace"]=1
        }};
        var req=new ForeverLevel60SimulationRequest{ClassKey="priest",Specialization="shadow",
            Shadow=r,ItemizedTalentMode=true,ItemizedTalentRanks=new(r.Talents.Ranks)};
        var action=await new ForeverLevel60SimulationController().Simulate(req,default);
        Assert.IsType<OkObjectResult>(action);
        var result=new ShadowPriestSimRunner().Run(r);
        var casts=result.Run.Timeline.Where(e=>e.Type==CombatEventType.AbilityCastCompleted).Select(e=>e.AbilityKey);
        Assert.Contains("inner-focus",casts);
        Assert.Contains("power-infusion",casts);
        Assert.DoesNotContain("penance",casts);
        Assert.Equal(result.DamageDone*.7m,result.Run.Timeline.Where(e=>e.Type==CombatEventType.ThreatChanged).Sum(e=>e.Amount));
        Assert.Equal(0m,r.ManaRegenerationWhileCastingFraction);
        req.ItemizedTalentRanks.Remove("penance");
        Assert.IsType<BadRequestObjectResult>(await new ForeverLevel60SimulationController().Simulate(req,default));
    }

    [Theory]
    [InlineData("insect-swarm")]
    [InlineData("faerie-fire")]
    public void PureAuraApplicationsRollOnceWithoutPeriodicProcs(string key)
    {
        var request=new BalanceDruidSimRequest {DurationSeconds=11m,CustomPriority=[key],
            UseFaerieFire=true,UseInsectSwarm=true,UseOmenOfClarity=true,OmenProcChancePercent=100m};
        var result=new BalanceDruidSimRunner().Run(request);
        Assert.Equal(1,result.OmenProcs);
        Assert.Equal(0,result.OmenConsumed);
    }
}
