using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Characters.Equipment;
using WarcraftSim.Data.Forever.Simulation;
using Xunit;

namespace WarcraftSim.Tests.Consolidated;

public class MageGearConditionsTests
{
    private static CharacterEquipmentLoadout Load(params int[] ids) => new() {
        Items = ids.Select(id=>new CharacterEquipmentItem {
            SlotKey=ForeverEquipmentCatalog.FindItem(id).AllowedSlots.First(), ItemId=id
        }).ToList()
    };

    [Fact]
    public void SorcererThresholdsCountOnceAndRecomputeWhenGearChanges()
    {
        var gear=Load(226929,226930,226931,226932,226933,226934,226935,226936,13141);
        for(var n=8;n>=1;n--)
        {
            var stats=ForeverSharedEquipmentResolver.Resolve(gear,"mage").RawStats;
            var basePower=gear.Items.Sum(i=>ForeverEquipmentCatalog.FindItem(i.ItemId!.Value).Stats.GetValueOrDefault("spell-power"));
            Assert.Equal(n>=6?23m:0m,stats.Get("spell-power")-basePower);
            Assert.Equal(n>=4?1m:0m,stats.Get("mage-set-energize"));
            Assert.Equal(n>=3?11m:3m,stats.Get("mp5"));
            gear.Items.RemoveAt(n-1);
        }
    }

    [Fact]
    public void EnemyAndCustomBonusesRequireAllConditionsAndEquippedItem()
    {
        var gear=Load(6695);
        gear.ConditionalStats.Add(new() {
            ItemId=6695,EnemyType="undead",Biome="cave",Modifier="night",Stats=new(){["spell-power"]=50}
        });
        decimal Power()=>ForeverSharedEquipmentResolver.Resolve(gear,"mage").RawStats.Get("spell-power");
        Assert.Equal(5m,Power());
        gear.EnemyType="Undead";
        Assert.Equal(17m,Power());
        gear.Biome="Cave";
        Assert.Equal(17m,Power());
        gear.Modifiers.Add("night");
        Assert.Equal(67m,Power());
        gear.EnemyType="Demon";
        Assert.Equal(5m,Power());
        gear.Items.Clear();
        Assert.Equal(0m,Power());
    }

    [Fact]
    public void BiomeAndEnemySubtypesChangeOnlyConditionalPortion()
    {
        var gear=Load(12930,278976);
        decimal Power()=>ForeverSharedEquipmentResolver.Resolve(gear,"mage").RawStats.Get("spell-power");
        Assert.Equal(36m,Power());
        gear.Biome="marsh";
        Assert.Equal(51m,Power());
        gear.EnemyType="orc";
        Assert.Equal(81m,Power());
        gear.Biome="forest";
        Assert.Equal(66m,Power());
    }

    [Fact]
    public void CatalogManaRegenStacksWithMagebloodAndSorcererBonus()
    {
        var request=new MageSimRequest();
        request.Character.Equipment=Load(226929,226930,226931,13141);
        var profile=ForeverEquipmentStatBridge.ResolveProfile(
            ForeverExternalModifierCatalog.ApplyToProfile(request.Character,new(){Consumables=["mageblood-elixir"]}));
        var stats=ForeverCharacterSimulationRuntimeCalculatorFactory.CreateStandard(_=>1m).Calculate(profile).EffectiveStats;
        Assert.Equal(request.Character.BaseStats.Get("mp5")+3m+8m+12m,stats.Get("mp5"));
    }

    [Fact]
    public void MageSetProcReturnsRealManaAtFourPieces()
    {
        var request=new MageSimRequest {DurationSeconds=180,StartingManaPercent=80};
        request.Character.Equipment=Load(226929,226930,226931,226932);
        var events=Enumerable.Range(1,10).SelectMany(seed=>{
            request.Seed=seed;
            return new MageSimRunner().Run(request).Run.Timeline;
        });
        Assert.Contains(events,x=>x.AbilityKey=="mage-set-energize" && x.Amount==200m);
    }
}
