using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Rotations;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Core.Simulation.Healing;
using WarcraftSim.Data.Forever.Shaman;

namespace WarcraftSim.Api.Simulation;

/// <summary>CP133 Elemental Shaman single-target, full event-driven caster DPS preview.</summary>
public sealed class ElementalShamanSimRunner
{
    public ElementalShamanSimResponse Run(ElementalShamanSimRequest request,
        CancellationToken cancellationToken=default)
    {
        var prepared=Prepare(request,cancellationToken);
        request=prepared.Request;
        var (ctx,actor,boss,sp,maxMana,baseline,preparationNotes,rotation)=
            (prepared.Context,prepared.Actor,prepared.Target,prepared.SpellPower,
             prepared.MaximumMana,prepared.Baseline,prepared.Notes,prepared.Rotation);
        var t=request.Tuning;
        var aura=new AuraManager();
        var raidDebuffs = new ForeverExternalTargetDebuffProcessor(new ForeverExternalModifierSelection {
            TargetDebuffs = request.MaintainCurseOfElements ? ["curse-of-elements"] : [],
            TargetDebuffMode = "maintained"
        }, actor.Level, aura);
        var revelation = new CasterRevelation(actor, aura, request.Character.Equipment.Items
            .Any(item => item.EnchantSpellId == CasterRevelation.EnchantId));
        var roll=new ForeverCasterSoloSupport.SpellRolls(
            prepared.SpellHitPercent,prepared.SpellCritPercent,
            1.5m+request.Talents.Rank("elemental-fury")*.1m, revelation);
        var executor=new AbilityExecutor(aura,new LightningRolls(new CasterSpellPiercing(roll, request.DamageWindows)),new ForeverCasterSoloSupport.Unmitigated(),
            abilityTimingProvider:baseline is null ? null :
                new ForeverEquipmentCastHasteTimingProvider(BaseAbilityTimingProvider.Instance));
        var state=new ElementalState(request,actor,executor,rotation);
        var potion=baseline is null ? new CasterManaPotionProcessor(actor,executor,
            request.MajorManaPotionCharges,request.MajorManaPotionBelowManaPercent) : null;
        var items=new CombatUseItemProcessor(request.CombatItems,executor,actor,"target","shaman");
        var priority=new PriorityRotationExecutor(rotation,"shaman","target",executor,true)
        {
            ResumeRotationAt = request.RotationPauses.Count == 0 ? null :
                now => request.RotationPauses.FirstOrDefault(p => p.Start <= now && now < p.End)?.End
        };
        var fireTotem=new ShamanFireTotemProcessor(actor,aura,classWide:true);
        var totemSlots=new ShamanTotemLifecycleProcessor(actor,aura);
        var shield=new ShamanLightningShieldProcessor(actor,aura,executor,
            request.LightningShieldInternalCooldownSeconds);
        var devastation=new ShamanElementalDevastationProcessor(actor,aura,
            request.Talents.Rank("elemental-devastation"));
        var spirit = Math.Max(0m, actor.Stats.Get("spirit"));
        var spiritRate = request.UseSpiritManaRegen
            ? Math.Min(spirit, 50m) / 4m + Math.Max(0m, spirit - 50m) / 8m
            : t.ManaRegenPerSecond;
        var regen=new FiveSecondManaRegenerationProcessor("shaman",spiritRate,
            Math.Max(0m,actor.Stats.Get("mp5")),
            // Historical source uses exact ranks, not linear thirds of 50%.
            request.Talents.Rank("mindfulness") switch {1=>.17m,2=>.33m,3=>.5m,_=>0m});
        var raidTotems = request.UseRaidRotation
            ? new ElementalRaidTotems(actor, aura, executor, regen, request.Talents, sp + actor.Stats.Get("fire-spell-power"))
            : null;
        // Lightning Overload triggered copies cause damage but no threat.
        // Natural Grace reduces the threat of Shaman spells by 5% per rank.
        var threat=new ThreatManager(new SoloDamageThreatResolver("shaman",
            ev => 1m-.05m*request.Talents.Rank("natural-grace"),
            ev => ev.AbilityKey is not
                ("lightning-overload-bolt" or "lightning-overload-bolt-rank7" or "lightning-overload-bolt-rank8" or "lightning-overload-chain")));
        var engine=new SimulationEngine([
            new SoloDpsAddLifecycleProcessor(new() { Enabled = request.AddWindows.Count > 0, AddWindows = request.AddWindows }, "shaman"),
            revelation,executor,aura,raidDebuffs,totemSlots,fireTotem,shield,
            new ScriptedEncounterDamageProcessor(new ForeverCasterSoloSupport.Unmitigated(),
                modifyRawDamage:(context,defender,ev,raw)=>
                    defender.Key==actor.Key && ev.SchoolKey=="physical" &&
                    defender.ActiveAuras.Any(a=>a.Definition.Key=="shaman-stoneskin-totem" &&
                        a.IsActiveAt(context.CurrentTimeSeconds)) ? Math.Max(0m,raw-30m):raw),
            regen,..(raidTotems is null ? Array.Empty<ICombatEventProcessor>() : [raidTotems]),state,devastation,items,..(potion is null ? Array.Empty<ICombatEventProcessor>() : [potion]),threat,priority]);
        regen.Initialize(ctx);
        var run=engine.Run(ctx,started=> {
            if(request.IncomingBossHitDamage>0m)
                for(decimal at=2m;at<request.DurationSeconds;at+=request.IncomingBossSwingSeconds)
                    started.ScheduleEvent(new CombatEvent {
                        TimeSeconds=at,Type=CombatEventType.ScriptedDamage,
                        SourceActorKey=boss.Key,TargetActorKey=actor.Key,
                        SchoolKey="physical",MitigationType=DamageMitigationTypes.None,
                        RawAmount=request.IncomingBossHitDamage,
                        EncounterEventKey="elemental-shield-test"
                    });
        });
        run.CustomMetrics["revelation-procs"] = revelation.Procs;
        run.CustomMetrics["revelation-spent"] = revelation.Spent;
        run.CustomMetrics["shaman-focus-rolls"]=state.FocusRolls;
        run.CustomMetrics["shaman-lightning-shield-triggers"]=shield.Triggers;
        run.CustomMetrics["shaman-fire-totem-placements"]=fireTotem.Placements;
        run.CustomMetrics["shaman-totem-replacements"]=totemSlots.Replacements;
        run.CustomMetrics["shaman-totem-recall-mana"]=totemSlots.RecallManaGained;
        if(request.Talents.Rank("elemental-devastation")>0)
            run.CustomMetrics["shaman-elemental-devastation-procs"]=devastation.Procs;
        var report=run.Summary.ActorSummaries["shaman"];
        return new ElementalShamanSimResponse
        {
            Dps=report.DamageDone/request.DurationSeconds,DamageDone=report.DamageDone,
            EndingMana=actor.Resources["mana"].Current,MaximumMana=maxMana,SpellPower=sp,
            MaximumHealth=actor.MaximumHealth,EndingHealth=actor.CurrentHealth,
            ResolvedRotation=string.Join(" > ",rotation.Entries.Select(e=>e.AbilityKey)),
            ClearcastingProcs=state.ClearcastingProcs,
            ClearcastingConsumed=state.ClearcastingConsumed,
            ElementalMasteryCasts=state.ElementalMasteryCasts,
            LightningOverloadProcs=state.LightningOverloadProcs,
            LavaBurstFlameShockBuffed=state.BuffedLavaBursts,
            MajorManaPotionUses=potion?.Uses??items.Uses.GetValueOrDefault("major-mana-potion"),
            CombatItemUses=new Dictionary<string,int>(items.Uses,StringComparer.OrdinalIgnoreCase),
            DamageByAbility=new Dictionary<string,decimal>(report.DamageDoneByAbility,StringComparer.OrdinalIgnoreCase),
            Run=run,
            ModelingNotes=[
                ..ForeverCasterSoloSupport.BaselineModelingNotes(baseline,"shaman"),
                ..preparationNotes,
                request.UseRaidRotation ? "WoWSims Elemental raid rotation with trainer ranks, single-target Mastery and mana-aware Lightning Bolt VIII." :
                "Build 71427 defaults use Chain Lightning R4 523.2/495 and Flame Shock R6 292+320/12 sec for 410 mana. Lightning Bolt R10 uses 361.4 at level 60. Lava Burst remains provisional.",
                "Elemental Focus clearcasting, Tidal Focus hit, Mindfulness five-second-rule regen, Thundering Strikes crit, Lightning Mastery timing (legacy key elemental-mastery) and Searing Totem now modeled.",
                "Historical-provisional Trial by Fire adds 10% Fire Nova damage and reduces its cooldown by 2 seconds per rank, separately from Call of Flame. Nova still requires an owned active Fire totem; Magma Totem lasts 10 seconds longer per rank. Mindfulness retains exactly 0/17/33/50% of Spirit regeneration within the existing continuous five-second-rule model; MP5 is independent. These source-backed values are not current-client certification.",
                "CP137.1: Ancestral Knowledge increases Intellect and Mana by rank; Shamanistic Focus reduces Flame Shock Mana cost by 45%.",
                "Adaptive single-target Chain Lightning uses clearcasting or surplus mana outside Lightning Mastery; customPriority overrides it, and legacy preserves CP135 behavior.",
                "Lightning Overload rolls once per landed Bolt or at one third of that chance per landed Chain target. Chain Lightning and its half-damage copies retain 70% per jump.",
                "DoT ticks are currently allowed to crit without independent miss rolls; application-level hit and per-target spell tables need a general engine pass.",
                baseline is null
                    ? "Gear stats require verification for individual item slots, trinket use effects, enchants, racials and raid buffs. Profile sheet budgets are planning assumptions, not measured Forever gear."
                    : "Prepared catalog gear, static enchants and selected self buffs carry source labels above. Dynamic equipment effects, selected target debuffs and racial effects remain unsupported. Authored sheet budgets are planning assumptions, not measured Forever gear.",
                "Historical CP135 exports cannot directly validate post-Oct-16 damage balance. Rebenchmark multiple seeds on updated profiles."
            ]
        };
    }
    // The simulation and read-only previews share this exact isolated precombat path.
    // No events execute here, and no prepared mutable state survives a request.
    internal static ElementalPrecombatPreparation Prepare(ElementalShamanSimRequest request,
        CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(request);
        request=CasterSimulationRequestSnapshot.Create(request);
        if(request.Talents is null||request.Tuning is null||request.CombatItems is null||request.Character is null||request.ExternalModifiers is null)
            throw new ArgumentException("Elemental requires talents, tuning, items and a character.");
        RotationPause.Validate(request.RotationPauses, request.DurationSeconds);
        BossDamageWindow.Validate(request.DamageWindows, request.DurationSeconds);
        request.Talents.Validate();request.CombatItems.Validate("shaman");
        if (request.UseRaidRotation) ElementalRaidBuild.Validate(request.Talents);
        if(request.MajorManaPotionCharges is <0 or >20 ||
            request.MajorManaPotionBelowManaPercent is <0m or >100m)
            throw new ArgumentException("Invalid Mana Potion charges or threshold.");
        var baseline=ForeverLevel60Baseline.Resolve(request.Level60Baseline,
            request.UseReviewedLevel60Baseline,request.Character.Race??"","shaman",
            request.UseProvisionalLevel60Baseline);
        if(baseline is not null)
            ForeverCasterSoloSupport.PrepareCombatItems(request.CombatItems,
                request.MajorManaPotionCharges,request.MajorManaPotionBelowManaPercent);
        ForeverCasterSoloSupport.ValidatePercent(request.BaseSpellHitPercent,"Spell hit");
        ForeverCasterSoloSupport.ValidatePercent(request.SpellCritPercent,"Spell crit");
        var t=request.Tuning;
        if(request.IncomingBossHitDamage<0m || request.IncomingBossSwingSeconds<=0m ||
            request.LightningShieldInternalCooldownSeconds<0m ||
            new[]{t.LightningBoltDamage,t.LightningBoltMana,t.ChainLightningDamage,t.ChainLightningMana,
            t.FlameShockDirectDamage,t.FlameShockTickDamage,t.FlameShockMana,
            t.EarthShockDamage,t.EarthShockMana,t.LavaBurstDamage,
            t.LavaBurstMana,t.ManaRegenPerSecond,t.LavaBurstFlameShockBonusPercent,
            t.LightningOverloadChancePercentRank1,t.LightningOverloadChancePercentRank2,
            t.LightningOverloadChancePercentRank3}.Any(v=>v<0m)||
            t.LightningOverloadChancePercentRank3>100m||t.LightningOverloadChancePercentRank2>100m||
            t.LightningOverloadChancePercentRank1>100m)
            throw new ArgumentException("Elemental damage, costs, regen and proc chance must be nonnegative.");
        var preparationNotes=new List<string>();
        var (ctx,actor,boss,sp,baseMaxMana)=ForeverCasterSoloSupport.Create(request.Character,
            "shaman","elemental",request.Seed,request.DurationSeconds,request.CaptureTimeline,
            request.MaximumHealth,request.TargetMaximumHealth,request.StartingManaPercent,cancellationToken,baseline,
            baseline is null ? 1m : 1m+request.Talents.Rank("ancestral-knowledge")*.02m,
            request.ExternalModifiers,preparationNotes);
        // CP137.1: Ancestral Knowledge increases total Intellect by 2% per rank.
        // Apply it to the already-computed equipment/buff stats, before the fight starts,
        // then recalculate maximum and starting Mana. Do not mutate the request's
        // CharacterProfile or change the shared caster factory used by other classes.
        var maxMana=baseMaxMana;
        var ancestralKnowledgeRank=request.Talents.Rank("ancestral-knowledge");
        if (baseline is null && ancestralKnowledgeRank>0)
        {
            var intellect=Math.Max(0m,actor.Stats.Get("intellect")) *
                (1m+ancestralKnowledgeRank*.02m);
            actor.Stats.Set("intellect",intellect);
            maxMana=1376m+Math.Max(0m,intellect-20m)*15m;
            var manaResource=actor.Resources["mana"];
            manaResource.Maximum=maxMana;
            manaResource.SetCurrent(maxMana*request.StartingManaPercent/100m);
            // The context snapshots starting resources when it adds an actor,
            // before this Elemental-specific talent adjustment. Keep the report
            // consistent with the corrected precombat starting resource.
            ctx.Summary.ActorSummaries["shaman"].StartingResources["mana"]=manaResource.Current;
        }
        var stormRelic = request.Character.Equipment.Items.Any(item => item.ItemId == 23199 ||
            (item.ItemId is null && item.SlotKey == "relic" && item.Name == "Totem of the Storm"));
        var natureBonus = actor.Stats.Get("nature-power") + actor.Stats.Get("nature-spell-power");
        var fireBonus = actor.Stats.Get("fire-spell-power");
        var spells = ForeverElementalShamanSpellbook.Create(request.Talents,t,sp,stormRelic,natureBonus,fireBonus,request.UseRaidRotation);
        foreach (var ability in spells)
            actor.AddAbility(ability);
        // A single periodic aura drives pulses. Resolve the nearby targets on each
        // pulse so enemies arriving after placement can still be hit.
        var magma = ForeverShamanSharedAbilities.CreateMagmaTotem(
            1m + .05m * request.Talents.Rank("call-of-flame"), request.Talents.Rank("trial-by-fire"));
        var pulse = magma.Effects.Single();
        pulse.MaxTargets = 1;
        pulse.MinimumValue = pulse.MaximumValue = pulse.MinimumValue + pulse.ScalingCoefficient * (sp + fireBonus);
        pulse.ScalingCoefficient = 0m;
        actor.AddAbility(magma);
        var totemDiscount=1m-.05m*request.Talents.Rank("totemic-focus");
        foreach(var key in new[] {"strength-of-earth-totem","stoneskin-totem",
            "windfury-totem","mana-spring-totem","magma-totem"})
            actor.Abilities[key].Definition.ResourceCosts[0].Amount*=totemDiscount;
        if (request.TargetCount is < 1 or > 3 || request.CustomPriority is null ||
            request.CallOfElementsTotems is null ||
            request.CallOfAncestorsTotems is null ||
            request.CallOfSpiritsTotems is null)
            throw new ArgumentException("Elemental requires 1-3 targets and a non-null custom priority.");
        if (request.Talents.Rank("lightning-overload")>0 &&
            request.Talents.Rank("elemental-alacrity")<3)
            throw new ArgumentException("The Oct 16 Lightning Overload requires Elemental Alacrity 3/3.");
        if (!SoloDpsAddLifecycleProcessor.CreateTimedAdds(ctx, request.AddWindows))
        {
            for (var i=2;i<=request.TargetCount;i++)
            {
                var add=new SimulationActorState{Key=$"target-{i}",Name=$"Level 63 additional target {i}",
                    TeamKey="enemy",Level=63,MaximumHealth=request.TargetMaximumHealth};
                add.InitializeHealth(request.TargetMaximumHealth);
                ctx.AddActor(add);
            }
        }
        actor.AddAbility(ForeverShamanTotemCalls.Call("call-of-elements",
            actor.Abilities.Values.Select(x=>x.Definition).ToArray(),request.CallOfElementsTotems));
        actor.AddAbility(ForeverShamanTotemCalls.Call("call-of-ancestors",
            actor.Abilities.Values.Select(x=>x.Definition).ToArray(),request.CallOfAncestorsTotems));
        actor.AddAbility(ForeverShamanTotemCalls.Call("call-of-spirits",
            actor.Abilities.Values.Select(x=>x.Definition).ToArray(),request.CallOfSpiritsTotems));
        actor.AddAbility(ForeverShamanTotemCalls.Recall());
        var rotation=ElementalAdaptiveRotation.Build(request,sp,natureBonus,fireBonus,spells);
        return new(request,ctx,actor,boss,sp,maxMana,baseline,preparationNotes,rotation);
    }

    public static ElementalPrecombatPreview Preview(ElementalShamanSimRequest request)
    {
        var prepared=Prepare(request);
        var stats=new WarcraftSim.Core.Stats.StatCollection {
            Values=new(prepared.Actor.Stats.Values,prepared.Actor.Stats.Values.Comparer)
        };
        stats.Set("spell-power",prepared.SpellPower);
        stats.Set("health",prepared.Actor.MaximumHealth);
        stats.Set("mana",prepared.MaximumMana);
        stats.Set("spell-hit-chance-percent",Math.Min(100m,prepared.SpellHitPercent+prepared.Actor.Stats.Get("spell-hit-percent")));
        stats.Set("spell-critical-chance-percent",Math.Min(100m,prepared.SpellCritPercent));
        return new(stats,prepared.SpellPower,prepared.MaximumMana,prepared.Actor.MaximumHealth,
            prepared.Baseline is null ? null : ForeverLevel60Baseline.Summary(prepared.Baseline),
            prepared.Baseline?.VerificationStatus??"explicit-user-profile-not-client-verified",
            [..ForeverCasterSoloSupport.BaselineModelingNotes(prepared.Baseline,"shaman"),..prepared.Notes,
                "Display-only exact precombat snapshot. Hit and critical chance include manual, derived and passive talent inputs; ability-specific bonuses and combat procs are excluded. Hardcast haste does not alter GCDs, channels or periodic ticks. Historical model parity is not current-client certification."],
            prepared.Rotation,prepared.Baseline is null ? 0m : Math.Max(0m,
                prepared.Actor.Stats.Get("haste-percent")+prepared.Actor.Stats.Get("cast-haste-percent")));
    }

    // Each triggered copy owns its starting target. Count previous jumps
    // within this execution, including misses, before rolling the next one.
    private sealed class LightningRolls(ICombatRollResolver rolls) : ICombatRollResolver
    {
        public CombatRollResult Resolve(SimulationContext context, SimulationActorState source,
            SimulationActorState target, AbilityDefinition ability, AbilityEffectDefinition effect) =>
            Resolve(context, source, target, ability, effect, CombatEffectDeliveryType.Direct);

        public CombatRollResult Resolve(SimulationContext context, SimulationActorState source,
            SimulationActorState target, AbilityDefinition ability, AbilityEffectDefinition effect,
            CombatEffectDeliveryType delivery)
        {
            var result = rolls.Resolve(context, source, target, ability, effect, delivery);
            if (!result.Landed || ability.Key is not ("chain-lightning" or "lightning-overload-chain")
                || context.CurrentResolvingAbilityExecutionId is not Guid id) return result;
            var jump = context.GetAbilityExecution(id)!.EffectResultsByTarget.Count;
            if (jump == 0) return result;
            return new CombatRollResult {
                Landed = true, IsCritical = result.IsCritical, ResultKey = result.ResultKey,
                AmountMultiplier = result.AmountMultiplier * (jump == 1 ? .7m : .49m)
            };
        }
    }

    private sealed class ElementalState(ElementalShamanSimRequest request,
        SimulationActorState actor, AbilityExecutor executor, RotationProfile rotation) : ICombatEventProcessor
    {
        private readonly RotationEntry? _singleChain=!request.UseRaidRotation && !request.HasCleaveTargets && request.RotationPolicy=="adaptive"
            && request.CustomPriority.Count==0 ? rotation.Entries.Find(e=>e.AbilityKey=="chain-lightning") : null;
        private readonly Dictionary<string,decimal> _baseCosts=actor.Abilities
            .Where(p=>p.Value.Definition.ResourceCosts.Count>0)
            .ToDictionary(p=>p.Key,p=>p.Value.Definition.ResourceCosts[0].Amount,
                StringComparer.OrdinalIgnoreCase);
        private readonly decimal _lavaBase=actor.Abilities.TryGetValue("lava-burst",out var lava)
            ? lava.Definition.Effects[0].DamageMultiplier:1m;
        private bool _clearcast;
        private decimal _focusExpires;
        public int FocusRolls { get; private set; }
        private string? _discountedCast;
        private bool _mastery;
        public int LightningOverloadProcs{get;private set;}
        public int BuffedLavaBursts{get;private set;}
        public int ClearcastingProcs{get;private set;}
        public int ClearcastingConsumed{get;private set;}
        public int ElementalMasteryCasts{get;private set;}

        public void Process(SimulationContext ctx,CombatEvent ev)
        {
            if (!string.Equals(ev.SourceActorKey,"shaman",StringComparison.OrdinalIgnoreCase)) return;
            if (_clearcast && ctx.CurrentTimeSeconds >= _focusExpires)
            {
                _clearcast=false;
                RestoreCosts();
            }
            if (_singleChain != null && ev.Type==CombatEventType.RotationDecision)
            {
                // Reserve enough mana for Bolt filler. Mastery's faster Bolt wins
                // against one target even when Chain has no cooldown.
                var remaining=request.DurationSeconds-ctx.CurrentTimeSeconds;
                var bolt=actor.Abilities["lightning-bolt"].Definition;
                var chain=actor.Abilities["chain-lightning"].Definition;
                var fillers=Math.Max(0m,decimal.Floor((remaining-chain.CastTimeSeconds)/bolt.CastTimeSeconds));
                var budget=actor.Resources["mana"].Current+actor.Stats.Get("mp5")*remaining/5m;
                _singleChain.IsEnabled=!_mastery && (_clearcast ||
                    budget>=_baseCosts["chain-lightning"]+fillers*_baseCosts["lightning-bolt"]);
            }
            if (ev.Type==CombatEventType.AuraApplied && ev.AbilityKey=="elemental-mastery")
                SetMastery(true);
            if (ev.Type==CombatEventType.AuraRemoved && ev.AbilityKey=="elemental-mastery")
                SetMastery(false);
            if (ev.Type==CombatEventType.AbilityCastStarted)
            {
                if (ev.AbilityKey=="elemental-mastery") ElementalMasteryCasts++;
                if (ev.AbilityKey=="lava-burst" && actor.Abilities.TryGetValue("lava-burst",out var lava))
                {
                    var hasFlame=ctx.GetActor("target")?.ActiveAuras.Any(a=>a.Definition.Key=="flame-shock"&&
                        a.SourceActorKey=="shaman"&&a.ExpiresAtSeconds>ctx.CurrentTimeSeconds)??false;
                    lava.Definition.Effects[0].DamageMultiplier=_lavaBase*(hasFlame?
                        1m+request.Tuning.LavaBurstFlameShockBonusPercent/100m:1m);
                    if (hasFlame) BuffedLavaBursts++;
                }
                if (_clearcast && ev.AbilityKey is { } spell && ConsumesFocus(spell))
                {
                    _clearcast=false;
                    _discountedCast=ev.AbilityKey;
                    ClearcastingConsumed++;
                }
            }
            if (ev.Type==CombatEventType.AbilityCastCompleted && ev.AbilityKey==_discountedCast)
            {
                // The executor has already paid the discounted cost at completion.
                _discountedCast=null;
                RestoreCosts();
            }
            // EV-0137: Focus rolls once at launch, even on a miss. An
            // overload may grant a charge but cannot consume one.
            if (ev.Type == CombatEventType.AbilityCastCompleted && ev.AbilityKey is { } keyUsed &&
                (ConsumesFocus(keyUsed) || keyUsed.StartsWith("lightning-overload-", StringComparison.Ordinal)))
                RollFocus(ctx);
            if (ev.Type == CombatEventType.Damage && ev.AbilityKey == "magma-totem" &&
                ev.IsPeriodic && ev.TargetActorKey == "target" && ctx.GetActor("target") is { } boss)
            {
                var pulse = actor.Abilities["magma-totem"].Definition.Effects.Single();
                foreach (var add in ctx.Actors.Values.Where(a => a.IsAlive && a.TeamKey == boss.TeamKey &&
                    a != boss && ctx.InSameCleaveGroup(boss, a)).OrderBy(a => a.Key, StringComparer.Ordinal))
                {
                    executor.ExecuteBackgroundDirectDamage(ctx, actor, add, "magma-totem-secondary",
                        "Magma Totem (additional target)", new AbilityEffectDefinition
                        {
                            Key = "magma-totem-secondary-tick", EffectType = AbilityEffectTypes.DirectDamage,
                            TargetType = AbilityTargetTypes.Enemy, SchoolKey = pulse.SchoolKey,
                            ResolutionType = pulse.ResolutionType, CanMiss = pulse.CanMiss, CanCrit = pulse.CanCrit,
                            MinimumValue = pulse.MinimumValue, MaximumValue = pulse.MaximumValue
                        });
                }
            }
            if (ev.Type!=CombatEventType.Damage || ev.ResultKey is not ("hit" or "critical") ||
                ev.IsPeriodic || ev.IsChannelTick || ev.TargetActorKey is null) return;
            if (!request.UseLightningOverload || request.Talents.Rank("lightning-overload")==0 ||
                ev.AbilityKey is not ("lightning-bolt" or "lightning-bolt-rank7" or "lightning-bolt-rank8" or "chain-lightning")) return;
            var chance=request.Talents.Rank("lightning-overload") switch
            {
                1=>request.Tuning.LightningOverloadChancePercentRank1,
                2=>request.Tuning.LightningOverloadChancePercentRank2,
                _=>request.Tuning.LightningOverloadChancePercentRank3
            };
            if (ev.AbilityKey=="chain-lightning") chance/=3m;
            if ((decimal)ctx.Random.NextDouble()*100m>=chance) return;
            var key=ev.AbilityKey switch
            {
                "lightning-bolt"=>"lightning-overload-bolt",
                "lightning-bolt-rank7"=>"lightning-overload-bolt-rank7",
                "lightning-bolt-rank8"=>"lightning-overload-bolt-rank8",
                _=>"lightning-overload-chain"
            };
            // A triggered copy does not compete with the next hardcast or the
            // player's input lock. Preserve the engine's target selection for chains.
            if (request.UseRaidRotation && (key != "lightning-overload-chain" || !request.HasCleaveTargets) &&
                ctx.GetActor(ev.TargetActorKey) is { IsAlive: true } victim)
            {
                var copy = actor.Abilities[key].Definition;
                executor.ExecuteBackgroundDirectDamage(ctx, actor, victim, key, copy.Name, copy.Effects[0]);
                LightningOverloadProcs++;
                RollFocus(ctx);
            }
            else if (executor.TryStartAbility(ctx,"shaman",ev.TargetActorKey,key).Success) LightningOverloadProcs++;
        }

        private void RollFocus(SimulationContext ctx)
        {
            if (request.Talents.Rank("elemental-focus") == 0 || _clearcast) return;
            FocusRolls++;
            if (ctx.Random.NextDouble() >= .10) return;
            _clearcast = true;
            _focusExpires = ctx.CurrentTimeSeconds + 15m;
            ClearcastingProcs++;
            DiscountCosts();
        }
        private static bool ConsumesFocus(string key) => key is "lightning-bolt" or
            "lightning-bolt-rank7" or "lightning-bolt-rank8" or "chain-lightning" or "lava-burst" or "flame-shock" or
            "earth-shock" or "fire-nova";

        private void DiscountCosts()
        {
            foreach (var key in _baseCosts.Keys)
                if (actor.Abilities.TryGetValue(key,out var ability) && ability.Definition.ResourceCosts.Count>0 &&
                    ConsumesFocus(key))
                    ability.Definition.ResourceCosts[0].Amount=0m;
        }
        private void RestoreCosts()
        {
            foreach (var (key,cost) in _baseCosts)
                if (actor.Abilities.TryGetValue(key,out var ability) && ability.Definition.ResourceCosts.Count>0)
                    ability.Definition.ResourceCosts[0].Amount=cost;
        }
        private void SetMastery(bool enabled)
        {
            if (_mastery==enabled) return;
            _mastery=enabled;
            foreach (var key in new[]{"lightning-bolt","lightning-bolt-rank7","lightning-bolt-rank8","lava-burst"})
                if (actor.Abilities.TryGetValue(key,out var a))
                    a.Definition.CastTimeSeconds+=enabled?-.5m:.5m;
            if (actor.Abilities.TryGetValue("chain-lightning",out var chain))
                chain.Definition.CooldownSeconds=enabled?0m:6m;
        }
    }
}

internal sealed record ElementalPrecombatPreparation(ElementalShamanSimRequest Request,
    SimulationContext Context,SimulationActorState Actor,SimulationActorState Target,
    decimal SpellPower,decimal MaximumMana,ForeverLevel60BaselineObservation? Baseline,
    List<string> Notes,RotationProfile Rotation)
{
    public decimal SpellHitPercent=>Request.BaseSpellHitPercent+
        Actor.Stats.Get("spell-hit-chance-percent")+Request.Talents.Rank("tidal-focus");
    public decimal SpellCritPercent=>Request.SpellCritPercent+
        Actor.Stats.Get("spell-critical-chance-percent")+Request.Talents.Rank("thundering-strikes");
}

public sealed record ElementalPrecombatPreview(WarcraftSim.Core.Stats.StatCollection EffectiveStats,
    decimal SpellPower,decimal MaximumMana,decimal MaximumHealth,object? Baseline,
    string SourceStatus,IReadOnlyList<string> ModelingNotes,RotationProfile Rotation,
    decimal HardcastHastePercent)
{
    public string StatPreviewScope=>"elemental-exact-precombat-display-only-not-current-client-certified";
}
