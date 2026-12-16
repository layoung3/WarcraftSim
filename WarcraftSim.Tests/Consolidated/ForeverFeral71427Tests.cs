using WarcraftSim.Data.Forever.Druid;
using Xunit;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverFeral71427Tests
{
    [Theory]
    [InlineData("natural-reaction")]
    [InlineData("rend-and-tear")]
    public void DirectFeralBuildsAcceptFiveRanks(string key)
    {
        var talents = new ForeverFeralDruidTalents();
        talents.Ranks[key] = 5;
        talents.Validate();
        Assert.Equal(5, ForeverFeralDruidTalents.SupportedTalentMetadata.Single(t => t.Key == key).MaxRank);
        talents.Ranks[key] = 6;
        Assert.Throws<ArgumentException>(() => talents.Validate());
    }

    [Theory]
    [InlineData(0, 60, 4000)]
    [InlineData(1, 45, 4500)]
    [InlineData(2, 30, 5000)]
    public void BrutalImpactChangesBashCooldownAndStun(int rank, int cooldown, int milliseconds)
    {
        var talents = new ForeverFeralDruidTalents();
        talents.Ranks["brutal-impact"] = rank;
        var bash = ForeverFeralDruidSpellbook.Create(talents, new()).Single(a => a.Key == "bash");
        Assert.Equal((decimal)cooldown, bash.CooldownSeconds);
        Assert.Equal(milliseconds / 1000m, bash.Effects.Single().DurationSeconds);
    }
}
