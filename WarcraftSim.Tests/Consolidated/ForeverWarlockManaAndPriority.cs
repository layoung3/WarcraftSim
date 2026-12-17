using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Warlock;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverWarlockManaAndPriority
{
    [Theory]
    [InlineData(0, 69.0)]
    [InlineData(1, 66.93)]
    [InlineData(2, 64.86)]
    [InlineData(3, 62.1)]
    public void HavocDebitsRoundedBaseManaBeforeCataclysm(int rank, double expected)
    {
        var request = WarlockSimRequest.CreatePreset("destruction");
        request.Talents.Ranks["cataclysm"] = rank;
        request.AdditionalTargets = 1;
        request.BaneOfHavocTargetKey = "target-1";
        request.CustomPriority = ["bane-of-havoc"];
        request.DurationSeconds = 2;
        request.BaseSpellHitPercent = 100;
        var result = new WarlockSimRunner().Run(request);
        var debit = Assert.Single(result.Run.Timeline, e => e.Type == CombatEventType.ResourceChanged &&
            e.AbilityKey == "bane-of-havoc" && e.ResourceKey == "mana");
        Assert.Equal(-(decimal)expected, debit.Amount);
    }

    [Fact]
    public void SummonRoundsWarlockBaseCostBeforeTalentReductions()
    {
        var request = WarlockSimRequest.CreatePreset("demonology");
        request.Talents.Ranks["master-summoner"] = 2;
        var imp = ForeverWarlockSummonSpellbook.Replacement("imp", request.Talents, request.SummonBaseMana, false);
        Assert.Equal(1098m * .6m, Assert.Single(imp.ResourceCosts).Amount);
    }

    [Theory]
    [InlineData("voidwalker", "torment", 145)]
    [InlineData("voidwalker", "suffering", 600)]
    [InlineData("felhunter", "spell-lock", 200)]
    [InlineData("succubus", "seduction", 256)]
    [InlineData("incubus", "seduction", 256)]
    public void DemonUtilitySpellsUseLevel60ManaCosts(string demon, string spell, int mana)
    {
        var spells = ForeverWarlockDemonSpellbook.Create(ForeverWarlockDemons.Get(demon), new());
        var ability = Assert.Single(spells, a => a.Key == "demon-" + spell);
        Assert.Equal((decimal)mana, Assert.Single(ability.ResourceCosts).Amount);
    }

    [Theory]
    [InlineData("affliction", 0, 604.0)]
    [InlineData("demonology", 1, 664.4)]
    [InlineData("destruction", 2, 724.8)]
    public void LifeTapConvertsSpiritAndOnlyImprovesMana(string spec, int rank, double expected)
    {
        var r = WarlockSimRequest.CreatePreset(spec);
        r.Talents.Ranks["improved-life-tap"] = rank;
        r.EnablePet = false;
        r.PrePullSacrificedDemon = null;
        r.StartingManaPercent = 0;
        r.DurationSeconds = 3;
        r.AssumeExternalHealingForLifeTap = false;
        var result = new WarlockSimRunner().Run(r);
        var gain = Assert.Single(result.Run.Timeline, e => e.Type == CombatEventType.ResourceChanged &&
            e.AbilityKey == "life-tap" && e.ResourceKey == "mana");
        Assert.Equal((decimal)expected, gain.Amount);
        Assert.Equal(r.WarlockMaximumHealth - 604m, result.EndingHealth);
        Assert.Equal(28.75m, result.Run.CustomMetrics["warlock-spirit-regen-per-second"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FinalAffordableWrackDoesNotSpendAGlobalOnLifeTap(bool timeline)
    {
        var r = WarlockSimRequest.CreatePreset("affliction");
        r.DurationSeconds = 6;
        r.EnablePet = false;
        r.CaptureTimeline = timeline;
        r.BaseSpellHitPercent = 100;
        r.StartingManaPercent = 10;
        var result = new WarlockSimRunner().Run(r);
        Assert.Equal(0, result.LifeTapCasts);
        Assert.Equal(200m, result.Run.CustomMetrics["warlock-mana-spent"]);
        Assert.Equal(0m, result.Run.CustomMetrics["warlock-mana-life-tap"]);
        Assert.True(result.DamageByAbility["wrack"] > 0);
    }

    [Fact]
    public void ManaTotalsSeparateReturnsFromContinuousRegeneration()
    {
        var r = WarlockSimRequest.CreatePreset("affliction");
        r.EnablePet = false;
        r.DurationSeconds = 90;
        r.StartingManaPercent = 5;
        r.AssumeExternalHealingForLifeTap = true;
        r.ExternalModifiers.TargetDebuffs = ["judgement-of-wisdom"];
        r.CombatItems.MajorManaPotionCharges = 1;
        var run = new WarlockSimRunner().Run(r).Run;
        var changes = run.Timeline.Where(e => e.Type == CombatEventType.ResourceChanged &&
            e.TargetActorKey == "warlock" && e.ResourceKey == "mana").ToArray();
        foreach (var key in new[] { "life-tap", "judgement-of-wisdom", "major-mana-potion" })
        {
            var metric = key == "major-mana-potion" ? "other-gains" : key;
            var gained = changes.Where(e => e.AbilityKey == key).Sum(e => e.Amount ?? 0);
            Assert.True(gained > 0);
            Assert.Equal(gained, run.CustomMetrics["warlock-mana-" + metric]);
        }
        Assert.Equal(-changes.Where(e => e.Amount < 0).Sum(e => e.Amount ?? 0),
            run.CustomMetrics["warlock-mana-spent"]);
    }

    [Fact]
    public void SavedOverridesStillControlLifeTapAndRegeneration()
    {
        var r = WarlockSimRequest.CreatePreset("affliction");
        r.Tuning.LifeTapHealthCost = 350;
        r.Tuning.LifeTapMana = 550;
        r.Tuning.ManaRegenerationPerSecond = 5;
        Assert.Equal((350m, 876m), ForeverWarlockDpsSpellbook.LifeTapAmounts(r.Talents, r.Tuning, 180));
        Assert.Equal(5m, new WarlockSimRunner().Run(r).Run.CustomMetrics["warlock-spirit-regen-per-second"]);
    }

    [Fact]
    public void AutomaticDebuffsLetDoomLandBeforeFallingBackToAgony()
    {
        var r = WarlockSimRequest.CreatePreset("affliction");
        r.EnablePet = false;
        r.UseBaneOfDoom = r.UseBaneOfAgony = true;
        r.UseCurseOfTheElements = r.UseCurseOfRecklessness = true;
        r.DurationSeconds = 95;
        r.BaseSpellHitPercent = 100;
        var events = new WarlockSimRunner().Run(r).Run.Timeline;
        var doom = Assert.Single(events, e => e.AbilityKey == "bane-of-doom" && e.Type == CombatEventType.Damage);
        Assert.True(doom.Amount > 0m);
        Assert.Contains(events, e => e.AbilityKey == "bane-of-agony" &&
            e.Type == CombatEventType.AbilityCastStarted && e.TimeSeconds >= doom.TimeSeconds);
        Assert.DoesNotContain(events, e => e.AbilityKey == "curse-of-recklessness" &&
            e.Type == CombatEventType.AbilityCastStarted);
    }

    [Fact]
    public void DotSpreadingChecksEachAddLifetime()
    {
        var r = WarlockSimRequest.CreatePreset("affliction");
        r.DurationSeconds = 50;
        r.AdditionalTargets = 2;
        r.SoloEncounter.Enabled = true;
        r.SoloEncounter.AddWindows = [
            new() { TargetKey = "target-1", DespawnTimeSeconds = 5 },
            new() { TargetKey = "target-2", DespawnTimeSeconds = 30 }
        ];
        r.SpreadAfflictionDots = true;
        var events = new WarlockSimRunner().Run(r).Run.Timeline;
        Assert.DoesNotContain(events, e => e.TargetActorKey == "target-1" &&
            e.Type == CombatEventType.AbilityCastStarted && e.AbilityKey == "corruption");
        Assert.Contains(events, e => e.TargetActorKey == "target-2" &&
            e.Type == CombatEventType.AbilityCastStarted && e.AbilityKey == "corruption");
    }
}
