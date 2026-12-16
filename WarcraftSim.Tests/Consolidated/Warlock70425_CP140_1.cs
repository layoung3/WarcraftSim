using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Warlock;
using Xunit;
namespace WarcraftSim.Tests;

public sealed class Warlock70425Cp1401Tests
{
    private static decimal M(string ability, string school, CombatEffectDeliveryType delivery,
        bool imm = false, string pet = "felhunter", int mastery = 0,
        bool soul = false, int agony = 0, string source = "warlock") =>
        Warlock70425DamageModifiers.Multiplier(source,ability,school,delivery,
            imm,pet,mastery,soul,agony);

    [Fact] public void IncinerateBonusRequiresOwnImmolate() {
        Assert.Equal(1m,M("incinerate","fire",CombatEffectDeliveryType.Direct));
        Assert.Equal(1.25m,M("incinerate","fire",CombatEffectDeliveryType.Direct,imm:true));
    }
    [Fact] public void GrimReachIsValidButMaledictionIsRejected() {
        var t=WarlockSimRequest.CreatePreset("affliction").Talents;
        Assert.Equal(2,t.Rank("grim-reach"));
        t.Ranks["malediction"]=3;
        Assert.Throws<ArgumentException>(()=>t.Validate(60,"affliction"));
    }
    [Theory]
    [InlineData(0,0)] [InlineData(1,19.8)] [InlineData(2,40.2)] [InlineData(3,60)]
    public void DemonicKnowledgeNeedsPet(int rank,double expected) {
        Assert.Equal((decimal)expected,Warlock70425DamageModifiers.DemonicKnowledgeSpellPower(rank,60,true));
        Assert.Equal(0m,Warlock70425DamageModifiers.DemonicKnowledgeSpellPower(rank,60,false));
    }
    [Fact] public void SoulLinkAndMasterDemonologistAreConditional() {
        Assert.Equal(1.1m,M("shadow-bolt","shadow",CombatEffectDeliveryType.Direct,pet:"succubus",mastery:5));
        Assert.Equal(1.1m,M("incinerate","fire",CombatEffectDeliveryType.Direct,pet:"imp",mastery:5));
        Assert.Equal(1.03m,M("pet-melee","physical",CombatEffectDeliveryType.Direct,soul:true,source:"warlock-pet"));
    }
    [Fact] public void DemonologyPactHasActualPrerequisites() {
        var t=WarlockSimRequest.CreatePreset("demonology").Talents;
        Assert.Equal(1,t.Rank("demonic-sacrifice")); Assert.Equal(1,t.Rank("soul-link"));
        t.Ranks.Remove("soul-link");
        Assert.Throws<ArgumentException>(()=>t.Validate(60,"demonology"));
    }
    [Fact] public void AgonizingFlamesOnlyImprovesDestructionSpells() {
        Assert.Equal(1.1m,M("incinerate","fire",CombatEffectDeliveryType.Direct,agony:3));
        Assert.Equal(1m,M("corruption","shadow",CombatEffectDeliveryType.Periodic,agony:3));
    }
    [Fact] public void SoulFireUsesForeverOneMinuteCooldownBeforeDecimation() {
        var r=WarlockSimRequest.CreatePreset("demonology");
        r.Talents.Ranks["decimation"]=0;
        var soulFire=Assert.Single(ForeverWarlockDpsSpellbook.Create("demonology",r.Talents,r.Tuning,200m,180m),
            x=>x.Key=="soul-fire");
        Assert.Equal(60m,soulFire.CooldownSeconds);
    }
    [Fact] public void NewWarlockEffectsAppearInFullRun() {
        var a=WarlockSimRequest.CreatePreset("affliction"); a.CaptureTimeline=true;
        Assert.Contains(new WarlockSimRunner().Run(a).Run.Timeline,
            ev=>ev.Type==CombatEventType.AbilityChannelStarted && ev.AbilityKey=="wrack");
        var d=WarlockSimRequest.CreatePreset("destruction"); d.CaptureTimeline=true;
        Assert.Contains(new WarlockSimRunner().Run(d).Run.Timeline,
            ev=>ev.AbilityKey=="incinerate" && ev.Type==CombatEventType.Damage);
    }
}
