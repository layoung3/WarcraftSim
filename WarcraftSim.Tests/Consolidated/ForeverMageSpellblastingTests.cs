using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Items;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageSpellblastingTests
{
    private const string Major = ForeverCombatItemCatalog.MajorSpellblastingPotion;
    private const string Superior = ForeverCombatItemCatalog.SuperiorSpellblastingPotion;
    private const string Mana = ForeverCombatItemCatalog.MajorManaPotion;

    private static MageSimRequest Setup()
    {
        var r = MageSimRequest.CreatePreset("fire");
        r.CustomPriority = ["scorch"];
        r.Talents.Ranks.Clear();
        r.UseEvocation = false;
        r.UseMajorManaPotion = false;
        r.Character.BaseStats.Set("mana",30000m);
        r.BaseSpellHitPercent = 100m;
        r.SpellCritPercent = 0m;
        r.DurationSeconds = 45m;
        r.CombatItems = new();
        return r;
    }

    [Theory]
    [InlineData(Major,47)]
    [InlineData(Superior,33)]
    public void PotionScalesCastsForThirtySecondsOnly(string key,int power)
    {
        var r=Setup();
        r.CombatItems.MajorSpellblastingPotionCharges=key==Major ? 1 : 0;
        r.CombatItems.SuperiorSpellblastingPotionCharges=key==Superior ? 1 : 0;
        r.CombatItems.ManaItemTimings=[new(key,5m)];
        var run=new MageSimRunner().Run(r);
        var timeline=run.Run.Timeline;
        var start=Assert.Single(timeline,e=>e.AbilityKey==key && e.Type==CombatEventType.AuraApplied).TimeSeconds;
        var end=Assert.Single(timeline,e=>e.AbilityKey==key && e.Type==CombatEventType.AuraRemoved).TimeSeconds;
        Assert.InRange(start,5m,7m);
        Assert.Equal(start+30m,end);
        var hits=timeline.Where(e=>e.AbilityKey=="scorch" && e.Type==CombatEventType.Damage && !e.IsCritical).ToList();
        var before=hits.First(e=>e.TimeSeconds<start).Amount!.Value;
        var during=hits.First(e=>e.TimeSeconds>=start+5m).Amount!.Value;
        var after=hits.First(e=>e.TimeSeconds>=end+5m).Amount!.Value;
        Assert.Equal(before+power*.429m,during,5);
        Assert.Equal(before,after);
    }

    [Fact]
    public void AutomaticSpellblastingWorksAtFullManaAndDelaysManaPotion()
    {
        var r=Setup();
        r.DurationSeconds=140m;
        r.CombatItems.MajorSpellblastingPotionCharges=1;
        r.CombatItems.MajorManaPotionCharges=1;
        r.CombatItems.ManaItemTimings=[new(Mana,60m)];
        var run=new MageSimRunner().Run(r);
        Assert.Equal(0m,Assert.Single(run.Run.Timeline,e=>e.AbilityKey==Major &&
            e.Type==CombatEventType.AuraApplied).TimeSeconds);
        var gain=Assert.Single(run.Run.Timeline,e=>e.AbilityKey==Mana && e.Type==CombatEventType.ResourceChanged);
        Assert.InRange(gain.TimeSeconds,120m,122m);
    }

    [Fact]
    public void CannotScheduleUnstockedOrUnsupportedSpellblasting()
    {
        var options=new CombatUseItemsOptions {ManaItemTimings=[new(Major,1m)]};
        Assert.Throws<ArgumentException>(()=>options.Validate("mage"));
        options.ManaItemTimings=[];
        options.MajorSpellblastingPotionCharges=1;
        Assert.Throws<ArgumentException>(()=>options.Validate("warrior"));
    }
}
