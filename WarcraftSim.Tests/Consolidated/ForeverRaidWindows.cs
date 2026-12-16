using WarcraftSim.Api.Simulation;
using Xunit;

namespace WarcraftSim.Tests.Consolidated;

public sealed class ForeverRaidWindows
{
    [Theory]
    [InlineData(1272794, "frost", 1)]
    [InlineData(1287664, "arcane", 120)]
    [InlineData(1293889, "fire", 125)]
    [InlineData(1293889, "frost", 100)]
    [InlineData(1294510, "fire", 0)]
    public void WindowsAreHalfOpenAndSchoolSpecific(int id,string school,int percent)
    {
        var window = new BossDamageWindow { SpellId=id, Start=10, End=20 };
        Assert.Equal(1m,window.Multiplier(9.99m,school));
        Assert.Equal(percent/100m,window.Multiplier(10m,school));
        Assert.Equal(1m,window.Multiplier(20m,school));
    }

    [Fact]
    public void MageDamageChangesAndOverlapsAreRejected()
    {
        var request = MageSimRequest.CreatePreset("frost");
        request.DurationSeconds=30;
        request.SoloEncounter.Enabled=true;
        var runner = new MageSimRunner();
        var baseline=runner.Run(request).DamageDone;
        Assert.True(baseline>0);
        var window = new BossDamageWindow { SpellId=1287664, Start=0, End=30 };
        request.SoloEncounter.DamageWindows.Add(window);
        Assert.InRange(runner.Run(request).DamageDone/baseline,1.19m,1.21m);
        request.SoloEncounter.DamageWindows.Add(window);
        Assert.Throws<ArgumentException>(()=>runner.Run(request));
    }
}
