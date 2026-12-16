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
    public async Task BisUsesCurrentMageBuildAndCanStartFromLevelFiveGear()
    {
        var setup = Setup();
        var mage = setup.Mage!;
        mage.Character.Equipment.Items.Add(new() { SlotKey="chest", ItemId=2572 });
        var baseline = new MageSimRunner().Run(mage).Dps;
        var controller = new ForeverBulkUpgradesController();
        var result = await controller.BestInSlot(new(setup, 1, true, true), default);
        var response = Assert.IsType<OkObjectResult>(result);
        var report = System.Text.Json.JsonSerializer.SerializeToElement(response.Value,
            System.Text.Json.JsonSerializerOptions.Web);
        Assert.Equal(baseline, report.GetProperty("baselineDps").GetDecimal());
        Assert.True(report.GetProperty("bestDps").GetDecimal() > baseline);
        Assert.InRange(report.GetProperty("tested").GetInt32(), 2, 300);
        Assert.Equal(2572, Assert.Single(mage.Character.Equipment.Items).ItemId);
        var items=report.GetProperty("items").EnumerateArray().ToArray();
        Assert.Contains(items, i=>i.GetProperty("enchantSpellId").ValueKind==System.Text.Json.JsonValueKind.Number);
        foreach(var i in items)
        {
            var item=ForeverEquipmentCatalog.FindItem(i.GetProperty("itemId").GetInt32());
            Assert.NotEqual("raid",item.Acquisition);
            Assert.NotEqual("client",item.VerificationStatus);
        }
        Assert.IsType<BadRequestObjectResult>(await controller.BestInSlot(new(setup, 21), default));
    }

    [Fact]
    public void BisTrialsDynamicRingsOutsideTheStaticShortlist()
    {
        var ring=ForeverEquipmentCatalog.FindItem(21190);
        var pool=ForeverEquipmentCatalog.GetCatalog().Items
            .Where(i=>i.AllowedSlots.Contains("finger1") && i.Stats.GetValueOrDefault("spell-power")>0)
            .Take(12).Append(ring).ToArray();
        Assert.True(pool.Length>6);
        var result=BestInSlotSearch.Run("mage",[],pool,
            (items,runs)=>[items.Any(i=>i.ItemId==21190) ? 125m : 100m],1,default);
        Assert.Equal(125m,result.Dps);
    }

    [Fact]
    public void BisCanFindSetThresholdFromEmptyGearEvenWhenSinglesLose()
    {
        var pool=Enumerable.Range(226929,8).Select(ForeverEquipmentCatalog.FindItem);
        var result=BestInSlotSearch.Run("mage",[],pool,
            (items,runs)=>[items.Count>=6 ? 120m : items.Count==0 ? 100m : 80m],1,default);
        Assert.Equal(120m,result.Dps);
        Assert.True(result.Items.Count>=6);
        Assert.Equal(100m,result.BaselineDps);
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BaselineTracksEquippedGearAndBothEnchantsAcrossComparisons(bool screen)
    {
        var setup = Setup();
        var mage = setup.Mage!;
        var gear = mage.Character.Equipment;
        gear.Items.Add(new() { SlotKey = "main-hand", ItemId = 19102, EnchantSpellId = 22749,
            TemporaryEnchantSpellId = 25122 });
        gear.Items.Add(new() { SlotKey = "chest", ItemId = 2572 }); // Red Linen Robe
        var search = new ForeverBulkUpgradesController.SearchRequest(setup,
            [new("main-hand", 19102, "owned"), new("chest", 3292, "owned")], 1, 2, screen);
        var controller = new ForeverBulkUpgradesController();
        async Task<UpgradeReport> Compare()
        {
            var action = await controller.Search(search, default);
            return Assert.IsType<UpgradeReport>(Assert.IsType<OkObjectResult>(action).Value);
        }
        var enchanted = await Compare();
        Assert.Equal(new MageSimRunner().Run(mage).Dps, enchanted.BaselineDps);
        Assert.True(enchanted.Results[0].Direct!.Delta < 0);
        gear.Items[0].EnchantSpellId = null;
        gear.Items[0].TemporaryEnchantSpellId = null;
        var plain = await Compare();
        Assert.Equal(enchanted.Results[0].Direct!.Dps, plain.BaselineDps);
        Assert.Equal(0m, plain.Results[0].Direct!.Delta);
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

    [Fact]
    public void LargeSearchKeepsEverySingleAndAllSubsetsOfFinalists()
    {
        var candidates = ForeverSharedEquipmentResolver.Slots.Take(10)
            .Select((s,i) => new UpgradeCandidate(s, i+1, "owned")).ToArray();
        Assert.Throws<ArgumentException>(() =>
            BulkUpgradeSearch.Combinations(candidates, 8, 20, default));
        var selections = BulkUpgradeSearch.Combinations(candidates, 8, 20, default, true);
        var scores = selections.Where(c => c.Length > 1)
            .ToDictionary(BulkUpgradeSearch.Mask, c => (decimal)c.Length);
        var budget = (10000 - scores.Count) / 20 - 1;
        var finalists = BulkUpgradeSearch.Shortlist(selections, scores, budget, default);
        Assert.Equal(10, finalists.Count(c => c.Length == 1));
        Assert.Contains(finalists, c => c.Length == 8);
        Assert.True((finalists.Count + 1) * 20 + scores.Count <= 10000);
        var masks = finalists.Select(BulkUpgradeSearch.Mask).ToHashSet();
        foreach (var mask in masks)
            for (uint sub = mask; sub != 0; sub = (sub-1) & mask)
                Assert.Contains(sub, masks);
        Assert.Throws<ArgumentException>(() =>
            BulkUpgradeSearch.Combinations(candidates, 8, 100, default, true));
    }

    [Fact]
    public void SourceRecommendationsRespectAvailabilityAndKeepEquippedOnTies()
    {
        var search = new BulkUpgradeSearch([
            new("head", 1, "owned"), new("legs", 2, "dungeon"), new("neck", 3, "raid")], [100]);
        search.Record([0], [], [100]);
        search.Record([1], [], [99]);
        search.Record([0,1], [], [105]);
        search.Record([2], [], [120]);
        var best = search.Report().BestBySource;
        Assert.Null(best["owned"]);
        Assert.Equal(new[] { 0,1 }, best["dungeon"]!.Changes);
        Assert.Equal(120, best["raid"]!.Dps);
    }

    [Fact]
    public async Task ScreenedFinalistsReuseExactSearchSeedsWithoutScreenSample()
    {
        var setup = Setup();
        var controller = new ForeverBulkUpgradesController();
        var request = new ForeverBulkUpgradesController.SearchRequest(setup, [
            new("main-hand", 19102, "owned", 22749), new("head", 16686, "dungeon")
        ], 3, 2);
        async Task<UpgradeReport> Run(bool screen) => Assert.IsType<UpgradeReport>(
            Assert.IsType<OkObjectResult>(await controller.Search(request with { Screen = screen }, default)).Value);
        var exact = await Run(false);
        var screened = await Run(true);
        Assert.Equal(1, screened.Screened);
        Assert.Equal(3, screened.LoadoutsTested);
        Assert.Equal(exact.BaselineDps, screened.BaselineDps);
        Assert.Equal(exact.Results.Select(r => r.Best!.Dps), screened.Results.Select(r => r.Best!.Dps));
        Assert.Equal(exact.Results.Select(r => r.Direct!.Dps), screened.Results.Select(r => r.Direct!.Dps));
    }
}
