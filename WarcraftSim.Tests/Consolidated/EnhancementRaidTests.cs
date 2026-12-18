using Microsoft.AspNetCore.Mvc;
using WarcraftSim.Api.Controllers;
using WarcraftSim.Api.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Tests.Consolidated;

public sealed class EnhancementRaidTests
{
    private static EnhancementShamanSimRequest Profile()
    {
        var request = Assert.IsType<EnhancementShamanSimRequest>(Assert.IsType<OkObjectResult>(
            new EnhancementShamanSimController().Defaults(raid:true).Result).Value);
        request.Character.Race = "orc";
        request.Character.BaseStats.Values = new()
        {
            ["attack-power"] = 1118m, ["spell-power"] = 700m, ["intellect"] = 330m,
            ["mana"] = -144m, ["mp5"] = 100m
        };
        request.WeaponMinDamage = 152m;
        request.WeaponMaxDamage = 255m;
        request.WeaponSpeedSeconds = 3.6m;
        request.UseManualCombatAssumptions = true;
        request.BaseMeleeHitPercent = 100m;
        request.BaseSpellHitPercent = 93m;
        request.CriticalChancePercent = 11.3892m;
        request.Tuning.SpellCritPercent = 20.4347m;
        request.Tuning.ManaRegenPerSecond = 19.125m;
        request.Seed = 41001;
        return request;
    }

    [Fact]
    public void RaidAllocationAndPriorityUseClassWideTalentValidation()
    {
        var request = Profile();
        var preview = EnhancementShamanSimRunner.Preview(request);
        Assert.Equal(51, request.Talents.Ranks.Values.Sum());
        Assert.Equal((17,33,1), (request.Talents.ElementalPointsSpent,
            request.Talents.EnhancementPointsSpent, request.Talents.RestorationPointsSpent));
        Assert.Equal((1481m,808.9m,6521m), (preview.AttackPower,preview.SpellPower,preview.MaximumMana));
        Assert.Equal(new[] { "magma-totem", "rage-of-the-farseer", "flame-shock", "stormstrike",
            "maelstrom-lightning-bolt", "earth-shock", "fire-nova" }, preview.Rotation.Entries.Select(x=>x.AbilityKey));
        request.Talents.Ranks.Remove("stormstrike");
        request.Talents.Ranks["elemental-weapons"]++;
        Assert.Throws<ArgumentException>(() => EnhancementShamanSimRunner.Preview(request));
    }

    [Fact]
    public void SharedShockCooldownWakesBetweenAutoAttacksAndRageDoesNotSpendAGlobal()
    {
        var request = Profile();
        request.DurationSeconds = 7m;
        request.Talents.Ranks.Remove("elemental-focus");
        request.Talents.Ranks["reverberation"]++;
        var timeline = new EnhancementShamanSimRunner().Run(request).Run.Timeline;
        var casts = timeline.Where(e => e.Type == CombatEventType.AbilityCastStarted);
        Assert.Equal(new (string,decimal)[] { ("magma-totem",0m),("rage-of-the-farseer",1m),
            ("flame-shock",1m),("stormstrike",2.5m),("fire-nova",4m),("earth-shock",6.2m) },
            casts.Select(x => (x.AbilityKey!,x.TimeSeconds)));
        Assert.Equal(new decimal[] { -650m,-189.75m,-122m,-375m,-247.5m },
            timeline.Where(e=>e.ResourceKey=="mana" && e.Amount<0m).Select(e=>e.Amount!.Value));
    }

    [Fact]
    public void FiveStackBoltRetainsBothDamageAndSpellPowerBonusWithoutManaSpend()
    {
        var request = Profile();
        var result = new EnhancementShamanSimRunner().Run(request);
        var bolts = result.Run.Timeline.Where(e => e.AbilityKey == "maelstrom-lightning-bolt").ToList();
        Assert.True(result.MaelstromInstantBolts > 0);
        Assert.Equal(result.WindfuryWeaponProcs * 2, result.WindfuryWeaponExtraAttacks);
        Assert.DoesNotContain(bolts, e=>e.ResourceKey=="mana" && e.Amount<0m);
        Assert.Contains(bolts, e => e.Type == CombatEventType.Damage && e.Amount > 0m);
        var minimum = (342.4m + .714m * 808.9m) * 1.05m * 1.75m;
        Assert.All(bolts.Where(e=>e.Type==CombatEventType.Damage),e=>Assert.True(e.Amount>=minimum));
    }
}
