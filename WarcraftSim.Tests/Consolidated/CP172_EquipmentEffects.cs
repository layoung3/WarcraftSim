using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using WarcraftSim.Api.Controllers;
using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Characters.Equipment;
using WarcraftSim.Core.Simulation.Engine;
using Xunit;

namespace WarcraftSim.Tests.Consolidated;

public sealed class Cp172EquipmentEffectIntegration
{
    private static CharacterEquipmentLoadout Gear(params (string Slot,int Id,int? Permanent,int? Temporary)[] inputs) =>
        new(){Items=inputs.Select(x=>new CharacterEquipmentItem {
            SlotKey=x.Slot,ItemId=x.Id,EnchantSpellId=x.Permanent,
            TemporaryEnchantSpellId=x.Temporary
        }).ToList()};

    [Fact]
    public void PreraidArcanumAndArmorKitsApplyOncePerCompatiblePiece()
    {
        var bare=Gear(("head",226935,null,null),("legs",226933,null,null),
            ("chest",14152,null,null),("hands",226930,null,null),("feet",226931,null,null));
        var gear=Gear(("head",226935,22844,null),("legs",226933,22844,null),
            ("chest",14152,1254770,null),("hands",226930,1254770,null),("feet",226931,1254770,null));
        var before=ForeverSharedEquipmentResolver.Resolve(bare,"mage",60).RawStats;
        var after=ForeverSharedEquipmentResolver.Resolve(gear,"mage",60).RawStats;
        Assert.Equal(34m,after.Get("spell-power")-before.Get("spell-power"));
        Assert.Equal(120m,after.Get("bonus-armor")-before.Get("bonus-armor"));
        Assert.Contains("legs",ForeverEquipmentCatalog.FindEnchant(1254770).AllowedSlots);
        Assert.Throws<ArgumentException>(()=>ForeverSharedEquipmentResolver.Resolve(
            Gear(("head",226935,1254770,null)),"mage"));
        Assert.Throws<ArgumentException>(()=>ForeverSharedEquipmentResolver.Resolve(
            Gear(("hands",226930,22844,null)),"mage"));
    }

    [Fact]
    public void PermanentAndTemporaryWeaponEnchantsAreIndependentStatSources()
    {
        var gear=Gear(("main-hand",19102,22749,25122),("hands",22501,13815,null));
        var resolved=ForeverSharedEquipmentResolver.Resolve(gear,"mage",60);
        Assert.Equal(66m,resolved.RawStats.Get("spell-power")-ForeverEquipmentCatalog.FindItem(19102).Stats.GetValueOrDefault("spell-power")-ForeverEquipmentCatalog.FindItem(22501).Stats.GetValueOrDefault("spell-power"));
        Assert.Equal(1m,resolved.RawStats.Get("spell-critical-chance-percent")-
            ForeverEquipmentCatalog.FindItem(22501).Stats.GetValueOrDefault("spell-critical-chance-percent"));
        Assert.Equal(7m,resolved.RawStats.Get("agility"));
        Assert.Equal(2,resolved.Loadout.Items.Single(x=>x.ItemId==19102).Modifiers.Count);
        var noOil=Gear(("main-hand",19102,22749,null));
        Assert.Equal(30m,ForeverSharedEquipmentResolver.Resolve(noOil,"mage").RawStats.Get("spell-power")-
            ForeverEquipmentCatalog.FindItem(19102).Stats.GetValueOrDefault("spell-power"));
        Assert.Throws<ArgumentException>(()=>
            ForeverSharedEquipmentResolver.Resolve(Gear(("main-hand",19102,25122,null)),"mage"));
        Assert.Throws<ArgumentException>(()=>
            ForeverSharedEquipmentResolver.Resolve(Gear(("hands",22501,null,25122)),"mage"));
        Assert.Throws<ArgumentException>(()=>
            ForeverSharedEquipmentResolver.Resolve(Gear(("main-hand",19102,null,22749)),"mage"));
    }

    [Fact]
    public void EnchantsAndEffectsAreSearchableAndUnknownIdsAreRejected()
    {
        var controller=new ForeverEquipmentController();
        Assert.IsType<OkObjectResult>(controller.GetEnchant(22749));
        Assert.IsType<NotFoundObjectResult>(controller.GetEnchant(999999));
        var list=Assert.IsType<OkObjectResult>(controller.Enchants(slot:"main-hand",temporary:true));
        using(var j=JsonDocument.Parse(JsonSerializer.Serialize(list.Value)))
        {
            Assert.True(j.RootElement.GetProperty("total").GetInt32()>=1);
            Assert.Contains(j.RootElement.GetProperty("enchants").EnumerateArray(),
                e=>e.GetProperty("SpellId").GetInt32()==25122);
        }
        Assert.IsType<OkObjectResult>(controller.GetEffect("ephemeral-power"));
        Assert.IsType<NotFoundObjectResult>(controller.GetEffect("unknown-equipment-proc"));
        Assert.IsType<BadRequestObjectResult>(controller.Enchants(pageSize:9999));
        var resolve=Assert.IsType<OkObjectResult>(controller.Resolve(new ForeverEquipmentResolveRequest {
            ClassKey="mage",Level=60,Equipment=Gear(("trinket1",18820,null,null))
        }));
        using var data=JsonDocument.Parse(JsonSerializer.Serialize(resolve.Value));
        Assert.Contains(data.RootElement.GetProperty("equippedEffects").EnumerateArray(),
            x=>x.GetProperty("Key").GetString()=="ephemeral-power");
    }

    [Fact]
    public void CompatibleEnchantEndpointUsesRealItemTypeAndResolveShowsSelectedSources()
    {
        var controller=new ForeverEquipmentController();
        var invalid=controller.CompatibleEnchants(14152,"main-hand");
        Assert.IsType<BadRequestObjectResult>(invalid);
        var weapon=Assert.IsType<OkObjectResult>(
            controller.CompatibleEnchants(19102,"main-hand"));
        using(var json=JsonDocument.Parse(JsonSerializer.Serialize(weapon.Value)))
        {
            Assert.Contains(json.RootElement.GetProperty("enchants").EnumerateArray(),
                x=>x.GetProperty("SpellId").GetInt32()==13898);
        }
        var offHand=Assert.IsType<OkObjectResult>(
            controller.CompatibleEnchants(13340,"back"));
        using(var json=JsonDocument.Parse(JsonSerializer.Serialize(offHand.Value)))
        {
            Assert.DoesNotContain(json.RootElement.GetProperty("enchants").EnumerateArray(),
                x=>x.GetProperty("RequiresWeapon").GetBoolean());
        }
        var resolved=Assert.IsType<OkObjectResult>(controller.Resolve(
            new ForeverEquipmentResolveRequest{
                ClassKey="mage",Equipment=Gear(("main-hand",19102,22749,25122))
            }));
        using var payload=JsonDocument.Parse(JsonSerializer.Serialize(resolved.Value));
        Assert.Equal(2,payload.RootElement.GetProperty("equippedEnchants").GetArrayLength());
        Assert.True(payload.RootElement.TryGetProperty("unmodeledEquippedEffects",out _));
    }

    [Fact]
    public void ExpandedForeverPermanentEnchantsResolveByCatalogAndRejectWrongSlots()
    {
        var cases=new (int SpellId,string Slot,int ItemId,string Stat,decimal Value)[] {
            (25080,"hands",22501,"agility",15m),
            (1220624,"wrist",22502,"spell-power",16m),
            (1248661,"wrist",22502,"intellect",9m),
            (1248599,"wrist",22502,"agility",9m),
            (20025,"chest",14152,"stamina",4m),
            (20014,"back",22731,"fire-resistance",5m)
        };
        var catalog=ForeverEquipmentCatalog.GetCatalog();
        foreach(var entry in cases)
        {
            var enchant=ForeverEquipmentCatalog.FindEnchant(entry.SpellId);
            Assert.True(enchant.Modeled);
            Assert.False(enchant.IsTemporary);
            Assert.Equal(entry.Value,enchant.Stats[entry.Stat]);
            Assert.Single(enchant.AllowedSlots);
            Assert.Contains(entry.Slot,enchant.AllowedSlots);
            Assert.False(string.IsNullOrWhiteSpace(enchant.SourceUrl));
        }
        var allStats=ForeverEquipmentCatalog.FindEnchant(20025).Stats;
        foreach(var key in new[]{"strength","agility","stamina","intellect","spirit"})
            Assert.Equal(4m,allStats[key]);
        Assert.Equal(5,allStats.Count);
        var resist=ForeverEquipmentCatalog.FindEnchant(20014).Stats;
        foreach(var key in new[]{"arcane-resistance","fire-resistance","frost-resistance",
            "nature-resistance","shadow-resistance","holy-resistance"})
            Assert.Equal(5m,resist[key]);
        Assert.Equal(171,catalog.Enchants.Count(e=>!e.IsTemporary));
        Assert.Equal(6,catalog.Enchants.Count(e=>e.IsTemporary));
        // Slot validation is independent of client data and must fail closed.
        Assert.Throws<ArgumentException>(() =>
            ForeverSharedEquipmentResolver.Resolve(Gear(("chest",14152,25080,null)),"mage"));
        Assert.Throws<ArgumentException>(() =>
            ForeverSharedEquipmentResolver.Resolve(Gear(("chest",14152,20014,null)),"mage"));
    }

    [Fact]
    public void Pinned70707EnchantPromotionsPreserveIdsStatsAndActualSlotRules()
    {
        var expected=new (int Spell,int ClientId,string Slot,string Stat,decimal Value)[] {
            (1219580,7662,"main-hand","spell-power",65m),
            (1248607,8211,"main-hand","spell-power",55m),
            (1248636,8212,"main-hand","healing-power",100m),
            (1248668,8215,"main-hand","strength",25m),
            (1248460,8204,"wrist","agility",4m),
            (1248459,8208,"wrist","healing-power",8m),
            (1248498,8209,"wrist","spell-power",6m),
            (1249057,8218,"neck","spell-power",6m),
            (1249058,8219,"neck","healing-power",11m),
            (1219587,7667,"back","agility",5m)
        };
        foreach(var (spell,clientId,slot,stat,value) in expected)
        {
            var enchant=ForeverEquipmentCatalog.FindEnchant(spell);
            Assert.True(enchant.Modeled);
            Assert.Equal(clientId,enchant.ClientEnchantId);
            Assert.Equal(value,enchant.Stats[stat]);
            Assert.Contains(slot,enchant.AllowedSlots);
            Assert.Equal("1.60.1.70707",enchant.SourceBuild);
            Assert.Contains("provisional",enchant.VerificationStatus);
        }
        var twoHand=ForeverSharedEquipmentResolver.Resolve(
            Gear(("main-hand",19102,1219580,null)),"mage");
        Assert.Equal(65m,twoHand.RawStats.Get("spell-power")-
            ForeverEquipmentCatalog.FindItem(19102).Stats.GetValueOrDefault("spell-power"));
        Assert.Throws<ArgumentException>(()=>ForeverSharedEquipmentResolver.Resolve(
            Gear(("main-hand",12940,1219580,null)),"warrior"));
        Assert.Throws<ArgumentException>(()=>ForeverSharedEquipmentResolver.Resolve(
            Gear(("back",13340,1219580,null)),"mage"));
        var controller=new ForeverEquipmentController();
        var onStaff=Assert.IsType<OkObjectResult>(
            controller.CompatibleEnchants(19102,"main-hand"));
        using(var json=JsonDocument.Parse(JsonSerializer.Serialize(onStaff.Value)))
            Assert.Contains(json.RootElement.GetProperty("enchants").EnumerateArray(),
                x=>x.GetProperty("SpellId").GetInt32()==1219580);
        var onSword=Assert.IsType<OkObjectResult>(
            controller.CompatibleEnchants(12940,"main-hand"));
        using(var json=JsonDocument.Parse(JsonSerializer.Serialize(onSword.Value)))
            Assert.DoesNotContain(json.RootElement.GetProperty("enchants").EnumerateArray(),
                x=>x.GetProperty("SpellId").GetInt32()==1219580);
    }

    [Fact]
    public void Cp172DoesNotReregisterCanonicalSuperiorAgilityEnchant()
    {
        var overlay=ForeverEquipmentEffectsCatalog.GetCatalog();
        var registered=ForeverEquipmentCatalog.GetCatalog();
        Assert.DoesNotContain(overlay.Enchants,x=>x.SpellId==25080);
        Assert.Single(registered.Enchants,x=>x.SpellId==25080);
        var existing=ForeverEquipmentCatalog.FindEnchant(25080);
        Assert.Equal("Enchant Gloves - Superior Agility",existing.Name);
        Assert.Equal(15m,existing.Stats["agility"]);
        Assert.Equal(new[]{"hands"},existing.AllowedSlots);
        var resolved=ForeverSharedEquipmentResolver.Resolve(
            Gear(("hands",22501,25080,null)),"mage");
        Assert.Equal(15m,resolved.RawStats.Get("agility")-
            ForeverEquipmentCatalog.FindItem(22501).Stats.GetValueOrDefault("agility"));
        Assert.Equal(9,overlay.Items.Count);
        Assert.Contains(overlay.Items,x=>x.Id==18820);
        Assert.Contains(overlay.Items,x=>x.Id==22954);
    }

    [Fact]
    public void AdditiveCatalogDuplicateItemAndEnchantIdsFailClosedWithExactId()
    {
        var baseline=new ForeverEquipmentCatalogDocument {
            Items=[new ForeverEquipmentItem{Id=18820}],
            Enchants=[new ForeverEquipmentEnchant{SpellId=25080}]
        };
        var distinct=new ForeverEquipmentEffectsDocument {
            Items=[new ForeverEquipmentItem{Id=22954}],
            Enchants=[new ForeverEquipmentEnchant{SpellId=20025}]
        };
        ForeverEquipmentCatalog.ValidateAdditiveIdentifiers(baseline,distinct);
        var duplicateItem=new ForeverEquipmentEffectsDocument {
            Items=[new ForeverEquipmentItem{Id=18820}]
        };
        var itemError=Assert.Throws<InvalidOperationException>(()=>
            ForeverEquipmentCatalog.ValidateAdditiveIdentifiers(baseline,duplicateItem));
        Assert.Contains("item ID 18820",itemError.Message);
        var duplicateEnchant=new ForeverEquipmentEffectsDocument {
            Enchants=[new ForeverEquipmentEnchant{SpellId=25080}]
        };
        var enchantError=Assert.Throws<InvalidOperationException>(()=>
            ForeverEquipmentCatalog.ValidateAdditiveIdentifiers(baseline,duplicateEnchant));
        Assert.Contains("enchant spell ID 25080",enchantError.Message);
        var withinOverlay=new ForeverEquipmentEffectsDocument {
            Items=[new ForeverEquipmentItem{Id=22954},new ForeverEquipmentItem{Id=22954}]
        };
        Assert.Throws<InvalidOperationException>(()=>
            ForeverEquipmentCatalog.ValidateAdditiveIdentifiers(baseline,withinOverlay));
    }

    [Fact]
    public void AdditionalForeverEnchantsUseVerifiedValuesAndStrictSlotExclusivity()
    {
        var bracerSpell=ForeverEquipmentCatalog.FindEnchant(1217189);
        var glovesStrength=ForeverEquipmentCatalog.FindEnchant(20013);
        var bootsAgility=ForeverEquipmentCatalog.FindEnchant(20023);
        Assert.Equal(12m,bracerSpell.Stats["spell-power"]);
        Assert.Equal(10m,glovesStrength.Stats["strength"]); // Forever, not Classic +7.
        Assert.Equal(7m,bootsAgility.Stats["agility"]);
        Assert.Equal(7655,bracerSpell.ClientEnchantId);
        Assert.Equal(8207,glovesStrength.ClientEnchantId);
        Assert.Equal(1887,bootsAgility.ClientEnchantId);
        var gloves=ForeverSharedEquipmentResolver.Resolve(
            Gear(("hands",22501,20013,null)),"mage");
        Assert.Equal(10m,gloves.RawStats.Get("strength")-
            ForeverEquipmentCatalog.FindItem(22501).Stats.GetValueOrDefault("strength"));
        var boots=ForeverSharedEquipmentResolver.Resolve(
            Gear(("feet",22500,20023,null)),"mage");
        Assert.Equal(7m,boots.RawStats.Get("agility")-
            ForeverEquipmentCatalog.FindItem(22500).Stats.GetValueOrDefault("agility"));
        Assert.Throws<ArgumentException>(()=>ForeverSharedEquipmentResolver.Resolve(
            Gear(("chest",14152,20013,null)),"mage"));
        Assert.Throws<ArgumentException>(()=>ForeverSharedEquipmentResolver.Resolve(
            Gear(("hands",22501,20013,null),("hands",22501,25080,null)),"mage"));
        Assert.Throws<ArgumentException>(()=>ForeverSharedEquipmentResolver.Resolve(
            Gear(("hands",22501,20013,25122)),"mage"));
    }

    [Fact]
    public void BracerSpellPowerEnchantsModifyActualMageAndWarlockSpellDamage()
    {
        MageSimRequest Mage(bool enchanted)
        {
            var request=MageSimRequest.CreatePreset("fire");
            request.DurationSeconds=35m;
            request.TargetMaximumHealth=1000000m;
            request.BaseSpellHitPercent=100m;
            request.SpellCritPercent=0m;
            request.Character.Equipment=Gear(("wrist",22503,enchanted?1217189:null,null));
            return request;
        }
        WarlockSimRequest Warlock(bool enchanted)
        {
            var request=WarlockSimRequest.CreatePreset("destruction");
            request.DurationSeconds=35m;
            request.TargetMaximumHealth=1000000m;
            request.BaseSpellHitPercent=100m;
            request.SpellCritPercent=0m;
            request.EnablePet=false;
            request.Character.Equipment=Gear(("wrist",22511,enchanted?1220624:null,null));
            return request;
        }
        var mageBase=new MageSimRunner().Run(Mage(false));
        var mageBuffed=new MageSimRunner().Run(Mage(true));
        Assert.True(mageBuffed.DamageDone>mageBase.DamageDone);
        Assert.Equal(mageBuffed.DamageDone,new MageSimRunner().Run(Mage(true)).DamageDone);
        var lockBase=new WarlockSimRunner().Run(Warlock(false));
        var lockBuffed=new WarlockSimRunner().Run(Warlock(true));
        Assert.True(lockBuffed.WarlockDamage>lockBase.WarlockDamage);
        Assert.Equal(lockBuffed.DamageDone,new WarlockSimRunner().Run(Warlock(true)).DamageDone);
    }

    [Fact]
    public void WeaponEnchantsRequireAnActualWeaponAndCannotBeAppliedToShields()
    {
        var staff=ForeverEquipmentCatalog.FindItem(19102);
        var swordEnchant=ForeverEquipmentCatalog.FindEnchant(22749);
        var fiery=ForeverEquipmentCatalog.FindEnchant(13898);
        var oil=ForeverEquipmentCatalog.FindEnchant(25122);
        Assert.True(swordEnchant.RequiresWeapon);
        Assert.True(fiery.RequiresWeapon);
        Assert.True(oil.RequiresWeapon);
        ForeverEquipmentCatalog.ValidateEnchantTarget(staff,swordEnchant,"main-hand");
        var shield=new ForeverEquipmentItem {Id=900000,Name="Synthetic shield",
            AllowedSlots=["off-hand"],ItemClass="armor",ItemSubclass="shield",
            ShieldBlockValue=10m};
        var held=new ForeverEquipmentItem {Id=900001,Name="Synthetic held item",
            AllowedSlots=["off-hand"]};
        foreach(var enchant in new[]{swordEnchant,fiery,oil})
        {
            var exception=Assert.Throws<ArgumentException>(()=>
                ForeverEquipmentCatalog.ValidateEnchantTarget(shield,enchant,"off-hand"));
            Assert.Contains("requires a weapon",exception.Message);
            Assert.Throws<ArgumentException>(()=>
                ForeverEquipmentCatalog.ValidateEnchantTarget(held,enchant,"off-hand"));
        }
        var gloveEnchant=ForeverEquipmentCatalog.FindEnchant(25080);
        Assert.False(gloveEnchant.RequiresWeapon);
        ForeverEquipmentCatalog.ValidateEnchantTarget(
            ForeverEquipmentCatalog.FindItem(22501),gloveEnchant,"hands");
    }

    [Fact]
    public void ExistingStaticSetBonusRequiresEntireThresholdAndDisappearsWithoutPiece()
    {
        var legs=ForeverSharedEquipmentResolver.Resolve(
            Gear(("legs",15062,null,null)),"hunter",60);
        var hands=ForeverSharedEquipmentResolver.Resolve(
            Gear(("hands",15063,null,null)),"hunter",60);
        var both=ForeverSharedEquipmentResolver.Resolve(
            Gear(("legs",15062,null,null),("hands",15063,null,null)),"hunter",60);
        var bonus=both.RawStats.Get("hit-chance-percent")-
            legs.RawStats.Get("hit-chance-percent")-
            hands.RawStats.Get("hit-chance-percent");
        Assert.Equal(2m,bonus);
        Assert.Contains(both.Loadout.Items.SelectMany(x=>x.Modifiers),
            x=>x.ModifierType=="set-bonus" && x.ModifierKey=="devilsaur-armor");
        Assert.DoesNotContain(legs.Loadout.Items.SelectMany(x=>x.Modifiers),
            x=>x.ModifierType=="set-bonus");
        Assert.DoesNotContain(hands.Loadout.Items.SelectMany(x=>x.Modifiers),
            x=>x.ModifierType=="set-bonus");
    }

    [Fact]
    public void EphemeralPowerUsesSharedAuraLifecycleAndActualMageDamage()
    {
        MageSimRequest Configure(bool selected)
        {
            var request=MageSimRequest.CreatePreset("fire");
            request.DurationSeconds=36m;
            request.TargetMaximumHealth=1000000m;
            request.BaseSpellHitPercent=100m;
            request.SpellCritPercent=0m;
            request.CaptureTimeline=true;
            if(selected)request.Character.Equipment=Gear(("trinket1",18820,null,null));
            return request;
        }
        var before=new MageSimRunner().Run(Configure(false));
        var withGear=Configure(true);
        var after=new MageSimRunner().Run(withGear);
        Assert.True(after.DamageDone>before.DamageDone);
        Assert.Equal(1m,after.Run.CustomMetrics["equipment-ephemeral-power@trinket1-activations"]);
        Assert.Contains(after.Run.Timeline,x=>x.Type==CombatEventType.AuraApplied &&
            x.EffectKey=="ephemeral-power@trinket1");
        Assert.Contains(after.Run.Timeline,x=>x.Type==CombatEventType.AuraRemoved &&
            x.EffectKey=="ephemeral-power@trinket1");
        Assert.Equal(after.DamageDone,new MageSimRunner().Run(withGear).DamageDone);
    }

    [Fact]
    public void EphemeralPowerChangesActualWarlockOwnerDamageWithoutPetProcs()
    {
        WarlockSimRequest Configure(bool selected)
        {
            var request=WarlockSimRequest.CreatePreset("demonology");
            request.DurationSeconds=40m;
            request.TargetMaximumHealth=1000000m;
            request.BaseSpellHitPercent=100m;
            request.SpellCritPercent=0m;
            request.EnablePet=true;
            request.PetType="imp";
            request.PrePullSacrificedDemon=null;
            if(selected)request.Character.Equipment=Gear(("trinket1",18820,null,null));
            return request;
        }
        var plain=new WarlockSimRunner().Run(Configure(false));
        var buffed=new WarlockSimRunner().Run(Configure(true));
        Assert.True(buffed.WarlockDamage>plain.WarlockDamage);
        Assert.True(buffed.PetDamage>=0m);
        Assert.Equal(1m,buffed.Run.CustomMetrics["equipment-ephemeral-power@trinket1-activations"]);
        Assert.Equal(buffed.DamageDone,buffed.WarlockDamage+buffed.PetDamage);
    }

    [Fact]
    public void EphemeralPowerRespectsNinetySecondCooldownAndExpiresAfterFifteenSeconds()
    {
        var request=MageSimRequest.CreatePreset("fire");
        request.DurationSeconds=116m;request.TargetMaximumHealth=5000000m;
        request.Character.Equipment=Gear(("trinket1",18820,null,null));
        request.CaptureTimeline=true;
        var response=new MageSimRunner().Run(request);
        Assert.Equal(2m,response.Run.CustomMetrics["equipment-ephemeral-power@trinket1-activations"]);
        var starts=response.Run.Timeline.Where(x=>x.Type==CombatEventType.AuraApplied &&
            x.EffectKey=="ephemeral-power@trinket1").Select(x=>x.TimeSeconds).ToArray();
        Assert.Equal(new[]{0m,90m},starts);
        Assert.Equal(2,response.Run.Timeline.Count(x=>x.Type==CombatEventType.AuraRemoved &&
            x.EffectKey=="ephemeral-power@trinket1"));
    }

    [Fact]
    public void KissOfTheSpiderOnUseReschedulesOwnerRangedSwingsAndExpires()
    {
        MarksmanshipHunterSimRequest Setup(bool equip)
        {
            var request=new MarksmanshipHunterSimRequest {
                DurationSeconds=35m,TargetMaximumHealth=9000000m,
                HasPet=false,UseRapidFire=false,UseAimedShot=false,
                UseSniperShot=false,UseMultiShot=false,UseArcaneShot=false,
                UseSerpentSting=false,CaptureTimeline=true
            };
            request.Tuning.HitChancePercent=100m;
            request.Tuning.CriticalChancePercent=0m;
            if(equip)request.Equipment=Gear(("trinket1",22954,null,null));
            return request;
        }
        var baseRun=new MarksmanshipHunterSimRunner().Run(Setup(false));
        var run=new MarksmanshipHunterSimRunner().Run(Setup(true));
        decimal[] Hits(MarksmanshipHunterSimResponse result)=>
            result.Run.Timeline.Where(x=>x.Type==CombatEventType.Damage &&
                x.SourceActorKey=="hunter" && x.AbilityKey=="auto-shot" &&
                x.Amount>0m).Select(x=>x.TimeSeconds).ToArray();
        var regular=Hits(baseRun);var hasted=Hits(run);
        Assert.True(regular.Length>4 && hasted.Length>4);
        Assert.True(hasted[2]-hasted[1] < regular[2]-regular[1]);
        Assert.Contains(run.Run.Timeline,x=>x.Type==CombatEventType.AuraRemoved &&
            x.EffectKey=="kiss-of-the-spider@trinket1");
        Assert.Equal(1m,run.Run.CustomMetrics["equipment-kiss-of-the-spider@trinket1-activations"]);
        Assert.Equal(run.DamageDone,new MarksmanshipHunterSimRunner().Run(Setup(true)).DamageDone);
    }

    [Fact]
    public void TwoOnUseTrinketsRespectSharedCooldownAndIndependentDurations()
    {
        var request=MageSimRequest.CreatePreset("fire");
        request.DurationSeconds=40m;
        request.TargetMaximumHealth=9000000m;
        request.CaptureTimeline=true;
        request.Character.Equipment=Gear(("trinket1",18820,null,null),
                                         ("trinket2",22954,null,null));
        var run=new MageSimRunner().Run(request);
        var ephemeral=run.Run.Timeline.Where(x=>x.Type==CombatEventType.AuraApplied &&
            x.EffectKey=="ephemeral-power@trinket1").Select(x=>x.TimeSeconds).ToArray();
        var spider=run.Run.Timeline.Where(x=>x.Type==CombatEventType.AuraApplied &&
            x.EffectKey=="kiss-of-the-spider@trinket2").Select(x=>x.TimeSeconds).ToArray();
        Assert.Equal(new[]{0m},ephemeral);
        Assert.Equal(new[]{15m},spider);
        Assert.Contains(run.Run.Timeline,x=>x.Type==CombatEventType.AuraRemoved &&
            x.EffectKey=="kiss-of-the-spider@trinket2" && x.TimeSeconds==30m);
        Assert.Equal(1m,run.Run.CustomMetrics["equipment-ephemeral-power@trinket1-activations"]);
        Assert.Equal(1m,run.Run.CustomMetrics["equipment-kiss-of-the-spider@trinket2-activations"]);
    }

    [Fact]
    public void RobeOfArchmageOnUseRestoresRealManaWithoutInventingFullManaProc()
    {
        var request=MageSimRequest.CreatePreset("fire");
        request.DurationSeconds=35m;
        request.TargetMaximumHealth=1000000m;
        request.StartingManaPercent=20m;
        request.CaptureTimeline=true;
        request.Character.Equipment=Gear(("chest",14152,null,null));
        var run=new MageSimRunner().Run(request);
        var generated=run.Run.Timeline.Where(x=>x.Type==CombatEventType.ResourceChanged &&
            x.AbilityKey=="equipment-robe-of-archmage-mana@chest" &&
            x.ResourceKey=="mana" && x.Amount>0m).ToArray();
        var one=Assert.Single(generated);
        Assert.InRange(one.Amount!.Value,375m,625m);
        Assert.NotNull(one.ResourceTotalAfter);
        Assert.Equal(1m,run.Run.CustomMetrics["equipment-robe-of-archmage-mana@chest-activations"]);
        Assert.Equal("modeled",ForeverEquipmentCatalog.FindItem(14152).Effects
            .Single(x=>x.SpellId==18385).ExecutionStatus);
        Assert.Equal(run.DamageDone,new MageSimRunner().Run(request).DamageDone);
    }

    [Fact]
    public void FieryMeleeEnchantNeverProcsFromRangedAutosOrCompanionHits()
    {
        var request=new MarksmanshipHunterSimRequest {
            DurationSeconds=90m,TargetMaximumHealth=9000000m,
            HasPet=true,PetFamily="cat",UseAimedShot=false,UseSniperShot=false,
            UseMultiShot=false,UseArcaneShot=false,UseSerpentSting=false,
            UseRapidFire=false,CaptureTimeline=true,
            Equipment=Gear(("main-hand",279259,13898,null))
        };
        request.Tuning.HitChancePercent=100m;
        request.Tuning.CriticalChancePercent=0m;
        var run=new MarksmanshipHunterSimRunner().Run(request);
        Assert.True(run.PetDamage>0m);
        Assert.Contains(run.Run.Timeline,x=>x.Type==CombatEventType.Damage &&
            x.AbilityKey=="auto-shot" && x.SourceActorKey=="hunter");
        Assert.DoesNotContain(run.Run.Timeline,x=>x.Type==CombatEventType.Damage &&
            x.AbilityKey=="equipment-fiery-weapon@main-hand");
        Assert.False(run.Run.CustomMetrics.ContainsKey("equipment-fiery-weapon@main-hand-activations"));
        Assert.Equal(run.DamageDone,new MarksmanshipHunterSimRunner().Run(request).DamageDone);
    }

    [Fact]
    public void FieryWeaponHasSourcedDamageAndProvisionalPpmWithoutPetOwnership()
    {
        var source=ForeverEquipmentEffectsCatalog.GetCatalog();
        var fiery=Assert.Single(source.Effects,x=>x.EnchantSpellId==13898);
        Assert.Equal(40m,fiery.Damage);
        Assert.Equal(6m,fiery.ProcsPerMinute);
        Assert.True(fiery.Provisional);
        var crusader=Assert.Single(source.Effects,x=>x.EnchantSpellId==20034);
        Assert.False(crusader.Modeled);
        Assert.True(crusader.Provisional);
        var request=new SurvivalHunterSimRequest {
            CombatMode="melee",DurationSeconds=100m,
            TargetMaximumHealth=9000000m,UseFireTraps=false,
            UseFrostTraps=false,HasPet=false,CaptureTimeline=true
        };
        request.Equipment=Gear(("main-hand",279259,13898,null));
        request.Tuning.HitChancePercent=100m;
        request.Tuning.TargetDodgePercent=0m;
        request.Tuning.TargetParryPercent=0m;
        var result=new SurvivalHunterSimRunner().Run(request);
        Assert.Contains(result.Run.Timeline,x=>x.Type==CombatEventType.Damage &&
            x.AbilityKey=="equipment-fiery-weapon@main-hand" && x.Amount>0m);
        Assert.True(result.Run.CustomMetrics["equipment-fiery-weapon@main-hand-activations"]>0m);
        var procDamage=result.Run.Timeline.Where(x=>x.Type==CombatEventType.Damage &&
            x.AbilityKey=="equipment-fiery-weapon@main-hand" && x.Amount>0m)
            .Sum(x=>x.Amount??0m);
        Assert.Equal(procDamage,result.Run.CustomMetrics["equipment-fiery-weapon@main-hand-damage"]);
        Assert.DoesNotContain(result.Run.Timeline,x=>x.AbilityKey is not null &&
            x.AbilityKey.StartsWith("equipment-") && x.SourceActorKey=="hunter-pet");
    }
}
