using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using WarcraftSim.Api.Controllers;
using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using Xunit;
using Xunit.Abstractions;

namespace WarcraftSim.Tests.Consolidated;

public sealed class Cp175F3AWarriorTalentCertification(ITestOutputHelper output)
{
    private static WarriorSimRequest Base(string preset="fury") => new()
    {
        Preset=preset,TalentMode="tree",Iterations=1,Seed=1753001,
        DurationSeconds=15m,StartingRage=100m,StartingStance="battle",
        CaptureRepresentativeTimeline=true,TargetLevel=60,
        TargetDodgePercent=0m,TargetParryPercent=0m,
        UseBloodrage=false,UseRend=false,UseExecute=false,UseHeroicStrike=false,
        RotationMode="custom"
    };

    private static WarriorSimRequest SpearingOffTree()
    {
        // Legal 20 Arms / 31 Fury: both capstone Bloodthirst and row-4
        // Spearing Strike may be learned regardless of the Fury preset.
        var r=Base();
        r.TalentRanks=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase)
        {
            ["cruelty"]=5,["unbridled-wrath"]=5,
            ["blood-craze"]=3,["furious-precision"]=2,
            ["enrage"]=5,["death-wish"]=1,
            ["improved-berserker-rage"]=2,["improved-intercept"]=2,
            ["flurry"]=5,["bloodthirst"]=1,
            ["improved-rend"]=3,["deflection"]=2,["improved-heroic-strike"]=1,
            ["improved-tactical-mastery"]=5,["deep-wounds"]=3,
            ["anger-management"]=1,["two-handed-weapon-specialization"]=2,
            ["spearing-strike"]=1,["impale"]=2
        };
        r.CustomRotation=[new WarriorRotationRule{Action="spearing-strike",Enabled=true}];
        ForeverWarriorTalentCatalog.Validate(r);
        Assert.Equal(51,r.TalentRanks.Values.Sum());
        return r;
    }

    private static WarriorSimRequest ShieldSlamOffTree()
    {
        var r=Base("arms");
        r.StartingStance="defensive";
        r.IsTwoHanded=false;r.ShieldEquipped=true;
        r.TalentRanks=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase)
        {
            ["improved-bloodrage"]=2,["shield-specialization"]=5,
            ["anticipation"]=5,["improved-revenge"]=3,
            ["improved-thunder-clap"]=3,["last-stand"]=1,
            ["master-of-defense"]=2,["focused-rage"]=3,
            ["concussion-blow"]=1,["bastion"]=5,["shield-slam"]=1,
            ["improved-heroic-strike"]=3,["deflection"]=5,
            ["improved-rend"]=3,["improved-tactical-mastery"]=5,
            ["improved-overpower"]=2,["deep-wounds"]=2
        };
        r.CustomRotation=[new WarriorRotationRule{Action="shield-slam",Enabled=true}];
        ForeverWarriorTalentCatalog.Validate(r);
        Assert.Equal(51,r.TalentRanks.Values.Sum());
        return r;
    }

    [Fact]
    public void CurrentBetaCatalogExposesAllThreeTreesAndIndependentSourceStatus()
    {
        var byTree=ForeverWarriorTalentCatalog.Talents.GroupBy(x=>x.Tree)
            .ToDictionary(x=>x.Key,x=>x.Count());
        Assert.Equal(17,byTree["arms"]);
        Assert.Equal(17,byTree["fury"]);
        Assert.Equal(18,byTree["protection"]);
        Assert.All(ForeverWarriorTalentCatalog.Talents,x=>
        {
            var updated = x.Id is "mortal-strike" or "spearing-strike" or "enrage" or "iron-will" or "two-handed-weapon-specialization";
            Assert.Equal(updated ? "1.60.1.71427" : "1.60.1.70707",x.SourceBuild);
            Assert.Equal("provisional",x.DataConfidence);
            Assert.Contains(x.ImplementationStatus,new[]{"fully-implemented","partially-implemented","not-implemented"});
        });
        var action=Assert.IsType<OkObjectResult>(new ForeverWarriorBuilderController().Talents());
        using var doc=JsonDocument.Parse(JsonSerializer.Serialize(action.Value,new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        var impale=Assert.Single(doc.RootElement.GetProperty("talents").EnumerateArray(),
            x=>x.GetProperty("key").GetString()=="impale");
        Assert.Equal(1,impale.GetProperty("enginePrerequisiteRank").GetInt32());
        Assert.Equal("provisional",impale.GetProperty("dataConfidence").GetString());
    }

    [Fact]
    public void ImpaleNeedsOneDeepWoundsRankButNeverBypassesTierOrImprovedRend()
    {
        var r=Base("arms");
        r.TalentRanks=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase)
        {
            ["improved-rend"]=3,["deflection"]=5,
            ["improved-tactical-mastery"]=5,["improved-overpower"]=2,
            ["deep-wounds"]=1,["impale"]=2
        };
        ForeverWarriorTalentCatalog.Validate(r);
        r.TalentRanks["deep-wounds"]=0;
        Assert.Throws<ArgumentException>(()=>ForeverWarriorTalentCatalog.Validate(r));
        r.TalentRanks["deep-wounds"]=1;
        r.TalentRanks["improved-rend"]=2;
        Assert.Throws<ArgumentException>(()=>ForeverWarriorTalentCatalog.Validate(r));
    }

    [Theory]
    [InlineData(0,15)]
    [InlineData(95,5)]
    public void SpearingStrikeGrantsRageOnDodgeAndRespectsCap(int start,int gain)
    {
        var r=SpearingOffTree();
        r.StartingRage=start;
        r.TargetDodgePercent=100m;
        r.MeleeHitPercent=100m;
        r.OpeningAutoAttackSeconds=5m;
        var events=new ForeverWarriorSimRunner().Run(r).Batch.RepresentativeRun.Timeline
            .Where(e=>e.AbilityKey=="spearing-strike" && e.TimeSeconds<5m).ToList();
        var change=Assert.Single(events,e=>e.Type==CombatEventType.ResourceChanged);
        var strike=Assert.Single(events,e=>e.Type==CombatEventType.Damage);
        Assert.Equal("dodge",strike.ResultKey);
        Assert.Equal("rage",change.ResourceKey);
        Assert.Equal((decimal)gain,change.Amount);
        Assert.Equal((decimal)(start+gain),change.ResourceTotalAfter);
        Assert.Equal(change.AbilityExecutionId,strike.AbilityExecutionId);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void TwoHandedSpecializationUsesSpell12163RankCurve(int rank)
    {
        static decimal FirstStrike(int points, bool twoHand)
        {
            var r=SpearingOffTree();
            r.IsTwoHanded=twoHand;
            r.MeleeCritPercent=0m;
            r.MeleeHitPercent=100m;
            r.TalentRanks["impale"]=1;
            r.TalentRanks["two-handed-weapon-specialization"]=points;
            var hit=new ForeverWarriorSimRunner().Run(r).Batch.RepresentativeRun.Timeline
                .First(e=>e.AbilityKey=="spearing-strike" && e.Type==CombatEventType.Damage);
            return hit.RawAmount!.Value;
        }

        var baseline=FirstStrike(0,true);
        Assert.True(baseline>0m);
        Assert.Equal(baseline*(1m+.02m*rank),FirstStrike(rank,true),8);
        Assert.Equal(FirstStrike(0,false),FirstStrike(rank,false));
    }

    [Fact]
    public void FuryPresetCanUseLearnedOffTreeSpearingStrikeInBattleStance()
    {
        var r=SpearingOffTree();
        WarriorRotationRules.Validate(r);
        var first=new ForeverWarriorSimRunner().Run(r);
        Assert.Contains(first.Batch.RepresentativeRun.Timeline,
            x=>x.AbilityKey=="spearing-strike" &&
               x.Type==CombatEventType.AbilityCastCompleted);
        var spearDamage=first.Batch.RepresentativeRun.Timeline.Where(x=>
            x.AbilityKey=="spearing-strike" && x.Type==CombatEventType.Damage)
            .Sum(x=>x.Amount??0m);
        Assert.True(spearDamage>0m);
        output.WriteLine($"F3A Fury off-tree Spearing Strike recorded {spearDamage:0.##} damage; DPS {first.MeanDps:0.####}");
        Assert.Equal(first.MeanDps,new ForeverWarriorSimRunner().Run(r).MeanDps);
        r.TalentRanks.Remove("spearing-strike");
        ForeverWarriorTalentCatalog.Validate(r);
        Assert.Contains(WarriorRotationRules.GetUnavailableTalentActions(r),
            x=>x.Contains("spearing-strike"));
        Assert.Throws<ArgumentException>(()=>WarriorRotationRules.Validate(r));
        // The saved off-preset row stays visible for diagnostics, but cannot
        // become executable without the actual selected talent.
    }

    [Fact]
    public void FuryTemplateExecutesLearnedSweepingStrikesAndRealSecondTargetEcho()
    {
        var r=SpearingOffTree();
        // 20 Arms / 31 Fury -> 21 Arms / 30 Fury: an actual legal
        // cross-tree Sweeping Strikes allocation, no Bloodthirst capstone.
        r.TalentRanks.Remove("bloodthirst");
        r.TalentRanks["sweeping-strikes"]=1;
        r.CustomRotation=[new WarriorRotationRule {
            Action="sweeping-strikes",Enabled=true
        }];
        r.AdditionalTargets.Add(new WarriorAdditionalTarget {
            Key="add-1",Name="Nearby add",SpawnTimeSeconds=0m,
            DespawnTimeSeconds=15m,InCleaveRange=true,
            Armor=0m,DodgePercent=0m,ParryPercent=0m
        });
        ForeverWarriorTalentCatalog.Validate(r);
        WarriorRotationRules.Validate(r);
        var result=new ForeverWarriorSimRunner().Run(r);
        var timeline=result.Batch.RepresentativeRun.Timeline;
        Assert.Contains(timeline,x=>x.AbilityKey=="sweeping-strikes" &&
            x.Type==CombatEventType.AbilityCastCompleted);
        Assert.Contains(timeline,x=>x.AbilityKey==WarriorSweepingStrikesProcessor.EchoKey &&
            x.TargetActorKey=="add-1" && x.Type==CombatEventType.Damage && x.Amount>0m);
        var echoDamage=timeline.Where(x=>x.AbilityKey==WarriorSweepingStrikesProcessor.EchoKey &&
            x.Type==CombatEventType.Damage).Sum(x=>x.Amount??0m);
        output.WriteLine($"F3A Fury off-tree Sweeping Strikes echoed {echoDamage:0.##} damage; DPS {result.MeanDps:0.####}");
        Assert.Equal(result.MeanDps,new ForeverWarriorSimRunner().Run(r).MeanDps);
    }

    [Fact]
    public void ArmsPresetCanUseRankUnlockedProtectionShieldSlamWithShield()
    {
        var r=ShieldSlamOffTree();
        WarriorRotationRules.Validate(r);
        var run=new ForeverWarriorSimRunner().Run(r);
        Assert.Contains(run.Batch.RepresentativeRun.Timeline,
            x=>x.AbilityKey=="shield-slam" &&
               x.Type==CombatEventType.AbilityCastCompleted);
        var damage=run.Batch.RepresentativeRun.Timeline.Where(x=>x.AbilityKey=="shield-slam" &&
            x.Type==CombatEventType.Damage).Sum(x=>x.Amount??0m);
        Assert.True(damage>0m);
        output.WriteLine($"F3A Arms preset, learned Protection Shield Slam dealt {damage:0.##} damage; DPS {run.MeanDps:0.####}");
        Assert.Equal(run.MeanDps,new ForeverWarriorSimRunner().Run(r).MeanDps);
        r.ShieldEquipped=false;
        Assert.Throws<ArgumentException>(()=>WarriorRotationRules.Validate(r));
    }

    [Fact]
    public void AutoPriorityOffersLearnedOffPresetArmsActiveWithoutForcingUtility()
    {
        var r=SpearingOffTree();
        r.RotationMode="automatic";
        string[] Actions(WarriorSimRequest request)
        {
            var response=Assert.IsType<OkObjectResult>(
                new ForeverWarriorBuilderController().RotationPreview(request));
            using var doc=JsonDocument.Parse(JsonSerializer.Serialize(response.Value,
                new JsonSerializerOptions(JsonSerializerDefaults.Web)));
            return doc.RootElement.GetProperty("entries").EnumerateArray()
                .Select(x=>x.GetProperty("abilityKey").GetString()??"").ToArray();
        }
        var entries=Actions(r);
        Assert.Contains("spearing-strike",entries);
        Assert.Contains("bloodthirst",entries);
        Assert.DoesNotContain("piercing-howl",entries);
        r.TalentRanks.Remove("spearing-strike");
        Assert.DoesNotContain("spearing-strike",Actions(r));
    }
}
