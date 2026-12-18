using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Characters.Equipment;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageTrinketTests
{
    private static CharacterEquipmentLoadout Gear(params int[] ids) =>
        new() { Items=ids.Select((id,index)=>new CharacterEquipmentItem {
            ItemId=id,SlotKey=$"trinket{index+1}"
        }).ToList() };

    private static MageSimResponse Sim(CharacterEquipmentLoadout gear,int seed=42, bool isolateSpellPower=false)
    {
        var request=MageSimRequest.CreatePreset("fire");
        request.Character.Equipment=gear;
        if (isolateSpellPower)
        {
            // Penetration changes the RNG sequence. Compare identical casts
            // without crit-dependent procs, mana starvation or cooldowns.
            request.Talents = new();
            request.CustomPriority = ["scorch"];
            request.Character.BaseStats.Set("mp5", 1000);
        }
        request.Seed=seed;
        request.CaptureTimeline=true;
        request.DurationSeconds=75;
        request.BaseSpellHitPercent=100;
        request.SpellCritPercent=0;
        request.TargetMaximumHealth=5000000;
        return new MageSimRunner().Run(request);
    }

    [Theory]
    [InlineData(13968,1287840)]
    [InlineData(274615,1295233)]
    [InlineData(21473,26166)]
    [InlineData(22268,1318931)]
    [InlineData(23027,28760)]
    public void DynamicEffectsAreLinkedOnceAndRespectClassEligibility(int id,int spell)
    {
        var item=ForeverEquipmentCatalog.FindItem(id);
        Assert.True(ForeverEquipmentEligibility.Assess(item,"mage").CanExecute);
        Assert.Equal("modeled",Assert.Single(item.Effects).ExecutionStatus);
        var gear=ForeverSharedEquipmentResolver.Resolve(Gear(id),"mage");
        Assert.Equal(0,gear.RawStats.Get("spell-power"));
        Assert.Equal(spell,Assert.Single(ForeverEquipmentEffectsCatalog.Select(gear.Loadout)).SpellId);
        Assert.Throws<ArgumentException>(()=>ForeverSharedEquipmentResolver.Resolve(Gear(id,id),"mage"));
        if (id == 13968)
            Assert.Equal(1m, ForeverSharedEquipmentResolver.Resolve(Gear(id), "warlock").RawStats.Get("spell-critical-chance-percent"));
        else
            Assert.Throws<ArgumentException>(()=>ForeverSharedEquipmentResolver.Resolve(Gear(id),"warlock"));
    }

    [Theory]
    [InlineData(274615,"heart-of-the-primeval")]
    [InlineData(21473,"obsidian-insight")]
    public void SharedTrinketLockoutDelaysDamageBuff(int id,string key)
    {
        var sim=Sim(Gear(13968,id), isolateSpellPower:true);
        Assert.True(sim.DamageDone>Sim(Gear(13968), isolateSpellPower:true).DamageDone);
        Assert.Equal(20,sim.Run.CustomMetrics["equipment-eye-of-the-beast@trinket1-uptime-seconds"]);
        Assert.Equal(30,sim.Run.CustomMetrics[$"equipment-{key}@trinket2-uptime-seconds"]);
        var applied=Assert.Single(sim.Run.Timeline,e=>e.EffectKey==key+"@trinket2" &&
            e.Type==CombatEventType.AuraApplied);
        Assert.Equal(20,applied.TimeSeconds);
    }

    [Fact]
    public void AnalyzerExpiresOnFirstDirectCritAndStaffAppliesIntellect()
    {
        var r=MageSimRequest.CreatePreset("fire");
        r.Character.Equipment=Gear(272438);
        r.Character.Equipment.Items.Add(new(){ItemId=13937,SlotKey="main-hand"});
        r.DurationSeconds=30;
        r.CaptureTimeline=true;
        r.SpellCritPercent=100;
        r.BaseSpellHitPercent=100;
        r.CustomPriority=["fireball"];
        var run=new MageSimRunner().Run(r).Run;
        var crit=run.Timeline.First(e=>e.Type==CombatEventType.Damage && e.IsCritical && !e.IsPeriodic);
        Assert.Equal(crit.TimeSeconds,run.CustomMetrics["equipment-weakness-analyzer@trinket1-uptime-seconds"]);
        Assert.Equal(30,run.CustomMetrics["equipment-headmasters-charge@main-hand-uptime-seconds"]);
        Assert.Equal(90,ForeverEquipmentCatalog.FindItem(13937).Stats["spell-power"]);
    }

    [Fact]
    public void WarmthRestoresManaAfterSpending()
    {
        var sim=Sim(Gear(23027));
        Assert.Equal(500,sim.Run.CustomMetrics["equipment-warmth-of-forgiveness@trinket1-resource"]);
    }

    [Fact]
    public void EmblemCanProcOnChannelStartAndIndividualMissiles()
    {
        var r=MageSimRequest.CreatePreset("arcane");
        r.Character.Equipment=Gear(22268);
        r.DurationSeconds=5.1m;
        r.CaptureTimeline=true;
        r.CustomPriority=["arcane-missiles"];
        r.BaseSpellHitPercent=100;
        r.UseMissileBarrage=false;
        bool start=false, missile=false;
        for(int seed=1;seed<=100 && !(start&&missile);seed++)
        {
            r.Seed=seed;
            var events=new MageSimRunner().Run(r).Run.Timeline;
            foreach(var proc in events.Where(x=>x.Type==CombatEventType.AuraApplied &&
                x.EffectKey=="draconic-infused-emblem@trinket1"))
            {
                var simultaneous=events.Where(e=>e.TimeSeconds==proc.TimeSeconds &&
                    e.AbilityKey=="arcane-missiles").ToList();
                start |= simultaneous.Any(e=>e.Type==CombatEventType.AbilityChannelStarted);
                missile |= simultaneous.Any(e=>e.Type==CombatEventType.Damage && e.IsChannelTick);
            }
        }
        Assert.True(start);
        Assert.True(missile);
    }

    [Fact]
    public void EmblemDoublesOnlyTheProcBonusAgainstDragonkin()
    {
        var gear=Gear(22268);
        var baseline=Sim(Gear()).DamageDone;
        var normal=Sim(gear);
        Assert.True(normal.DamageDone>baseline);
        gear.EnemyType="Dragonkin";
        var dragon=Sim(gear);
        Assert.Equal(normal.Run.CustomMetrics["equipment-draconic-infused-emblem@trinket1-activations"],
            dragon.Run.CustomMetrics["equipment-draconic-infused-emblem@trinket1-activations"]);
        Assert.Equal(2*(normal.DamageDone-baseline),dragon.DamageDone-baseline,2);
        gear.EnemyType="humanoid";
        Assert.Equal(normal.DamageDone,Sim(gear).DamageDone);
    }
}
