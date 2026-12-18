using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Rotations;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Druid;

namespace WarcraftSim.Api.Simulation;

/// <summary>WoWSims Forever 7f10bcf Cat, 050021-53200032123012125001-055.
/// Kept separate from the historical Feral calculator, which places Furor and
/// Heart of the Wild in different trees and has no Predatory Discipline.</summary>
public static class FeralCatRaidBuild
{
    private static readonly Dictionary<string, int> Ranks = new()
    {
        ["genesis"] = 5, ["natures-majesty"] = 2, ["natures-reach"] = 1,
        ["ferocity"] = 5, ["furor"] = 3, ["feral-swiftness"] = 2,
        ["shredding-attacks"] = 3, ["savage-fury"] = 2, ["feral-charge"] = 1,
        ["sharpened-claws"] = 2, ["predatory-strikes"] = 3, ["predatory-discipline"] = 1,
        ["blood-frenzy"] = 2, ["leader-of-the-pack"] = 1, ["natural-instinct"] = 2,
        ["rend-and-tear"] = 5, ["shifting-power"] = 1,
        ["heart-of-the-wild"] = 5, ["naturalist"] = 5
    };

    public static FeralDruidSimRequest Create()
    {
        var t = ForeverFeralDruidTuning.CurrentCat();
        t.WeaponDps = 56.5m;
        t.AttackPower = 1125m;
        t.MeleeHitPercent = 93.5m;
        t.MeleeCritPercent = 11.35m;
        t.BaseStrength = 80m;
        t.BaseIntellect = 100m;
        t.ShapeshiftMana = 0m; // Already in Cat Form before combat.
        return new()
        {
            Role = "cat", UseRaidRotation = true, RaidSpellHitPercent = 94m, UseFaerieFire = true, Tuning = t,
            RaidCasterAttackPower = 940m, RaidWeaponSpeedSeconds = 3.6m, RaidWeaponMin = 152m, RaidWeaponMax = 255m,
            MaximumMana = 2464m, DurationSeconds = 180m, TargetArmor = 3500m,
            TargetMaximumHealth = 10_000_000m, Talents = new() { Ranks = new(Ranks) }
        };
    }

    internal static ForeverFeralDruidTalents Validate(FeralDruidSimRequest request)
    {
        if (request.Role != "cat" || request.FormTransitions.Count > 0 || request.StartInProwl ||
            !request.Tuning.UseCurrentCatRanks || request.Tuning.ShapeshiftMana != 0m ||
            request.RaidCasterAttackPower < 0m || request.RaidWeaponSpeedSeconds <= 0m ||
            request.RaidWeaponMin < 0m || request.RaidWeaponMax < request.RaidWeaponMin ||
            request.RaidMp5 < 0m || request.RaidSpellHitPercent is < 0m or > 100m)
            throw new ArgumentException("Use the Cat raid preset in Cat Form with no scripted shifts or Prowl.");
        var ranks = request.Talents.Ranks;
        if (ranks is null || ranks.Count != Ranks.Count ||
            Ranks.Any(pair => ranks.GetValueOrDefault(pair.Key) != pair.Value))
            throw new ArgumentException("The Cat raid rotation requires the complete 8/33/10 Cat allocation.");

        // Preserve the full request. Only the shared legacy spellbook needs the subset it accepts.
        return new() { Ranks = ranks.Where(p => p.Key is not
            ("genesis" or "natures-majesty" or "natures-reach" or "naturalist" or "predatory-discipline"))
            .ToDictionary() };
    }

    internal static void Configure(List<AbilityDefinition> spells, FeralDruidSimRequest request)
    {
        var shift = spells.Single(x => x.Key == "shifting-power");
        shift.CooldownSeconds = 8m;
        var fire = spells.Single(x => x.Key == "faerie-fire").Effects[0];
        fire.ResolutionType = CombatResolutionTypes.Spell;
        fire.CanMiss = true;
        var naturalist = 1m + .02m * request.Talents.Rank("naturalist");
        var genesis = 1m + .02m * request.Talents.Rank("genesis");
        foreach (var spell in spells.Where(s => s.Key is "rake" or "shred" or "claw" or "rip" or "ferocious-bite"))
            foreach (var effect in spell.Effects)
            {
                var scale = naturalist * (effect.EffectType == AbilityEffectTypes.PeriodicDamage ? genesis : 1m);
                effect.MinimumValue *= scale;
                effect.MaximumValue *= scale;
            }
        spells.Add(Utility("innervate", "druid-innervate", 20m, 62m, 360m));
        spells.Add(Utility("cat-form", "cat-form-entry", .1m, shift.ResourceCosts[0].Amount, 0m));
    }

    private static AbilityDefinition Utility(string key, string aura, decimal duration, decimal mana, decimal cooldown) =>
        new()
        {
            Key = key, Name = key, ClassKey = "druid", SpecializationKey = "feral",
            GlobalCooldownSeconds = 1.5m, CooldownSeconds = cooldown,
            ResourceCosts = [new() { ResourceKey = "mana", Amount = mana }],
            Effects = [new() { Key = key + "-state", EffectType = AbilityEffectTypes.ApplyAura,
                TargetType = AbilityTargetTypes.Self, DurationSeconds = duration, AuraKey = aura,
                ResolutionType = CombatResolutionTypes.AlwaysHits, CanMiss = false, CanCrit = false }]
        };

    // Single-target, behind the boss, no item-use branches of Adaptive Cat.
    internal static void Prioritize(SimulationContext context, SimulationActorState druid, SimulationActorState target,
        RotationProfile rotation, int points, bool free, bool inCat, bool behind)
    {
        var now = context.CurrentTimeSeconds;
        var left = context.Options.DurationSeconds - now;
        var energy = druid.Resources["energy"];
        var rip = target.ActiveAuras.FirstOrDefault(a => a.Definition.Key == "rip" && a.IsActiveAt(now));
        var biteWindow = points >= 4 && rip != null && rip.ExpiresAtSeconds - now >= 4m;
        var biteThreshold = free ? 45m : points == 5 ? 60m : 65m;
        var builder = behind ? "shred" : "claw";
        decimal Cost(string key) => druid.Abilities[key].Definition.ResourceCosts[0].Amount;
        var anotherBuilder = left >= 9m && energy.Current + 10m >= Cost(builder) + Cost("rip");
        var finishing = left <= 1m && points >= 2;
        var bite = finishing || biteWindow && energy.Current >= biteThreshold;
        var paidThreshold = biteWindow ? biteThreshold : 60m;
        var pooling = points >= 4 && energy.Current < paidThreshold;
        if (pooling && !free)
        {
            var at = energy.GetTimeWhenAvailable(paidThreshold, now);
            if (at > now && at < context.Options.DurationSeconds)
                context.ScheduleEvent(new CombatEvent { Type = CombatEventType.RotationDecision,
                    TimeSeconds = at.Value, SourceActorKey = druid.Key, IsInternal = true, EffectKey = "cat-energy-pool" });
        }
        foreach (var entry in rotation.Entries)
        {
            entry.IsEnabled = entry.AbilityKey switch
            {
                "cat-form" => !inCat,
                _ when !inCat => false,
                "ferocious-bite" => bite || points == 5 && left < 8m,
                "shifting-power" => energy.Current <= 53m,
                "rip" => !free && points >= 4 && (points == 5 || !anotherBuilder) && rip == null && left >= 8m,
                "rake" => !free && entry.IsEnabled && left > 3m,
                "shred" or "claw" => builder == entry.AbilityKey && (free || !pooling),
                "innervate" => druid.Resources["mana"].Current < 1400m && energy.Current <= 30m && !free && left >= 15m,
                _ => entry.IsEnabled
            };
            if (entry.AbilityKey == "ferocious-bite") entry.Priority = bite ? 2 : 4;
        }
    }
}
