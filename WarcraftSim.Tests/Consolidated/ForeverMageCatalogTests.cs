using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Characters.Equipment;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageCatalogTests
{
    [Theory]
    [InlineData(12936,"wrist")]
    [InlineData(13142,"waist")]
    [InlineData(13358,"shoulder")]
    [InlineData(18521,"feet")]
    [InlineData(12939,"off-hand")]
    [InlineData(279259,"off-hand")]
    [InlineData(22514,"head")]
    public void MageCannotBypassArmorHandOrClassRestriction(int id,string slot)
    {
        var gear=new CharacterEquipmentLoadout { Items=[new(){ItemId=id,SlotKey=slot}] };
        Assert.Throws<ArgumentException>(()=>ForeverSharedEquipmentResolver.Resolve(gear,"Mage"));
    }

    [Fact]
    public void AstralthornDaggerKeepsConditionalDamageSeparate()
    {
        var gear=new CharacterEquipmentLoadout { Items=[new(){ItemId=278454,SlotKey="main-hand"}] };
        Assert.Equal(98,ForeverSharedEquipmentResolver.Resolve(gear,"mage").RawStats.Get("spell-power"));
        gear.EnemyType="elemental";
        Assert.Equal(126,ForeverSharedEquipmentResolver.Resolve(gear,"mage").RawStats.Get("spell-power"));
    }

    [Fact]
    public void ObservedSorcererGearHasSeparateIdsFromHistoricalSet()
    {
        var catalog = ForeverEquipmentCatalog.GetCatalog();
        var rows = catalog.Items.Where(i => i.SourceStatus.StartsWith("published-mage-",StringComparison.Ordinal)).ToArray();
        Assert.True(rows.Length >= 6200);
        Assert.True(rows.Count(i => i.ImplementationStatus=="static") >= 4000);
        var live = Enumerable.Range(226929,8).Select(ForeverEquipmentCatalog.FindItem).ToArray();
        Assert.All(live, i => {
            Assert.Equal("sorcerers-regalia-forever",i.SetKey);
            Assert.Equal("observed",i.VerificationStatus);
            Assert.True(ForeverEquipmentEligibility.Assess(i,"mage").CanExecute);
        });
        Assert.Equal("sorcerers-regalia",ForeverEquipmentCatalog.FindItem(22065).SetKey);
        Assert.Equal(21m,ForeverEquipmentCatalog.FindItem(226935).Stats["spell-power"]);
        var gear = new CharacterEquipmentLoadout {
            Items = live.Select(i=>new CharacterEquipmentItem{ItemId=i.Id,SlotKey=i.AllowedSlots.Single()}).ToList()
        };
        var result = ForeverSharedEquipmentResolver.Resolve(gear,"mage");
        Assert.Equal(137m,result.RawStats.Get("spell-power"));
        Assert.Equal(2m,result.RawStats.Get("spell-hit-chance-percent"));
        Assert.Equal(2m,result.RawStats.Get("spell-critical-chance-percent"));
        Assert.Throws<ArgumentException>(()=>ForeverSharedEquipmentResolver.Resolve(gear,"warrior"));
    }

    [Theory]
    [InlineData(25117,"spell-power",8)]
    [InlineData(25118,"mana-per-5",5)]
    [InlineData(25121,"spell-power",24)]
    [InlineData(25123,"mana-per-5",15)]
    [InlineData(28898,"spell-power",60)]
    public void OilAppliesToAWeaponOnceAndChecksTarget(int spell,string stat,int amount)
    {
        var gear=new CharacterEquipmentLoadout {
            Items=[new(){ItemId=278221,SlotKey="main-hand"}]
        };
        decimal Total() => ForeverSharedEquipmentResolver.Resolve(gear,"mage").RawStats.Get(stat);
        gear.EnemyType="undead";
        var baseline=Total();
        gear.Items[0].TemporaryEnchantSpellId=spell;
        Assert.Equal(baseline+amount,Total());
        if(spell==28898){
            gear.EnemyType="dragonkin";
            Assert.Equal(98m,Total());
        }
    }

    [Fact]
    public void RaidHotfixReplacesOlderValuesAndKeepsConditionalBonusesSeparate()
    {
        var blade=ForeverEquipmentCatalog.FindItem(278221);
        Assert.Equal("raid",blade.Acquisition);
        Assert.Equal(98m,blade.Stats["spell-power"]);
        Assert.Equal(26m,blade.Stats["spell-power-vs-undead"]);
        Assert.Equal(20m,ForeverEquipmentCatalog.FindItem(278280).Stats["spell-power"]);
        Assert.Equal(1.1m,ForeverEquipmentCatalog.FindItem(280451).Stats["spell-hit-chance-percent"]);
    }

    [Theory]
    [InlineData(1213626,"arcane-spell-power")]
    [InlineData(25078,"fire-spell-power")]
    [InlineData(25074,"frost-spell-power")]
    public void GlovesGrantOneSchoolBonus(int spellId,string stat)
    {
        var gear=new CharacterEquipmentLoadout {
            Items=[new(){ItemId=226930,SlotKey="hands",EnchantSpellId=spellId}]
        };
        Assert.Equal(20m,ForeverSharedEquipmentResolver.Resolve(gear,"mage").RawStats.Get(stat));
        Assert.Equal(175,ForeverEquipmentCatalog.GetCatalog().Enchants.Count);
    }

    [Theory]
    [InlineData(19950,"trinket1")]
    [InlineData(24358,"finger1")]
    [InlineData(18968,"finger1")]
    [InlineData(16795,"head")]
    public void UnsupportedEffectsTestItemsAndEraFallbackRemainReferenceOnly(int id,string slot)
    {
        var gear=new CharacterEquipmentLoadout { Items=[new(){ItemId=id,SlotKey=slot}] };
        Assert.False(ForeverEquipmentEligibility.Assess(ForeverEquipmentCatalog.FindItem(id),"mage").CanExecute);
        Assert.Throws<ArgumentException>(()=>ForeverSharedEquipmentResolver.Resolve(gear,"mage"));
    }
}
