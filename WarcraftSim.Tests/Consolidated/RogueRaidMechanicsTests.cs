using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed partial class Cp175RogueClassWideExecution
{
    private static RogueSimRequest RaidSubtlety()
    {
        var ranks = Subtlety25();
        ranks["boot-knife"] = 5;
        ranks["death-mark"] = 1;
        ranks["coup-de-grace"] = 3;
        var request = Request(ranks);
        request.UseRaidRotation = true;
        request.Specialization = request.Character.SpecializationKey = "subtlety";
        return request;
    }

    [Fact]
    public void RaidDeathMarkStoresOnlyOwnPhysicalHitsAndAppliesCoupOnce()
    {
        var h = new Harness(RaidSubtlety(), 12);
        h.Points(5);
        h.At(5, () => h.Cast("death-mark"));
        h.At(6, () => h.Cast("ghostly-strike"));
        h.At(7, () => h.Cast("garrote"));
        h.At(8, () =>
        {
            foreach (var (key, school) in new[] { ("instant-poison", "nature"), ("windfury-totem-extra", "physical") })
                h.Context.EmitEvent(new()
                {
                    Type = CombatEventType.Damage, TimeSeconds = h.Context.CurrentTimeSeconds,
                    SourceActorKey = "rogue", TargetActorKey = "target", AbilityKey = key,
                    SchoolKey = school, Amount = 9999
                });
        });
        h.Run();

        var strike = Assert.Single(h.Damage("ghostly-strike")).Amount!.Value;
        var bleed = Assert.Single(h.Damage("garrote"), e => e.IsPeriodic).Amount!.Value;
        var expected = (strike + 2m * bleed) * .12m * 5 * 1.2m;
        Assert.Equal(expected, h.Combat.ClassWide!.DeathMarkStored);
        Assert.Equal(expected, Assert.Single(h.Damage("death-mark-damage")).Amount);
    }

    [Fact]
    public void RaidDeathMarkChecksTheLiveCapWithoutDiscardingPreviouslyStoredDamage()
    {
        var h = new Harness(RaidSubtlety(), 12);
        h.Points(5);
        h.At(5, () => h.Cast("death-mark"));
        void FillPool(decimal ap, decimal crit)
        {
            h.Actor.Stats.Set("attack-power", ap);
            h.Actor.Stats.Set("attack-critical-chance-percent", crit);
            h.Context.EmitEvent(new()
            {
                Type = CombatEventType.Damage, TimeSeconds = h.Context.CurrentTimeSeconds,
                SourceActorKey = "rogue", TargetActorKey = "target", AbilityKey = "rogue-main-hand",
                SchoolKey = "physical", Amount = 10000
            });
        }
        h.At(6, () => FillPool(0, 0));
        h.At(7, () => FillPool(1000, 20.2m));
        h.At(8, () => FillPool(0, 0));
        h.Run();

        const decimal cap = (156m + (245m + .04m * 1000) * 5) * 1.25m * 1.2m * 1.5m;
        Assert.Equal(cap, h.Combat.ClassWide!.DeathMarkStored);
        Assert.Equal(cap, Assert.Single(h.Damage("death-mark-damage")).Amount);
    }

    [Fact]
    public void RaidShankAndDeathMarkPreservePoisedWhileBootKnifeDiscountsTheFinisher()
    {
        var request = RaidSubtlety();
        request.TargetDodgePercent = 100;
        var h = new Harness(request, 3);
        h.At(0, () => h.Cast("shank"));
        h.At(1, () => h.Cast("death-mark"));
        h.At(2, () => h.Cast("sinister-strike"));
        h.Run();

        var spent = h.Context.Timeline.Where(e => e.Type == CombatEventType.ResourceChanged && e.Amount < 0)
            .Select(e => e.Amount);
        Assert.Equal(new decimal?[] { -5m, -15m, -35m }, spent);
        Assert.Equal(1, h.Combat.ClassWide!.BootKnifeProcs);
        Assert.Equal(1, h.Combat.ClassWide.PoisedUses);
        Assert.Equal(28m, Assert.Single(h.Context.Timeline, e => e.AbilityKey == "sinister-strike-refund").Amount);
    }

    [Fact]
    public void RaidPremeditationDoesNotRequireStealthOrLoseItsPointsAfterTwentySeconds()
    {
        var request = RaidSubtlety();
        request.CustomPriority = ["premeditation"];
        request.DurationSeconds = 25;
        var result = new RogueSimRunner().Run(request);
        Assert.Equal(2, result.EndingComboPoints);
    }
}
