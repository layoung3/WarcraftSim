using WarcraftSim.Core.Rotations;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

/// <summary>Default spell selection is rebuilt from selected talents; per-decision
/// Mana and DoT horizon checks are separate from the user's explicit priorities.</summary>
public static class WarlockAdaptiveRotation
{
    private static readonly HashSet<string> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {"corruption","bane-of-agony","bane-of-havoc","immolate","wrack","shadow-bolt","soul-fire","conflagrate","incinerate","drain-life","siphon-life","searing-pain","shadowburn","rain-of-fire","death-coil","bane-of-doom","curse-of-the-elements","curse-of-recklessness","drain-soul","drain-mana","hellfire","amplify-curse","health-funnel"};
    public static RotationProfile Build(WarlockSimRequest r)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (r.RotationPolicy is not ("adaptive" or "legacy") || r.CustomPriority is null)
            throw new ArgumentException("Warlock rotationPolicy must be adaptive or legacy, and customPriority must not be null.");
        if(r.BaneOfHavocTargetKey is { } chosenHavoc &&
           (!Enumerable.Range(1,r.AdditionalTargets).Any(i=>
                string.Equals(chosenHavoc,$"target-{i}",StringComparison.OrdinalIgnoreCase))))
            throw new ArgumentException("Havoc secondary target must be a configured additional enemy.");
        var keys=r.CustomPriority.Count>0 ? r.CustomPriority.Distinct(StringComparer.OrdinalIgnoreCase).ToList() : DefaultKeys(r);
        foreach(var key in keys)
        {
            if(!Allowed.Contains(key) ||
               key=="amplify-curse"&&r.Talents.Rank("amplify-curse")==0 ||
               key=="wrack"&&r.Talents.Rank("wrack")==0 ||
               key=="siphon-life"&&r.Talents.Rank("siphon-life")==0 ||
               key=="shadowburn"&&r.Talents.Rank("shadowburn")==0 ||
               key=="bane-of-havoc"&&r.Talents.Rank("bane-of-havoc")==0 ||
               key=="incinerate"&&r.Talents.Rank("incinerate")==0 ||
               key=="conflagrate"&&r.Talents.Rank("conflagrate")==0 )
                throw new ArgumentException($"Unsupported Warlock priority for {r.Specialization}: {key}");
        }
        var rot=new RotationProfile {Name=$"Warlock {r.Specialization} {r.RotationPolicy}",ClassKey="warlock",
            RulesetKey="wow-forever",SimulationType=SimulationType.Dps};
        var order=0;
        if(r.UseLifeTap)
        {
            var c=new List<RotationConditionDefinition>{new(){ConditionType=RotationConditionTypes.SourceResourcePercent,
                Key="mana",ComparisonOperator=RotationComparisonOperators.LessThanOrEqual,
                Value=r.LifeTapBelowManaPercent}};
            if(!r.AssumeExternalHealingForLifeTap)c.Add(new(){ConditionType=RotationConditionTypes.SourceHealthPercent,
                ComparisonOperator=RotationComparisonOperators.GreaterThan,Value=r.LifeTapAboveHealthPercent});
            rot.Entries.Add(new RotationEntry{Priority=order++,AbilityKey="life-tap",Conditions=c});
        }
        if(r.AfflictionAdditionalTargetPriority is null)
            throw new ArgumentException("Affliction target priority selection cannot be null.");
        // Source-owned class DoTs and learned off-tree Siphon Life must not be
        // disabled solely by the preset which initialized the character.
        // Target-specific maintenance uses the same ordinary ability execution,
        // source-owned aura predicates, costs and GCD as the main priority.
        // Override entries take precedence over fallback spreading on that target.
        for(var targetIndex=1;targetIndex<=r.AdditionalTargets;targetIndex++)
        {
            var targetKey=$"target-{targetIndex}";
            if(!r.AfflictionAdditionalTargetPriority.TryGetValue(targetKey,out var chosen))
                continue;
            if(chosen is null)
                throw new ArgumentException($"Null Affliction target priority: {targetKey}");
            foreach(var effect in chosen.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if(effect is not ("corruption" or "bane-of-agony" or "bane-of-doom" or
                    "siphon-life" or "curse-of-the-elements" or "curse-of-recklessness") ||
                   effect=="siphon-life" && r.Talents.Rank("siphon-life")==0)
                    throw new ArgumentException($"Unsupported target-specific Affliction effect: {effect}");
                rot.Entries.Add(new RotationEntry {
                    Priority=order++,AbilityKey=effect,
                    Target=new RotationTargetDefinition {
                        Mode=RotationTargetSelectionModes.Fixed,ActorKey=targetKey
                    },
                    Conditions=[new RotationConditionDefinition {
                        ConditionType=RotationConditionTypes.TargetAuraMissing,
                        Key=effect,RequireSourceOwnership=true
                    }]
                });
            }
        }
        foreach(var requestedTarget in r.AfflictionAdditionalTargetPriority.Keys)
            if(!Enumerable.Range(1,r.AdditionalTargets).Any(i=>
                string.Equals(requestedTarget,$"target-{i}",StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException($"Unknown Affliction target: {requestedTarget}");

        if(r.DestructionAdditionalTargetPriority is null)
            throw new ArgumentException("Destruction target priority selection cannot be null.");
        // The actual learned spell/talent gates below remain authoritative,
        // independent of the request's starting specialization.
        foreach(var (targetKey,effects) in r.DestructionAdditionalTargetPriority)
        {
            if(!Enumerable.Range(1,r.AdditionalTargets).Any(i=>
                string.Equals(targetKey,$"target-{i}",StringComparison.OrdinalIgnoreCase)) ||
                effects is null)
                throw new ArgumentException($"Unknown Destruction target: {targetKey}");
            foreach(var spell in effects.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if(spell is not ("immolate" or "conflagrate" or "incinerate" or
                    "shadow-bolt" or "searing-pain" or "shadowburn") ||
                   spell=="conflagrate" && r.Talents.Rank("conflagrate")==0 ||
                   spell=="incinerate" && r.Talents.Rank("incinerate")==0 ||
                   spell=="shadowburn" && r.Talents.Rank("shadowburn")==0)
                    throw new ArgumentException($"Unsupported secondary Destruction ability: {spell}");
                var e=new RotationEntry {
                    Priority=order++,AbilityKey=spell,
                    Target=new RotationTargetDefinition {
                        Mode=RotationTargetSelectionModes.Fixed,ActorKey=targetKey
                    }
                };
                if(spell=="immolate")e.Conditions.Add(new RotationConditionDefinition {
                    ConditionType=RotationConditionTypes.TargetAuraMissing,Key="immolate",
                    RequireSourceOwnership=true
                });
                if(spell=="conflagrate")e.Conditions.Add(new RotationConditionDefinition {
                    ConditionType=RotationConditionTypes.TargetAuraActive,Key="immolate",
                    RequireSourceOwnership=true
                });
                rot.Entries.Add(e);
            }
        }
        if (r.RotationPolicy == "adaptive" && r.CustomPriority.Count == 0 && r.Talents.Rank("nightfall") > 0)
            rot.Entries.Add(new RotationEntry {
                Priority = order++, AbilityKey = "shadow-bolt",
                Conditions = [new() { ConditionType = RotationConditionTypes.SourceAuraActive, Key = "warlock-shadow-trance" }]
            });
        foreach(var key in keys)
        {
            var entry=new RotationEntry{Priority=order++,AbilityKey=key};
            if(key=="bane-of-havoc" && r.BaneOfHavocTargetKey is { } havocKey)
                entry.Target=new RotationTargetDefinition {
                    Mode=RotationTargetSelectionModes.Fixed,ActorKey=havocKey
                };
            if(key is "corruption" or "bane-of-agony" or "bane-of-havoc" or "immolate" or "siphon-life" or "bane-of-doom" or "curse-of-the-elements" or "curse-of-recklessness")
                entry.Conditions.Add(new RotationConditionDefinition{ConditionType=RotationConditionTypes.TargetAuraMissing,Key=key,RequireSourceOwnership=true});
            if(key=="conflagrate")entry.Conditions.Add(new RotationConditionDefinition
                {ConditionType=RotationConditionTypes.TargetAuraActive,Key="immolate",RequireSourceOwnership=true});
            rot.Entries.Add(entry);
            // Give each additional enemy its own source-owned DoT/Curse entry.
            // The shared selector resolves each actual actor, and the normal
            // target-aura-missing condition prevents per-target recast spam.
            // Keep Bane of Havoc on the selected primary victim: spreading a
            // unique secondary-target Bane would actively move it each cast.
            if(r.SpreadAfflictionDots &&
               key is ("corruption" or "bane-of-agony" or "bane-of-doom" or
                    "siphon-life" or "curse-of-the-elements" or "curse-of-recklessness"))
            {
                for(var targetIndex=1;targetIndex<=r.AdditionalTargets;targetIndex++)
                {
                    if(r.AfflictionAdditionalTargetPriority.ContainsKey($"target-{targetIndex}"))
                        continue;
                    var copy=new RotationEntry {
                        Priority=order++,AbilityKey=key,
                        Target=new RotationTargetDefinition {
                            Mode=RotationTargetSelectionModes.Fixed,
                            ActorKey=$"target-{targetIndex}"
                        },
                        Conditions=entry.Conditions.Select(condition=>new RotationConditionDefinition {
                            ConditionType=condition.ConditionType,Key=condition.Key,
                            RequireSourceOwnership=condition.RequireSourceOwnership
                        }).ToList()
                    };
                    rot.Entries.Add(copy);
                }
            }
        }
        return rot;
    }
    private static List<string> DefaultKeys(WarlockSimRequest r)
    {
        var a=new List<string>();
        // CP174 opt-in from the unified builder. Existing typed API callers
        // retain their original specialization-specific defaults.
        var selectedTree=r.Specialization;
        if(r.TalentAwareAutoRotation && r.RotationPolicy=="adaptive" &&
           r.CustomPriority.Count==0)
        {
            var trees=new[]{
                (Key:"affliction",Points:r.Talents.AfflictionPointsSpent),
                (Key:"demonology",Points:r.Talents.DemonologyPointsSpent),
                (Key:"destruction",Points:r.Talents.DestructionPointsSpent)
            }.OrderByDescending(x=>x.Points).ToArray();
            if(trees[0].Points>trees[1].Points)selectedTree=trees[0].Key;
        }
        var reoriented=r.TalentAwareAutoRotation && selectedTree!=r.Specialization;
        if(r.UseAmplifyCurse&&r.Talents.Rank("amplify-curse")>0)a.Add("amplify-curse");
        if(r.UseCurseOfTheElements)a.Add("curse-of-the-elements");
        if(r.UseCurseOfRecklessness)a.Add("curse-of-recklessness");

        if(r.UseHellfire && r.AdditionalTargets>0)a.Add("hellfire");
        if(r.UseDrainSoul)a.Add("drain-soul");
        if(r.UseDrainMana && r.TargetStartingMana is >0m)a.Add("drain-mana");
        if(r.UseDeathCoil)a.Add("death-coil");
        if(r.UseCorruption)a.Add("corruption");
        if(r.UseBaneOfDoom)a.Add("bane-of-doom");
        if(r.UseBaneOfAgony)a.Add("bane-of-agony");
        if(r.UseBaneOfHavoc && r.Talents.Rank("bane-of-havoc")>0 &&
            r.AdditionalTargets>0)a.Insert(0,"bane-of-havoc");
        if(r.UseImmolate)a.Add("immolate");
        switch(selectedTree)
        {
            case "affliction":
                if((r.UseSiphonLife||reoriented)&&r.Talents.Rank("siphon-life")>0)a.Add("siphon-life");
                if((r.UseWrack||reoriented)&&r.Talents.Rank("wrack")>0)a.Add("wrack");
                if(r.UseDrainLife)a.Add("drain-life");
                a.Add("shadow-bolt"); break;
            case "demonology": a.Add("soul-fire");a.Add("shadow-bolt");break;
            case "destruction":
                if((r.UseShadowburn||reoriented) && r.Talents.Rank("shadowburn")>0 && r.StartingSoulShards>0)a.Add("shadowburn");
                if((r.UseConflagrate||reoriented)&&(r.UseImmolate||reoriented)&&r.Talents.Rank("conflagrate")>0){if(!a.Contains("immolate"))a.Add("immolate");a.Add("conflagrate");}
                if((r.UseIncinerate||reoriented)&&r.Talents.Rank("incinerate")>0)a.Add("incinerate");
                if(r.UseSoulFire)a.Add("soul-fire");
                a.Add("shadow-bolt");break;
        }
        // CP175-F3C4: a 51-point hybrid's dominant tree chooses the
        // filler, not the ENTIRE set of learned actions. The unified builder
        // may execute legally selected off-tree DoTs, finishers and damage
        // spells without hand-authoring a custom priority. Keep this opt-in;
        // the older typed API specialization defaults remain unchanged.
        if(r.TalentAwareAutoRotation && r.RotationPolicy=="adaptive")
        {
            var additional=new List<string>();
            void Include(string key)
            {
                if(!a.Contains(key,StringComparer.OrdinalIgnoreCase) &&
                   !additional.Contains(key,StringComparer.OrdinalIgnoreCase))
                    additional.Add(key);
            }
            if(r.UseSiphonLife && r.Talents.Rank("siphon-life")>0)
                Include("siphon-life");
            if(r.UseWrack && r.Talents.Rank("wrack")>0)
                Include("wrack");
            if(r.UseShadowburn && r.Talents.Rank("shadowburn")>0 &&
               r.StartingSoulShards>0)
                Include("shadowburn");
            if(r.UseConflagrate && r.UseImmolate &&
               r.Talents.Rank("conflagrate")>0)
            {
                Include("immolate");
                Include("conflagrate");
            }
            if(r.UseIncinerate && r.Talents.Rank("incinerate")>0)
                Include("incinerate");
            var firstFiller=a.FindIndex(key=>key is
                ("shadow-bolt" or "soul-fire" or "incinerate"));
            a.InsertRange(firstFiller>=0?firstFiller:a.Count,additional);
        }
        if(r.UseRainOfFire && r.AdditionalTargets>0)a.Insert(0,"rain-of-fire");
        if (r.UseSearingPain)
        {
            var filler = a.IndexOf("shadow-bolt");
            a.Insert(r.RotationPolicy == "adaptive" && filler >= 0 ? filler : 0, "searing-pain");
        }
        // Pet survival can protect sustained DPS; check live pet HP on each
        // decision rather than preemptively channeling at full health.
        if(r.UseHealthFunnel && r.EnablePet)a.Insert(0,"health-funnel");
        return a;
    }
}

/// <summary>Horizon and Mana gates applied only to generated priorities.
/// Does not alter damage formulas or pretend that raid healer costs are free.</summary>
public sealed class WarlockAdaptivePriorityProcessor(WarlockSimRequest request,RotationProfile rotation,
    SimulationActorState actor):ICombatEventProcessor
{
    private readonly Dictionary<string,decimal> _despawns = request.SoloEncounter is { Enabled: true, AddWindows: { } windows }
        ? windows.Where(a => a?.TargetKey != null).ToDictionary(a => a.TargetKey, a => a.DespawnTimeSeconds,
            StringComparer.OrdinalIgnoreCase) : new(StringComparer.OrdinalIgnoreCase);

    private static string? ExclusiveFamily(string spell) => spell switch
    {
        "bane-of-doom" or "bane-of-agony" or "bane-of-havoc" => "bane",
        "curse-of-the-elements" or "curse-of-recklessness" => "curse",
        _ => null
    };

    private static bool HasTargetMana(SimulationContext context) =>
        context.GetActor(context.DefaultBossKey) is { } target &&
        target.Resources.TryGetValue("mana",out var mana) && mana.Current>0m;

    public void Process(SimulationContext context, CombatEvent ev)
    {
        if(ev.Type!=CombatEventType.RotationDecision)return;
        var now = context.CurrentTimeSeconds;
        if (request.SpellQueueWindowMs > 0 && ev.SourceActorKey == actor.Key)
        {
            // Conflagrate needs this caster's Immolate at queue time. When the
            // DoT lands at the end of the current cast, the filler is already queued.
            var queuedAt = now - request.SpellQueueWindowMs / 1000m;
            foreach (var entry in rotation.Entries.Where(e => e.AbilityKey == "conflagrate"))
                entry.IsEnabled = context.GetActor(entry.Target.ActorKey ?? context.DefaultBossKey)?
                    .ActiveAuras.Any(a => a.Definition.Key == "immolate" && a.SourceActorKey == actor.Key &&
                        a.IsActiveAt(queuedAt)) == true;
        }
        if(request.RotationPolicy!="adaptive"||request.CustomPriority.Count>0)return;
        actor.Resources.TryGetValue("mana", out var resource);
        resource?.AdvanceTo(now);
        var mana = resource?.Current ?? 0m;
        var manaPercent=resource is not null&&resource.Maximum>0m ? mana*100m/resource.Maximum:100m;
        // Save the GCD if the final channel is already affordable. A target swap
        // is not the end of combat, and an explicit priority keeps its own rules.
        var canFinishWithWrack = request.UseWrack && request.Talents.Rank("wrack") > 0 &&
            request.PriorityConditions.Count == 0 && actor.Abilities.TryGetValue("wrack", out var wrack) &&
            request.DurationSeconds - now <= wrack.Definition.ChannelDurationSeconds &&
            (context.DefaultBossEnd ?? request.DurationSeconds) >= request.DurationSeconds &&
            wrack.Definition.ResourceCosts.All(cost => actor.Resources[cost.ResourceKey].Current >= cost.Amount);
        // Minimum remaining time for useful periodic applications; no late Life Tap.
        foreach(var entry in rotation.Entries)
        {
            var target = entry.Target.ActorKey ?? context.DefaultBossKey;
            var remaining = Math.Max(0m, _despawns.GetValueOrDefault(target, context.DefaultBossEnd ?? request.DurationSeconds) - now);
            // Preserve the first successful Bane and Curse independently on
            // each victim. Replacing them every GCD prevents Doom ever ticking.
            if (ExclusiveFamily(entry.AbilityKey) is { } family &&
                context.GetActor(target)?.ActiveAuras.Any(a => a.SourceActorKey == actor.Key &&
                    a.IsActiveAt(now) && ExclusiveFamily(a.Definition.Key) == family) == true)
            {
                entry.IsEnabled = false;
                continue;
            }
            entry.IsEnabled=entry.AbilityKey switch
            {
                "corruption" => remaining>=7m,
                "bane-of-agony" => remaining>=12m,
                "bane-of-doom" => remaining>=60m,
                "immolate" => remaining>=6m,
                "wrack" => remaining>=1m,
                "siphon-life" => remaining>=9m,
                "drain-life" => remaining>=5m,
                "drain-soul" => remaining>=3m,
                "drain-mana" => remaining>=1m && HasTargetMana(context),
                "hellfire" => remaining>=5m,
                "rain-of-fire" => remaining>=8m,
                "conflagrate" when request.SpellQueueWindowMs > 0 => entry.IsEnabled,
                "shadowburn" => remaining>=1.5m,
                "soul-fire" when request.UseSearingPain && request.Talents.Rank("decimation") > 0 =>
                    actor.ActiveAuras.Any(a => a.Definition.Key == "warlock-decimation" && a.IsActiveAt(now)) &&
                    remaining >= actor.Abilities["soul-fire"].Definition.CastTimeSeconds * (1m - .2m * request.Talents.Rank("decimation")),
                "soul-fire" => remaining>=4m && (remaining<=20m || manaPercent>=40m),
                "life-tap" => !canFinishWithWrack && remaining>=3m && actor.CurrentHealth >
                    actor.Abilities["life-tap"].Definition.Effects.Single(e => e.Key == "life-tap-health").MinimumValue,
                "incinerate" => remaining>=2.5m && (!request.UseImmolate ||
                    context.GetActor(target)?.ActiveAuras.Any(a => a.Definition.Key == "immolate" &&
                        a.SourceActorKey == actor.Key && a.IsActiveAt(now)) == true),
                _ => true
            };
        }
    }
}
