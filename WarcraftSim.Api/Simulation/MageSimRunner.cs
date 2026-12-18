using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Auras;
using WarcraftSim.Core.Rotations;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Simulation.Building;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Core.Simulation.Healing;
using WarcraftSim.Data.Forever.Combat;
using WarcraftSim.Data.Forever.Items;
using WarcraftSim.Data.Forever.Simulation;
using WarcraftSim.Data.Forever.Mage;

namespace WarcraftSim.Api.Simulation;

/// <summary>CP132: three Mage single-target rotations with event-driven Arcane,
/// Fire, Frost proc states. All damage calibration remains provisional.</summary>
public sealed class MageSimRunner
{
    // At level 60 the first 20 Intellect each grant one mana. A measured
    // naked pool already contains this contribution.
    internal static decimal MageManaFromIntellect(decimal intellect) =>
        Math.Min(20m,intellect)+Math.Max(0m,intellect-20m)*15m;

    public MageSimResponse Run(MageSimRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        // Runtime inventory adaptation and derived resource caps belong to this
        // invocation. Never alter a caller's saved build or a later replay.
        request=CasterSimulationRequestSnapshot.Create(request);
        var observedBaseline=ForeverLevel60Baseline.Resolve(
            request.Level60Baseline,request.UseReviewedLevel60Baseline,
            request.Character?.Race??"","mage",request.UseProvisionalLevel60Baseline);
        if(observedBaseline is not null && request.Character is not null)
        {
            request.Character=ForeverLevel60Baseline.Generate(
                request.Character,observedBaseline);
        }
        if (request.Character is null || request.Tuning is null || request.Talents is null ||
            request.Character.Level != 60 ||
            !string.Equals(request.Character.ClassKey, "mage", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(request.Character.SpecializationKey, request.Specialization, StringComparison.OrdinalIgnoreCase) ||
            request.DurationSeconds is <= 0m or > 1200m || request.TargetMaximumHealth <= 0m ||
            request.InputLatencyMs is < 0m or > 1000m ||
            request.AdditionalTargets is < 0 or > SoloDpsAddLifecycleProcessor.CasterWindowLimit ||
            (request.AdditionalTargets>8 && (request.SoloEncounter?.Enabled!=true ||
                request.SoloEncounter.AddWindows?.Count!=request.AdditionalTargets)) ||
            request.MageMaximumHealth <= 0m || request.StartingManaPercent is < 0m or > 100m ||
            request.IncomingDamageAtSeconds is <0m ||
            request.IncomingDamageAmount <0m ||
            string.IsNullOrWhiteSpace(request.IncomingDamageSchool) ||
            request.BaseSpellHitPercent is < 0m or > 100m || request.SpellCritPercent is < 0m or > 100m ||
            request.ArcaneBlastsBeforeRelease is < 1 or > 4 ||
            request.EvocationBelowManaPercent is < 0m or > 100m ||
            request.MajorManaPotionBelowManaPercent is < 0m or > 100m ||
            request.MajorManaPotionCharges is < 0 or > 20 || request.CombatItems is null)
            throw new ArgumentException("Mage requires a valid level-60 configuration, duration, health, hit and crit.");
        if (request.ElementalPurgingPrePullSeconds != 0m &&
            request.ElementalPurgingPrePullSeconds is <1m or >300m)
            throw new ArgumentException("Use Potion of Elemental Purging 1–300 seconds before pull, or 0 to disable.");
        // Adapt explicitly enabled legacy Mage inventory into the one shared
        // scheduler. The old rotation/spellbook must never execute the potion.
        if(request.UseMajorManaPotion && request.MajorManaPotionCharges>0)
        {
            if(request.CombatItems.MajorManaPotionCharges>0 &&
               request.CombatItems.MajorManaPotionCharges!=request.MajorManaPotionCharges)
                throw new ArgumentException("Conflicting Major Mana Potion inventories.");
            request.CombatItems.MajorManaPotionCharges=request.MajorManaPotionCharges;
            request.CombatItems.MajorManaPotionBelowManaPercent=request.MajorManaPotionBelowManaPercent;
        }
        if (request.EvocationTailSeconds is <0m or >=2m ||
            request.EvocationTicks==4 && request.EvocationTailSeconds>0m)
            throw new ArgumentException("Evocation must end within eight seconds and before the next tick.");
        if (request.BerserkingAtSeconds<0 || request.ArcanePowerEarliestSeconds<0 || request.EvocationTicks is <1 or >4 || request.ArchmageRobeEarliestSeconds<0 ||
            request.Trinket1EarliestSeconds<0 || request.Trinket2EarliestSeconds<0)
            throw new ArgumentException("Choose 1–4 Evocation ticks and nonnegative cooldown and equipment use times.");
        if (request.BlinkAtSeconds is not { Count: <= 100 } blinks ||
            blinks.Any(t=>t<0 || t>=request.DurationSeconds) ||
            blinks.Zip(blinks.Skip(1)).Any(pair=>pair.Second-pair.First<15m))
            throw new ArgumentException("Schedule Blinks in the fight, at least 15 seconds apart.");
        request.CombatItems.Validate("mage");
        request.Talents.Validate(request.Specialization);
        ValidateTuning(request.Tuning);
        if(request.ArcaneMissilesRank is not (7 or 8))
            throw new ArgumentException("Arcane Missiles requires trained rank 7 or tome rank 8.");
        // The per-run copy keeps the caller's rank 8 tuning intact. Both
        // spell construction and post-proc cost restoration read these values.
        if(request.ArcaneMissilesRank==7)
        {
            request.Tuning.ArcaneMissilesMana=595m; // 10212
            request.Tuning.ArcaneMissilesTick=171m+4m*.9m; // 10274 at level 60
        }
        if(request.FrostboltRank is not (10 or 11))
            throw new ArgumentException("Frostbolt requires trained rank 10 or tome rank 11.");
        if(request.FrostboltRank==10)
        {
            // Spell 10181, effect 687197. Same cast time and coefficient as the tome.
            request.Tuning.FrostboltMana=260m;
            request.Tuning.FrostboltDamage=386m+4m*2.9m;
        }
        var kings = new MageKingsContributor(request.Talents.Rank("arcane-mind"));
        var stats = ForeverCharacterSimulationRuntimeCalculatorFactory.CreateStandard(
                _ => request.MageMaximumHealth,
                additionalStatContributors: [kings])
            .Calculate(ForeverRacialPassives.ApplyToProfile(
                ForeverEquipmentStatBridge.ResolveProfile(
                    ForeverExternalModifierCatalog.ApplyToProfile(
                        request.Character,request.ExternalModifiers,request.DurationSeconds)),
                observedPrimariesAlreadyContainRacials:observedBaseline?.IncludesRacialPassives==true)).EffectiveStats;
        var remainingMind = MageKingsContributor.Active(stats) ? 0 : request.Talents.Rank("arcane-mind");
        var intellect = Math.Max(0m, stats.Get("intellect")) * (1m + remainingMind * .02m);
        var arcaneResilienceBonusArmor = MageArcaneResilienceArmor.Apply(
            stats, request.Talents.Rank("arcane-resilience"),
            remainingMind);
        var spellPower = Math.Max(0m, stats.Get("spell-power"));
        var spirit = Math.Max(0m, stats.Get("spirit"));
        var maxMana = observedBaseline?.ObservedUnbuffedMaximumMana is { } observedMana ?
                observedMana+15m*(intellect-observedBaseline.Intellect) :
                ForeverClientBaseManaCatalog.GetBaseMana("mage",60)+
                    MageManaFromIntellect(intellect);
        maxMana+=stats.Get("mana");
        if(observedBaseline is not null && observedBaseline.ObservedUnbuffedMaximumHealth is { } observedHealth)
            request.MageMaximumHealth=observedHealth+
                10m*(stats.Get("stamina")-observedBaseline.Stamina)+stats.Get("health");
        if(observedBaseline is null)
            request.MageMaximumHealth+=stats.Get("health")+10m*stats.Get("stamina");
        var context = new SimulationContext(new SimulationRunOptions
        {
            InputLatencySeconds = request.InputLatencyMs / 1000m,
            Seed = request.Seed, DurationSeconds = request.DurationSeconds,
            CaptureTimeline = request.CaptureTimeline, PrimaryActorKey = "mage",
            MaximumProcessedEvents = 60000, CancellationToken = cancellationToken
        });
        var mage = new SimulationActorState
        {
            Key = "mage", Name = request.Character.Name, TeamKey = "raid",
            Level = 60, MaximumHealth = request.MageMaximumHealth, Stats = stats
        };
        mage.InitializeHealth(mage.MaximumHealth);
        mage.AddResource(new ResourceState("mana", maxMana, maxMana * request.StartingManaPercent / 100m));
        ForeverRacialPassives.ApplyResourcePassives(mage,request.Character.Race,
            observedManaAlreadyContainsRacial:observedBaseline?.IncludesRacialPassives==true &&
                observedBaseline.ObservedUnbuffedMaximumMana is not null,
            observedHealthAlreadyContainsRacial:observedBaseline?.IncludesRacialPassives==true &&
                observedBaseline.ObservedUnbuffedMaximumHealth is not null);
        // Use the same post-racial pool for Arcane Wrath, the report and consumable headroom.
        maxMana = mage.Resources["mana"].Maximum;
        var boss = new SimulationActorState
        {
            Key = "target", Name = "Level 63 Mage training boss", TeamKey = "enemy",
            Level = 63, MaximumHealth = request.TargetMaximumHealth
        };
        if(request.SoloEncounter?.Enabled==true)
            boss.MaximumHealth=1_000_000_000_000_000_000m;
        boss.InitializeHealth(boss.MaximumHealth);
        context.AddActor(mage);
        context.AddActor(boss);
        request.SoloEncounter?.Apply(context);
        for (var i = 1; i <= request.AdditionalTargets; i++)
        {
            var target = new SimulationActorState { Key = $"target-{i}",
                Name = $"Additional Mage target {i}", TeamKey = "enemy", Level = 63,
                MaximumHealth = request.TargetMaximumHealth };
            target.InitializeHealth(target.MaximumHealth);
            context.AddActor(target);
        }
        IReadOnlyList<AbilityDefinition> BuildSpells(decimal power)
        {
            var book=ForeverMageDpsSpellbook.Create(request.Talents, request.Tuning, power, spirit, maxMana,
                stats.Get("fire-spell-power"), stats.Get("frost-spell-power"), stats.Get("arcane-spell-power"),
                stats.Get("mage-mana-shield-bonus"));
            if(request.UseRankOneFireball)
            {
                // Spell 133 in Forever spell data. Apply before dynamic gear
                // scaling so temporary power uses the low rank coefficient.
                var fireball=book.Single(a=>a.Key=="fireball");
                fireball.Name="Fireball (Rank 1)";
                fireball.ResourceCosts=[new() { ResourceKey="mana", Amount=30m }];
                fireball.CastTimeSeconds=Math.Max(1m,1.5m-.1m*request.Talents.Rank("accelerant"));
                var hit=fireball.Effects[0];
                hit.MinimumValue=hit.MaximumValue=18.8m+.429m*(power+stats.Get("fire-spell-power"));
                var burn=fireball.Effects[1];
                burn.DurationSeconds=4m;
                burn.MinimumValue=burn.MaximumValue=1m+.01m*request.Talents.Rank("arcane-instability");
            }
            return book;
        }
        var spells=BuildSpells(spellPower).ToList();
        if(ForeverEquipmentEffectsCatalog.Select(request.Character.Equipment)
            .Any(x=>x.StatBonuses.ContainsKey("spell-power") && x.DurationSeconds>0m) ||
           request.UseRacialActive && request.Character.Race=="orc")
            ForeverEquipmentDynamicSpellScaling.Enable(spells,
                BuildSpells(0m),
                BuildSpells(1m),
                spellPower,mage.Stats);
        MageProjectileTiming.Configure(request,spells);
        foreach(var ability in spells)
        {
            if (ability.Key=="arcane-power" && stats.Get("mage-manaflare")>0)
                ability.CooldownSeconds=Math.Max(0,ability.CooldownSeconds-60);
            if (ability.Key=="evocation")
                ability.ChannelDurationSeconds=request.EvocationTicks*ability.ChannelTickIntervalSeconds+request.EvocationTailSeconds;
            if (ability.Key=="evocation" && stats.Get("mage-evocation-reduction")>0)
                ability.CooldownSeconds=Math.Max(0,ability.CooldownSeconds-60);
            mage.AddAbility(ability);
        }
        // Spell 1953 consumes a GCD and mana. Boss position stays under encounter control.
        if (blinks.Count>0)
            mage.AddAbility(new AbilityDefinition { Key="blink",Name="Blink",ClassKey="mage",
                CooldownSeconds=15m,GlobalCooldownSeconds=1.5m,
                ResourceCosts=[new() { ResourceKey="mana",Amount=425m }] });
        // High Order Skyborne, standard (unempowered) Read Leyline.
        // WoWSims Forever sim/core/racials.go, spells 1259705 and 1270842.
        if (request.ReadLeylineAtSeconds is decimal leyline)
        {
            if (request.Character.Race!="high-order-skyborne" || leyline<0 || leyline>=request.DurationSeconds)
                throw new ArgumentException("Read Leyline requires a High Order Skyborne and a time within the fight.");
            mage.AddAbility(new AbilityDefinition { Key="read-leyline",Name="Read Leyline",ClassKey="mage",
                CooldownSeconds=120m,CastTimeSeconds=.5m,GlobalCooldownSeconds=1.5m });
        }
        var rotation = MageAdaptiveRotation.Build(request);
        SoloDpsPriorityConditionBridge.Apply(rotation,request.PriorityConditions,request.CustomPriority,context.Actors.Keys);
        var waves = new MageWaveRotation(request, rotation, mage, context);

        var auraManager = new AuraManager();
        var externalDebuffs=new ForeverExternalTargetDebuffProcessor(
            request.ExternalModifiers,request.Character.Level,auraManager);
        var racialActive=new ForeverRacialActiveProcessor(
            "mage",request.Character.Race,
            request.UseRacialActive && request.ReadLeylineAtSeconds is null,auraManager,
            pairBloodFuryWithPower:MageAdaptiveRotation.BuildsChargesForPower(request))
            { FirstActivationSeconds=request.Character.Race=="troll" ? request.BerserkingAtSeconds : 0m };
        var scorchVulnerability = new MageImprovedScorchProcessor(mage,auraManager,
            request.Talents.Rank("improved-scorch"));
        var state = new MageSpecializationProcessor(request, rotation, mage, scorchVulnerability);
        var impact = new MageImpactProcProcessor(mage,auraManager,
            request.Talents.Rank("impact"));
        var frostbite=new MageFrostbiteProcProcessor(mage,auraManager,
            request.Talents.Rank("frostbite"),request.Talents.Rank("improved-blizzard"));
        var absorbs = new AbsorbManager();
        var timing = new MageOpeningTiming(new ForeverEquipmentCastHasteTimingProvider(state));
        var revelation = new CasterRevelation(mage,auraManager,request.Character.Equipment.Items
            .Any(item=>item.EnchantSpellId==CasterRevelation.EnchantId));
        var executor = new AbilityExecutor(auraManager, new MageRollResolver(request, state,scorchVulnerability,revelation),
            new MageNoMitigation(),absorbManager:absorbs,abilityTimingProvider: timing,
            // A same-timestamp decision must see the preceding cast's mana
            // payment, restored costs and charge generation.
            completionOrderedAbilityKeys: new HashSet<string> {
                "arcane-blast", "arcane-wrath", "frostbolt", "fireball", "scorch", "pyroblast", "frostfire-bolt"
            });
        var manaShield=new MageManaShieldAbsorption(mage,absorbs,request.Talents.Rank("arcane-shielding"));
        var incoming = new ScriptedCasterIncomingDamageProcessor(mage,boss,absorbs,
            request.IncomingDamageAtSeconds,request.IncomingDamageAmount,
            request.IncomingDamageSchool,request.IncomingDamageFullyResisted,
            resolveAbsorbs:(ctx,damage)=>manaShield.Apply(ctx,damage,request.IncomingDamageSchool));
        var burningSoulChance=request.Talents.Rank("burning-soul") switch {
            1=>23m,2=>47m,3=>70m,_=>0m };
        var magicAbsorption=new MageMagicAbsorptionProcessor(
            request.Talents.Rank("magic-absorption"));
        var improvedChanneling=new MageImprovedChannelingProcessor(
            executor,request.Talents.Rank("improved-channeling"));
        var firePushback=new CastDamagePushbackProcessor(executor,"mage",
            burningSoulChance,["fire"]);
        var items = new CombatUseItemProcessor(request.CombatItems, executor, mage, "target", "mage",
            request.Character.Equipment.EnemyType);
        var priority = new PriorityRotationExecutor(rotation, "mage", "target", executor, true);
        var spiritRate = ForeverMageDpsSpellbook.SpiritManaPerSecond(spirit);
        var initialMp5 = Math.Max(0m,stats.Get("mp5"));
        var regen = new FiveSecondManaRegenerationProcessor("mage",
            request.Tuning.ManaRegenPerSecond ?? spiritRate, initialMp5,
            // Spell 18462 rank values, build 71427.
            request.Talents.Rank("arcane-meditation") switch { 1=>.17m,2=>.33m,3=>.50m,_=>0m },
            ()=>mage.ActiveAuras.Any(a=>a.Definition.Key=="mage-armor" &&
                a.IsActiveAt(context.CurrentTimeSeconds)) ? .5m : 0m,
            // Evocation's resource ticks include the normal Spirit component.
            // Flat MP5 continues independently throughout the channel.
            spiritRegenMultiplier:()=>mage.CurrentCastAbilityKey=="evocation" ? 0m : 1m,
            additionalSpiritPerSecond:()=>request.Tuning.ManaRegenPerSecond.HasValue ? 0m :
                ForeverMageDpsSpellbook.SpiritManaPerSecond(mage.Stats.Get("spirit"))-spiritRate)
        {
            ManaRegenMultiplier=()=>mage.ActiveAuras.Any(a=>a.Definition.Key=="energized" &&
                a.IsActiveAt(context.CurrentTimeSeconds)) ? 1.5m : 1m
        };
        state.Attach(auraManager,regen);
        var innervate = new MageInnervate(request, auraManager, mage, regen);
        var manaPlanner = new MageWaveManaPlanner(request, rotation, mage, waves, innervate);
        var armorState=new MageArmorResistanceProcessor(
            mage,request.Talents.Rank("arcane-shielding"));
        var equipmentEffects=new ForeverEquipmentEffectProcessor(request.Character.Equipment,
            "mage","target",auraManager,executor,request.Seed,classKey:"mage",targetHasMana:request.TargetHasMana,
            reserveManaForConsumables:(actor,now)=>!request.UseArchmageRobe ||
                items.ReserveManaForConsumables(actor,now),
            earliestUse:slot=>slot switch {
                "trinket1"=>request.Trinket1EarliestSeconds,
                "trinket2"=>request.Trinket2EarliestSeconds,
                "chest"=>request.ArchmageRobeEarliestSeconds,
                _=>0m
            },
            onStatDelta:(ctx,actor,delta)=>
            {
                ForeverEquipmentDynamicResourceCaps.Apply(ctx,actor,delta);
                if(delta.ContainsKey("spirit"))
                {
                    regen.RefreshRate(ctx);
                    var tick=actor.Abilities["evocation"].Definition.Effects.Single();
                    tick.MinimumValue=tick.MaximumValue=
                        ForeverMageDpsSpellbook.EvocationManaPerTick(actor.Stats.Get("spirit"));
                }
            });
        var manaItems = new MageManaItemProcessor(request, kings.TappedMindLoss);
        var engine = new SimulationEngine([new SoloDpsAddLifecycleProcessor(request.SoloEncounter,"mage"),
            new SoloBossWindows(request.SoloEncounter,context,"mage",executor,auraManager,request.ExternalModifiers),
            revelation,executor, auraManager, equipmentEffects, manaItems, racialActive, externalDebuffs, new MageRaidMana(request,mage), innervate, regen, state,scorchVulnerability,armorState,
            incoming,firePushback,magicAbsorption,improvedChanneling,
            new MageIgniteRollingProcessor(auraManager,
                request.UseIgnite ? request.Talents.Rank("ignite") : 0),
            new MageOpeningCast(request.PrePullSpell, mage, executor, timing),
            impact,frostbite,items, new ThreatManager(new MageDamageThreatResolver(request)), waves, manaPlanner, priority]);
        regen.Initialize(context);
        if (request.PrePullActions is null || request.PrePullActions.Count > 5 ||
            request.PrePullActions.Any(a => a is null || a.TimeSeconds is < -60m or >= 0m ||
                a.Spell is not ("mage-armor" or "mana-shield" or "ice-barrier" or "arcane-power" or "combustion")) ||
            request.PrePullActions.DistinctBy(a => a.Spell).Count() != request.PrePullActions.Count)
            throw new ArgumentException("Choose each supported Mage buff once between -60s and the pull (exclusive).");
        if (request.PrePullActions.Count > 0)
        {
            var actions = request.PrePullActions.OrderBy(a => a.TimeSeconds)
                .Select(a => (a.TimeSeconds, a.Spell)).ToArray();
            var preparation = new SimulationEngine([executor, auraManager, regen, state, armorState]);
            preparation.PrepareSelfBuffs(context, mage, executor, actions);
            if (!string.IsNullOrEmpty(request.PrePullSpell) &&
                mage.Abilities.TryGetValue(request.PrePullSpell, out var opener))
            {
                var start = -timing.Resolve(context, mage, opener.Definition).CastTimeSeconds;
                if (actions[^1].TimeSeconds > start || mage.GlobalCooldownReadyAtSeconds > start)
                    throw new ArgumentException($"Finish pre-pull buffs and global cooldown by {start}s to cast {request.PrePullSpell}.");
            }
        }
        var prePotion = request.ElementalPurgingPrePullSeconds;
        if (prePotion > 0m)
            mage.StartSharedCooldown("combat-potion", -prePotion, 120m);
        var run = engine.Run(context,started=>incoming.Start(started));
        if (prePotion > 0m)
        {
            run.CustomMetrics["mage-elemental-purging-seconds"]=Math.Min(request.DurationSeconds,state.ElementalPurgingUntil);
            run.CustomMetrics["mage-pre-pull-potion-lockout-seconds"]=Math.Max(0m,120m-prePotion);
        }
        if (state.PeakArcaneStacks > 0)
        {
            run.CustomMetrics["mage-arcane-peak-stacks"]=state.PeakArcaneStacks;
            run.CustomMetrics["mage-arcane-peak-bonus-spell-power"]=state.PeakArcaneBonus;
            run.CustomMetrics["mage-arcane-base-bonus-per-stack"]=intellect*.12m;
        }
        run.CustomMetrics["mage-frostbolt-rank"]=request.FrostboltRank;
        run.CustomMetrics["mage-initial-intellect"]=intellect;
        run.CustomMetrics["mage-initial-spirit"]=spirit;
        run.CustomMetrics["mage-arcane-missiles-rank"]=request.ArcaneMissilesRank;
        run.CustomMetrics["mage-input-delay-ms"] = mage.InputDelaySeconds * 1000m;
        if (timing.PrecastSeconds > 0m)
            run.CustomMetrics["mage-pre-pull-cast-seconds"] = timing.PrecastSeconds;
        foreach (var spell in spells.Where(s=>s.Effects.Any(e=>e.TravelTimeSeconds>0m)))
            run.CustomMetrics[$"mage-{spell.Key}-travel-seconds"]=spell.Effects[0].TravelTimeSeconds;
        equipmentEffects.WriteMetrics(run);
        manaItems.WriteMetrics(run);
        manaPlanner.WriteMetrics(run);
        racialActive.WriteMetrics(run);
        run.CustomMetrics["mage-burning-soul-resisted-hits"]=firePushback.ResistedHits;
        run.CustomMetrics["mage-cast-pushback-seconds"]=firePushback.TotalPushbackSeconds;
        run.CustomMetrics["mage-improved-channeling-resisted"]=improvedChanneling.ResistedHits;
        run.CustomMetrics["mage-arcane-channel-cancellations"]=improvedChanneling.ChannelsCancelled;
        run.CustomMetrics["mage-arcane-cast-pushback-seconds"]=improvedChanneling.CastPushbackSeconds;
        run.CustomMetrics["mage-magic-absorption-refunds"]=magicAbsorption.Refunds;
        run.CustomMetrics["mage-arcane-resilience-bonus-armor"]=arcaneResilienceBonusArmor;
        run.CustomMetrics["mage-clearcasting-rolls"]=state.ClearcastingRolls;
        run.CustomMetrics["mage-arcane-blast-stacks-at-end"]=state.ArcaneStacksAt(request.DurationSeconds);
        run.CustomMetrics["mage-armor-arcane-resistance"] = mage.Stats.Get("arcane-resistance");
        run.CustomMetrics["mage-mana-shield-absorbed"]=manaShield.TotalAbsorbed;
        run.CustomMetrics["mage-mana-shield-spent-mana"]=manaShield.TotalManaSpent;
        run.CustomMetrics["mage-initial-mp5"] = initialMp5;
        run.CustomMetrics["mage-spirit-at-pull"] = spirit;
        run.CustomMetrics["mage-spirit-regen-per-second"] = request.Tuning.ManaRegenPerSecond ?? spiritRate;
        run.CustomMetrics["mage-mana-regen-rate-end"] = mage.Resources["mana"].RegenerationPerSecond;
        run.CustomMetrics["mage-missile-barrage-active-at-end"]=
            state.MissileBarrageActiveAt(request.DurationSeconds)?1m:0m;
        run.CustomMetrics["mage-queued-frozen-lances"]=state.QueuedFrozenLances;
        run.CustomMetrics["mage-fingers-charges-granted"] = state.FingersChargesGranted;
        run.CustomMetrics["mage-fingers-charges-end"] = state.FingersChargesAt(request.DurationSeconds);
        run.CustomMetrics["mage-fingers-chill-triggers"] = state.ChillTriggers;
        run.CustomMetrics["mage-heating-up-charges-granted"] = state.HeatingUpChargesGranted;
        run.CustomMetrics["mage-heating-up-charges-at-end"] = state.HeatingUpChargesAt(request.DurationSeconds);
        run.CustomMetrics["mage-master-of-elements-refund"] = state.MasterOfElementsManaRestored;
        run.CustomMetrics["mage-improved-scorch-applications"] = scorchVulnerability.Applications;
        run.CustomMetrics["mage-impact-procs"] = impact.Procs;
        run.CustomMetrics["mage-frostbite-procs"] = frostbite.Procs;
        run.CustomMetrics["mage-combustion-hits-total"]=state.CombustionHitsTotal;
        run.CustomMetrics["mage-combustion-crits-total"]=state.CombustionCritsTotal;
        run.CustomMetrics["mage-revelation-rolls"] = revelation.Rolls;
        run.CustomMetrics["mage-revelation-procs"] = revelation.Procs;
        run.CustomMetrics["mage-revelation-spent"] = revelation.Spent;
        var owner = run.Summary.ActorSummaries["mage"];
        var breakdown = new Dictionary<string, decimal>(owner.DamageDoneByAbility, StringComparer.OrdinalIgnoreCase);
        return new MageSimResponse
        {
            Specialization = request.Specialization,
            ResolvedRotation = string.Join(" > ",rotation.Entries.Select(x=>x.AbilityKey)),
            DamageDone = owner.DamageDone, Dps = owner.DamageDone / request.DurationSeconds,
            EndingHealth = mage.CurrentHealth,
            EndingMana = mage.Resources["mana"].Current, MaximumMana = maxMana, SpellPower = spellPower,
            MissileBarrageProcs = state.MissileBarrageProcs,
            ClearcastingProcs = state.ClearcastingProcs,
            ClearcastingConsumed = state.ClearcastingConsumed,
            EvocationCasts = owner.Abilities.TryGetValue("evocation", out var evoc) ? evoc.ChannelStartedCount : 0,
            MajorManaPotionUses = items.Uses.GetValueOrDefault(WarcraftSim.Data.Forever.Items.ForeverCombatItemCatalog.MajorManaPotion),
            CombatItemUses = new Dictionary<string, int>(items.Uses, StringComparer.OrdinalIgnoreCase),
            CombatItemDecisionReasons = items.SelectionReasons.ToList(),
            ManaRestoredByEvocation = state.EvocationManaGained,
            ManaRestoredByPotions = state.PotionManaGained,
            ArcaneWrathCasts = owner.Abilities.TryGetValue("arcane-wrath", out var wrath) ? wrath.CastCompletedCount : 0,
            ArcaneBlastCasts = owner.Abilities.TryGetValue("arcane-blast", out var blast) ? blast.CastCompletedCount : 0,
            HeatingUpPyroblasts = state.HeatingUpPyroblasts,
            FingersOfFrostProcs = state.FingersOfFrostProcs,
            FingersOfFrostIceLances = state.FingersOfFrostIceLances,
            IgniteDamage = breakdown.GetValueOrDefault("mage-ignite"),
            DamageByAbility = breakdown, Run = run,
            CooldownsByAbility = mage.Abilities.Where(pair => pair.Value.Definition.CooldownSeconds > 0m)
                .ToDictionary(pair => pair.Key, pair => pair.Value.Definition.CooldownSeconds),
            ModelingNotes =
            [
                "CP132 models three Mage solo DPS priorities with the shared cast, channel, aura and resource event engine.",
                "Provisional 70707 Arcane Blast grants +12% Intellect as Spell Damage per stack, max 4, for 18 seconds from first application and +100% base Mana cost per stack; stacks persist through other spells.",
                "70707 provisional Missile Barrage: 20/40% Arcane Blast, 10/20% eligible direct spells, no Arcane Missiles channel-tick procs. Consumed by one channel; tooltip/hotfix disagree on tick cadence, so 0.5s remains provisional.",
                "70707 Heating Up grants a 20s sourced aura after landed eligible Fire criticals and additional landed Fire Blast hits (two charges if critical), consumed by Pyroblast unless Presence of Mind supplied its instant cast.",
                "Client 70707 provisional: Ice Lance gains +300% vs Frozen targets (4x) and shares a category-19 eight-second lockout with Fire Blast; Winter's Chill grants +20% Cone damage per stack, remains owner/target-specific and noncritical.",
                "Frostfire Bolt is modeled as Fire damage with both Fire/Frost talent multipliers and a periodic effect; dual-school resistance selection and stacking require later validation.",
                "Ignite uses source-owned 4-second two-tick rolling damage; its exact server rollover and final damage coefficients remain numerically provisional.",
                "Talents include modeled subset with non-effective filler points; full 51-point tree prerequisites and final spell ranks are not verified.",
                "Evocation restores Spirit-based mana every two seconds for up to four ticks (480s base cooldown) and optional Major Mana Potion (1350-2250, 120s cooldown, configured inventory charge limit).",
                "CP132.2 adds a reusable item catalog with Mana Ruby, Dark/Demonic Runes, Dense Dynamite, Goblin Sapper and Mighty Rage Potion. Their inventory, resource use, cooldown group and engineering requirements are modeled.",
                "CP139 adaptive default: Arcane varies Blast release stacks by remaining duration and Mana; Fire limits proc Pyro use at the encounter end; Frost only uses Ice Lance with Fingers charges. CustomPriority overrides default spell decisions.",
                "CP139.1 replaces old Arcane Blast release damage with timed Int-based Spell Damage, adds provisional Arcane Wrath and Frost Blast ranks, and applies the Fire/Frost changes from October 15. Remaining levels/consumes and crowd-control/AoE are provisional.",
                "CP167 70685: Mage Armor, Arcane Power, Combustion and explicit-target AoE are executable. Raid geometry, external buffs and Water Elemental companion remain outside this solo certification."
            ]
        };
    }

    // The clock begins at launch. Only the first timing snapshot changes.
    // A second cast of the same spell uses normal haste, GCD and cast time.
    private sealed class MageOpeningTiming(IAbilityTimingProvider inner) : IAbilityTimingProvider
    {
        public bool Opening { get; set; }
        public decimal PrecastSeconds { get; private set; }

        public AbilityTimingSnapshot Resolve(SimulationContext context,
            SimulationActorState source, AbilityDefinition ability)
        {
            var normal = inner.Resolve(context, source, ability);
            if (!Opening) return normal;
            PrecastSeconds = normal.CastTimeSeconds;
            return new AbilityTimingSnapshot {
                GlobalCooldownSeconds = Math.Max(0m, normal.GlobalCooldownSeconds - PrecastSeconds)
            };
        }
    }

    private sealed class MageOpeningCast(string? spell, SimulationActorState mage,
        AbilityExecutor executor, MageOpeningTiming timing) : ICombatEventProcessor
    {
        public void Process(SimulationContext context, CombatEvent ev)
        {
            if (ev.Type != CombatEventType.SimulationStarted || string.IsNullOrEmpty(spell)) return;
            if (spell is not ("fireball" or "frostbolt" or "frostfire-bolt" or "pyroblast" or
                "arcane-blast" or "arcane-wrath" or "scorch") ||
                !mage.Abilities.TryGetValue(spell, out var learned) ||
                learned.Definition.CastTimeSeconds <= 0m)
                throw new ArgumentException($"Pre-pull requires a learned Mage cast-time spell. Check '{spell}' and your talents.");

            timing.Opening = true;
            try
            {
                var result = executor.TryStartAbility(context, mage.Key, "target", spell);
                if (!result.Success)
                    throw new ArgumentException($"Cannot pre-cast {spell}. {result.FailureReason}");
            }
            finally { timing.Opening = false; }
            // Let all pull-time cost and immediate events settle before the
            // first priority decision, as for other queued instant transitions.
            mage.RegisterActionStarted(context.CurrentTimeSeconds, 0.000001m, 0m);
        }
    }

    private static void ValidateTuning(ForeverMageTuning t)
    {
        var values = new[] { t.FireballDamage,t.FireballDotTick,t.FireballMana,t.FireballCastSeconds,
            t.FrostboltDamage,t.FrostboltMana,t.FrostboltCastSeconds,
            t.ArcaneBlastDamage,t.ArcaneBlastMana,t.ArcaneBlastBonusDamagePerStackPercent,
            t.ScorchDamage,t.ScorchMana,
            t.ArcaneBlastExtraManaPerStackPercent,t.ArcaneWrathDamage,t.ArcaneWrathMana,t.FrostBlastDamage,t.FrostBlastMana,t.FrostBlastSpellPowerCoefficient,t.MissileBarrageArcaneMissileChancePercentPerRank,t.ArcaneMissilesTick,t.ArcaneMissilesMana,
            t.PyroblastDamage,t.PyroblastMana,t.PyroblastDotTick,t.PyroblastDotPowerPerTick,
            t.FireBlastDamage,t.FireBlastMana,
            t.FrostfireBoltDamage,t.FrostfireBoltMana,t.FrostfireDotTick,
            t.IceLanceDamage,t.IceLanceMana,t.MissileBarrageArcaneBlastChancePercent,
            t.MissileBarrageOtherChancePercent,t.FingersOfFrostChancePercentPerRank,
            t.ManaRegenPerSecond ?? 0m };
        if (values.Any(v => v < 0m) || t.FireballCastSeconds <= 0m ||
            t.FrostboltCastSeconds <= 0m ||
            t.MissileBarrageArcaneBlastChancePercent > 100m ||
            t.MissileBarrageOtherChancePercent > 100m ||
            t.MissileBarrageArcaneMissileChancePercentPerRank > 50m ||
            t.FingersOfFrostChancePercentPerRank > 50m)
            throw new ArgumentException("Mage damage/cost/timing must be nonnegative; proc chances must be valid.");
    }

    private sealed class MageNoMitigation : IDamageMitigationResolver
    {
        public DamageMitigationResult Resolve(SimulationContext context, SimulationActorState source,
            SimulationActorState target, AbilityDefinition ability,
            AbilityEffectDefinition effect, decimal rawAmount) => DamageMitigationResult.Unmitigated(rawAmount);
    }

    private sealed class MageDamageThreatResolver(MageSimRequest request) : IThreatGenerationResolver
    {
        public IReadOnlyList<ThreatGenerationContribution> Resolve(
            SimulationContext context, CombatEvent ev)
        {
            if (ev.Type != CombatEventType.Damage || ev.SourceActorKey != "mage" ||
                ev.TargetActorKey is null || ev.Amount is not > 0m ||
                context.GetActor(ev.TargetActorKey) is not { TeamKey: "enemy" })
                return [];
            // Frost Channeling reduces FROST threat by 10% per talent rank.
            // Frostfire Bolt is a dual-school spell, represented as Fire for
            // damage; its Frost threat qualification is kept explicit.
            var frost = ev.SchoolKey == "frost" || ev.AbilityKey == "frostfire-bolt";
            var modifier = frost ? 1m - .10m * request.Talents.Rank("frost-channeling") : 1m;
            // Provisional 70707: Arcane Subtlety -15% threat per rank for Arcane spells.
            if(ev.SchoolKey=="arcane") modifier*=1m-.15m*request.Talents.Rank("arcane-subtlety");
            // Burning Soul reduces Fire threat by 10/20/30%.
            if(ev.SchoolKey=="fire" || ev.AbilityKey=="frostfire-bolt")
                modifier*=1m-.10m*request.Talents.Rank("burning-soul");
            return [new ThreatGenerationContribution {
                ThreatOwnerActorKey = ev.TargetActorKey,
                ThreatSourceActorKey = "mage",
                Amount = Math.Max(0m, ev.Amount.Value * modifier)
            }];
        }
    }

    private sealed class MageRollResolver(MageSimRequest request,
        MageSpecializationProcessor state, MageImprovedScorchProcessor scorch, CasterRevelation revelation) : ICombatRollResolver
    {
        public CombatRollResult Resolve(SimulationContext context, SimulationActorState source,
            SimulationActorState target, AbilityDefinition ability, AbilityEffectDefinition effect) =>
            Resolve(context, source, target, ability, effect, CombatEffectDeliveryType.Direct);
        public CombatRollResult Resolve(SimulationContext context, SimulationActorState source,
            SimulationActorState target, AbilityDefinition ability, AbilityEffectDefinition effect,
            CombatEffectDeliveryType deliveryType)
        {
            // A target swap blocks impacts, including in-flight spells and periodic ticks.
            if (target.Key=="target" && request.SoloEncounter is { Enabled:true } script &&
                script.DamageWindows.Any(w=>w.IsTransition && context.CurrentTimeSeconds>=w.Start &&
                    context.CurrentTimeSeconds<w.End))
                return new CombatRollResult { Landed=false, ResultKey=CombatResultTypes.Immune, AmountMultiplier=0m };
            // Combat items and gear procs use the same executor. They are
            // not Mage spells, even if they deal Fire damage.
            if (ability.ClassKey != "mage" && !effect.CanMiss && !effect.CanCrit)
                return new CombatRollResult { Landed=true, ResultKey=CombatResultTypes.Hit, AmountMultiplier=1m };
            // Ignite is derived from the already-modified Fire critical hit;
            // do not apply the vulnerability twice on its separate ticks.
            var fireVulnerability = effect.SchoolKey=="fire" &&
                ability.Key!="mage-ignite" &&
                source.TeamKey != target.TeamKey
                ? scorch.FireDamageMultiplier(target.Key,context.CurrentTimeSeconds) : 1m;
            if (target.Key == "target" && ability.Key != "mage-ignite" &&
                request.SoloEncounter is { Enabled: true } encounter)
                foreach (var window in encounter.DamageWindows)
                    fireVulnerability *= window.Multiplier(context.CurrentTimeSeconds, effect.SchoolKey);
            if (ability.Key == "flamestrike" && deliveryType == CombatEffectDeliveryType.Periodic &&
                request.SoloEncounter is { Enabled: true } scriptWithAdds && target.Key != "target")
                fireVulnerability *= (scriptWithAdds.AddWindows.FirstOrDefault(a => a.TargetKey == target.Key)
                    ?.MageAoe?.FlamestrikeCoveragePercent ?? 100m) / 100m;
            // 70707 Fire Power: own Ignite, Improved Scorch, Fireball,
            // Pyroblast and Impact effects count. Frostfire benefits from
            // those effects, but its dual-school aura cannot COUNT as one.
            // Ignite itself already carries direct critical damage bonuses.
            if(effect.SchoolKey=="fire" && source.TeamKey!=target.TeamKey)
                fireVulnerability*=MageFirePowerModifier.Multiplier(
                    target,source.Key,ability.Key,request.Talents.Rank("fire-power"),
                    context.CurrentTimeSeconds);
            // Winter's Chill is owned by the actual enemy. Applying the
            // modifier at each target's resolution (rather than mutating the
            // shared ability on cast start) also makes Cone AoE target-safe.
            if(ability.Key=="cone-of-cold" && effect.Key=="cone-of-cold-impact")
                fireVulnerability*=state.WintersChillConeMultiplier(
                    target.Key,context.CurrentTimeSeconds,
                    effect.MinimumValue + (effect.ScalingStatKey=="spell-power"
                        ? effect.ScalingCoefficient*source.Stats.Get("spell-power") : 0m),
                    source.Stats.Get("spell-power")+source.Stats.Get("frost-spell-power"));
            // Client 70707 Ice Barrier: +15% Frost damage for the full
            // one-minute aura, another +5% while its actual absorb survives.
            // Source/target state is evaluated at damage resolution; shield
            // depletion immediately removes only the conditional component.
            if((effect.SchoolKey=="frost" || ability.Key=="frostfire-bolt") && source.TeamKey!=target.TeamKey &&
                source.ActiveAuras.Any(a=>
                    a.Definition.Key=="mage-ice-barrier-frost-offense" &&
                    a.SourceActorKey==source.Key &&
                    a.IsActiveAt(context.CurrentTimeSeconds)))
            {
                var shieldHolds=source.ActiveAbsorbs.Any(a=>
                    a.AbsorbKey=="mage-ice-barrier" &&
                    a.SourceActorKey==source.Key &&
                    a.IsActiveAt(context.CurrentTimeSeconds));
                // Additive 15+5 percentage points while shield holds,
                // not compounded into 20.75%.
                fireVulnerability*=shieldHolds?1.20m:1.15m;
            }
            if (!effect.CanMiss && !effect.CanCrit)
                return new CombatRollResult {Landed=true,ResultKey=CombatResultTypes.Hit,
                    AmountMultiplier=fireVulnerability};
            var arcane = effect.SchoolKey == "arcane";
            // 70685 removes Arcane Focus; Precision now grants 2% hit
            // per rank to EVERY spell school, including Arcane.
            var hitChance = Math.Min(100m, request.BaseSpellHitPercent +
                source.Stats.Get("spell-hit-percent") +
                source.Stats.Get("spell-hit-chance-percent") +
                2m*request.Talents.Rank("precision"));
            if (effect.CanMiss && (decimal)context.Random.NextDouble() * 100m >= hitChance)
                return CombatRollResult.Miss();
            // Arcane Subtlety (11210) supplies all-school piercing. EV-0142
            // keeps full resistance rolls on Pyroblast and Frostfire ticks.
            if (ability.ClassKey == "mage" && source.TeamKey != target.TeamKey &&
                ability.Key != "mage-ignite" &&
                (deliveryType != CombatEffectDeliveryType.Periodic ||
                 ability.Key is "pyroblast" or "frostfire-bolt"))
            {
                var piercing = request.Talents.Rank("arcane-subtlety") switch
                {
                    1 => 8m, 2 => 15m, _ => 0m
                };
                fireVulnerability *= CasterSpellPiercing.RollMultiplier(context, source, piercing);
            }
            var crit = request.SpellCritPercent + source.Stats.Get("spell-critical-chance-percent") +
                effect.BonusCriticalChancePercent + request.Talents.Rank("arcane-instability");
            if (ability.ClassKey=="mage" && context.GetHealthPercentForConditions(target)<25m)
                crit += source.Stats.Get("mage-execute-crit-percent");
            if (effect.SchoolKey == "arcane") crit += request.Talents.Rank("arcane-impact") * 2m;
            if (effect.SchoolKey == "fire") crit += request.Talents.Rank("critical-mass") * 2m;
            if (effect.SchoolKey == "fire" && deliveryType == CombatEffectDeliveryType.Direct &&
                state.CombustionActive) crit += state.CombustionHits * 10m;
            // Forever Incineration affects the named spells across all three
            // schools, not every Fire spell. Three ranks, +2% each.
            if (ability.Key is "fire-blast" or "arcane-blast" or "ice-lance" or "scorch")
                crit += request.Talents.Rank("incineration") * 2m;
            // Current Forever Shatter: 17/33/50% crit for ALL spells
            // against targets treated as Frozen by a Fingers of Frost charge.
            // EV-0029/0030: Blizzard never uses Shatter from charges.
            // Each missile checks the charges still live when it lands.
            var frozen=deliveryType==CombatEffectDeliveryType.ChannelTick
                ? ability.Key=="arcane-missiles" && state.FingersChargesAt(context.CurrentTimeSeconds)>0
                : state.IsFrozenSpellDamage(
                context.CurrentResolvingAbilityExecutionId,ability.Key,deliveryType) ||
                (deliveryType==CombatEffectDeliveryType.Direct &&
                 target.ActiveAuras.Any(a=>a.Definition.Key=="mage-frostbite-freeze" &&
                     a.SourceActorKey==source.Key &&
                     a.IsActiveAt(context.CurrentTimeSeconds)));
            if(frozen)
                crit += request.Talents.Rank("shatter") switch {
                    1=>17m,2=>33m,3=>50m,_=>0m};
            // Ice Lance's triple damage belongs to the original
            // execution that spent FoF, not a mutable global spell value.
            if(frozen && ability.Key=="ice-lance")
                fireVulnerability*=4m; // Client 70707: +300% = 4x normal, not 3x.
            if (revelation.GuaranteesCrit(context,deliveryType,effect)) crit = 100m;
            if (effect.CanCrit && (decimal)context.Random.NextDouble() * 100m < Math.Min(100m, crit))
            {
                var multiplier = effect.SchoolKey == "frost" || ability.Key == "frostfire-bolt" ?
                    1.5m + request.Talents.Rank("ice-shards") * .1m : 1.5m;
                // +20% of the ordinary +50% CRITICAL BONUS per rank,
                // rather than a flat +2% critical multiplier per rank.
                if (arcane) multiplier += request.Talents.Rank("arcane-mind") * .10m;
                return CombatRollResult.Critical(multiplier*fireVulnerability);
            }
            return new CombatRollResult {Landed=true,ResultKey=CombatResultTypes.Hit,
                AmountMultiplier=fireVulnerability};
        }
    }

    private sealed class MageSpecializationProcessor : ICombatEventProcessor, IAbilityTimingProvider
    {
        private readonly MageSimRequest _r;
        private readonly RotationProfile _rotation;
        private readonly SimulationActorState _actor;
        private readonly Dictionary<string, decimal> _baseMultipliers = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, decimal> _baseAmounts = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, decimal> _baseManaCosts = new(StringComparer.OrdinalIgnoreCase);
        private AuraManager? _auras;
        private bool _clearcasting;
        private decimal _clearcastingExpiresAt;
        private decimal _clearcastingNextProcAt;
        // Only one Clearcasting roll for any one spell execution, including AoE.
        private readonly HashSet<Guid> _clearcastingRolledExecutions=[];
        private Guid? _clearcastingReservedCast;
        public int ArcaneStacksAt(decimal now) => _arcaneExpires>now ? _arcaneStacks : 0;
        public int ClearcastingRolls { get; private set; }
        public int ClearcastingProcs { get; private set; }
        public int ClearcastingConsumed { get; private set; }
        private decimal _intellect => Math.Max(0m,_actor.Stats.Get("intellect"))*
            (MageKingsContributor.Active(_actor.Stats) ? 1m : 1m+_r.Talents.Rank("arcane-mind")*.02m);
        public int PeakArcaneStacks { get; private set; }
        public decimal PeakArcaneBonus { get; private set; }
        public decimal ElementalPurgingUntil { get; }
        private decimal ChargePower(int stacks) => stacks * _intellect * .12m;
        public decimal EvocationManaGained { get; private set; }
        public decimal PotionManaGained { get; private set; }
        public decimal MasterOfElementsManaRestored { get; private set; }
        private bool _presenceOfMind;
        private bool _arcanePower, _usedPower;
        private int _combustionHits;
        private int _combustionCrits;
        private bool _combustionActive;
        private int _arcaneStacks;
        private decimal _currentTime;
        private decimal _arcaneExpires;
        private int _heatingUp;
        private decimal _heatingUpExpiresAt;
        public int HeatingUpChargesGranted { get; private set; }
        public int CombustionHitsTotal {get;private set;}
        public int CombustionCritsTotal {get;private set;}
        public int HeatingUpChargesAt(decimal now) => now>=_heatingUpExpiresAt?0:_heatingUp;
        private int _fingers;
        private decimal _fingersExpiresAt;
        public int FingersChargesGranted { get; private set; }
        public int FingersChargesAt(decimal now) =>
            now >= _fingersExpiresAt ? 0 : _fingers;
        public int ChillTriggers { get; private set; }
        private bool _barrage;
        private decimal _barrageExpiresAt;
        public bool MissileBarrageActiveAt(decimal now) => _barrage && now<_barrageExpiresAt;
        private bool _barrageCastPending;
        // A distinct 15s source-owned Winter's Chill window per enemy.
        // An AoE Cone consumes only the targets it actually damages.
        private readonly Dictionary<string,(int Stacks,decimal ExpiresAt)> _winterByTarget=
            new(StringComparer.OrdinalIgnoreCase);
        public int MajorManaPotionUses { get; private set; }
        public int MissileBarrageProcs { get; private set; }
        public int HeatingUpPyroblasts { get; private set; }
        public int FingersOfFrostProcs { get; private set; }
        public int FingersOfFrostIceLances { get; private set; }
        private string _currentBoss = "target";
        public int WintersChillStacks => WinterStacks(_currentBoss,_currentTime);
        public int WinterStacks(string targetKey,decimal now) =>
            _winterByTarget.TryGetValue(targetKey,out var state) &&
            state.ExpiresAt>now?state.Stacks:0;
        public decimal WintersChillConeMultiplier(
            string targetKey,decimal now,decimal baseDamage,decimal spellPower)
        {
            var stacks=WinterStacks(targetKey,now);
            if(stacks<=0)return 1m;
            // Client 70707 changes the next Cone's damage-taken bonus to
            // +20% PER stack, retaining the +7% of spell power per stack.
            // This is provisional, not independently live-verified.
            var extra=stacks*.07m*Math.Max(0m,spellPower);
            return (1m+stacks*.20m)*
                (baseDamage>0m?1m+extra/baseDamage:1m);
        }
        public bool CurrentIceLanceFrozen { get; private set; }
        public bool CurrentSpellFrozen { get; private set; }
        private string? _frozenSpellKey;
        // FoF belongs to the cast that SPENT a charge, not whichever new
        // cast the actor may have started before prior damage arrives.
        private readonly Dictionary<Guid,string> _frozenExecutions=new();
        public bool IsFrozenSpellDamage(Guid? executionId,string key,
            CombatEffectDeliveryType delivery) =>
            executionId is { } id && _frozenExecutions.TryGetValue(id,out var usedKey) &&
            string.Equals(key,usedKey,StringComparison.OrdinalIgnoreCase) &&
            delivery!=CombatEffectDeliveryType.Periodic;
        public bool CombustionActive => _combustionActive;
        public bool ArcanePowerActive => _arcanePower; 
        public int CombustionHits => _combustionHits;
        private readonly MageImprovedScorchProcessor _scorch;
        private readonly bool _closeRangeCone;
        private bool _threeEnemies;
        private int _nextBlink;
        private bool _leylineUsed;
        // Chillhowl 17.347s and 39.443s: Lance shared the final charge with
        // the queued Frostbolt. WoWSims EV-0030 uses a 10 ms batch window.
        private decimal _frozenBatchUntil = decimal.MinValue;
        private bool TravelingBolt => _actor.Abilities.TryGetValue("frostbolt", out var spell) &&
            spell.Definition.Effects.Any(e=>e.TravelTimeSeconds>0m);
        public int QueuedFrozenLances { get; private set; }
        private decimal _fourWinterVisibleAt, _fullWinterVisibleAt;
        public MageSpecializationProcessor(MageSimRequest r, RotationProfile rotation, SimulationActorState actor,
            MageImprovedScorchProcessor scorch)
        {
            _scorch=scorch;
            // Spell 1252558. Equipment.EnemyType is the scenario-wide type.
            if (r.ElementalPurgingPrePullSeconds > 0m &&
                string.Equals(r.Character.Equipment.EnemyType?.Trim(),"elemental",StringComparison.OrdinalIgnoreCase))
                ElementalPurgingUntil = 300m-r.ElementalPurgingPrePullSeconds;
            _closeRangeCone = MageAdaptiveRotation.UsesCloseRangeCone(r);
            _r = r; _rotation = rotation; _actor = actor;
            foreach (var a in actor.Abilities.Values)
                foreach (var effect in a.Definition.Effects)
                {
                    var id=$"{a.Definition.Key}:{effect.Key}";
                    _baseMultipliers[id] = effect.DamageMultiplier;
                    _baseAmounts[id] = effect.MinimumValue;
                }

            foreach (var entry in actor.Abilities.Values)
                if (IsDamageSpell(entry.Definition) &&
                    entry.Definition.ResourceCosts.FirstOrDefault(c => c.ResourceKey == "mana") is { } mana)
                    _baseManaCosts[entry.Definition.Key] = mana.Amount;
            RefreshRotation();
        }
        private FiveSecondManaRegenerationProcessor? _regen;
        public void Attach(AuraManager auras, FiveSecondManaRegenerationProcessor regen)
        {
            _auras=auras;
            _regen=regen;
        }

        private static bool IsDamageSpell(AbilityDefinition spell) =>
            spell.ClassKey == "mage" && spell.Key != "mage-ignite" &&
            spell.Effects.Any(e => e.EffectType is
                AbilityEffectTypes.DirectDamage or AbilityEffectTypes.PeriodicDamage);

        // The executor validates resource availability when the cast starts
        // and spends the cost when it completes. Keep a free spell's cost at
        // zero throughout its cast, restoring its current stacked cost only
        // after the successful completion event.
        private bool IsSpellCastInProgress(string key) =>
            _actor.CurrentCastExecutionId.HasValue &&
            string.Equals(_actor.CurrentCastAbilityKey,key,
                StringComparison.OrdinalIgnoreCase);

        private void RefreshClearcastingCosts()
        {
            foreach (var (key, baseCost) in _baseManaCosts)
            {
                if (key is "arcane-blast" or "arcane-missiles" ||
                    IsSpellCastInProgress(key)) continue;
                if (_actor.Abilities.TryGetValue(key, out var entry))
                {
                    var cost = entry.Definition.ResourceCosts
                        .FirstOrDefault(c => c.ResourceKey == "mana");
                    if (cost is not null) cost.Amount = _clearcasting ? 0m :
                        baseCost * (_arcanePower ? 1.30m : 1m);
                }
            }
            RefreshArcaneCost();
            RefreshMissilesCost();
        }

        private void EndClearcasting(SimulationContext context, string reason)
        {
            if (!_clearcasting) return;
            _clearcasting = false;
            _clearcastingReservedCast = null;
            _auras?.RemoveAuras(context, _actor, "mage-clearcasting", _actor.Key, reason);
            RefreshClearcastingCosts();
        }

        private void TryProcClearcasting(SimulationContext context, CombatEvent ev)
        {
            var rank = _r.Talents.Rank("arcane-concentration");
            var missiles = ev.AbilityKey == "arcane-missiles";
            var channelStart = missiles && ev.Type == CombatEventType.AbilityChannelStarted;
            if (rank <= 0 || _clearcasting || context.CurrentTimeSeconds < _clearcastingNextProcAt ||
                !channelStart && (ev.IsPeriodic || ev.Amount is not > 0m ||
                    ev.ResultKey is not ("hit" or "critical")) ||
                ev.AbilityKey is null || !_actor.Abilities.TryGetValue(ev.AbilityKey, out var spell) ||
                !IsDamageSpell(spell.Definition)) return;
            if(!missiles && ev.AbilityExecutionId is { } rolledExecution &&
                !_clearcastingRolledExecutions.Add(rolledExecution)) return;
            // EV-0098 splits the chance across channel start and five missiles.
            ClearcastingRolls++;
            var chance = 2m * rank / (missiles ? 6m : 1m);
            if ((decimal)context.Random.NextDouble() * 100m >= chance) return;
            _clearcasting = true;
            // A projectile may land during the next hardcast. The mana
            // debit occurs at completion (Frostbolt 16.05 -> 17.347 on
            // Chillhowl). A channel already paid at its start.
            if (_actor.CurrentCastExecutionId is Guid pending &&
                _actor.CurrentCastAbilityKey is { } key &&
                _actor.Abilities.TryGetValue(key,out var casting) &&
                !casting.Definition.IsChanneled && IsDamageSpell(casting.Definition) &&
                casting.Definition.ResourceCosts.FirstOrDefault(c=>c.ResourceKey=="mana") is { Amount: >0 } cost)
            {
                cost.Amount=0m;
                _clearcastingReservedCast=pending;
            }
            _clearcastingExpiresAt = context.CurrentTimeSeconds + 15m;
            _clearcastingNextProcAt = context.CurrentTimeSeconds + 1m;
            ClearcastingProcs++;
            _auras?.ApplyAura(context, _actor, new AuraDefinition {
                Key = "mage-clearcasting", Name = "Clearcasting",
                DurationSeconds = 15m
            }, _actor.Key, "arcane-concentration", "clearcasting");
            RefreshClearcastingCosts();
        }
        public AbilityTimingSnapshot Resolve(SimulationContext context, SimulationActorState source, AbilityDefinition ability)
        {
            var pyroTime = ability.Key == "pyroblast" && _r.UseHeatingUp ?
                Math.Max(1.5m, ability.CastTimeSeconds * (1m - _heatingUp * .25m)) : ability.CastTimeSeconds;
            return new AbilityTimingSnapshot
            {
                CastTimeSeconds = _presenceOfMind && pyroTime > 0m && pyroTime < 10m &&
                    IsDamageSpell(ability) ? 0m : pyroTime,
                GlobalCooldownSeconds = ability.GlobalCooldownSeconds,
                ChannelDurationSeconds = ability.Key == "arcane-missiles" && _barrage ? 2.5m : ability.ChannelDurationSeconds,
                ChannelTickIntervalSeconds = ability.Key == "arcane-missiles" && _barrage ? .5m : ability.ChannelTickIntervalSeconds
            };
        }
        public void Process(SimulationContext context, CombatEvent ev)
        {
            if (ev.Type == CombatEventType.SimulationEnded) return;
            _currentTime=context.CurrentTimeSeconds;
            _currentBoss=context.DefaultBossKey;
            if (_closeRangeCone && ev.Type == CombatEventType.RotationDecision)
                _threeEnemies = context.Actors.Values.Count(a => a.IsAlive && a.TeamKey == "enemy" && context.InSameCleaveGroup(context.GetActor(_currentBoss)!, a)) >= 3;
            if (_clearcasting && _clearcastingReservedCast is null &&
                context.CurrentTimeSeconds >= _clearcastingExpiresAt)
                EndClearcasting(context, "clearcasting expired");
            if (_arcaneStacks > 0 && context.CurrentTimeSeconds >= _arcaneExpires)
            {
                _arcaneStacks = 0;
                RefreshArcaneCost();
            }
            // No global Winter expiry: each target uses its own exact
            // time boundary in WinterStacks(). Stale entries are harmless.
            if (_fingers > 0 && context.CurrentTimeSeconds >= _fingersExpiresAt)
            {
                _fingers = 0;
                _auras?.RemoveAuras(context,_actor,"mage-fingers-of-frost",_actor.Key,
                    "Fingers of Frost expired");
            }
            if (_heatingUp > 0 && context.CurrentTimeSeconds >= _heatingUpExpiresAt)
                _heatingUp = 0;
            if (_barrage && context.CurrentTimeSeconds>=_barrageExpiresAt)
            {
                _barrage=false;
                // The channel already in progress retains its start snapshot.
                RefreshMissilesCost();
            }
            if (ev.Type==CombatEventType.AuraApplied && ev.AbilityKey=="innervate" && ev.TargetActorKey==_actor.Key)
                _auras?.RemoveAuras(context,_actor,"energized",_actor.Key,"Innervate replaces Energized");
            if (ev.AbilityKey=="read-leyline" && ev.Type is CombatEventType.AuraApplied or CombatEventType.AuraRemoved)
                _regen?.RefreshRate(context);
            if (!string.Equals(ev.SourceActorKey, "mage", StringComparison.OrdinalIgnoreCase))
            {
                if (ev.Type == CombatEventType.RotationDecision) RefreshRotation();
                return;
            }
            if (ev.AbilityKey?.StartsWith("equipment-", StringComparison.Ordinal)==true) return;
            // Evocation boosts Spirit regeneration for the channel's duration.
            // Settle only the portion after the final full tick, once the executor
            // confirms completion. An interrupted channel has no scheduled tail.
            if (_r.EvocationTailSeconds>0 && ev.AbilityKey=="evocation" &&
                ev.Type==CombatEventType.AbilityChannelCompleted && !ev.IsInternal)
            {
                var mana=_actor.Resources["mana"];
                mana.AdvanceTo(_currentTime);
                var tick=_actor.Abilities["evocation"].Definition.Effects.Single().MinimumValue;
                var restored=mana.Gain(tick*_r.EvocationTailSeconds/2m);
                context.EmitEvent(new CombatEvent {
                    Type=CombatEventType.ResourceChanged, TimeSeconds=_currentTime,
                    SourceActorKey=_actor.Key, TargetActorKey=_actor.Key, AbilityKey="evocation",
                    EffectKey="evocation-partial", ResourceKey="mana", Amount=restored,
                    ResourceTotalAfter=mana.Current
                });
            }
            if(ev.AbilityKey=="evocation" && ev.Type is CombatEventType.AbilityChannelStarted or
                CombatEventType.AbilityChannelCancelled or CombatEventType.AbilityChannelCompleted)
                _regen?.RefreshRate(context);
            switch (ev.Type)
            {
                case CombatEventType.AbilityChannelStarted:
                    if (ev.AbilityKey == "arcane-missiles") TryProcClearcasting(context, ev);
                    break;
                case CombatEventType.AbilityCastStarted:
                    if (ev.AbilityKey=="blink") _nextBlink++;
                    // Forever's November 2 notes: Barrage funds this channel
                    // without reserving or consuming an active Clearcasting.
                    // Capture it before the channel consumes the Barrage aura.
                    var barrageFundedMissiles = ev.AbilityKey == "arcane-missiles" && _barrage;
                    // The October 15 change makes Presence of Mind take
                    // precedence: a PoM Pyroblast does NOT consume Heating Up.
                    var pyroStartedWithPom = ev.AbilityKey=="pyroblast" && _presenceOfMind;
                    // A queued Presence of Mind applies only to an eligible hard cast,
                    // not to channels, passive procs or other instant abilities.
                    if (_presenceOfMind && ev.AbilityKey is not null &&
                        _actor.Abilities.TryGetValue(ev.AbilityKey, out var pomAbility) &&
                        IsDamageSpell(pomAbility.Definition) &&
                        pomAbility.Definition.CastTimeSeconds is > 0m and < 10m)
                    {
                        _presenceOfMind = false;
                        _auras?.RemoveAuras(context, _actor, "mage-presence-of-mind",
                            _actor.Key, "eligible Mage spell started");
                    }
                    if (_clearcasting && !barrageFundedMissiles && ev.AbilityExecutionId.HasValue &&
                        ev.AbilityKey is not null &&
                        _actor.Abilities.TryGetValue(ev.AbilityKey, out var freeSpell) &&
                        IsDamageSpell(freeSpell.Definition))
                        _clearcastingReservedCast = ev.AbilityExecutionId;
                    if (ev.AbilityKey == "mage-ignite") break;
                    CurrentSpellFrozen = false;
                    _frozenSpellKey = null;
                    if(ev.AbilityKey is not null &&
                        _actor.Abilities.TryGetValue(ev.AbilityKey,out var frozenCandidate) &&
                        !frozenCandidate.Definition.IsChanneled &&
                        IsDamageSpell(frozenCandidate.Definition) &&
                        !(ev.AbilityKey=="frostbolt" && TravelingBolt) &&
                        (_fingers>0 || ev.AbilityKey is ("ice-lance" or "cone-of-cold") && _currentTime<_frozenBatchUntil))
                    {
                        CurrentSpellFrozen = true;
                        _frozenSpellKey = ev.AbilityKey;
                        if(ev.AbilityExecutionId is { } frozenExecution)
                            _frozenExecutions[frozenExecution]=ev.AbilityKey;
                        if (_fingers>0) SpendFingersCharge(context);
                        else if (ev.AbilityKey=="ice-lance") QueuedFrozenLances++;
                        _frozenBatchUntil=decimal.MinValue;
                        if(ev.AbilityKey=="ice-lance") FingersOfFrostIceLances++;
                    }
                    if (ev.AbilityKey == "arcane-missiles")
                    {
                        _barrageCastPending = barrageFundedMissiles;
                        _barrage = false;
                        if(_barrageCastPending)
                            _auras?.RemoveAuras(context,_actor,"mage-missile-barrage",
                                _actor.Key,"consumed by Arcane Missiles");
                    }
                    if (ev.AbilityKey == "pyroblast" && _heatingUp > 0 && !pyroStartedWithPom)
                    {
                        HeatingUpPyroblasts++;
                        _heatingUp = 0;
                        _auras?.RemoveAuras(context,_actor,"mage-heating-up",
                            _actor.Key,"consumed by Pyroblast");
                    }
                    if (ev.AbilityKey == "ice-lance")
                    {
                        CurrentIceLanceFrozen = CurrentSpellFrozen;
                    }
                    if (ev.AbilityKey is not null && _actor.Abilities.TryGetValue(ev.AbilityKey, out var castAbility))
                    {
                        // Snapshot additional spell damage when the cast starts.
                        // Do not mutate reactive Ignite, potions or item effects.
                        var castTime = ev.AbilityExecutionId is Guid executionId
                            ? context.GetAbilityExecution(executionId)?.Timing.CastTimeSeconds ?? 0m : 0m;
                        var launch = context.CurrentTimeSeconds + castTime;
                        // EV-0190: price the cast on old stacks, then add a
                        // charge before Blast damage. Re-read current Intellect
                        // even if it changed since the last charge was gained.
                        var charges = ArcaneStacksAt(launch);
                        if (ev.AbilityKey == "arcane-blast")
                        {
                            // Affordability used the start price. Payment at
                            // completion sees expirations before the new stack.
                            if (charges != _arcaneStacks && castAbility.Definition.ResourceCosts.Count > 0)
                                castAbility.Definition.ResourceCosts[0].Amount = ArcaneBlastCost(charges);
                            charges = Math.Min(4, charges + 1);
                        }
                        var bonus = ChargePower(charges);
                        decimal potionPower = ElementalPurgingUntil > 0m && launch < ElementalPurgingUntil ? 105m : 0m;
                        foreach (var aura in _actor.ActiveAuras)
                            if (aura.ExpiresAtSeconds > context.CurrentTimeSeconds)
                                potionPower += ForeverCombatItemCatalog.SpellblastingPower(aura.Definition.Key);
                        foreach (var effect in castAbility.Definition.Effects)
                        {
                            var id=$"{castAbility.Definition.Key}:{effect.Key}";
                            if (!_baseMultipliers.TryGetValue(id,out var multiplier) ||
                                !_baseAmounts.TryGetValue(id,out var raw) ||
                                ev.AbilityKey is "mage-ignite" or "evocation") continue;
                            effect.DamageMultiplier=multiplier*
                                (_arcanePower ? 1.3m : 1m);
                            decimal coef=ev.AbilityKey switch
                            {
                                "arcane-blast" => .429m, "arcane-wrath" => 1m,
                                "arcane-missiles" => ForeverMageDpsSpellbook.ArcaneMissilesPowerPerTick,
                                "fireball" => _r.UseRankOneFireball ? .429m : 1m,
                                "frostbolt" => .814m, "frost-blast" => _r.Tuning.FrostBlastSpellPowerCoefficient,
                                "fire-blast" => .429m, "scorch" => .429m, "pyroblast" => 1m,
                                "arcane-explosion" => ForeverMageDpsSpellbook.ArcaneExplosionPower,
                                "blizzard" => ForeverMageDpsSpellbook.BlizzardTickPower,
                                "flamestrike" => ForeverMageDpsSpellbook.FlamestrikePower,
                                "blast-wave" => .129m,
                                "ice-lance" => .115m, "cone-of-cold" => .129m,
                                "frostfire-bolt" => .814m,
                                _ => 0m
                            };
                            // Periodic components use their own coefficients.
                            // They never inherit a direct impact's full spell
                            // coefficient from Arcane Blast's spell-damage aura.
                            if (effect.EffectType == AbilityEffectTypes.PeriodicDamage)
                                coef = ev.AbilityKey switch {
                                    "frostfire-bolt" => .08m,
                                    // The periodic coefficient for Fireball
                                    // is not independently validated; never
                                    // apply its full direct coefficient per tick.
                                    "fireball" => 0m,
                                    "flamestrike" => ForeverMageDpsSpellbook.FlamestrikeTickPower,
                                    "pyroblast" => _r.Tuning.PyroblastDotPowerPerTick,
                                    _ => coef
                                };
                            effect.MinimumValue = effect.MaximumValue = raw + coef * (bonus + potionPower);
                        }
                    }
                    RefreshRotation();
                    break;
                case CombatEventType.AbilityCastCompleted:
                    if (ev.AbilityKey=="read-leyline")
                    {
                        _leylineUsed=true;
                        if (!_actor.ActiveAuras.Any(a=>a.Definition.Key=="druid-innervate" && a.IsActiveAt(_currentTime)))
                            _auras?.ApplyAura(context,_actor,new AuraDefinition {
                                Key="energized",Name="Energized",DurationSeconds=15m
                            },_actor.Key,"read-leyline","energized");
                        RefreshRotation();
                        break;
                    }
                    // A previous projectile may grant Fingers during this cast.
                    // Resolve at launch, before the projectile can proc for itself.
                    if (ev.AbilityKey=="frostbolt" && TravelingBolt && _fingers>0 &&
                        ev.AbilityExecutionId is Guid bolt)
                    {
                        _frozenExecutions[bolt]="frostbolt";
                        if (_fingers==1 && _currentTime>=_fingersVisibleAt)
                            _frozenBatchUntil=Math.Min(_fingersExpiresAt,_currentTime+.010m);
                        SpendFingersCharge(context);
                    }
                    // The executor reserves the charge on start. Wrath's six
                    // seconds run from completion, including actual haste,
                    // pushback and any instant Presence of Mind cast.
                    if (ev.AbilityKey=="arcane-wrath")
                    {
                        var wrath=_actor.Abilities["arcane-wrath"];
                        wrath.ResetCooldown(context.CurrentTimeSeconds);
                        wrath.ConsumeCharge(context.CurrentTimeSeconds);
                    }
                    if (_actor.Stats.Get("mage-set-energize")>0 && ev.AbilityKey is { } cast &&
                        _baseManaCosts.ContainsKey(cast) && context.Random.NextDouble()<.05)
                    {
                        var manaPool=_actor.Resources["mana"];
                        manaPool.AdvanceTo(context.CurrentTimeSeconds);
                        var restored=manaPool.Gain(200m);
                        context.EmitEvent(new CombatEvent {
                            TimeSeconds=context.CurrentTimeSeconds, Type=CombatEventType.ResourceChanged,
                            SourceActorKey=_actor.Key, TargetActorKey=_actor.Key,
                            AbilityKey="mage-set-energize", EffectKey="mage-set-energize",
                            ResourceKey="mana", Amount=restored, ResourceTotalAfter=manaPool.Current,
                            Description="Mage set bonus restored mana."
                        });
                    }
                    if (ev.AbilityKey == "cold-snap")
                    {
                        foreach (var frostKey in new[] { "frost-blast", "frost-nova", "cone-of-cold", "ice-barrier", "ice-block", "ice-lance" })
                            if (_actor.Abilities.TryGetValue(frostKey, out var frostAbility))
                            {
                                frostAbility.ResetCooldown(context.CurrentTimeSeconds);
                                // Cold Snap also resets Ice Lance's shared Fire
                                // Blast category. Resetting its personal CD alone
                                // would leave the learned Frost spell unusable.
                                if(frostKey=="ice-lance")
                                    _actor.ResetSharedCooldown(frostAbility.Definition.SharedCooldownGroupKey);
                            }
                    }
                    if (_clearcastingReservedCast.HasValue &&
                        ev.AbilityExecutionId == _clearcastingReservedCast)
                    {
                        ClearcastingConsumed++;
                        EndClearcasting(context, "clearcasting consumed");
                    }
                    if (ev.AbilityKey == "major-mana-potion") MajorManaPotionUses++;
                    // Heating Up is resolved from the landed damage event,
                    // not cast completion: a missed Fire Blast grants no charge.
                    if (ev.AbilityKey == "arcane-missiles") _barrageCastPending = false;
                    if (ev.AbilityKey == "arcane-blast")
                    {
                        if (_arcaneStacks == 0)
                        {
                            _arcaneExpires = context.CurrentTimeSeconds + 18m;
                            // An idle Mage can afford an uncharged Blast before
                            // the forecast for a fully charged Blast comes due.
                            if (_arcaneExpires < context.Options.DurationSeconds)
                                context.ScheduleEvent(new CombatEvent
                                {
                                    TimeSeconds = _arcaneExpires, Type = CombatEventType.RotationDecision,
                                    SourceActorKey = _actor.Key, EffectKey = "arcane-charge-expiry", IsInternal = true
                                });
                        }
                        _arcaneStacks = Math.Min(4, _arcaneStacks + 1);
                        PeakArcaneStacks = Math.Max(PeakArcaneStacks,_arcaneStacks);
                        PeakArcaneBonus = Math.Max(PeakArcaneBonus,ChargePower(_arcaneStacks));
                        RefreshArcaneCost();
                    }
                    // The just-completed hardcast has paid its reserved
                    // cost. Recompute definitions for the NEXT cast only.
                    RefreshClearcastingCosts(); RefreshRotation();
                    break;
                case CombatEventType.AbilityCastCancelled:
                    if(ev.AbilityKey=="arcane-missiles")_barrageCastPending=false;
                    if(ev.AbilityExecutionId is { } cancelledId)
                        _frozenExecutions.Remove(cancelledId);
                    if (ev.AbilityExecutionId == _clearcastingReservedCast)
                        _clearcastingReservedCast = null;
                    // Interrupted casts pay no Mana. Restore the up-to-date
                    // next-cast cost after releasing their reserved snapshot.
                    RefreshClearcastingCosts();
                    break;
                case CombatEventType.AbilityChannelCancelled:
                case CombatEventType.AbilityChannelCompleted:
                    if(ev.AbilityKey=="arcane-missiles")_barrageCastPending=false;
                    break;
                case CombatEventType.Damage:
                    // Forever Master of Elements rank 1/2/3: each eligible direct
                    // Fire/Frost critical strike returns 10/20/30% of the spell's
                    // base Mana expense, not its Arcane Power-inflated cost.
                    // A fully absorbed/missed attack never qualifies.
                    if (_r.Talents.Rank("master-of-elements") is > 0 &&
                        ev.IsCritical && ev.Amount is > 0m &&
                        !ev.IsPeriodic && !ev.IsChannelTick &&
                        ev.SchoolKey is ("fire" or "frost") &&
                        ev.AbilityKey is { } criticalKey &&
                        _baseManaCosts.TryGetValue(criticalKey, out var initialCost) &&
                        _actor.Resources.TryGetValue("mana", out var refundMana))
                    {
                        refundMana.AdvanceTo(context.CurrentTimeSeconds);
                        var gained = refundMana.Gain(initialCost *
                            .10m * _r.Talents.Rank("master-of-elements"));
                        if (gained > 0m)
                        {
                            MasterOfElementsManaRestored += gained;
                            context.EmitEvent(new CombatEvent {
                                TimeSeconds = context.CurrentTimeSeconds,
                                Type = CombatEventType.ResourceChanged,
                                SourceActorKey = _actor.Key, TargetActorKey = _actor.Key,
                                AbilityKey = "master-of-elements",
                                EffectKey = criticalKey + "-critical-mana-refund",
                                ResourceKey = "mana", Amount = gained,
                                ResourceTotalAfter = refundMana.Current,
                                Description = "Master of Elements returned base spell Mana."
                            });
                        }
                    }
                    if (_combustionActive && !ev.IsPeriodic && !ev.IsChannelTick &&
                        ev.AbilityKey is { } fireKey && _actor.Abilities.TryGetValue(fireKey,out var fireAbility) &&
                        IsDamageSpell(fireAbility.Definition) &&
                        ev.SchoolKey == "fire" && ev.Amount is > 0m &&
                        ev.ResultKey is ("hit" or "critical"))
                    {
                        _combustionHits++;
                        CombustionHitsTotal++;
                        if (ev.IsCritical){_combustionCrits++;CombustionCritsTotal++;}
                        if (_combustionCrits >= (_actor.Stats.Get("mage-manaflare")>0 ? 4 : 3))
                        {
                            _combustionActive = false;
                            _combustionHits = 0;
                            _auras?.RemoveAuras(context, _actor, "mage-combustion", _actor.Key, "Combustion critical strike limit reached");
                        }
                    }
                    var landed = ev.ResultKey is "hit" or "critical";
                    if (landed && ev.IsChannelTick && ev.AbilityKey=="arcane-missiles" && _fingers>0)
                        SpendFingersCharge(context);
                    var empoweredLance = ev.AbilityKey=="ice-lance" &&
                        IsFrozenSpellDamage(ev.AbilityExecutionId,
                            "ice-lance",ev.EffectDeliveryType);
                    if (ev.AbilityKey == "ice-lance") CurrentIceLanceFrozen = false;
                    if(ev.AbilityKey=="cone-of-cold" && landed &&
                        ev.Amount is >0m && ev.TargetActorKey is { } coneTarget)
                    {
                        _winterByTarget.Remove(coneTarget);
                        if(context.GetActor(coneTarget) is { } coneVictim)
                            _auras?.RemoveAuras(context,coneVictim,"mage-winters-chill",
                                _actor.Key,"consumed by landed Cone of Cold");
                    }
                    // 70707 removed Arcane Missiles channel-tick proc eligibility.
                    // Earlier 70630 builds allowed per-tick Missile Barrage rolls.
                    // Forever 70532 Fingers of Frost: each eligible landed Chill
                    // has a 15% chance regardless of rank. Rank 1 grants ONE
                    // frozen-treatment charge; rank 2 grants TWO, for 15 seconds.
                    // Improved Blizzard provides Chill from each successful tick,
                    // without pretending an immune raid boss is actually slowed.
                    var chillApplied = ev.ResultKey is ("hit" or "critical") &&
                        ev.Amount is >0m && ev.TargetActorKey is not null &&
                        context.GetActor(ev.TargetActorKey) is { TeamKey:"enemy" } &&
                        ((!ev.IsPeriodic && !ev.IsChannelTick &&
                            ev.AbilityKey is ("frostbolt" or "frost-blast" or "frostfire-bolt" or "cone-of-cold")) ||
                         (ev.AbilityKey=="blizzard" && ev.IsChannelTick &&
                            _r.Talents.Rank("improved-blizzard")>0));
                    if (chillApplied)
                    {
                        ChillTriggers++;
                        if(ev.AbilityKey=="blizzard" && _auras is not null &&
                            context.GetActor(ev.TargetActorKey??"") is { } chillTarget)
                        {
                            var slow = _r.Talents.Rank("improved-blizzard") switch {
                                1=>15,2=>25,3=>40,_=>0};
                            if(slow>0)
                                _auras.ApplyAura(context,chillTarget,new AuraDefinition {
                                    Key="mage-improved-blizzard-chill",
                                    Name=$"Blizzard Chill ({slow}% movement slow, no boss-motion model)",
                                    DurationSeconds=1.5m*
                                        (1m+.11m*_r.Talents.Rank("permafrost"))
                                },_actor.Key,"blizzard","improved-blizzard-chill");
                        }
                        if (_r.UseFingersOfFrost && _r.Talents.Rank("fingers-of-frost") is >0 &&
                            (decimal)context.Random.NextDouble()*100m <
                                _r.Tuning.FingersOfFrostChancePercentPerRank + (_actor.Stats.Get("mage-manaflare")>0 ? 5m : 0m))
                        {
                            if (_fingers==0) _fingersVisibleAt = ReactionAt;
                            _fingers = _r.Talents.Rank("fingers-of-frost");
                            _fingersExpiresAt = context.CurrentTimeSeconds+15m;
                            FingersChargesGranted += _fingers;
                            FingersOfFrostProcs++;
                            _auras?.ApplyAura(context,_actor,new AuraDefinition {
                                Key="mage-fingers-of-frost",Name="Fingers of Frost",
                                DurationSeconds=15m
                            },_actor.Key,"fingers-of-frost","fingers-of-frost-proc");
                        }
                    }
                    // Winter's Chill only procs from Frostbolt, Frost Blast,
                    // and Fingers of Frost-empowered Ice Lance after a hit.
                    if (landed && !ev.IsPeriodic && !ev.IsChannelTick &&
                        _r.UseWintersChill &&
                        _r.Talents.Rank("winters-chill") > 0 &&
                        (ev.AbilityKey is "frostbolt" or "frost-blast" ||
                            empoweredLance) &&
                        (decimal)context.Random.NextDouble() * 100m <
                            20m * _r.Talents.Rank("winters-chill"))
                    {
                        if(ev.TargetActorKey is { } chilledTarget)
                        {
                            if (_closeRangeCone && chilledTarget == _currentBoss && WintersChillStacks == 3)
                                _fourWinterVisibleAt = ReactionAt;
                            if (_closeRangeCone && chilledTarget == _currentBoss && WintersChillStacks == 4)
                                _fullWinterVisibleAt = ReactionAt;
                            _winterByTarget[chilledTarget]=(
                                Math.Min(5,WinterStacks(chilledTarget,
                                    context.CurrentTimeSeconds)+1),
                                context.CurrentTimeSeconds+15m);
                            if(context.GetActor(chilledTarget) is { } winterVictim)
                                _auras?.ApplyAura(context,winterVictim,new AuraDefinition{
                                    Key="mage-winters-chill",Name="Winter's Chill",
                                    DurationSeconds=15m
                                },_actor.Key,"winters-chill","winters-chill-stack");
                        }
                    }
                    if (!ev.IsPeriodic && !ev.IsChannelTick &&
                        ev.AbilityKey is ("fireball" or "frostfire-bolt" or "fire-blast" or "scorch") &&
                        ev.ResultKey is ("hit" or "critical") && ev.Amount is >0m &&
                        _r.UseHeatingUp && _r.Talents.Rank("heating-up") > 0)
                    {
                        // Current client 70532: one stack on an eligible direct
                        // crit, plus one ADDITIONAL stack when Fire Blast deals
                        // damage (even without a crit). One damage event cannot
                        // generate more than those two stacks.
                        var gain=(ev.IsCritical?1:0)+(ev.AbilityKey=="fire-blast"?1:0);
                        if(gain>0)
                        {
                            var next=Math.Min(3,_heatingUp+gain);
                            HeatingUpChargesGranted+=next-_heatingUp;
                            if (_heatingUp < 2 && next >= 2) _twoHeatVisibleAt = ReactionAt;
                            if (_heatingUp < 3 && next == 3) _threeHeatVisibleAt = ReactionAt;
                            _heatingUp=next;
                            _heatingUpExpiresAt=context.CurrentTimeSeconds+20m;
                            _auras?.ApplyAura(context,_actor,new AuraDefinition{
                                Key="mage-heating-up",Name="Heating Up",
                                DurationSeconds=20m
                            },_actor.Key,"heating-up","heating-up-stack");
                        }
                    }

                    // Barrage procs only from a successfully resolved hit,
                    // never cast completion alone. The hit may resolve after
                    // another action started at the same timestamp.
                    if (!ev.IsPeriodic && !ev.IsChannelTick &&
                        ev.ResultKey is ("hit" or "critical") && ev.Amount is >0m &&
                        _r.UseMissileBarrage && _r.Talents.Rank("missile-barrage")>0 &&
                        ev.AbilityKey is ("arcane-blast" or "arcane-wrath" or "fireball" or
                            "frostbolt" or "frost-blast" or "frostfire-bolt"))
                    {
                        var rank=_r.Talents.Rank("missile-barrage");
                        var chance=(ev.AbilityKey=="arcane-blast"?
                            _r.Tuning.MissileBarrageArcaneBlastChancePercent:
                            _r.Tuning.MissileBarrageOtherChancePercent)*rank/2m;
                        if((decimal)context.Random.NextDouble()*100m<chance)
                        {
                            // Spell 400589 refreshes a held proc (Chillhowl, Frost).
                            // The existing charge stays visible and cannot bank a second cast.
                            if (!_barrage) _barrageVisibleAt = ReactionAt;
                            _barrage=true;_barrageExpiresAt=context.CurrentTimeSeconds+15m;
                            MissileBarrageProcs++;
                            _auras?.ApplyAura(context,_actor,new AuraDefinition {
                                Key="mage-missile-barrage",Name="Missile Barrage",DurationSeconds=15m
                            },_actor.Key,"missile-barrage","missile-barrage-proc");
                        }
                    }

                    TryProcClearcasting(context, ev);
                    RefreshRotation();
                    break;
                case CombatEventType.AuraApplied:
                    if (ev.AbilityKey == "presence-of-mind")
                        _presenceOfMind = true;
                    if (ev.AbilityKey == "arcane-power")
                    {
                        _arcanePower = _usedPower = true;
                        RefreshClearcastingCosts();
                    }
                    if (ev.AbilityKey == "combustion")
                    {
                        _combustionActive = true;
                        _combustionHits = 0;
                        _combustionCrits = 0;
                    }
                    break;
                case CombatEventType.AuraRemoved:
                    if (ev.EffectKey=="ice-block-aura" && ev.AbilityKey=="ice-block")
                        context.ScheduleEvent(new CombatEvent {
                            TimeSeconds=context.CurrentTimeSeconds,
                            Type=CombatEventType.RotationDecision,
                            SourceActorKey=_actor.Key,TargetActorKey="target",IsInternal=true,
                            Description="Ice Block ended; Mage can cast again"
                        });
                    if (ev.AbilityKey == "presence-of-mind") _presenceOfMind = false;
                    if (ev.AbilityKey == "arcane-power")
                    {
                        _arcanePower = false;
                        RefreshClearcastingCosts();
                    }
                    if (ev.AbilityKey == "combustion") _combustionActive = false;
                    break;
                case CombatEventType.ActorDied:
                    if(ev.TargetActorKey is { } deadTarget)
                        _winterByTarget.Remove(deadTarget);
                    break;
                case CombatEventType.ResourceChanged:
                    if (ev.Amount > 0m && ev.AbilityKey=="evocation")
                        EvocationManaGained+=ev.Amount.Value;
                    if (ev.Amount > 0m && ev.AbilityKey is "major-mana-potion" or "superior-mana-potion")
                        PotionManaGained+=ev.Amount.Value;
                    break;
                case CombatEventType.RotationDecision: RefreshRotation(); break;
            }
        }
        private void SpendFingersCharge(SimulationContext context)
        {
            if (--_fingers == 0)
                _auras?.RemoveAuras(context,_actor,"mage-fingers-of-frost",
                    _actor.Key,"last charge consumed");
        }
        private void RefreshArcaneCost()
        {
            if (IsSpellCastInProgress("arcane-blast") ||
                !_actor.Abilities.TryGetValue("arcane-blast", out var s) || s.Definition.ResourceCosts.Count==0) return;
            s.Definition.ResourceCosts[0].Amount = ArcaneBlastCost(_arcaneStacks);
        }
        private decimal ArcaneBlastCost(int charges) => _clearcasting ? 0m :
            _r.Tuning.ArcaneBlastMana *
            (1m + charges * _r.Tuning.ArcaneBlastExtraManaPerStackPercent / 100m) *
            (_arcanePower ? 1.30m : 1m);
        private void RefreshMissilesCost()
        {
            if (IsSpellCastInProgress("arcane-missiles") ||
                !_actor.Abilities.TryGetValue("arcane-missiles", out var s) || s.Definition.ResourceCosts.Count==0) return;
            s.Definition.ResourceCosts[0].Amount = _clearcasting || _barrage || _barrageCastPending
                ? 0m : _r.Tuning.ArcaneMissilesMana * (_arcanePower ? 1.30m : 1m);
        }
        // Procs take effect immediately. Only adaptive decisions wait for
        // recognition, and a refresh never hides a charge already seen.
        private decimal _fingersVisibleAt, _twoHeatVisibleAt, _threeHeatVisibleAt, _barrageVisibleAt;
        private decimal ReactionAt => _currentTime + _r.ProcReactionMilliseconds / 1000m;
        // A talented six-second Fire Blast cycle has room for a Fireball
        // and one Scorch after the opening GCD. Only bridge the final slot.
        private bool CanBridgeFireBlast(decimal remaining)
        {
            if (_r.UseFrostfireBolt || _r.Talents.Rank("improved-fire-blast") != 2 ||
                !_actor.Abilities.TryGetValue("fire-blast", out var blast) ||
                !_actor.Abilities.TryGetValue("fireball", out var fireball)) return false;
            var wait = blast.GetNextReadyTime(_currentTime) - _currentTime;
            var scorch = _actor.Abilities["scorch"].Definition;
            var slot = Math.Max(scorch.CastTimeSeconds, scorch.GlobalCooldownSeconds);
            return wait > 0m && wait <= slot && remaining > slot &&
                fireball.Definition.CastTimeSeconds > slot;
        }
        private void RefreshRotation()
        {
            var remaining=Math.Max(0m,_r.DurationSeconds-_currentTime);
            var mana=_actor.Resources.TryGetValue("mana",out var pool) ? pool.Current : 0m;
            var manaPercent=pool is not null&&pool.Maximum>0m ? mana*100m/pool.Maximum : 100m;
            var adaptive = _r.RotationPolicy=="adaptive" && _r.CustomPriority.Count==0;
            var barrage = _barrage && (!adaptive || _currentTime>=_barrageVisibleAt);
            var fingers = _fingers>0 && (!adaptive || _currentTime>=_fingersVisibleAt);
            var queuedLance = _currentTime<_frozenBatchUntil;
            var arcaneFire=MageAdaptiveRotation.UsesArcaneFire(_r);
            var wrathReady=arcaneFire && _actor.Abilities.TryGetValue("arcane-wrath",out var arcaneWrath) &&
                arcaneWrath.IsReady(_currentTime);
            var blastFirst = arcaneFire && _r.FavorArcaneBlast && _r.Talents.Rank("arcane-blast")>0;
            var frostFirst = _closeRangeCone && _r.FavorWintersChill &&
                _r.UseWintersChill && _r.Talents.Rank("winters-chill")>0;
            var pairedWrath=_presenceOfMind && wrathReady;
            // Spend a free cast on a stacked Blast rather than a cheaper instant.
            var freeBlast = blastFirst && _clearcasting && !barrage && _arcaneStacks>=2 &&
                remaining>_actor.Abilities["arcane-blast"].Definition.CastTimeSeconds;
            var lanceReady = frostFirst && (fingers || queuedLance) && _r.UseFingersOfFrost &&
                _actor.Abilities.TryGetValue("ice-lance",out var iceLance) && iceLance.IsReady(_currentTime);
            // With a queued instant, finish one more Frostbolt before spending
            // the last charge. Longer input delays cannot share the spell batch.
            var pairLance = lanceReady && !queuedLance && _fingers==1 && TravelingBolt &&
                !_r.UseFrostfireBolt && _actor.InputDelaySeconds<.010m && !_threeEnemies &&
                WintersChillStacks<4 && remaining>4m && _fingersExpiresAt-_currentTime>3m &&
                mana>=_r.Tuning.FrostboltMana+_r.Tuning.IceLanceMana;
            // Let Blast-first profiles open Power after the first charge.
            // Keep the usual three-charge opening for other hybrids.
            var openingPower = arcaneFire && !_usedPower &&
                MageAdaptiveRotation.BuildsChargesForPower(_r);
            var holdPower = openingPower && _arcaneStacks<(blastFirst ? 1 : 3) &&
                _currentTime<12m && remaining>15m;
            var maintainBlast = adaptive && _r.Specialization is "fire" or "frost";
            var refreshArcaneBlast = maintainBlast &&
                _r.Talents.Rank("arcane-blast")>0 && (_arcaneStacks==0 ||
                    _arcaneExpires-_currentTime < _actor.Abilities["arcane-blast"].Definition.CastTimeSeconds);
            // Longer fights with low resources favor shorter Arcane Blast cycles.
            // Never raise the user-configured stack ceiling.
            var releaseAt=_r.ArcaneBlastsBeforeRelease;
            if(adaptive && remaining>30m)
            {
                if(manaPercent<40m)releaseAt=Math.Min(releaseAt,1);
                else if(manaPercent<70m)releaseAt=Math.Min(releaseAt,2);
            }
            foreach (var entry in _rotation.Entries)
                entry.IsEnabled = entry.AbilityKey switch
                {
                    "read-leyline" => !_leylineUsed && _currentTime>=_r.ReadLeylineAtSeconds &&
                        !_actor.ActiveAuras.Any(a=>a.Definition.Key=="druid-innervate" && a.IsActiveAt(_currentTime)),
                    "blink" => _nextBlink<_r.BlinkAtSeconds.Count && _currentTime>=_r.BlinkAtSeconds[_nextBlink],
                    // Keep the Presence → Wrath sequence intact if a proc
                    // becomes visible during the input delay between casts.
                    _ when pairedWrath => entry.AbilityKey=="arcane-wrath",
                    "ice-lance" when queuedLance => true,
                    "ice-lance" or "arcane-blast" when pairLance => false,
                    "cone-of-cold" when queuedLance && lanceReady => false,
                    "pyroblast" or "fire-blast" when freeBlast => false,
                    "pyroblast" when arcaneFire => _heatingUp==3 && _currentTime>=_threeHeatVisibleAt,
                    "arcane-power" when _currentTime<_r.ArcanePowerEarliestSeconds => false,
                    "arcane-power" when openingPower => !holdPower,
                    "presence-of-mind" when holdPower => false,
                    // Start a fresh pull with Wrath so its cooldown runs during
                    // the opening Fire Blast and Blast charge sequence.
                    "fire-blast" when blastFirst && _arcaneStacks==0 && _currentTime<5m => false,
                    "fire-blast" when holdPower && wrathReady && _currentTime==0m &&
                        string.IsNullOrEmpty(_r.PrePullSpell) => false,
                    "arcane-power" when arcaneFire => barrage || wrathReady,
                    // WoWSims arcaneFireFill checks the fourth stack when
                    // no Blast is in progress. Our decisions run between casts.
                    "arcane-wrath" when blastFirst => !barrage && (_currentTime==0m ||
                        !_clearcasting && (_arcaneStacks>=4 || _arcaneStacks>=3 && manaPercent<35m) ||
                        remaining<5m),
                    "arcane-blast" when blastFirst => !barrage && (_arcaneStacks<3 ||
                        _clearcasting || _arcaneExpires-_currentTime<1.5m ||
                        _arcaneStacks==3 && (manaPercent>=35m || remaining<20m) ||
                        manaPercent>=20m+1.3m*remaining || remaining<8m),
                    "arcane-blast" when arcaneFire => !barrage &&
                        (_arcaneStacks<4 || _arcaneExpires-_currentTime <
                            _actor.Abilities["arcane-blast"].Definition.CastTimeSeconds ||
                         !wrathReady && manaPercent>=20m+1.3m*remaining),
                    "fireball" when arcaneFire && _r.UseRankOneFireball => !barrage,
                    "scorch" when arcaneFire => true,
                    "scorch" when entry == _rotation.Entries[^1] &&
                        MageAdaptiveRotation.UsesScorchFiller(_r) => true,
                    "evocation" => _r.UseEvocation &&
                        (_r.RotationPolicy=="legacy" || remaining>2m*_r.EvocationTicks+_r.EvocationTailSeconds+1m),
                    // A channel can consume Fingers charges and delay a ready Cone.
                    "arcane-missiles" when frostFirst => barrage && !fingers && !queuedLance &&
                        WintersChillStacks<4 && (_r.UseEarlyFrostBarrage || manaPercent<25m || _barrageExpiresAt-_currentTime<1.5m),
                    "arcane-missiles" => _r.CustomPriority.Count>0 || barrage,
                    // WoWSims Arcane pairs Presence with Wrath. A precast
                    // Wrath may still be cooling down on the pull.
                    "presence-of-mind" when adaptive && _r.Specialization=="arcane" &&
                        _actor.Abilities.TryGetValue("arcane-wrath", out var wrath) =>
                        !barrage && wrath.IsReady(_currentTime) &&
                        wrath.Definition.ResourceCosts.All(c=>c.ResourceKey!="mana" || c.Amount<=mana+_actor.Stats.Get("mana-cost-reduction")),
                    // Fire and Frost hybrids keep the Blast buff without ramping
                    // expensive stacks. Recast as the fixed window closes.
                    "arcane-blast" when frostFirst => _currentTime>0m && !fingers && refreshArcaneBlast &&
                        WintersChillStacks<2 && remaining>10m,
                    "arcane-blast" when maintainBlast => refreshArcaneBlast,
                    "combustion" when adaptive && _r.Specialization=="fire" &&
                        _r.UseScorch && _r.Talents.Rank("improved-scorch")>0 =>
                        _scorch.GetStacks(_currentBoss,_currentTime)==5,
                    "arcane-wrath" => _r.CustomPriority.Count>0 || _r.Talents.Rank("arcane-wrath")>0 && !barrage,
                    "arcane-blast" => _r.CustomPriority.Count>0 || !barrage &&
                        (_arcaneStacks < releaseAt || _arcaneExpires-_currentTime < 2m),
                    "fireball" or "frostfire-bolt" when _r.Specialization == "arcane" =>
                        _r.CustomPriority.Count>0 || _r.Talents.Rank("arcane-blast")==0 ||
                        !barrage && (_arcaneStacks >= releaseAt || adaptive &&
                            _actor.Abilities["arcane-blast"].Definition.ResourceCosts.Any(
                                c=>c.ResourceKey=="mana" && c.Amount>mana+_actor.Stats.Get("mana-cost-reduction"))),
                    "pyroblast" => _r.CustomPriority.Count>0 || _heatingUp>=3 && (!adaptive || _currentTime>=_threeHeatVisibleAt) ||
                        (_r.RotationPolicy=="adaptive"&&remaining<=6m&&_heatingUp>=2 && _currentTime>=_twoHeatVisibleAt),
                    // Rebuild and refresh maintained stacks with time for
                    // another hard cast. Explicit priorities keep full control.
                    "scorch" => _r.CustomPriority.Count>0 || _r.RotationPolicy=="legacy" ||
                        _r.Talents.Rank("improved-scorch")==0 ||
                        _scorch.GetStacks(_currentBoss, _currentTime+Math.Min(6m,remaining))<5 ||
                        (adaptive && _r.Specialization=="fire" && !barrage &&
                            !refreshArcaneBlast && CanBridgeFireBlast(remaining)),
                    // Forever Frost APL uses five Winter's Chill stacks on the boss.
                    // With three active enemies it also spends a Fingers charge on Cone.
                    "cone-of-cold" when _closeRangeCone =>
                        frostFirst && (!lanceReady || _fingers==2) && WintersChillStacks == 4 && _currentTime >= _fourWinterVisibleAt ||
                        frostFirst && remaining<2.5m && WintersChillStacks>=3 ||
                        WintersChillStacks == 5 && _currentTime >= _fullWinterVisibleAt ||
                        _threeEnemies && fingers,
                    "cold-snap" when _closeRangeCone =>
                        _actor.Abilities["cone-of-cold"].GetNextReadyTime(_currentTime) - _currentTime
                            >= (_threeEnemies ? 5m : 7m),
                    // Cold Snap resets the cooldown but leaves the absorb intact.
                    // Refresh in the last three seconds, or sooner if damage breaks it.
                    "ice-barrier" when _closeRangeCone => !_actor.ActiveAbsorbs.Any(a =>
                        a.AbsorbKey == "mage-ice-barrier" && a.SourceActorKey == _actor.Key &&
                        a.IsActiveAt(_currentTime) && a.ExpiresAtSeconds - _currentTime > 3m),
                    // Ranged Frost saves Cold Snap for a charge Ice Lance cannot spend.
                    "cold-snap" => _r.CustomPriority.Count>0 ||
                        _r.RotationPolicy=="adaptive" && fingers &&
                        _actor.Abilities.TryGetValue("ice-lance",out var lance) &&
                        !lance.IsReady(_currentTime) && remaining>1.5m,
                    "ice-lance" => _r.CustomPriority.Count>0 || fingers,
                    _ => true
                };
            RefreshMissilesCost();
        }
    }
}
