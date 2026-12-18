using WarcraftSim.Core.Rotations;
using WarcraftSim.Core.Simulation;

namespace WarcraftSim.Api.Simulation;

/// <summary>Spec- and talent-aware baseline priority; mana decisions are updated
/// during combat by MageSpecializationProcessor, never frozen into a gear preset.</summary>
public static class MageAdaptiveRotation
{
    // Rank 5 (10161) has a ten-yard radius. Log medians do not establish range.
    internal static bool UsesCloseRangeCone(MageSimRequest request) =>
        request.UseConeOfCold && request.Specialization == "frost" &&
        request.ProjectileMode == "distance" && request.ProjectileDistanceYards is >= 0m and <= 10m &&
        request.RotationPolicy == "adaptive" && request.CustomPriority.Count == 0;

    private static bool FrostDominates(MageSimRequest r) =>
        r.Talents.FrostPointsSpent>r.Talents.FirePointsSpent &&
        r.Talents.FrostPointsSpent>r.Talents.ArcanePointsSpent;

    internal static bool UsesScorchFiller(MageSimRequest r) =>
        r.Specialization=="fire" && r.RotationPolicy=="adaptive" && r.CustomPriority.Count==0 &&
        r.UseScorch && r.UseScorchFiller && !r.UseFrostfireBolt && !FrostDominates(r);

    internal static bool UsesArcaneFire(MageSimRequest r) =>
        r.Specialization=="arcane" && r.RotationPolicy=="adaptive" && r.CustomPriority.Count==0 &&
        r.UseHeatingUp && !r.UseFrostfireBolt && r.Talents.Rank("heating-up")>0 &&
        r.Talents.Rank("pyroblast")>0 && r.Talents.ArcanePointsSpent>=r.Talents.FrostPointsSpent;

    internal static bool BuildsChargesForPower(MageSimRequest r) =>
        UsesArcaneFire(r) && r.UseArcanePower && r.Talents.Rank("arcane-power")>0 &&
        r.Talents.Rank("arcane-blast")>0 && r.DurationSeconds>15m &&
        r.PrePullActions?.Any(a=>a?.Spell=="arcane-power")==false;

    public static RotationProfile Build(MageSimRequest r)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (r.RotationPolicy is not ("adaptive" or "legacy") || r.CustomPriority is null)
            throw new ArgumentException("Mage rotationPolicy must be adaptive or legacy, and customPriority must not be null.");
        if (r.ProcReactionMilliseconds is <0 or >2000)
            throw new ArgumentException("Mage proc reaction must be between 0 and 2000 milliseconds.");
        if (r.Specialization is not ("arcane" or "fire" or "frost"))
            throw new ArgumentException("Unknown Mage specialization.");
        // Class trainer spells are legal from every starting preset.
        var trainers = new HashSet<string>(StringComparer.Ordinal) {
            "mage-armor", "mana-shield", "fire-blast", "scorch", "flamestrike",
            "fireball", "frostbolt", "frost-blast", "frostfire-bolt", "cone-of-cold",
            "frost-nova", "blizzard", "arcane-explosion", "arcane-missiles"
        };
        var learnedActions = new HashSet<string>(StringComparer.Ordinal) {
            "presence-of-mind", "arcane-power", "combustion", "cold-snap",
            "arcane-blast", "arcane-wrath", "pyroblast", "ice-lance",
            "blast-wave", "ice-barrier", "ice-block"
        };
        var custom=r.CustomPriority.Count>0;
        var arcaneFire=UsesArcaneFire(r);
        var actions=new List<string>();
        if(custom)actions.AddRange(r.CustomPriority.Select(key =>
            key?.Trim().ToLowerInvariant() ?? "").Distinct(StringComparer.Ordinal));
        else
        {
            // Explicitly enabled learned offensive cooldowns are class-wide.
            // No utility/defensive talent is auto-inserted solely because learned.
            if(r.UseArcanePower && r.Talents.Rank("arcane-power")>0)actions.Add("arcane-power");
            if(r.UsePresenceOfMind && r.Talents.Rank("presence-of-mind")>0)actions.Add("presence-of-mind");
        }
        if(!custom)switch(r.Specialization)
        {
            case "arcane":
                if(r.UseFlamestrike && r.AdditionalTargets>0)actions.Add("flamestrike");
                if(r.UseArcaneExplosion && r.AdditionalTargets>0)actions.Add("arcane-explosion");
                if(r.UseMissileBarrage&&r.Talents.Rank("missile-barrage")>0)
                    actions.Add("arcane-missiles");
                if(arcaneFire)
                {
                    // arcaneFireFill.apl.json spends full Heating Up first
                    // (inserted below), then Fire Blast, before mana recovery.
                    actions.Insert(0,"fire-blast");
                    // Most ranked Wraths land before four Blast charges.
                    // Let a ready Wrath outrank another expensive stack.
                    if(r.Talents.Rank("arcane-wrath")>0)actions.Add("arcane-wrath");
                    if(r.Talents.Rank("arcane-blast")>0)actions.Add("arcane-blast");
                    actions.Add(r.UseRankOneFireball ? "fireball" : "scorch");
                    break;
                }
                if(r.Talents.Rank("arcane-wrath")>0)actions.Add("arcane-wrath");
                if(r.RotationPolicy=="adaptive" && r.Talents.Rank("arcane-wrath")>0)
                    actions.Add("fire-blast");
                if(r.Talents.Rank("arcane-blast")>0)actions.Add("arcane-blast");
                actions.Add(r.UseFrostfireBolt?"frostfire-bolt":"fireball");
                break;
            case "fire":
                if(r.UseBlastWave && r.Talents.Rank("blast-wave")>0 && r.AdditionalTargets>0)
                    actions.Add("blast-wave");
                if(r.UseFlamestrike && r.AdditionalTargets>0)actions.Add("flamestrike");
                if(r.UseArcaneExplosion && r.AdditionalTargets>0)actions.Add("arcane-explosion");
                var frostfireScorch = r.RotationPolicy=="adaptive" && r.UseFrostfireBolt &&
                    r.UseScorch && r.Talents.Rank("improved-scorch")>0;
                if(frostfireScorch)actions.Add("scorch");
                if(r.UseCombustion&&r.Talents.Rank("combustion")>0)actions.Add("combustion");
                if(r.UseHeatingUp&&r.Talents.Rank("heating-up")>0&&r.Talents.Rank("pyroblast")>0)
                    actions.Add("pyroblast");
                actions.Add("fire-blast");
                var scorchFiller=UsesScorchFiller(r);
                if(r.UseScorch && !frostfireScorch &&
                    (!scorchFiller || r.Talents.Rank("improved-scorch")>0)) actions.Add("scorch");
                if(r.RotationPolicy=="adaptive" && !r.UseFrostfireBolt)
                {
                    if(r.Talents.Rank("arcane-blast")>0)actions.Add("arcane-blast");
                    if(r.UseMissileBarrage && r.Talents.Rank("missile-barrage")>0)
                        actions.Add("arcane-missiles");
                }
                // The earlier Scorch builds vulnerability. The final filler
                // must leave both Arcane Blast and Missile Barrage reachable.
                actions.Add(scorchFiller?"scorch":r.UseFrostfireBolt?"frostfire-bolt":"fireball");
                break;
            case "frost":
                var closeRange = UsesCloseRangeCone(r);
                var coldSnap = r.UseColdSnap && r.Talents.Rank("cold-snap") > 0;
                if (closeRange)
                {
                    if (coldSnap) actions.Add("cold-snap");
                    actions.Add("cone-of-cold");
                }
                if(r.UseBlizzard && r.AdditionalTargets>0)actions.Add("blizzard");
                if(r.UseFrostNova && r.AdditionalTargets>0)actions.Add("frost-nova");
                if(r.UseFlamestrike && r.AdditionalTargets>0)actions.Add("flamestrike");
                if(r.UseArcaneExplosion && r.AdditionalTargets>0)actions.Add("arcane-explosion");
                if(r.UseIceBarrier&&r.Talents.Rank("ice-barrier")>0)actions.Add("ice-barrier");
                if(r.UseIceBlock&&r.Talents.Rank("ice-block")>0)actions.Insert(0,"ice-block");
                if (!closeRange && coldSnap) actions.Add("cold-snap");
                if(r.UseFingersOfFrost&&r.Talents.Rank("fingers-of-frost")>0&&r.Talents.Rank("ice-lance")>0)
                    actions.Add("ice-lance");
                // Frost hybrids can maintain the same Arcane Blast buff as Scorch builds.
                if(r.RotationPolicy=="adaptive" && !r.UseFrostfireBolt && r.Talents.Rank("arcane-blast")>0)
                    actions.Add("arcane-blast");
                actions.Add(r.UseFrostfireBolt?"frostfire-bolt":"frostbolt");
                break;
        }
        // CP174: specialization initializes a preset, but a subsequently dominant
        // Frost allocation may select the class-wide Frostbolt filler even when
        // the starting preset was Fire or Arcane. Frostbolt is already executable
        // and permitted in those typed runners. Do not claim cross-spec capstones
        // or other trees execute until their runner gates are reconciled.
        if(!custom && r.RotationPolicy=="adaptive" &&
           FrostDominates(r) && r.Specialization!="frost")
        {
            actions.RemoveAll(x=>x is "fireball" or "frostfire-bolt");
            actions.Add("frostbolt");
        }
        if(!custom)
        {
            // Preserve the user's starting spec as a preference, but include
            // legally learned off-tree reactive spells/cooldowns when enabled.
            // The Mage processor still gates each action on actual proc state.
            if(r.Specialization!="arcane" && !actions.Contains("arcane-missiles") && r.UseMissileBarrage &&
                r.Talents.Rank("missile-barrage")>0)
                actions.Insert(0,"arcane-missiles");
            if(r.Specialization!="fire" && r.UseCombustion &&
                r.Talents.Rank("combustion")>0)
                actions.Insert(0,"combustion");
            if(r.Specialization!="fire" && r.UseHeatingUp &&
                r.Talents.Rank("heating-up")>0 && r.Talents.Rank("pyroblast")>0)
                actions.Insert(0,"pyroblast");
            if(r.Specialization!="frost" && r.UseFingersOfFrost &&
                r.Talents.Rank("fingers-of-frost")>0 && r.Talents.Rank("ice-lance")>0)
                actions.Insert(0,"ice-lance");
        }
        if(BuildsChargesForPower(r) && actions.Remove("arcane-power"))
            actions.Insert(0,"arcane-power");
        if(!custom && r.UseMageArmor)actions.Insert(0,"mage-armor");
        foreach(var key in actions)
        {
            if(trainers.Contains(key))continue;
            if(!learnedActions.Contains(key))
                throw new ArgumentException($"Unsupported Mage custom priority for {r.Specialization}: {key}");
            if(r.Talents.Rank(key)==0)
                throw new ArgumentException($"Mage priority requires a missing talent: {key}");
        }
        var result=new RotationProfile { Name=$"Mage {r.Specialization} {r.RotationPolicy}",
            ClassKey="mage",RulesetKey="wow-forever",SimulationType=SimulationType.Dps};
        var priority=0;
        void recovery(string key,decimal threshold)
        {
            result.Entries.Add(new RotationEntry { Priority=priority++,AbilityKey=key,
                Conditions=[new RotationConditionDefinition {ConditionType=RotationConditionTypes.SourceResourcePercent,
                    Key="mana",ComparisonOperator=RotationComparisonOperators.LessThanOrEqual,Value=threshold}] });
        }
        if(r.ReadLeylineAtSeconds.HasValue)
            result.Entries.Add(new RotationEntry { Priority=-109, AbilityKey="read-leyline", IsEnabled=false });
        if(r.BlinkAtSeconds is {Count:>0})
            result.Entries.Add(new RotationEntry { Priority=-110, AbilityKey="blink", IsEnabled=false });
        if(!arcaneFire)recovery("evocation",r.EvocationBelowManaPercent);
        foreach(var key in actions)
        {
            var entry=new RotationEntry{Priority=priority++,AbilityKey=key};
            // AdditionalTargets includes scripted adds before spawn and after
            // despawn. Spend AoE Mana only while a second enemy is alive.
            if(!custom && r.RotationPolicy=="adaptive" &&
                key is ("arcane-explosion" or "blast-wave" or "flamestrike" or "blizzard" or "frost-nova"))
                entry.Conditions.Add(new RotationConditionDefinition {
                    ConditionType=RotationConditionTypes.ActiveEnemyCount,
                    ComparisonOperator=RotationComparisonOperators.GreaterThan,Value=1m });
            if(key=="mage-armor")entry.Conditions.Add(new RotationConditionDefinition {
                ConditionType=RotationConditionTypes.SourceAuraMissing,Key="mage-armor" });
            if(key=="flamestrike")entry.Conditions.Add(new RotationConditionDefinition {
                ConditionType=RotationConditionTypes.TargetAuraMissing,Key="flamestrike" });
            result.Entries.Add(entry);
            if(arcaneFire && key=="fire-blast")recovery("evocation",r.EvocationBelowManaPercent);
        }
        return result;
    }
}
