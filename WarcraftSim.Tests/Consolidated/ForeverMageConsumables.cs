using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Items;
using Xunit;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageConsumables
{
    [Fact]
    public void HolyWaterRequiresUndeadAndDamagesEachAvailableTarget()
    {
        var r = MageSimRequest.CreatePreset("frost");
        r.AdditionalTargets = 2;
        r.DurationSeconds = 20;
        r.CombatItems.StratholmeHolyWaterCharges = 2;
        r.Character.Equipment.EnemyType = "humanoid";
        Assert.Empty(new MageSimRunner().Run(r).CombatItemUses);
        r.Character.Equipment.EnemyType = "Undead";
        var result = new MageSimRunner().Run(r);
        Assert.Equal(1, result.CombatItemUses[ForeverCombatItemCatalog.StratholmeHolyWater]);
        var hits = result.Run.Timeline.Where(e => e.Type == CombatEventType.Damage &&
            e.AbilityKey == ForeverCombatItemCatalog.StratholmeHolyWater).ToList();
        Assert.Equal(3, hits.Count);
        Assert.All(hits, e => Assert.InRange(e.Amount!.Value, 438m, 562m));
    }

    [Fact]
    public void EngineeringAndDisabledInventoryAndSharedCooldownAreEnforced()
    {
        var r = MageSimRequest.CreatePreset("frost");
        r.DurationSeconds = 90;
        r.CombatItems = new() { EngineeringSkill = 175, IronGrenadeCharges = 1,
            ThoriumGrenadeCharges = 1, CrystalChargeCharges = 1 };
        Assert.Throws<ArgumentException>(() => r.CombatItems.Validate("mage"));
        r.CombatItems.DisabledItemKeys.Add(ForeverCombatItemCatalog.ThoriumGrenade);
        var result = new MageSimRunner().Run(r);
        Assert.Equal(2, result.CombatItemUses.Count);
        var hits = result.Run.Timeline.Where(e => e.Type == CombatEventType.Damage &&
            e.AbilityKey is "crystal-charge" or "iron-grenade").ToList();
        Assert.Equal(2, hits.Count);
        Assert.Equal("crystal-charge", hits[0].AbilityKey);
        Assert.True(hits[1].TimeSeconds - hits[0].TimeSeconds >= 60m);
    }

    [Fact]
    public void StackingAndCharacterContributions()
    {
        var stats = ForeverExternalModifierCatalog.SumSelfRawStats(new() {
            Consumables=["crystal-force","spirit-of-zanza","mageblood-elixir","gizzard-gum"]
        },60);
        Assert.Equal(105m,stats["spirit"]);
        Assert.Equal(50m,stats["stamina"]);
        Assert.Equal(12m,stats["mp5"]);
        foreach(var pair in new[] {
            new[]{"gizzard-gum","cerebral-cortex-compound"},
            new[]{"mageblood-elixir","greater-mageblood-elixir"},
            new[]{"arcane-elixir","greater-arcane-elixir"}
        }) Assert.Throws<ArgumentException>(() => ForeverExternalModifierCatalog.Resolve(
            new() { Consumables=[..pair] },60));
    }

    [Fact]
    public void StrongerRaidBuffsSuppressOnlyOverlappingStatsRegardlessOfSelectionOrder()
    {
        var selection = new ForeverExternalModifierSelection {
            Buffs=["arcane-intellect","power-word-fortitude","mark-of-the-wild"],
            Consumables=["elixir-of-the-owl","elixir-of-the-mongoose","elixir-of-brute-force",
                "elixir-of-ferocity","scroll-of-intellect-iv","juju-power","elixir-of-sages"]
        };
        for (var i = 0; i < 2; i++)
        {
            var stats = ForeverExternalModifierCatalog.SumSelfRawStats(selection,60);
            Assert.Equal(47m,stats["intellect"]);
            Assert.Equal(86m,stats["stamina"]);
            Assert.Equal(41m,stats["agility"]);
            Assert.Equal(46m,stats["strength"]);
            Assert.Equal(41m,stats["spirit"]);
            Assert.Equal(2m,stats["spell-critical-chance-percent"]);
            selection.Consumables.Reverse();
        }
    }

    [Fact]
    public void FrostPowerAppliesOnlyToFrostDamage()
    {
        var r = MageSimRequest.CreatePreset("frost");
        r.DurationSeconds = 20;
        r.CustomPriority = ["frostbolt"];
        decimal Hit() => new MageSimRunner().Run(r).Run.Timeline.First(e =>
            e.Type == CombatEventType.Damage && e.AbilityKey == "frostbolt").Amount!.Value;
        var original = Hit();
        r.ExternalModifiers.Consumables.Add("elixir-of-fire-power");
        Assert.Equal(original, Hit());
        r.ExternalModifiers.Consumables.Add("elixir-of-frost-power");
        Assert.True(Hit() > original);
    }
}
