using WarcraftSim.Api.Simulation;
using Xunit;

namespace WarcraftSim.Tests.Consolidated;

public sealed partial class Cp175RogueClassWideExecution
{
    private static RogueSimRequest RaidPoisonRequest(Dictionary<string, int>? ranks = null)
    {
        var request = Request(ranks);
        request.UseRaidRotation = true;
        request.UseInstantPoison = true;
        request.MainHandPoison = request.OffHandPoison = "instant";
        request.Tuning.InstantPoisonChancePercent = 100m;
        request.TargetArmor = 3500m;
        return request;
    }

    [Fact]
    public void RaidPoisonUsesVenomOnTheTriggeringShankAndLivePowerOnBothHands()
    {
        var ranks = Assassination25();
        ranks["venom"] = 1;
        var h = new Harness(RaidPoisonRequest(ranks), 9, .5);
        h.Actor.Stats.Set("attack-power", 1000);
        h.At(0, () => h.Cast("shank"));
        h.At(1, () => h.Cast("sinister-strike"));
        h.At(7, () =>
        {
            h.Actor.Stats.Set("attack-power", 0);
            h.Cast("sinister-strike");
        });
        h.Run();
        Assert.Equal(new[] { 118.05m * 1.2m * 1.3m, 118.05m * 1.2m * 1.3m, 106m * 1.2m },
            h.Damage("instant-poison").Select(e => e.Amount!.Value));
    }

    [Fact]
    public void RaidPoisonRollsOnceOnBleedApplicationAndNeverOnTicks()
    {
        var h = new Harness(RaidPoisonRequest(), 18, .5);
        h.Points(4);
        h.At(4, () => h.Cast("rupture"));
        h.Run();
        Assert.Contains(h.Damage("rupture"), e => e.IsPeriodic);
        Assert.Equal(new decimal[] { 0, 1, 2, 3, 4 }, h.Damage("instant-poison").Select(e => e.TimeSeconds));
    }

    [Fact]
    public void DeathMarkSuppressesWeaponProcs()
    {
        var request = RaidSubtlety();
        request.UseInstantPoison = true;
        request.MainHandPoison = "instant";
        request.Tuning.InstantPoisonChancePercent = 100m;
        var h = new Harness(request, 12m, .5);
        h.Points(4);
        h.At(4, () => h.Cast("death-mark"));
        h.Run();
        Assert.Equal(new decimal[] { 0, 1, 2, 3 }, h.Damage("instant-poison").Select(e => e.TimeSeconds));
    }

    [Fact]
    public void RaidPoisonUsesSpellHitAndMaliceInsteadOfWeaponCrit()
    {
        var request = RaidPoisonRequest(new() { ["malice"] = 5 });
        request.Tuning.PhysicalCritPercent = 100;
        var h = new Harness(request, 4, .95);
        h.At(0, () => h.Cast("sinister-strike"));
        h.At(1, () =>
        {
            h.Actor.Stats.Set("spell-hit-chance-percent", 17);
            h.Cast("sinister-strike");
        });
        h.At(2, () =>
        {
            h.Actor.Stats.Set("spell-critical-chance-percent", 91);
            h.Cast("sinister-strike");
        });
        h.Run();
        var poisons = h.Damage("instant-poison");
        Assert.Equal(new[] { "miss", "hit", "critical" }, poisons.Select(e => e.ResultKey));
        Assert.Equal(poisons[1].Amount * 1.5m, poisons[2].Amount);
    }
}
