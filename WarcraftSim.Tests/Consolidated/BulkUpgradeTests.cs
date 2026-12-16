using Microsoft.AspNetCore.Mvc;
using WarcraftSim.Api.Controllers;
using WarcraftSim.Api.Simulation;

namespace WarcraftSim.Tests.Consolidated;

public sealed class BulkUpgradeTests
{
    private static ForeverLevel60SimulationRequest Setup()
    {
        var mage = MageSimRequest.CreatePreset("fire");
        mage.Character.Race = "human";
        mage.UseProvisionalLevel60Baseline = true;
        mage.DurationSeconds = 15;
        mage.BaseSpellHitPercent = 100;
        mage.TargetMaximumHealth = 1000000;
        return Cp174ItemizedPresetFixture.Apply(new ForeverLevel60SimulationRequest
        {
            ClassKey = "mage", Specialization = "fire", Mage = mage
        });
    }

    [Fact]
    public async Task SameStaffCanBeReenchantedAndOiledWithoutCrossCombiningVariants()
    {
        var setup = Setup();
        var gear = setup.Mage!.Character.Equipment;
        gear.Items.Add(new() { SlotKey = "main-hand", ItemId = 19102 });
        var action = await new ForeverBulkUpgradesController().Search(new(setup, [
            new("main-hand", 19102, "owned"),
            new("main-hand", 19102, "owned", 22749),
            new("main-hand", 19102, "owned", 22749, 25122)
        ], 2, 3), default);
        var report = Assert.IsType<UpgradeReport>(Assert.IsType<OkObjectResult>(action).Value);
        Assert.Equal(3, report.LoadoutsTested);
        Assert.Equal(0, report.InvalidLoadouts);
        Assert.Equal("hold", report.Results[0].Status);
        Assert.Equal(0m, report.Results[0].Direct!.Delta);
        Assert.True(report.Results[1].Direct!.Delta > 0m);
        Assert.True(report.Results[2].Direct!.Delta > report.Results[1].Direct!.Delta);
        Assert.Null(gear.Items[0].EnchantSpellId);
        Assert.Null(gear.Items[0].TemporaryEnchantSpellId);
    }

    [Fact]
    public async Task SorcererSixPieceLossIsVisibleInRealMageComparison()
    {
        var setup = Setup();
        var gear = setup.Mage!.Character.Equipment;
        foreach (var id in Enumerable.Range(226930, 6))
        {
            var item = ForeverEquipmentCatalog.FindItem(id);
            gear.Items.Add(new() { SlotKey = item.AllowedSlots.Single(), ItemId = id });
        }
        var action = await new ForeverBulkUpgradesController().Search(new(setup,
            [new("head", 16686, "dungeon")], 2, 1), default);
        var report = Assert.IsType<UpgradeReport>(Assert.IsType<OkObjectResult>(action).Value);
        var result = Assert.Single(report.Results);
        Assert.Equal("hold", result.Status);
        Assert.Contains("Sorcerer's Regalia (6 pieces)", result.Direct!.LostBonuses);
        Assert.True(result.Direct.Delta < 0);
        Assert.Equal(6, gear.Items.Count);
    }

    [Fact]
    public async Task ActualMageGearUsesSameSeedsAndPreservesCurrentBuild()
    {
        var setup = Setup();
        var mage = setup.Mage!;
        var seed = mage.Seed;
        var action = await new ForeverBulkUpgradesController().Search(new(setup, [
            new("main-hand", 19102, "raid"),
            new("main-hand", 19102, "owned", 25080), // gloves
            new("head", 19102, "dungeon")], 2, 2), default);
        var report = Assert.IsType<UpgradeReport>(Assert.IsType<OkObjectResult>(action).Value);
        Assert.Empty(mage.Character.Equipment.Items);
        Assert.Equal(seed, mage.Seed);
        Assert.Equal(1, report.LoadoutsTested);
        Assert.Equal(4, report.InvalidLoadouts);
        Assert.Equal("invalid", report.Results[1].Status);
        Assert.Equal("invalid", report.Results[2].Status);
        Assert.Equal("now", report.Results[0].Status);
        var direct = report.Results[0].Direct!;
        Assert.True(direct.Delta > 0);
        Assert.NotNull(direct.StandardError);
        mage.Character.Equipment.Items.Add(new() { SlotKey = "main-hand", ItemId = 19102 });
        var first = new MageSimRunner().Run(mage);
        mage.Seed++;
        var second = new MageSimRunner().Run(mage);
        Assert.Equal((first.Dps + second.Dps) / 2, direct.Dps);
    }

    [Fact]
    public void SetBreakCanRequireCompanionsButCannotTakeCreditForUnrelatedGains()
    {
        var search = new BulkUpgradeSearch([
            new("head", 1, "raid"), new("legs", 2, "dungeon"),
            new("hands", 3, "raid"), new("neck", 4, "owned")], [100]);
        search.Record([0], [], [90]);
        search.Record([1], [], [105]);
        search.Record([0,1], [], [104]); // still worse than legs alone
        search.Record([0,2], [], [125]);
        var report = search.Report();
        Assert.Equal("raid", report.Results[0].Status);
        Assert.Equal("now", report.Results[1].Status);
        search.Record([0,1,3], [], [110]);
        var result = search.Report().Results[0];
        Assert.Equal("dungeon", result.Status);
        Assert.Equal(125, result.Best!.Dps);
        Assert.Equal(5, result.Recommended!.MarginalDelta);
        Assert.Null(result.Recommended.StandardError);
        search.Record([0,3], [], [101]);
        Assert.Equal("owned", search.Report().Results[0].Status);
    }

    [Fact]
    public void TwoHandedWeaponClearsOldOffhandAndPreservesBothEnchantSlots()
    {
        var items = BulkUpgradeSearch.Equip([new() { SlotKey = "off-hand" }],
            [new("main-hand", 19102, "owned", 123, 456)], [0], out var removed);
        Assert.Equal("off-hand", Assert.Single(removed));
        Assert.Equal(123, Assert.Single(items).EnchantSpellId);
        Assert.Equal(456, items[0].TemporaryEnchantSpellId);
    }

    [Fact]
    public async Task ExcessiveSearchAndMissingStrictRanksFailBeforeSampling()
    {
        var setup = Setup();
        var controller = new ForeverBulkUpgradesController();
        var many = ForeverSharedEquipmentResolver.Slots.Select(s => new UpgradeCandidate(s, 1, "owned")).ToArray();
        Assert.IsType<BadRequestObjectResult>(await controller.Search(new(setup, many, 100, 3), default));
        setup.ItemizedTalentRanks = null;
        Assert.IsType<BadRequestObjectResult>(await controller.Search(new(setup, [many[0]], 1), default));
        Assert.Equal(499, Assert.IsType<ObjectResult>(await controller.Search(
            new(setup, [many[0]], 1), new CancellationToken(true))).StatusCode);
    }

    [Fact]
    public async Task MageScalingValidatesBuildAndReplaysSameSeedsAtHitCap()
    {
        var setup = Setup();
        var controller = new ForeverBulkUpgradesController();
        var action = await controller.MageScaling(new(setup, 2), default);
        var report = Assert.IsType<ForeverBulkUpgradesController.ScalingReport>(
            Assert.IsType<OkObjectResult>(action).Value);
        Assert.Equal(6, report.Results.Count);
        Assert.True(report.Results.Single(x => x.Stat == "spell-power").Delta > 0);
        var hit = report.Results.Single(x => x.Stat == "spell-hit-chance-percent");
        Assert.Equal(0m, hit.Delta);
        Assert.Equal(0m, hit.StandardError);
        Assert.Empty(setup.Mage!.Character.Buffs.Selections);
        setup.ItemizedTalentRanks = null;
        Assert.IsType<BadRequestObjectResult>(await controller.MageScaling(new(setup, 2), default));
    }
}
