using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Items;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageCasterEquipmentTests
{
    [Fact]
    public void SagebladeAddsWeaponSpellDamageOnceWithoutAnEnchant()
    {
        var request = MageSimRequest.CreatePreset("arcane");
        request.DurationSeconds = 5m;
        request.CustomPriority = ["arcane-blast"];
        request.BaseSpellHitPercent = 100m;
        var runner = new MageSimRunner();
        var baseline = runner.Run(request);
        request.Character.Equipment.Items = [new() { SlotKey="main-hand", ItemId=22383 }];
        var equipped = runner.Run(request);
        Assert.Equal(94m,equipped.SpellPower-baseline.SpellPower);
        Assert.True(equipped.DamageDone > baseline.DamageDone);
    }

    [Theory]
    [InlineData("major-mana-potion",1620,2700)]
    [InlineData("superior-mana-potion",1080,1800)]
    [InlineData("major-healing-potion",1260,2100)]
    [InlineData("superior-healing-potion",840,1080)]
    [InlineData("mana-ruby",1000,1200)]
    [InlineData("major-healthstone",1440,1440)]
    public void StoneOnlyScalesHealingAndManaPotions(string key,int low,int high)
    {
        var mage = new SimulationActorState { Key="mage", TeamKey="raid" };
        mage.Stats.Set("mage-potion-bonus-percent",20m);
        var executor = new AbilityExecutor(new AuraManager(),new SimpleCombatRollResolver(),
            new RulesetDamageMitigationResolver(new()));
        _ = new CombatUseItemProcessor(new() {
            MajorManaPotionCharges=1, SuperiorManaPotionCharges=1,
            MajorHealingPotionCharges=1, SuperiorHealingPotionCharges=1,
            ManaRubyCharges=1, MajorHealthstoneCharges=1
        },executor,mage,"target","mage");
        var effect = Assert.Single(mage.Abilities[key].Definition.Effects);
        Assert.Equal((decimal)low,effect.MinimumValue);
        Assert.Equal((decimal)high,effect.MaximumValue);
        Assert.Equal(2250m,ForeverCombatItemCatalog.CreateMajorManaPotion().Effects.Single().MaximumValue);
    }

    [Fact]
    public void StoneChangesActualPotionAndMinimumHeadroom()
    {
        var request = MageSimRequest.CreatePreset("frost");
        request.DurationSeconds = 1m;
        request.StartingManaPercent = 0m;
        request.UseEvocation = false;
        request.CombatItems = new() { MajorManaPotionCharges=1, MajorManaPotionBelowManaPercent=100m };
        var runner = new MageSimRunner();
        var baseline = runner.Run(request);
        request.Character.Equipment.Items = [new() { SlotKey="trinket1", ItemId=13503 }];
        var boosted = runner.Run(request);
        Assert.InRange(boosted.ManaRestoredByPotions,1620m,2700m);
        Assert.Equal(baseline.ManaRestoredByPotions * 1.2m,boosted.ManaRestoredByPotions,8);
        request.StartingManaPercent = 100m - 2400m * 100m / boosted.MaximumMana;
        Assert.Equal(0,runner.Run(request).MajorManaPotionUses);
        request.Character.Equipment.Items.Clear();
        Assert.Equal(1,runner.Run(request).MajorManaPotionUses);
    }

    [Fact]
    public void BlackthorneChecksScriptedHealthAtEachImpact()
    {
        var r = MageSimRequest.CreatePreset("frost");
        r.DurationSeconds = 3m;
        r.PrePullSpell = "frostbolt";
        r.BaseSpellHitPercent = 100m;
        r.SpellCritPercent = 94m;
        r.Talents.Ranks.Clear();
        r.CustomPriority = ["frostbolt"];
        r.Character.Equipment.Items = [new() { SlotKey="feet", ItemId=278501 }];
        r.SoloEncounter.Enabled = true;
        var runner = new MageSimRunner();
        bool Crit(decimal hp)
        {
            r.SoloEncounter.StartingHealthPercent = hp;
            return runner.Run(r).Run.Timeline.First(e => e.Type == CombatEventType.Damage &&
                e.AbilityKey == "frostbolt").IsCritical;
        }
        // Find a baseline roll in the last six percentage points, then
        // replay the identical seed at the other side of the boundary.
        for (r.Seed = 1; r.Seed <= 256; r.Seed++)
        {
            if (Crit(25m)) continue;
            Assert.True(Crit(24.99m));
            return;
        }
        Assert.Fail("No noncritical Frostbolt at the 25% boundary.");
    }

    [Fact]
    public void SapphironHasPassivePowerAndTwentySecondsOfActivePower()
    {
        var r = MageSimRequest.CreatePreset("fire");
        r.DurationSeconds = 26m;
        r.CustomPriority = ["fireball"];
        r.BaseSpellHitPercent = 100m;
        r.SpellCritPercent = 100m;
        var runner = new MageSimRunner();
        var baseline = runner.Run(r);
        r.Character.Equipment.Items = [new() { SlotKey="trinket1", ItemId=23046 }];
        var active = runner.Run(r);
        Assert.Equal(baseline.SpellPower + 40m,active.SpellPower);
        Assert.Equal(20m,active.Run.CustomMetrics["equipment-essence-of-sapphiron@trinket1-uptime-seconds"]);
        Assert.True(active.DamageDone > baseline.DamageDone);
    }

    [Theory]
    [InlineData(18396,72)]
    [InlineData(12532,64)]
    [InlineData(278236,30)]
    [InlineData(280213,13)]
    public void UtilityDoesNotGrantExtraDamage(int id,int spellPower)
    {
        var item = ForeverEquipmentCatalog.FindItem(id);
        Assert.True(ForeverEquipmentEligibility.Assess(item,"mage").CanExecute);
        Assert.Equal("inactive-in-mage-dps",Assert.Single(item.Effects).Kind);
        Assert.Equal((decimal)spellPower,item.Stats["spell-power"]);
    }
}
