using WarcraftSim.Api.Simulation;
using Xunit;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverMageFamiliarTests
{
    private const string Cat = "scroll-of-cat-familiar";

    [Fact]
    public void FamiliarHasDistinctIntellectAuraAndMageRestriction()
    {
        var selection=new ForeverExternalModifierSelection {
            Buffs=["arcane-intellect"], Consumables=[Cat]
        };
        var effect=Assert.Single(ForeverExternalModifierCatalog.Resolve(selection,60), x=>x.Key==Cat);
        Assert.Equal(277493,effect.ItemId);
        Assert.Equal(1302303,effect.SpellId);
        Assert.Equal(3600m,effect.DurationSeconds);
        Assert.Equal(43m,ForeverExternalModifierCatalog.SumSelfRawStats(selection,60)["intellect"]);
        Assert.Throws<ArgumentException>(()=>ForeverExternalModifierCatalog.ApplyToProfile(
            new() { Level=60, ClassKey="warlock" }, selection));
        Assert.Throws<ArgumentException>(()=>ForeverExternalModifierCatalog.Resolve(
            new() { Consumables=[Cat] },24));
        selection.Consumables.Add(Cat);
        Assert.Throws<ArgumentException>(()=>ForeverExternalModifierCatalog.Resolve(selection,60));
    }

    [Fact]
    public void FamiliarEntersMageManaBeforeArcaneMind()
    {
        var request=MageSimRequest.CreatePreset("arcane");
        request.DurationSeconds=10;
        request.Talents.Ranks["arcane-mind"]=5;
        var runner=new MageSimRunner();
        var original=runner.Run(request);
        request.ExternalModifiers.Consumables.Add(Cat);
        var familiar=runner.Run(request);
        Assert.Equal(12m*1.10m*15m,familiar.MaximumMana-original.MaximumMana);
    }
}
