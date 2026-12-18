using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Rotations;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Core.Simulation.Healing;
using WarcraftSim.Data.Forever.Druid;
using WarcraftSim.Data.Forever.Items;

namespace WarcraftSim.Api.Simulation;

/// <summary>CP138: adaptive level-60 Moonkin DPS with Eclipse, Nature's Grace and
/// baseline Omen, using the common event-driven resource and item pipelines.</summary>
public sealed class BalanceDruidSimRunner
{
    public BalanceDruidSimResponse Run(BalanceDruidSimRequest request,
        CancellationToken cancellationToken=default)
    {
        var prepared=Prepare(request,cancellationToken);
        request=prepared.Request;
        var (ctx,actor,boss,sp,maxMana,baseline,preparationNotes,rotation)=
            (prepared.Context,prepared.Actor,prepared.Target,prepared.SpellPower,
             prepared.MaximumMana,prepared.Baseline,prepared.Notes,prepared.Rotation);
        var t=request.Tuning;

        var aura=new AuraManager();
        var raidDebuffs=new ForeverExternalTargetDebuffProcessor(new ForeverExternalModifierSelection {
            TargetDebuffs=request.MaintainCurseOfElements ? ["curse-of-elements"] : [],
            TargetDebuffMode="maintained"
        },actor.Level,aura);
        var revelation = new CasterRevelation(actor, aura, request.Character.Equipment.Items
            .Any(item => item.EnchantSpellId == CasterRevelation.EnchantId));
        var roll=new ForeverCasterSoloSupport.SpellRolls(
            prepared.SpellHitPercent,prepared.SpellCritPercent,
            1.5m+request.Talents.Rank("vengeance")*.1m, revelation);
        var wrathRolls = new BalanceWrathRolls(roll);
        var state = new BalanceState(request, rotation, actor, sp, baseline is not null)
        {
            ProjectileRolls = request.ProjectileDistanceYards > 0m ? wrathRolls : null,
            HitCapped = prepared.SpellHitPercent + actor.Stats.Get("spell-hit-percent") >= 100m
        };
        var executor=new AbilityExecutor(aura,new CasterSpellPiercing(wrathRolls, request.DamageWindows),new ForeverCasterSoloSupport.Unmitigated(),
            abilityTimingProvider:baseline is null ? state : new ForeverEquipmentCastHasteTimingProvider(state),
            // A simultaneous decision must see the spent Eclipse stack and mana debit.
            completionOrderedAbilityKeys: request.Talents.UseBuild71427
                ? new HashSet<string> { "starfire", "wrath" } : null);
        var potion=baseline is null ? new CasterManaPotionProcessor(actor,executor,
            request.MajorManaPotionCharges,request.MajorManaPotionBelowManaPercent) : null;
        var items=new CombatUseItemProcessor(request.CombatItems,executor,actor,"target","druid");
        var priority=new PriorityRotationExecutor(rotation,"druid","target",executor,true)
        {
            ResumeRotationAt = request.RotationPauses.Count == 0 ? null :
                now => request.RotationPauses.FirstOrDefault(p => p.Start <= now && now < p.End)?.End
        };
        var hurricane=new BalanceHurricaneCleaveProcessor("druid",executor,
            request.HurricaneSecondaryTargetLimit);
        var thornsDamage=t.ThornsBaseDamage + (sp+actor.Stats.Get("nature-power")+actor.Stats.Get("nature-spell-power"))*t.ThornsSpellPowerCoefficient;
        // Balance-only historical Naturalist and Nature-school Moonfury scaling.
        // Base/power conventions remain provisional; shared Feral is unchanged.
        // Restoration currently has no Thorns wiring.
        if(request.Talents.Rank("naturalist")!=0)
            thornsDamage*=request.Talents.NaturalistMultiplier();
        if(request.Talents.Rank("moonfury")!=0)
            thornsDamage*=1m+request.Talents.Rank("moonfury")*.02m;
        if (request.Talents.UseBuild71427 && request.Talents.Rank("moonkin-form") > 0)
            thornsDamage *= 1.10m;
        var thorns=new FeralThornsProcessor("druid",request.UseThorns,thornsDamage);
        var absorbs=new AbsorbManager();
        var regen=new FiveSecondManaRegenerationProcessor("druid",t.ManaRegenPerSecond,
            Math.Max(0m,actor.Stats.Get("mp5")),request.Talents.CastingRegenFraction())
        {
            InnervateIncludesMp5 = request.Talents.UseBuild71427
        };
        var engine=new SimulationEngine([
            new SoloDpsAddLifecycleProcessor(new() { Enabled = request.AddWindows.Count > 0, AddWindows = request.AddWindows }, "druid"),
            revelation,wrathRolls,executor,aura,absorbs,raidDebuffs,
            new ScriptedEncounterDamageProcessor(new ForeverCasterSoloSupport.Unmitigated(),absorbs,
                modifyRawDamage: (context, defender, ev, raw) =>
                    ev.SchoolKey == "physical" && defender.ActiveAuras.Any(a =>
                        a.Definition.Key == "druid-barkskin" &&
                        a.IsActiveAt(context.CurrentTimeSeconds)) ? raw * .8m : raw),
            regen,state,items,..(potion is null ? Array.Empty<ICombatEventProcessor>() : [potion]),hurricane,thorns,
            new ThreatManager(new SoloDamageThreatResolver("druid",
                ev => ev.SchoolKey is "nature" or "arcane"
                    ? 1m-.10m*request.Talents.Rank("subtlety")
                    : 1m)),priority]);
        regen.Initialize(ctx);
        var run=engine.Run(ctx,started => {
            if(request.UseThorns)
                aura.ApplyAura(started,actor,new WarcraftSim.Core.Auras.AuraDefinition {
                    Key="druid-thorns",Name="Thorns",DurationSeconds=request.DurationSeconds+1m
                },actor.Key,"thorns","balance-thorns");
            if(request.IncomingBossHitDamage>0m)
                for(decimal at=2m;at<request.DurationSeconds;at+=request.BossSwingIntervalSeconds)
                    started.ScheduleEvent(new CombatEvent {
                        TimeSeconds=at,Type=CombatEventType.ScriptedDamage,
                        SourceActorKey=boss.Key,TargetActorKey=actor.Key,
                        EncounterEventKey="balance-incoming-test",SchoolKey="physical",
                        MitigationType=DamageMitigationTypes.None,RawAmount=request.IncomingBossHitDamage
                    });
        });
        run.CustomMetrics["revelation-procs"] = revelation.Procs;
        run.CustomMetrics["revelation-spent"] = revelation.Spent;
        run.CustomMetrics["balance-hurricane-secondary-hits"]=hurricane.SecondaryHits;
        run.CustomMetrics["balance-thorns-hits"]=thorns.Hits;
        var report=run.Summary.ActorSummaries["druid"];
        return new BalanceDruidSimResponse
        {
            Dps=report.DamageDone/request.DurationSeconds,DamageDone=report.DamageDone,
            EndingMana=actor.Resources["mana"].Current,MaximumMana=maxMana,SpellPower=sp,
            MaximumHealth=actor.MaximumHealth,EndingHealth=actor.CurrentHealth,
            ResolvedRotation=string.Join(" > ",rotation.Entries.Select(e=>e.AbilityKey)),
            EclipseChargesGenerated=state.ChargesGenerated,
            EclipseEmpoweredStarfires=state.EmpoweredStarfires,
            MaximumEclipseCharges=state.MaxCharges,
            OmenProcs=state.OmenProcs,OmenConsumed=state.OmenConsumed,
            NaturesGraceProcs=state.NaturesGraceProcs,
            MajorManaPotionUses=potion?.Uses??items.Uses.GetValueOrDefault("major-mana-potion"),
            CombatItemUses=new Dictionary<string,int>(items.Uses,StringComparer.OrdinalIgnoreCase),
            DamageByAbility=new Dictionary<string,decimal>(report.DamageDoneByAbility,StringComparer.OrdinalIgnoreCase),
            Run=run,
            ModelingNotes=[
                ..ForeverCasterSoloSupport.BaselineModelingNotes(baseline,"druid"),
                ..preparationNotes,
                request.MaintainCurseOfElements ? "Curse of the Elements is maintained on the primary target." : "No external curse assumed.",
                $"Base damage uses {t.WrathDamage} for Wrath, {t.StarfireDamage} for Starfire, {t.MoonfireDirectDamage} plus {t.MoonfireTickDamage} per tick for Moonfire and {t.InsectSwarmTickDamage} per tick for Insect Swarm.",
                request.Talents.UseBuild71427
                    ? "Build 71427 Balance ranks. Only Starlight Wrath reduces both cast times. Improved Starfire stuns, Roots, Dreamstate on allies and pushback protection have no effect in this solo scenario."
                    : request.Talents.Rank("starlight-wrath") > 0
                    ? "Starlight Wrath reduces Wrath mana and both Wrath and Starfire cast times."
                    : "Historical Improved Wrath and Improved Starfire retain their separate cast reductions.",
                request.Talents.UseBuild71427
                    ? "Nature's Grace begins 10ms after a direct crit. It grants 10% cast speed and reduces the global cooldown another 10% for three seconds."
                    : "Historical Nature's Grace reduces cast time and GCD by 10% for three seconds after a direct crit.",
                request.Talents.UseBuild71427
                    ? "Clearcasting arrives 10ms after a proc and is consumed at payment. Omen scales its 1.5s reference chance by base cast time. Moonkin doubles the chance and halves the 10s cooldown. Clearcasting lasts 15s and excludes Wrath."
                    : "Omen uses a configurable chance and 10s cooldown. Wrath cannot consume it.",
                request.Talents.UseBuild71427
                    ? "Eclipse grants two charges per landed Wrath at release for 15 seconds, capped at four. Wrath travels at 20 yards/s. Self Innervate scales Spirit and MP5."
                    : "Eclipse grants two charges on completed Wrath, capped at four, for 15s. Each empowered Starfire consumes one charge.",
                "Default priority maintains DoTs only when enough time remains and considers Eclipse, free-cast procs, expected throughput, Mana and encounter length. CustomPriority overrides it.",
                baseline is null
                    ? "Profiles represent provisional gear/enchants and assumed aggregate budgets. Trinket use, raid buffs, boss debuffs, moving targets are not yet resolved by this solo runner."
                    : "Prepared catalog gear, static enchants and selected self buffs carry source labels above. Dynamic trinket effects, selected target debuffs, moving targets remain unsupported.",
                "Hurricane III defaults to 1,495 mana with ten one-second ticks at 132 base damage per target.",
                "Periodic hit/crit resolution is still based on the generic engine. The Omen proc rate and rank-60 spell-power scaling remain provisional.",
                "CP152: Faerie Fire applies a target-owned 40s armor debuff, with rank 4 armor/mana verified; Balance deals no physical damage without external melee attackers.",
                "CP152: Hurricane hits configured additional enemies with independent spell rolls; raid geometry is not modeled. Optional Thorns + scripted incoming attacks are off by default."
            ]
        };
    }

    // Exact isolated precombat path, shared with read-only previews. No events run.
    internal static BalancePrecombatPreparation Prepare(BalanceDruidSimRequest request,
        CancellationToken cancellationToken=default)
    {
        ArgumentNullException.ThrowIfNull(request);
        request=CasterSimulationRequestSnapshot.Create(request);
        if(request.Talents is null||request.Tuning is null||request.CombatItems is null||request.Character is null||request.ExternalModifiers is null)
            throw new ArgumentException("Balance requires talents, tuning, items and a character.");
        RotationPause.Validate(request.RotationPauses, request.DurationSeconds);
        BossDamageWindow.Validate(request.DamageWindows, request.DurationSeconds);
        request.Talents.Validate();request.CombatItems.Validate("druid");
        if (request.ProjectileDistanceYards is < 0m or > 100m)
            throw new ArgumentException("Balance projectile distance must be between 0 and 100 yards.");
        if (request.UseRaidRotation && !request.Talents.UseBuild71427)
            throw new ArgumentException("The Balance raid priority requires current talents.");
        if(request.MajorManaPotionCharges is <0 or >20 ||
            request.MajorManaPotionBelowManaPercent is <0m or >100m)
            throw new ArgumentException("Invalid Mana Potion charges or threshold.");
        var baseline=ForeverLevel60Baseline.Resolve(request.Level60Baseline,
            request.UseReviewedLevel60Baseline,request.Character.Race??"","druid",
            request.UseProvisionalLevel60Baseline);
        if(baseline is not null)
            ForeverCasterSoloSupport.PrepareCombatItems(request.CombatItems,
                request.MajorManaPotionCharges,request.MajorManaPotionBelowManaPercent);
        if (request.AdditionalTargets is <0 or >8 ||
            request.HurricaneSecondaryTargetLimit is <0 or >8 ||
            request.IncomingBossHitDamage<0m || request.BossSwingIntervalSeconds<=0m)
            throw new ArgumentException("Invalid Balance Druid multi-target scenario.");
        ForeverCasterSoloSupport.ValidatePercent(request.BaseSpellHitPercent,"Spell hit");
        ForeverCasterSoloSupport.ValidatePercent(request.SpellCritPercent,"Spell crit");
        ForeverCasterSoloSupport.ValidatePercent(request.OmenProcChancePercent,"Omen proc chance");
        var t=request.Tuning;
        if(new[]{t.WrathDamage,t.WrathMana,t.StarfireDamage,t.StarfireMana,
            t.MoonfireDirectDamage,t.MoonfireTickDamage,t.MoonfireMana,
            t.InsectSwarmTickDamage,t.InsectSwarmMana,t.HurricaneTickDamage,
            t.HurricaneMana,t.ManaRegenPerSecond,
            t.EclipseCastReductionPerRank}.Any(v=>v<0m))
            throw new ArgumentException("Balance damage, costs and timing must be nonnegative.");
        var preparationNotes=new List<string>();
        var (ctx,actor,boss,sp,maxMana)=ForeverCasterSoloSupport.Create(request.Character,
            "druid","balance",request.Seed,request.DurationSeconds,request.CaptureTimeline,
            request.MaximumHealth,request.TargetMaximumHealth,request.StartingManaPercent,cancellationToken,baseline,
            intellectMultiplier:request.Talents.Rank("heart-of-the-wild") is > 0 and var heart ? 1m + .02m * heart : 1m,
            externalModifiers:request.ExternalModifiers,preparationNotes:preparationNotes,
            includeManualFlatMana:request.UseRaidRotation);
        // WoWSims Forever, sim/core/mana_regen_test.go. This is a private
        // request snapshot. Only the Spirit component is multiplied by Innervate.
        if(request.UseSpiritBasedManaRegen)
        {
            t.ManaRegenPerSecond=6.25m+Math.Max(0m,actor.Stats.Get("spirit"))/8m;
            preparationNotes.Add($"Level 60 Spirit grants {t.ManaRegenPerSecond:0.###} mana/s outside the five-second rule. The manual rate is ignored.");
        }
        if (!SoloDpsAddLifecycleProcessor.CreateTimedAdds(ctx, request.AddWindows))
        {
            for (var i=1;i<=request.AdditionalTargets;i++)
            {
                var add=new SimulationActorState {Key=$"target-{i}",TeamKey="enemy",
                    Level=63,Name="Hurricane target",MaximumHealth=request.TargetMaximumHealth};
                add.InitializeHealth(add.MaximumHealth);ctx.AddActor(add);
            }
        }
        foreach (var spell in ForeverBalanceDruidSpellbook.Create(request.Talents, t, sp,
            actor.Stats.Get("arcane-power")+actor.Stats.Get("arcane-spell-power"), actor.Stats.Get("nature-power")+actor.Stats.Get("nature-spell-power")))
        {
            if (request.Talents.UseBuild71427 && !request.UseEclipse && spell.Key == "wrath")
                spell.Effects[0].BonusCriticalChancePercent = 0m;
            if (spell.Key == "wrath")
                spell.Effects[0].TravelTimeSeconds = request.ProjectileDistanceYards / 20m;
            // Swarming Idol (1291061) adds a tick independently of Nature's Splendor.
            if (spell.Key == "insect-swarm" && request.Character.Equipment.Items.Any(item =>
                item.ItemId == 272430 && item.SlotKey is "ranged" or "relic"))
                spell.Effects[0].DurationSeconds += 2m;
            actor.AddAbility(spell);
        }
        actor.AddAbility(ForeverDruidSharedCooldowns.CreateInnervate());
        actor.AddAbility(ForeverDruidSharedCooldowns.CreateBarkskin());
        var rotation=BalanceAdaptiveRotation.Build(request);
        return new(request,ctx,actor,boss,sp,maxMana,baseline,preparationNotes,rotation);
    }

    public static BalancePrecombatPreview Preview(BalanceDruidSimRequest request)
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
            [..ForeverCasterSoloSupport.BaselineModelingNotes(prepared.Baseline,"druid"),..prepared.Notes,
                "Display-only exact precombat snapshot. Hit and critical chance include manual, derived and passive talent inputs, excluding ability-specific bonuses and combat procs. Rotation entries are initial priority only: BalanceState reorders adaptive priorities during combat using Eclipse, procs, Mana and remaining time. Hardcast haste excludes dynamic Nature's Grace and Eclipse, GCDs, channels and periodic ticks. Historical model parity is not current-client certification."],
            prepared.Rotation,prepared.Baseline is null ? 0m : Math.Max(0m,
                prepared.Actor.Stats.Get("haste-percent")+prepared.Actor.Stats.Get("cast-haste-percent")));
    }

    private sealed class BalanceState(BalanceDruidSimRequest r,RotationProfile rotation,
        SimulationActorState actor,decimal spellPower,bool preparedCombatItems):ICombatEventProcessor,IAbilityTimingProvider
    {
        public BalanceWrathRolls? ProjectileRolls { get; init; }
        public bool HitCapped { get; init; }

        private static readonly HashSet<string> CombatItemKeys=ForeverCombatItemCatalog.CreateAll()
            .Select(item=>item.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string,decimal> _baseCosts=actor.Abilities
            .Where(p=>p.Value.Definition.ResourceCosts.Count>0)
            .ToDictionary(p=>p.Key,p=>p.Value.Definition.ResourceCosts[0].Amount,StringComparer.OrdinalIgnoreCase);
        private readonly decimal _eclipseReduction = r.Talents.UseBuild71427
            ? BalanceTalentTree71427.EclipseCastReduction(r.Talents.Rank("eclipse"))
            : r.Tuning.EclipseCastReductionPerRank * r.Talents.Rank("eclipse");
        private int _charges;
        private decimal _expires;
        private decimal? _queuedBeforeEclipse;
        private decimal _graceStarts;
        private decimal _graceExpires;
        private Guid? _empoweredCast;
        private Guid? _lastEmpoweredStarfire;
        private decimal _nextOmenEligible;
        private bool _omen;
        private decimal _omenExpires;
        private bool CanConsumeOmen(string key) => r.Talents.UseBuild71427
            ? key is "moonfire" or "starfire" or "insect-swarm" or "hurricane"
            : key != "wrath";

        private void TryOmen(SimulationContext ctx, string key, int rolls = 1, Guid? execution = null)
        {
            if (!r.UseOmenOfClarity || (_omen && !r.Talents.UseBuild71427) || ctx.CurrentTimeSeconds < _nextOmenEligible) return;
            var moonkin = r.Talents.Rank("moonkin-form") > 0;
            var chance = r.OmenProcChancePercent * (moonkin ? 2m : 1m);
            if (r.Talents.UseBuild71427 && actor.Abilities[key].Definition.CastTimeSeconds > 0)
            {
                // WoWSims omenSpeed reads the flat-adjusted, pre-haste cast
                // time. Eclipse shortens that time even on the last charge.
                var cast = actor.Abilities[key].Definition.CastTimeSeconds;
                if (key == "starfire" && execution.HasValue && _lastEmpoweredStarfire == execution)
                    cast -= _eclipseReduction;
                chance *= cast / 1.5m;
            }
            for (var i = 0; i < rolls; i++)
            {
                if ((decimal)ctx.Random.NextDouble() * 100m >= chance) continue;
                if (r.Talents.UseBuild71427)
                {
                    // The batch arrives after same-timestamp instants have paid.
                    ctx.ScheduleEvent(new CombatEvent
                    {
                        TimeSeconds = ctx.CurrentTimeSeconds + .010m,
                        Type = CombatEventType.AuraApplied, SourceActorKey = "druid",
                        TargetActorKey = "druid", AbilityKey = "clearcasting"
                    });
                }
                else ActivateOmen(ctx);
                _nextOmenEligible = ctx.CurrentTimeSeconds + (r.Talents.UseBuild71427 && moonkin ? 5m : 10m);
                return;
            }
        }
        private void ActivateOmen(SimulationContext ctx)
        {
            _omen = true;
            OmenProcs++;
            _omenExpires = ctx.CurrentTimeSeconds + 15m;
            DiscountOmen();
        }

        private string? _freeCast;
        public int ChargesGenerated{get;private set;}
        public int EmpoweredStarfires{get;private set;}
        public int MaxCharges{get;private set;}
        public int OmenProcs{get;private set;}
        public int OmenConsumed{get;private set;}
        public int NaturesGraceProcs{get;private set;}
        public AbilityTimingSnapshot Resolve(SimulationContext context,SimulationActorState source,
            AbilityDefinition ability)
        {
            // Prepared catalog items retain their own timing, including instant
            // off-GCD recovery. Eclipse and Nature's Grace affect class spells,
            // not item casts, GCDs or channels. Preserve the legacy preview path.
            if(preparedCombatItems && CombatItemKeys.Contains(ability.Key))
                return AbilityTimingSnapshot.FromAbility(ability);
            var stacks=EffectiveCharges(context);
            var reduction=ability.Key=="starfire"&&r.UseEclipse&&r.Talents.Rank("eclipse")>0&&stacks>0
                ?_eclipseReduction:0m;
            var grace=context.CurrentTimeSeconds>=_graceStarts && context.CurrentTimeSeconds<_graceExpires;
            var cast=Math.Max(0m,ability.CastTimeSeconds-reduction);
            var gcd=ability.GlobalCooldownSeconds;
            if(grace)
            {
                cast=r.Talents.UseBuild71427 ? cast/1.10m : cast*.90m;
                if (!r.Talents.UseBuild71427 || ability.Key != "innervate") gcd*=.90m;
                if(r.Talents.UseBuild71427)gcd/=1.10m;
            }
            return new AbilityTimingSnapshot
            {
                CastTimeSeconds=cast,
                GlobalCooldownSeconds=gcd>0m ? Math.Max(1m,gcd) : 0m,
                ChannelDurationSeconds=ability.ChannelDurationSeconds,
                ChannelTickIntervalSeconds=ability.ChannelTickIntervalSeconds
            };
        }
        private int EffectiveCharges(SimulationContext context)
        {
            if(_charges>0&&context.CurrentTimeSeconds>=_expires)_charges=0;
            return _charges;
        }
        private bool CanAffordStarfireOverRemainingFight(SimulationContext ctx)
        {
            if(!r.ConserveManaForEncounter||_omen)return true;
            if(!actor.Resources.TryGetValue("mana",out var mana))return true;
            var remaining=Math.Max(0m,r.DurationSeconds-ctx.CurrentTimeSeconds);
            if(remaining<=12m)return true;
            var wrathCost=_baseCosts.GetValueOrDefault("wrath");
            var starfireCost=_baseCosts.GetValueOrDefault("starfire");
            var wrathCast=Math.Max(1.5m,2m-r.Talents.WrathSpeedRank()*.1m);
            // Sustained casting suppresses Spirit. Avoid budgeting a whole horizon
            // of out-of-combat regen or extending a temporary Innervate.
            var regen=Math.Max(0m,actor.Stats.Get("mp5"))/5m+
                r.Tuning.ManaRegenPerSecond*r.Talents.CastingRegenFraction();
            // Reserve a modest horizon of cheap Wrath casts; do not reserve the whole
            // 300s fight, which would incorrectly refuse all profitable Starfires.
            var horizon=Math.Min(35m,remaining);
            var expectedFillerCost=horizon/wrathCast*wrathCost;
            var projectedMana=mana.Current+horizon*regen;
            return projectedMana-expectedFillerCost>=Math.Max(0m,starfireCost-wrathCost);
        }
        private bool ShouldUseStarfire(SimulationContext ctx)
        {
            if(!r.UseStarfire)return false;
            if(r.CustomPriority.Count>0)return true;
            var stacks=EffectiveCharges(ctx);
            if(r.StarfireOnlyWithEclipse && (!r.UseEclipse||r.Talents.Rank("eclipse")==0||stacks==0))
                return false;
            if(r.RotationPolicy=="legacy")return CanAffordStarfireOverRemainingFight(ctx);
            // The reference queues during Wrath before the result is known.
            // Only a hit-capped caster can anticipate newly granted charges.
            if (r.UseRaidRotation && _queuedBeforeEclipse == ctx.CurrentTimeSeconds)
                return false;
            if(!CanAffordStarfireOverRemainingFight(ctx))return false;
            var wrathDamage=(r.Tuning.WrathDamage+(spellPower+actor.Stats.Get("nature-power")+actor.Stats.Get("nature-spell-power"))*.571m);
            var starfireDamage=(r.Tuning.StarfireDamage+spellPower+actor.Stats.Get("arcane-power")+actor.Stats.Get("arcane-spell-power"));
            var wrathTime=Math.Max(1.5m,2m-r.Talents.WrathSpeedRank()*.1m);
            var starfireTime=Math.Max(1.5m,3.5m-r.Talents.StarfireSpeedRank()*.1m-
                (stacks>0?_eclipseReduction:0m));
            // If the ability is not throughput-positive, use Wrath to save Mana;
            // still use a free Omen Starfire even if the difference is small.
            return _omen||starfireDamage/starfireTime>=wrathDamage/wrathTime*1.01m;
        }
        private void RefreshRotation(SimulationContext ctx)
        {
            if(r.CustomPriority.Count>0)return;
            var remaining = r.DurationSeconds - ctx.CurrentTimeSeconds;
            var current = r.Talents.UseBuild71427 && r.RotationPolicy == "adaptive";
            var refreshDots = current ? remaining > 8m : remaining >= 3m;
            foreach(var entry in rotation.Entries)
            {
                switch(entry.AbilityKey)
                {
                    case "starfire":entry.IsEnabled=ShouldUseStarfire(ctx);break;
                    case "moonfire":
                        // The final instant is worthwhile for its direct hit
                        // even when the existing DoT has time left.
                        var finish = current && remaining <= 2.5m;
                        entry.IsEnabled = r.UseMoonfire && (refreshDots || finish);
                        if (finish)
                            entry.Conditions.RemoveAll(c => c.ConditionType == RotationConditionTypes.TargetAuraMissing);
                        break;
                    case "insect-swarm":
                        entry.IsEnabled = r.UseInsectSwarm && refreshDots;
                        break;
                }
            }
        }
        private void DiscountOmen()
        {
            foreach(var (key,cost) in _baseCosts)
                if(CanConsumeOmen(key)&&actor.Abilities.TryGetValue(key,out var ability)&&
                    ability.Definition.ResourceCosts.Count>0)
                    ability.Definition.ResourceCosts[0].Amount=0m;
        }
        private void RestoreCosts()
        {
            foreach(var (key,cost) in _baseCosts)
                if(actor.Abilities.TryGetValue(key,out var ability)&&
                    ability.Definition.ResourceCosts.Count>0)
                    ability.Definition.ResourceCosts[0].Amount=cost;
        }
        private void GrantEclipse(SimulationContext ctx)
        {
            if (!r.UseEclipse || r.Talents.Rank("eclipse") == 0) return;
            var before = _charges;
            _charges = Math.Min(4, _charges + 2);
            ChargesGenerated += _charges - before;
            MaxCharges = Math.Max(MaxCharges, _charges);
            _expires = ctx.CurrentTimeSeconds + 15m;
        }

        public void Process(SimulationContext ctx,CombatEvent ev)
        {
            EffectiveCharges(ctx);
            if (r.Talents.UseBuild71427 && _omen && ctx.CurrentTimeSeconds >= _omenExpires)
            {
                _omen = false;
                RestoreCosts();
            }
            if(ev.SourceActorKey=="druid")
            {
                if (ev.Type == CombatEventType.AuraApplied && ev.AbilityKey == "clearcasting")
                    ActivateOmen(ctx);
                if(ev.Type==CombatEventType.AbilityCastStarted)
                {
                    if (ev.AbilityKey == "hurricane" && r.HurricaneAtSeconds.HasValue)
                        rotation.Entries.Single(e => e.AbilityKey == "hurricane").IsEnabled = false;
                    if(ev.AbilityKey=="starfire"&&_charges>0)
                    {
                        _empoweredCast=ev.AbilityExecutionId;
                    }
                    if(!r.Talents.UseBuild71427&&_omen&&ev.AbilityKey is not null&&CanConsumeOmen(ev.AbilityKey)&&
                        _baseCosts.ContainsKey(ev.AbilityKey))
                    {
                        _omen=false;_freeCast=ev.AbilityKey;OmenConsumed++;
                    }
                }
                if(ev.Type==CombatEventType.AbilityCastCompleted)
                {
                    if (ev.AbilityKey=="starfire" && _empoweredCast.HasValue && ev.AbilityExecutionId==_empoweredCast)
                    {
                        // The speed is snapshotted at start. A completed cast
                        // spends a charge even if its hit roll subsequently misses.
                        if (_charges>0) _charges--;
                        EmpoweredStarfires++;
                        _lastEmpoweredStarfire = ev.AbilityExecutionId;
                        _empoweredCast=null;
                    }
                    if (ev.AbilityKey == "wrath")
                    {
                        if (!HitCapped && _charges == 0)
                            _queuedBeforeEclipse = ctx.CurrentTimeSeconds;
                        var landed = ProjectileRolls?.Launch(ctx, actor, ev) == true;
                        if (!r.Talents.UseBuild71427 || landed)
                            GrantEclipse(ctx);
                    }
                    // The executor debits mana on completion. A batch during
                    // a hardcast discounts that cast and consumes the proc once.
                    if (r.Talents.UseBuild71427 && _omen && ev.AbilityKey is { } key && CanConsumeOmen(key))
                    {
                        _omen = false;
                        OmenConsumed++;
                        RestoreCosts();
                    }
                    if(_freeCast==ev.AbilityKey)
                    {
                        _freeCast=null;RestoreCosts();
                    }
                }
                if(ev.Type==CombatEventType.Damage&&!ev.IsPeriodic&&!ev.IsChannelTick&&
                    ev.AbilityKey!="hurricane-secondary"&&
                    (ev.ResultKey is "hit" or "critical"))
                {
                    if (r.Talents.UseBuild71427 && ev.AbilityKey == "wrath" && r.ProjectileDistanceYards == 0m)
                    {
                        GrantEclipse(ctx);
                        RefreshRotation(ctx);
                    }
                    if(ev.ResultKey=="critical"&&r.Talents.Rank("natures-grace")>0)
                    {
                        var applied=ctx.CurrentTimeSeconds+(r.Talents.UseBuild71427 ? .010m : 0m);
                        if(ctx.CurrentTimeSeconds>=_graceExpires) _graceStarts=applied;
                        _graceExpires=applied+3m;
                        NaturesGraceProcs++;
                    }
                    if (ev.AbilityKey is "wrath" or "starfire" or "moonfire")
                        TryOmen(ctx, ev.AbilityKey, execution: ev.AbilityExecutionId);
                }
                if (r.Talents.UseBuild71427)
                {
                    if (ev.Type == CombatEventType.AuraApplied && ev.AbilityKey is "insect-swarm" or "faerie-fire")
                        TryOmen(ctx, ev.AbilityKey, execution: ev.AbilityExecutionId);
                    if (ev.Type == CombatEventType.AbilityCastCompleted && ev.AbilityKey == "innervate" &&
                        r.Talents.Rank("moonkin-form") > 0)
                        TryOmen(ctx, "innervate");
                    if (ev.Type == CombatEventType.AbilityCastStarted && ev.AbilityKey == "hurricane")
                        TryOmen(ctx, "hurricane", 1 + Math.Min(r.HurricaneSecondaryTargetLimit,
                            ctx.Actors.Values.Count(a => a.IsAlive && a.TeamKey == "enemy" && a.Key != "target" &&
                                ctx.InSameCleaveGroup(ctx.GetActor("target")!, a))));
                }
            }
            if(ev.Type==CombatEventType.RotationDecision||ev.Type is
                CombatEventType.AbilityCastStarted or CombatEventType.AbilityCastCompleted)
                RefreshRotation(ctx);
        }
    }
}

internal sealed record BalancePrecombatPreparation(BalanceDruidSimRequest Request,
    SimulationContext Context,SimulationActorState Actor,SimulationActorState Target,
    decimal SpellPower,decimal MaximumMana,ForeverLevel60BaselineObservation? Baseline,
    List<string> Notes,RotationProfile Rotation)
{
    public decimal SpellHitPercent=>Request.BaseSpellHitPercent+
        Request.Talents.Rank("natures-reach")*2m+Actor.Stats.Get("spell-hit-chance-percent");
    public decimal SpellCritPercent=>Request.SpellCritPercent+
        Request.Talents.Rank("natures-majesty")*2m+(Request.Talents.Rank("moonkin-form")>0?3m:0m)+
        Actor.Stats.Get("spell-critical-chance-percent");
}
public sealed record BalancePrecombatPreview(WarcraftSim.Core.Stats.StatCollection EffectiveStats,
    decimal SpellPower,decimal MaximumMana,decimal MaximumHealth,object? Baseline,
    string SourceStatus,IReadOnlyList<string> ModelingNotes,RotationProfile Rotation,
    decimal HardcastHastePercent)
{
    public string StatPreviewScope=>"balance-exact-precombat-display-only-not-current-client-certified";
    public string RotationPreviewScope=>"initial-priority-adaptive-order-changes-during-combat";
}
