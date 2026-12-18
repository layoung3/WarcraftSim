using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Auras;
using WarcraftSim.Core.Rotations;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Core.Simulation.Healing;
using WarcraftSim.Core.Stats;
using WarcraftSim.Data.Forever.Combat;
using WarcraftSim.Data.Forever.Hunter;

namespace WarcraftSim.Api.Simulation;

/// <summary>
/// Forever Survival, deterministic positional scenario with real engine ability,
/// swing, aura, periodic-damage, resource and summary resolution.
/// </summary>
public sealed class SurvivalHunterSimRunner
{
    public SurvivalHunterSimResponse Run(SurvivalHunterSimRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.UseRaidRotation) HunterRaidBuilds.Validate(request);
        // Off-tree allocation normalization must not mutate the caller's
        // itemized build; reusing a seeded request must replay identically.
        request=System.Text.Json.JsonSerializer.Deserialize<SurvivalHunterSimRequest>(
            System.Text.Json.JsonSerializer.Serialize(request))!;
        request=ForeverExternalHunterStatAdapter.Apply(
            ForeverEquipmentStatBridge.Resolve(
                ForeverLevel60HunterObservationAdapter.Apply(request)));
        if (request.Talents is null || request.Tuning is null ||
            request.DurationSeconds is <= 0m or > 1200m ||
            request.TargetMaximumHealth <= 0m || request.AdditionalTargets is < 0 or > 8 ||
            request.CombatMode is not ("melee" or "ranged" or "hybrid" or "weave") ||
            request.MajorFrenzyRemainingSeconds is < 0m or > 30m ||
            request.BlackhandsBreadthAtSeconds < 0m || request.BlackhandsBreadthAtSeconds >= request.DurationSeconds ||
            (request.TwoHandedMeleeWeapon && request.UseOffhandWeapon) ||
            request.FireTrapKind is not ("explosive" or "immolation") ||
            request.FrostTrapKind is not ("frost" or "freezing") ||
            request.CombatMode == "hybrid" && (request.SwitchAtSeconds <= 0m ||
                request.SwitchAtSeconds >= request.DurationSeconds) ||
            request.TrapTriggerDelaySeconds < 0m || request.WeaveTravelSeconds < 0m ||
            request.WeaveRangedSeconds <= 0m || request.WeaveMinimumMeleeSeconds < 0m || request.WeaveManaReserve < 0m ||
            request.ScriptedAvoidanceEverySeconds is <= 0m ||
            request.PetTuning is null || request.PetTalents is null ||
            request.PetAbilityPriority is null ||
            request.PetEngagementDelaySeconds < 0m ||
            request.PetIncomingHitDamage < 0m ||
            request.PetIncomingHitEverySeconds <= 0m ||
            request.DurationSeconds > 1200m)
            throw new ArgumentException("Survival requires valid deterministic melee/ranged and companion conditions.");
        request.RaidEvents?.Validate(request);
        // The unified itemized Hunter builder now accepts legal BM points
        // alongside Survival. Split those ranked nodes into the ALREADY
        // existing pet talent runner rather than rejecting or dropping them.
        // No synthetic tier totals or new pet actor are created.
        var beastKeys=ForeverBeastMasteryHunterTalents.SupportedTalentMetadata
            .Where(x=>x.Tree=="beast-mastery")
            .Select(x=>x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unsupportedSelectedFromUnified=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var key in request.Talents.Ranks.Keys
            .Where(beastKeys.Contains).ToArray())
        {
            var rank=request.Talents.Ranks[key];
            if(rank>0 && key is ("deadly-aspects" or "improved-mend-pet" or
                "improved-aspect-of-the-monkey" or "pathfinding"))
                unsupportedSelectedFromUnified.Add(key);
            if(request.PetTalents.Ranks.TryGetValue(key,out var existing) &&
               existing!=rank)
                throw new ArgumentException($"Conflicting off-tree Beast Mastery rank for {key}.");
            request.PetTalents.Ranks[key]=rank;
            request.Talents.Ranks.Remove(key);
        }
        // The selected preset does not limit learned MM actions. Split out
        // actual Marksmanship ranks, then use its existing spellbook and
        // prerequisite validation rather than inventing special-case spells.
        var mmKeys=ForeverMarksmanshipHunterTalents.SupportedTalentMetadata
            .Select(x=>x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var mmRanks=request.Talents.Ranks.Where(x=>mmKeys.Contains(x.Key))
            .ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);
        foreach(var key in mmRanks.Keys)request.Talents.Ranks.Remove(key);
        var mmTalents=new ForeverMarksmanshipHunterTalents {
            Ranks=mmRanks,MarksmanshipPointsSpent=mmRanks.Values.Sum(),
            BeastMasteryPointsSpent=request.PetTalents.Ranks.Values.Sum(),
            SurvivalPointsSpent=request.Talents.Ranks.Values.Sum()
        };
        mmTalents.Validate();
        var lethalAttacksRank=mmTalents.Rank("lethal-attacks");
        request.Talents.Validate(); request.Tuning.Validate();
        request.PetTuning.Validate();
        request.PetTalents.Validate();
        if(request.PetTalents.Ranks.Values.Sum()+
            request.Talents.Ranks.Values.Sum()+mmRanks.Values.Sum()>51)
            throw new ArgumentException("Survival and off-tree pet talents exceed 51 points.");
        // Strict unified selections must never silently gain inactive BM
        // effects. Preserve legacy typed pet-talent requests used by CP169
        // while allowing the frontend validation layer to fail closed.
        if (request.UseRaidRotation) unsupportedSelectedFromUnified.Remove("deadly-aspects");
        if(unsupportedSelectedFromUnified.Count>0)
            throw new ArgumentException(
                "Selected Beast Mastery talent has no Survival runtime implementation.");
        var family=request.HasPet?ForeverHunterPetFamilies.Get(request.PetFamily):null;
        var talents = request.Talents;
        var t = request.Tuning;
        var supplies = HunterRangedSupplies.Resolve(request.AmmunitionItemId, request.QuiverItemId,
            t.RangedWeaponSpeedSeconds, request.UseRaidRotation && request.CombatMode != "melee");
        t.RangedWeaponMinDamage += supplies.Damage;
        t.RangedWeaponMaxDamage += supplies.Damage;
        var stats = new StatCollection();
        // Keep quiver speed off melee swings when moving in and out of range.
        if (supplies.Haste > 0m) stats.Set(HunterRaidTiming.QuiverHaste, supplies.Haste);
        if (request.UseRaidRotation)
        {
            var carefulAim = t.Intellect * .2m * mmTalents.Rank("careful-aim");
            t.MeleeAttackPower += carefulAim;
            t.RangedAttackPower += carefulAim;
        }
        SurvivalHunterAgilityStats.Initialize(stats, t, talents.Rank("lightning-reflexes"), request.UseRaidRotation);
        var agilityAtPull = stats.Get("agility");
        var agilityCritBonus = stats.Get("ranged-critical-chance-percent") - t.CriticalChancePercent;
        var agilityDodgeBonus = stats.Get("hunter-dodge-chance-percent");
        if(lethalAttacksRank>0){
            stats.Set("ranged-critical-chance-percent",
                stats.Get("ranged-critical-chance-percent")+lethalAttacksRank);
            stats.Set("melee-critical-chance-percent",
                stats.Get("melee-critical-chance-percent")+lethalAttacksRank);
        }
        stats.Set("armor",request.PetTuning.HunterArmor+
            (agilityAtPull - t.Agility) *
                ForeverPrimaryPhysicalStatProfiles.ArmorPerAgility);
        stats.Set("ranged-hit-bonus-percent",request.PetTuning.HunterRangedHitBonusPercent);
        stats.Set(ForeverCombatStatKeys.DodgeReductionPercent,request.PetTuning.HunterExpertisePercent);
        stats.Set(ForeverCombatStatKeys.ParryReductionPercent,request.PetTuning.HunterExpertisePercent);
        var context = new SimulationContext(new SimulationRunOptions {
            Seed = request.Seed, DurationSeconds = request.DurationSeconds,
            PrimaryActorKey = "hunter", CaptureTimeline = request.CaptureTimeline,
            MaximumProcessedEvents = 70000, CancellationToken = cancellationToken
        });
        var hunter = new SimulationActorState {
            Key = "hunter", Name = "Survival Hunter", TeamKey = "raid", Level = 60,
            MaximumHealth = t.MaximumHealth * (1m + .02m * talents.Rank("survivalist")), Stats = stats
        };
        hunter.InitializeHealth(hunter.MaximumHealth);
        hunter.AddResource(new ResourceState("mana", t.MaximumMana, t.MaximumMana)
        {
            RegenerationTickSeconds = request.UseRaidRotation ? .1m : 0m
        });
        ForeverRacialPassives.ApplyHunterStats(hunter,request.Race);
        ForeverRacialPassives.ApplyResourcePassives(hunter,request.Race,
            observedManaAlreadyContainsRacial:(request.Level60Baseline?.IncludesRacialPassives ??
                !request.UseProvisionalLevel60Baseline) &&
                request.Level60Baseline?.ObservedUnbuffedMaximumMana is not null,
            observedHealthAlreadyContainsRacial:(request.Level60Baseline?.IncludesRacialPassives ??
                !request.UseProvisionalLevel60Baseline) &&
                request.Level60Baseline?.ObservedUnbuffedMaximumHealth is not null);
        var boss = new SimulationActorState { Key = "target", Name = "Level 63 training boss",
            TeamKey = "enemy", Level = 63, MaximumHealth = request.TargetMaximumHealth };
        if(request.SoloEncounter?.Enabled==true)
            boss.MaximumHealth=1_000_000_000_000_000_000m;
        boss.InitializeHealth(boss.MaximumHealth);
        context.AddActor(hunter); context.AddActor(boss);
        request.SoloEncounter?.Apply(context);
        for (var i = 1; i <= request.AdditionalTargets; i++) {
            var add = new SimulationActorState { Key = $"add-{i}", Name = $"Additional enemy {i}",
                TeamKey = "enemy", Level = 63, MaximumHealth = request.TargetMaximumHealth };
            add.InitializeHealth(add.MaximumHealth);
            context.AddActor(add);
        }
        var petTarget=context.GetActor(request.PetTargetKey);
        if(request.HasPet && (petTarget is null || petTarget.TeamKey!="enemy"))
            throw new ArgumentException("Pet target must be a configured enemy actor.");
        SimulationActorState? pet=null;
        if(family is not null)
            pet=HunterCompanionComposition.Create(context,hunter,family,request.PetTuning,
                request.PetTalents.Rank("endurance-training"),
                request.PetTalents.Rank("bestial-discipline"));
        var hawks=request.PetTalents.Rank("summon-hawk")>0?
            HunterSharedHawkRuntime.Create(context,hunter):
            new List<SimulationActorState>();
        foreach (var ability in ForeverSurvivalHunterSpellbook.Create(talents, t))
        {
            // 14266 queues the next main-hand swing without starting the GCD.
            if (request.UseRaidRotation && ability.Key == "raptor-strike")
            {
                ability.IsOffGlobalCooldown = true;
                ability.GlobalCooldownSeconds = 0m;
            }
            // 14271 is a normalized weapon strike. Two-hand specials use
            // 3.3 seconds for AP even when the equipped axe swings at 4.0.
            if (request.UseRaidRotation && request.TwoHandedMeleeWeapon && ability.Key == "mongoose-bite")
            {
                var bite = ability.Effects.Single();
                bite.MinimumValue = t.MeleeWeaponMinDamage + t.MongooseBiteBonusDamage;
                bite.MaximumValue = t.MeleeWeaponMaxDamage + t.MongooseBiteBonusDamage;
                bite.ScalingCoefficient = 3.3m / 14m;
            }
            ForeverHunterSharedAbilities.ApplyShotTalents(ability, mmTalents);
            hunter.AddAbility(ability);
        }
        if(mmTalents.Rank("scatter-shot")>0 || mmTalents.Rank("sniper-shot")>0)
        {
            var shotTuning=new ForeverMarksmanshipHunterTuning {
                RangedAttackPower=t.RangedAttackPower,MaximumMana=t.MaximumMana,
                BaseMana=t.BaseMana,WeaponMinDamage=t.RangedWeaponMinDamage,
                WeaponMaxDamage=t.RangedWeaponMaxDamage,
                WeaponSpeedSeconds=t.RangedWeaponSpeedSeconds,
                TargetArmor=t.TargetArmor,CriticalChancePercent=t.CriticalChancePercent,
                HitChancePercent=t.HitChancePercent
            };
            foreach(var spell in ForeverMarksmanshipHunterSpellbook.Create(mmTalents,
                shotTuning,t.RangedAttackPower,request.HasPet))
                if(spell.Key is "scatter-shot" or "sniper-shot")
                {
                    foreach(var effect in spell.Effects)
                        if(effect.ScalingStatKey=="attack-power")
                            effect.ScalingStatKey="hunter-ranged-attack-power";
                    hunter.AddAbility(spell);
                }
        }
        if(pet is not null || hawks.Count>0)
        {
            var bmSpells=ForeverBeastMasteryHunterSpellbook.Hunter(
                request.PetTalents,request.PetTuning,t.BaseMana);
            if(hawks.Count>0)
            {
                var summonHawk=bmSpells.Single(a=>a.Key=="summon-hawk");
                ForeverHunterSharedAbilities.ApplyShotTalents(summonHawk, mmTalents);
                hunter.AddAbility(summonHawk);
                // The current client puts Summon Hawk and Arcane Shot on
                // the same category, with Improved Arcane Shot applying to Arcane casts.
                if(hunter.Abilities.TryGetValue("arcane-shot",out var arcane))
                {
                    arcane.Definition.SharedCooldownGroupKey="hunter-arcane-hawk";
                    arcane.Definition.SharedCooldownSeconds=arcane.Definition.CooldownSeconds;
                }
            }
            if(pet is not null)
                foreach(var key in new[]{"bestial-wrath","intimidation"})
                    if(bmSpells.FirstOrDefault(a=>a.Key==key) is { } spell)
                        hunter.AddAbility(spell);
            if(pet is not null && request.UseRevivePet)
                hunter.AddAbility(bmSpells.Single(a=>a.Key=="revive-pet"));
        }
        hunter.AddReactiveOpportunityDefinition(new ReactiveAbilityOpportunityDefinition {
            OpportunityKey = "hunter-mongoose-ready", AbilityKey = "mongoose-bite", DodgeWindowSeconds = 10m
        });
        if (talents.Rank("counterattack") > 0)
            hunter.AddReactiveOpportunityDefinition(new ReactiveAbilityOpportunityDefinition {
                OpportunityKey = "hunter-counterattack-ready", AbilityKey = "counterattack", DodgeWindowSeconds = 5m
            });
        var aura = new AuraManager();
        var rolls = new SurvivalRolls(t, talents,request.PetTuning,request.PetTalents,mmTalents,
            request.UseRaidRotation ? request.BlackhandsBreadthAtSeconds : null);
        var mitigator = new SurvivalArmor(t, talents, request.TargetIsTracked,family,
            request.PetTalents,mmTalents);
        if (request.UseRaidRotation) HunterRaidShots.Configure(hunter);
        HunterProjectileTiming.Configure(hunter, request.ProjectileDistanceYards);
        var executor = new AbilityExecutor(aura, rolls, mitigator,
            abilityTimingProvider: request.UseRaidRotation ? HunterRaidTiming.Instance : null);
        var combatItems=new CombatUseItemProcessor(request.CombatItems,executor,hunter,"target","hunter");
        var autos = new AutoAttackProcessor(executor, new ForeverAutoAttackTimingProvider());
        var scatter=new HunterScatterShotProcessor(aura,autos);
        var aspects=new HunterAspectProcessor(hunter,aura,primaryAttackPowerIsRanged:false, raid:request.UseRaidRotation);
        var trueshot=new HunterTrueshotAuraProcessor(hunter,pet,request.PetTuning,
            request.UseRaidRotation ? 90m : new ForeverMarksmanshipHunterTuning().TrueshotAttackPower,
            rangedPrimary:false);
        var hawkRuntime=hawks.Count>0?
            new HunterSharedHawkRuntime(hunter,boss,hawks,aura,executor,autos,
                request.PetTuning):null;
        var petRuntime=pet is not null && family is not null?
            new HunterSharedCompanionRuntime(hunter,pet,petTarget!,family,request.PetTuning,
                aura,autos,HunterCompanionComposition.Melee(family,request.PetTuning),
                request.DurationSeconds,request.UsePetSpecial,
                request.PetEngagementDelaySeconds/
                    (request.PetTalents.Rank("bestial-swiftness")>0?1.3m:1m),
                request.PetIncomingHitDamage,request.PetIncomingHitEverySeconds,
                request.UseRevivePet,request.PetTalents.Rank("improved-revive-pet"),
                request.PetTalents.Rank("frenzy"),
                request.PetTalents.Rank("spirit-bond")):null;
        var meleeAuto = new AutoAttackDefinition {
            Key = "melee-auto", Name = "Melee Auto Attack",
            SwingIntervalSeconds = t.MeleeWeaponSpeedSeconds,
            DamageEffect = new AbilityEffectDefinition {
                Key = "melee-auto-impact", EffectType = AbilityEffectTypes.DirectDamage,
                TargetType = AbilityTargetTypes.Enemy, ResolutionType = CombatResolutionTypes.Melee,
                SchoolKey = "physical", MitigationType = DamageMitigationTypes.Armor,
                CanMiss = true, CanCrit = true, CanBeDodged = true, CanBeParried = true,
                MinimumValue = t.MeleeWeaponMinDamage, MaximumValue = t.MeleeWeaponMaxDamage,
                ScalingStatKey = ForeverCombatStatKeys.AttackPower,
                ScalingCoefficient = t.MeleeWeaponSpeedSeconds / 14m
            }
        };
        AutoAttackDefinition? offhandAuto = null;
        if (request.UseOffhandWeapon) offhandAuto = new AutoAttackDefinition {
            Key = "offhand-auto", Name = "Offhand Melee Attack",
            WeaponHandKey = WeaponHandKeys.OffHand,
            SwingIntervalSeconds = t.OffhandWeaponSpeedSeconds,
            DamageMultiplier = .5m * (1m + .10m * talents.Rank("predators-edge")),
            DamageEffect = new AbilityEffectDefinition {
                Key = "offhand-impact", EffectType = AbilityEffectTypes.DirectDamage,
                TargetType = AbilityTargetTypes.Enemy, WeaponHandKey = WeaponHandKeys.OffHand,
                ResolutionType = CombatResolutionTypes.Melee, SchoolKey = "physical",
                MitigationType = DamageMitigationTypes.Armor, CanMiss = true,
                CanCrit = true, CanBeDodged = true, CanBeParried = true,
                MinimumValue = t.OffhandWeaponMinDamage,
                MaximumValue = t.OffhandWeaponMaxDamage,
                ScalingStatKey = ForeverCombatStatKeys.AttackPower,
                ScalingCoefficient = t.OffhandWeaponSpeedSeconds / 14m
            }
        };
        var rangedAuto = new AutoAttackDefinition {
            Key = "auto-shot", Name = "Auto Shot", SwingIntervalSeconds = t.RangedWeaponSpeedSeconds / (1m + supplies.Haste / 100m),
            DamageEffect = new AbilityEffectDefinition {
                Key = "ranged-auto-impact", EffectType = AbilityEffectTypes.DirectDamage,
                TargetType = AbilityTargetTypes.Enemy, WeaponHandKey=WeaponHandKeys.Ranged,
                ResolutionType = CombatResolutionTypes.Melee,
                SchoolKey = "physical", MitigationType = DamageMitigationTypes.Armor,
                CanMiss = true, CanCrit = true,
                MinimumValue = t.RangedWeaponMinDamage,
                MaximumValue = t.RangedWeaponMaxDamage,
                ScalingStatKey="hunter-ranged-attack-power",
                ScalingCoefficient=t.RangedWeaponSpeedSeconds/14m
            }
        };
        var regen = new FiveSecondManaRegenerationProcessor("hunter", t.SpiritRegenPerSecond,
            t.ManaPerFiveSeconds, request.PetTalents.Rank("bestial-discipline") * .25m,
            additionalCastingSpiritFraction: request.UseRaidRotation
                ? () => hunter.ActiveAuras.Any(a => a.Definition.Key == HunterResourcefulnessProcessor.AuraKey &&
                    a.IsActiveAt(context.CurrentTimeSeconds)) ? .5m : 0m
                : null);
        var special = new SurvivalReactiveProcessor(request, context, hunter, boss, aura,
            executor, autos, meleeAuto, offhandAuto, rangedAuto, talents, t, regen);
        var rotation=BuildRotation(request,hunter);
        SoloDpsPriorityConditionBridge.Apply(rotation,request.PriorityConditions,request.CustomPriority,context.Actors.Keys);
        if(pet is not null && request.UseRevivePet)
            rotation.Entries.Insert(0,new RotationEntry{
                Priority=-1,AbilityKey="revive-pet"
            });
        var priority=new PriorityRotationExecutor(rotation,"hunter","target",
            executor,autoAttackProcessor:autos,reactToTargetStateChanges:true,
            evaluateOffGlobalCooldownDuringInputLock: request.UseRaidRotation && request.CombatMode == "weave");
        // Owner melee/ranged streams and pet auto/focus execute on one timeline.
        var equipmentEffects=new ForeverEquipmentEffectProcessor(
            request.Equipment,"hunter","target",aura,executor,request.Seed,autos,
            classKey:"hunter",
            onStatDelta:(ctx,actor,delta)=>SurvivalHunterAgilityStats.ApplyRuntimeDelta(
                ctx,actor,pet,request.PetTuning,t,talents.Rank("lightning-reflexes"),
                delta));
        var racialActive=new ForeverRacialActiveProcessor(
            "hunter",request.Race,request.UseRacialActive,aura,
            onStatDelta:(ctx,actor,delta)=>SurvivalHunterAgilityStats.ApplyRuntimeDelta(
                ctx,actor,pet,request.PetTuning,t,talents.Rank("lightning-reflexes"),delta),autoAttacks:autos);
        var externalDebuffs=new ForeverExternalTargetDebuffProcessor(
            request.ExternalModifiers,60,aura);
        var processors=new List<ICombatEventProcessor> {
            new SoloDpsAddLifecycleProcessor(request.SoloEncounter,"hunter"),executor,aura,combatItems,equipmentEffects,racialActive,externalDebuffs,aspects,autos,
            new ReactiveAbilityOpportunityProcessor(),special,scatter,trueshot,regen
        };
        if (request.UseRaidRotation)
        {
            if (request.RaidEvents is { } plan && (plan.HeartOfWyrmthalak || plan.BlackrockSlicer))
                processors.Add(new SurvivalWeaponProcs(plan, request, hunter, executor));
            processors.Add(HunterRaidTiming.Instance);
            processors.Add(new HunterRaidHaste(hunter, aura, autos, request.PetTalents.Rank("deadly-aspects")));
            processors.Add(new HunterRaidMark(hunter, rangedPrimary: false));
        }
        if(petRuntime is not null && pet is not null && family is not null)
        {
            processors.Add(petRuntime);
            processors.Add(new PriorityRotationExecutor(
                HunterCompanionComposition.Rotation(pet,family,request.UsePetSpecial,
                    request.UsePetBite,request.UsePetClaw,request.PetAbilityPriority),
                pet.Key,petTarget!.Key,executor,autoAttackProcessor:autos,
                reactToTargetStateChanges:true));
        }
        if(hawkRuntime is not null)processors.Add(hawkRuntime);
        processors.Add(new ThreatManager(request.HasPet || hawks.Count>0?
            new HunterOwnerAndPetThreatResolver():new SoloDamageThreatResolver("hunter")));
        processors.Add(priority);
        var engine = new SimulationEngine(processors);
        regen.Initialize(context);
        var run = engine.Run(context, started => {
            petRuntime?.Start(started,executor);
            if (request.UseRaidRotation && request.MajorFrenzyRemainingSeconds > 0m)
                special.StartFrenzy();
            if(mmTalents.Rank("trueshot-aura")>0)
                aura.ApplyAura(started,hunter,new AuraDefinition {
                    Key="hunter-trueshot-aura",Name="Trueshot Aura",
                    DurationSeconds=3600m
                },hunter.Key,"trueshot-aura","offtree-precast-aura");
            if (request.ApplyHuntersMark && request.UseRaidRotation)
                HunterRaidTiming.ApplyMark(started, aura, hunter, boss);
            else if (request.ApplyHuntersMark)
                aura.ApplyAura(started, boss, new AuraDefinition {
                    Key = "hunters-mark", Name = "Hunter's Mark", DurationSeconds = request.DurationSeconds
                }, hunter.Key, "hunters-mark", "precast-mark");
            if (request.CombatMode != "ranged" && !(request.CombatMode == "weave" && request.WeaveStartRanged)) {
                aura.ApplyAura(started, hunter, new AuraDefinition {
                    Key = "hunter-melee-stance", Name = "Scripted melee engagement",
                    DurationSeconds = request.CombatMode == "hybrid" ? request.SwitchAtSeconds : request.DurationSeconds
                }, hunter.Key, "hunter-melee-engage", "scripted-melee-stance");
                autos.Start(started, hunter.Key, boss.Key, meleeAuto);
                if (offhandAuto is not null)
                    autos.Start(started, hunter.Key, boss.Key, offhandAuto);
            } else {
                aura.ApplyAura(started, hunter, new AuraDefinition {
                    Key = "hunter-ranged-stance", Name = "Ranged engagement",
                    DurationSeconds = request.DurationSeconds
                }, hunter.Key, "hunter-ranged-engage", "scripted-ranged-stance");
                autos.Start(started, hunter.Key, boss.Key, rangedAuto, HunterProjectileTiming.FirstAutoImpact(request.ProjectileDistanceYards));
            }
            if (request.RaidEvents is { } events)
                special.ScheduleRaid(events);
            if (request.CombatMode == "weave" && request.WeaveStartRanged && request.RaidEvents?.MeleeWindows.Count is not > 0)
                special.OpenRanged();
            if (request.CombatMode == "weave" && request.RaidEvents?.MeleeWindows.Count is not > 0)
                started.ScheduleEvent(new CombatEvent { TimeSeconds = .5m,
                    Type = CombatEventType.RotationDecision, SourceActorKey = hunter.Key,
                    TargetActorKey = boss.Key, EffectKey = "hunter-weave-evaluate", IsInternal = true });
            if (request.CombatMode == "hybrid")
                started.ScheduleEvent(new CombatEvent { TimeSeconds = request.SwitchAtSeconds,
                    Type = CombatEventType.RotationDecision, SourceActorKey = hunter.Key,
                    TargetActorKey = boss.Key, EffectKey = "hunter-phase-ranged", IsInternal = true });
            if (request.ScriptedAvoidanceEverySeconds is { } every && request.CombatMode != "ranged")
                for (var when = every; when < request.DurationSeconds &&
                    (request.CombatMode is "melee" or "weave" || when < request.SwitchAtSeconds); when += every)
                    started.ScheduleEvent(new CombatEvent { TimeSeconds = when,
                        Type = CombatEventType.RotationDecision, SourceActorKey = hunter.Key,
                        TargetActorKey = boss.Key, EffectKey = "hunter-scripted-avoidance", IsInternal = true });
        });
        equipmentEffects.WriteMetrics(run);
        racialActive.WriteMetrics(run);
        var summary = run.Summary.ActorSummaries[hunter.Key];
        var petReport=pet is null?null:run.Summary.ActorSummaries[pet.Key];
        var petDamage=petReport?.DamageDone??0m;
        var hawkDamage=hawks.Sum(h=>run.Summary.ActorSummaries[h.Key].DamageDone);
        var damage = summary.DamageDoneByAbility;
        var breakdown=new Dictionary<string,decimal>(damage,StringComparer.OrdinalIgnoreCase);
        if(petReport is not null)
            foreach(var pair in petReport.DamageDoneByAbility)
                breakdown["pet:"+pair.Key]=pair.Value;
        foreach(var hawk in hawks)
            foreach(var pair in run.Summary.ActorSummaries[hawk.Key].DamageDoneByAbility)
                breakdown[hawk.Key+":"+pair.Key]=pair.Value;
        var traps = damage.Where(kv => kv.Key is "explosive-trap" or "immolation-trap")
            .Sum(kv => kv.Value);
        var melee = damage.Where(kv => kv.Key is "melee-auto" or "raptor-strike" or "mongoose-bite"
            or "wound" or "wing-clip" or "strider-kick" or "counterattack" or "lacerate" or
            "lacerating-strikes" or "offhand-auto")
            .Sum(kv => kv.Value);
        run.CustomMetrics["survival-trap-triggers"] = special.TrapTriggers;
        run.CustomMetrics["survival-entrapment-roots"] = special.EntrapmentRoots;
        run.CustomMetrics["survival-expose-prey-procs"] = special.ExposePreyProcs;
        run.CustomMetrics["survival-lacerating-bleed-ticks"] = special.BleedTicks;
        run.CustomMetrics["survival-offtree-lethal-attacks-crit-percent"] = lethalAttacksRank;
        run.CustomMetrics["survival-offtree-trueshot-applications"]=trueshot.Applications;
        run.CustomMetrics["survival-effective-agility-at-pull"] = agilityAtPull;
        run.CustomMetrics["survival-lightning-agility-crit-bonus-percent"] = agilityCritBonus;
        run.CustomMetrics["survival-lightning-dodge-bonus-percent"] = agilityDodgeBonus;
        run.CustomMetrics["survival-resourcefulness-procs"] = special.ResourcefulnessProcs;
        if (request.UseRaidRotation)
            run.CustomMetrics["survival-resourcefulness-seconds"] = special.ResourcefulnessSeconds;
        else
            run.CustomMetrics["survival-resourcefulness-mana"] = special.ResourcefulnessMana;
        run.CustomMetrics["survival-scripted-avoids"] = special.ScriptedAvoids;
        run.CustomMetrics["survival-weave-excursions"] = special.WeaveExcursions;
        run.CustomMetrics["survival-rapid-fire-casts"] = special.RapidFireCasts;
        return new SurvivalHunterSimResponse {
            DamageDone = summary.DamageDone+petDamage+hawkDamage,
            Dps = (summary.DamageDone+petDamage+hawkDamage) / request.DurationSeconds,
            HunterDamage=summary.DamageDone,PetDamage=petDamage,
            HawkDamage=hawkDamage,HawkSummons=hawkRuntime?.Summons??0,
            HawkThreat=hawks.Sum(h=>boss.ThreatTable.GetThreat(h.Key)),
            PetThreat=pet is null?0m:petTarget!.ThreatTable.GetThreat(pet.Key),
            PetFocus=pet?.Resources["focus"].Current??0m,
            PetUptimeSeconds=petRuntime?.UptimeSeconds??0m,
            PetDied=petRuntime?.Died??false,
            MeleeDamage = melee, TrapDamage = traps,
            RangedDamage = summary.DamageDone - melee - traps,
            EndingMana = hunter.Resources["mana"].Current,
            DamageByAbility = breakdown,
            CombatItemUses=combatItems.Uses.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase),
            CombatItemDecisionReasons=combatItems.SelectionReasons.ToList(),
            Run=run,OwnerPriority=rotation.Entries.ToList(),
            ModelingNotes = [
                request.UseRaidRotation
                    ? "Survival raid mode uses Aspect of the Hawk VI, the trained Trueshot Aura bonus and whole-point Lightning Reflexes. A selected Hunter's Mark is precast 22 seconds before the pull. Resourcefulness modifies Spirit regeneration inside the five-second rule."
                    : "Forever Survival (client 1.60.1.70753). Scripted avoidance and melee-first cooldown weaving; no geometric player movement; optional shared-engine pet actor.",
                "All Fire and Frost traps use one shared 30-second cooldown category, reduced by Survivalist's Discipline. Configured proximity triggers remain deterministic.",
                "Lightning Reflexes uses the approved level-60 Hunter 52.9 Agility/crit, 1 melee AP/Agility and 2 ranged AP/Agility; dodge per Agility is server-derived and remains optional/explicit rather than inferred.",
                "Lacerating Strikes always replaces the same Hunter's prior target-specific bleed, including weaker reapplications; 40% of landed Mongoose Bite damage over 21 seconds, seven ticks. No rollover damage.",
                "Trap fire Attack Power coefficient and several weapon bonuses are provisional editable tuning values.",
                "Optional dual wield uses the shared offhand swing stream with Predator's Edge offhand scaling.",
                "Deterrence and control auras are exposed, but crowd-control AI, trap geometric placement, disarm and movement remain deferred.",
                "Mongoose/Counterattack opportunities derive from Expose Prey and optional scripted incoming avoids, not invented enemy combat AI."
            ]
        };
    }

    private static RotationProfile BuildRotation(SurvivalHunterSimRequest req, SimulationActorState hunter)
    {
        var rotation = new RotationProfile { Name = "Survival scripted phase priority",
            ClassKey = "hunter", RulesetKey = "wow-forever", SimulationType = SimulationType.Dps };
        int order = 0;
        void add(bool enabled, string key, bool melee = false, string? targetMissing = null) {
            if (!enabled || !hunter.Abilities.ContainsKey(key)) return;
            var conditions = new List<RotationConditionDefinition> {
                new() { ConditionType = RotationConditionTypes.SourceAuraActive,
                    Key = melee ? "hunter-melee-stance" : "hunter-ranged-stance" }
            };
            if (targetMissing is not null)
                conditions.Add(new RotationConditionDefinition {
                    ConditionType = RotationConditionTypes.TargetAuraMissing, Key = targetMissing
                });
            rotation.Entries.Add(new RotationEntry { Priority = ++order, AbilityKey = key, Conditions = conditions });
        }
        // Traps can be placed in either range mode. Their target is the placement owner.

        void trap(bool enabled, string key)
        {
            if (!enabled || !hunter.Abilities.ContainsKey(key))
                return;
            void addTrapEntry(string stance)
            {
                rotation.Entries.Add(new RotationEntry
                {
                    Priority = ++order,
                    AbilityKey = key,
                    Conditions =
                    [
                        new RotationConditionDefinition
                {
                    ConditionType = RotationConditionTypes.SourceAuraActive,
                    Key = stance
                }
                    ]
                });
            }
            addTrapEntry("hunter-melee-stance");
            if (req.TriggerRangedTraps)
                addTrapEntry("hunter-ranged-stance");
        }

        if(req.UseAspectOfTheBeast)
            rotation.Entries.Add(new RotationEntry {
                Priority=++order,AbilityKey="aspect-of-the-beast",
                Conditions=[new RotationConditionDefinition {
                    ConditionType=RotationConditionTypes.SourceAuraMissing,Key="hunter-aspect-beast"
                }]
            });
        else if(req.UseAspectOfTheHawk)
            rotation.Entries.Add(new RotationEntry {
                Priority=++order,AbilityKey="aspect-of-the-hawk",
                Conditions=[new RotationConditionDefinition {
                    ConditionType=RotationConditionTypes.SourceAuraMissing,Key="hunter-aspect-hawk"
                }]
            });
        if(req.UseVolley && req.AdditionalTargets>0)
            add(true,"volley");
        // Off-tree ranged actions retain the same ranged-stance requirement
        // and spellbook costs/cooldowns, even in a melee-first preset.
        add(true,"scatter-shot");
        add(true,"sniper-shot");
        if (req.UseRapidFire) rotation.Entries.Add(new RotationEntry {
            Priority = ++order, AbilityKey = "rapid-fire" });
        if(hunter.Abilities.ContainsKey("summon-hawk"))
            rotation.Entries.Add(new RotationEntry {
                Priority=++order,AbilityKey="summon-hawk"
            });
        foreach(var key in new[]{"bestial-wrath","intimidation"})
            if(req.HasPet && hunter.Abilities.ContainsKey(key))
                rotation.Entries.Add(new RotationEntry {
                    Priority=++order,AbilityKey=key
                });
        trap(req.UseFireTraps, req.FireTrapKind + "-trap");
        trap(req.UseFrostTraps, req.FrostTrapKind + "-trap");
        if (req.UseRaidRotation && req.CombatMode == "weave")
            add(true, "raptor-strike", melee:true);
        add(true, "mongoose-bite", melee:true);
        add(true, "counterattack", melee:true);
        add(true, "strider-kick", melee:true);
        add(!(req.UseRaidRotation && req.CombatMode == "weave"), "raptor-strike", melee:true);
        add(req.UseLacerate, "lacerate", melee:true, targetMissing:"hunter-lacerate");
        add(req.UseWingClip, "wing-clip", melee:true, targetMissing:"hunter-wing-clip-slow");
        add(!req.UseRaidRotation && req.UseMultiShot && req.AdditionalTargets > 0, "multi-shot");
        add(true, "serpent-sting", targetMissing:"serpent-sting");
        add(true, "arcane-shot");
        add(req.UseRaidRotation && req.UseMultiShot, "multi-shot");
        add(req.UseAimedShot, "aimed-shot");
        if(req.CustomPriority is null)
            throw new ArgumentException("Survival custom priority cannot be null.");
        if(req.CustomPriority.Count>0)
        {
            if(req.CustomPriority.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=
                req.CustomPriority.Count)
                throw new ArgumentException("Survival custom priority repeats an ability.");
            var rank=0;
            var ordered=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            foreach(var key in req.CustomPriority)
            {
                if(!rotation.Entries.Any(e=>
                    string.Equals(e.AbilityKey,key,StringComparison.OrdinalIgnoreCase)))
                    throw new ArgumentException($"Unavailable Survival action: {key}");
                ordered[key]=++rank;
            }
            foreach(var entry in rotation.Entries)
            {
                var previous=entry.Priority;
                entry.Priority=ordered.TryGetValue(entry.AbilityKey,out var position)
                    ?position:1000+previous;
            }
        }
        return rotation;
    }

    private sealed class SurvivalRolls(ForeverSurvivalHunterTuning t,
        ForeverSurvivalHunterTalents talents,ForeverBeastMasteryHunterTuning petTuning,
        ForeverBeastMasteryHunterTalents petTalents,
        ForeverMarksmanshipHunterTalents mmTalents, decimal? breadthAt) : ICombatRollResolver
    {
        public CombatRollResult Resolve(SimulationContext context, SimulationActorState source,
            SimulationActorState target, AbilityDefinition ability, AbilityEffectDefinition effect) =>
            Resolve(context, source, target, ability, effect, CombatEffectDeliveryType.Direct);
        public CombatRollResult Resolve(SimulationContext context, SimulationActorState source,
            SimulationActorState target, AbilityDefinition ability, AbilityEffectDefinition effect,
            CombatEffectDeliveryType delivery)
        {
            if(source.Key=="hunter-pet" ||
               source.Key.StartsWith("hawk-",StringComparison.Ordinal))
                return HunterCompanionComposition.Resolve(context,source,target,effect,petTuning,
                    petTalents.Rank("ferocity"),
                    refreshOwnerStats:source.Key=="hunter-pet");
            bool melee=HunterOffTreeMeleeActions.IsMeleeAttack(ability.Key) || ability.Key == "wound";
            bool meleeAbility=HunterOffTreeMeleeActions.IsMeleeAbility(ability.Key);
            decimal hit = Math.Min(100m, t.HitChancePercent + talents.Rank("surefooted") + source.Stats.Get("hit-chance-percent") +
                HunterSurvivalEffectProcessor.TrapHitBonus(ability.Key,talents));
            if (effect.CanMiss && (decimal)context.Random.NextDouble() * 100m >= hit)
                return CombatRollResult.Miss();
            if (effect.CanBeDodged && (decimal)context.Random.NextDouble() * 100m < t.TargetDodgePercent)
                return CombatRollResult.Dodge();
            if (effect.CanBeParried && (decimal)context.Random.NextDouble() * 100m < t.TargetParryPercent)
                return CombatRollResult.Parry();
            if (!effect.CanCrit) return CombatRollResult.Hit();
            decimal crit = source.Stats.Get(melee?
                    "melee-critical-chance-percent":"ranged-critical-chance-percent") +
                (meleeAbility ? 2m * talents.Rank("savage-strikes") : 0m);
            // 1318944 marks only the selected enemy for the owner.
            if (breadthAt is decimal start && target.Key == "target" && source.Key == "hunter" &&
                context.CurrentTimeSeconds >= start && context.CurrentTimeSeconds < start + 20m)
                crit += 5m;
            if ((decimal)context.Random.NextDouble()*100m >= crit)
                return CombatRollResult.Hit();
            if (ability.Key == "flame-lash") return CombatRollResult.Critical(1.5m);
            decimal bonus = meleeAbility ? .06m * talents.Rank("predators-edge") : 0m;
            // EV-0134: Predator’s Edge compounds only on Raptor Strike.
            if (ability.Key == "raptor-strike") bonus += bonus * (1m + bonus);
            // Mortal Shots applies to the owner's ranged attacks and spells,
            // including Sniper/Scatter learned from another starting preset.
            if(!melee && source.Key=="hunter")
                bonus+=.06m*mmTalents.Rank("mortal-shots");
            return CombatRollResult.Critical(2m + bonus);
        }
    }

    private sealed class SurvivalArmor(ForeverSurvivalHunterTuning t,
        ForeverSurvivalHunterTalents talents,bool tracked,ForeverHunterPetFamily? petFamily,
        ForeverBeastMasteryHunterTalents petTalents,
        ForeverMarksmanshipHunterTalents mmTalents) : IDamageMitigationResolver
    {
        public DamageMitigationResult Resolve(SimulationContext context, SimulationActorState source,
            SimulationActorState target, AbilityDefinition ability,
            AbilityEffectDefinition effect, decimal rawAmount)
        {
            // Snapshot damage already includes Mongoose's owner multipliers.
            if (ability.Key == "lacerating-strikes")
                return DamageMitigationResult.Unmitigated(rawAmount);
            if (tracked && source.Key!="hunter-pet")
                rawAmount *= 1m + .01m * talents.Rank("improved-tracking");
            var activePet=context.GetActor("hunter-pet") is { IsAlive:true } &&
                context.GetActor("hunter")?.ActiveAuras.Any(a=>
                    a.Definition.Key=="hunter-pet-active" &&
                    a.IsActiveAt(context.CurrentTimeSeconds))==true;
            if(source.Key=="hunter" && !activePet && mmTalents.Rank("lone-wolf")>0)
                rawAmount*=1.15m;
            if(source.Key=="hunter" && effect.SchoolKey=="physical" &&
               ability.Key is ("auto-shot" or "aimed-shot" or "multi-shot" or
                   "sniper-shot" or "scatter-shot"))
                rawAmount*=1m+.01m*mmTalents.Rank("ranged-weapon-specialization");
            if(source.Key=="hunter" && ability.Key is
                ("aimed-shot" or "multi-shot" or "volley"))
                rawAmount*=1m+.05m*mmTalents.Rank("barrage");
            if(source.Key=="hunter-pet" && petFamily is not null)
                rawAmount*=HunterCompanionComposition.PetDamageFactor(ability.Key)*(1m+petFamily.DamageModifier)*
                    (1m+.03m*petTalents.Rank("unleashed-fury"));
            if(source.Key.StartsWith("hawk-",StringComparison.Ordinal))
                rawAmount*=1m+.03m*petTalents.Rank("unleashed-fury");
            if(source.Key=="hunter-pet" &&
               source.ActiveAuras.Any(a=>a.Definition.Key=="bestial-wrath" &&
                   a.SourceActorKey=="hunter" && a.IsActiveAt(context.CurrentTimeSeconds)))
                rawAmount*=1.5m;
            // Pet ownership alone is not enough: dismissal/disengagement
            // removes the active-pet aura even while the actor remains alive.
            var petActive=context.GetActor("hunter-pet") is { IsAlive:true } &&
                context.GetActor("hunter")?.ActiveAuras.Any(a=>
                    a.Definition.Key=="hunter-pet-active" &&
                    a.IsActiveAt(context.CurrentTimeSeconds))==true;
            if(petFamily is not null && petActive &&
               (source.Key is ("hunter" or "hunter-pet") ||
                source.Key.StartsWith("hawk-",StringComparison.Ordinal)))
                rawAmount*=1m+.01m*petTalents.Rank("focused-fire");
            if (effect.MitigationType != DamageMitigationTypes.Armor)
                return DamageMitigationResult.Unmitigated(rawAmount);
            var effectiveArmor=Math.Max(0m,t.TargetArmor+target.Stats.Get("armor"));
            var reduction = ForeverArmorMitigationMath.ClampArmorReductionFraction(
                effectiveArmor / (effectiveArmor + 400m + 85m * Math.Max(1, source.Level)));
            return new DamageMitigationResult { RawAmount = rawAmount,
                FinalAmount = rawAmount * (1m - reduction),
                MitigatedAmount = rawAmount * reduction, ReductionPercent = 100m * reduction,
                DefenseValue = effectiveArmor };
        }
    }

    private sealed class SurvivalReactiveProcessor(
        SurvivalHunterSimRequest request, SimulationContext ctx, SimulationActorState hunter,
        SimulationActorState boss, AuraManager aura, AbilityExecutor executor,
        AutoAttackProcessor autos, AutoAttackDefinition meleeAuto,
        AutoAttackDefinition? offhandAuto, AutoAttackDefinition rangedAuto,
        ForeverSurvivalHunterTalents talents, ForeverSurvivalHunterTuning t,
        FiveSecondManaRegenerationProcessor regen) : ICombatEventProcessor
    {
        private decimal _resourcefulExpires, _lastManaSpent = decimal.MinValue;
        private bool _resourceTickPending;
        private bool _weaveInTransit;
        private decimal _weaveLastReturned;
        private decimal _mainHandReadyAt;

        public void ScheduleRaid(SurvivalRaidEvents plan)
        {
            if (plan.ObservedExposePreySeconds is { } observed)
                foreach (var at in observed)
                    schedule(at, "hunter-observed-expose-prey");
            foreach (var gain in plan.WisdomReturns)
                schedule(gain.AtSeconds, gain.Blessing ? "hunter-blessing-return" : "hunter-wisdom-return", amount: gain.Amount);
            foreach (var window in plan.MeleeWindows)
            {
                schedule(window.StartSeconds - request.WeaveTravelSeconds, "hunter-enter-window");
                schedule(window.EndSeconds, "hunter-leave-window");
            }
        }

        public void StartFrenzy()
        {
            hunter.Stats.Add("hunter-ranged-attack-power", 80m);
            hunter.Stats.Add(ForeverCombatStatKeys.AttackPower, 80m);
            schedule(request.MajorFrenzyRemainingSeconds, "hunter-frenzy-end");
        }

        public void OpenRanged()
        {
            _weaveInTransit = true;
            schedule(request.WeaveRangedSeconds, "hunter-weave-return");
        }

        private void ArriveMelee(decimal now)
        {
            ApplyStance("hunter-melee-stance", now);
            // A weapon continues to cool down while out of reach. Do not
            // restart an entire four-second swing on each short melee visit.
            // Leave one input step to queue a ready Raptor before the swing.
            decimal? delay = request.UseRaidRotation
                ? Math.Max(.1m, _mainHandReadyAt - now)
                : null;
            autos.Start(ctx, hunter.Key, boss.Key, meleeAuto, delay);
            if (offhandAuto is not null) autos.Start(ctx, hunter.Key, boss.Key, offhandAuto);
            _weaveLastReturned = now;
            _weaveInTransit = false;
        }
        private decimal _rapidEnds;
        // Some same-timestamp casts are dispatched after a melee-to-ranged
        // transition even though the player started them while still in melee.
        // Preserve the departure boundary for instant trap placement only.
        private decimal _lastMeleeDepartureAt = decimal.MinValue;
        private HunterSurvivalEffectProcessor? _effects;
        private HunterSurvivalEffectProcessor Effects => _effects ??= new(
            ctx,hunter,boss,aura,executor,talents,t,request.TriggerTraps,
            request.TriggerRangedTraps,request.TrapTriggerDelaySeconds,request.BossImmuneToRoots,
            now => IsMelee(now) || _lastMeleeDepartureAt == now,
            trapDelayAtPlacement: TrapDelay,
            rollExposePrey: request.RaidEvents?.ObservedExposePreySeconds is null);

        private decimal? TrapDelay(decimal now)
        {
            // EV-0218 and WoWSims Forever traps.go. A trap stays where
            // placed, even if the hunter has moved away before it arms.
            var plan = request.RaidEvents;
            var visit = plan?.MeleeWindows.FirstOrDefault(w =>
                w.StartSeconds <= now && now <= w.EndSeconds);
            if (visit?.TrapTargetDistanceYards > 5m) return null;
            if (plan?.UseMeasuredTrapTiming != true) return request.TrapTriggerDelaySeconds;
            return .8m + (decimal)ctx.Random.NextDouble() * .4m +
                (ctx.Random.NextDouble() < .24 ? .4m : 0m);
        }
        public int WeaveExcursions { get; private set; }
        public int RapidFireCasts { get; private set; }
        public int TrapTriggers => Effects.TrapTriggers;
        public int EntrapmentRoots => Effects.EntrapmentRoots;
        public int ExposePreyProcs => Effects.ExposePreyProcs;
        public int BleedTicks => Effects.BleedTicks;
        public int ResourcefulnessProcs { get; private set; }
        public int ScriptedAvoids { get; private set; }
        public decimal ResourcefulnessSeconds { get; private set; }
        public decimal ResourcefulnessMana { get; private set; }
        private void schedule(decimal at, string effect, int? generation = null, string? target = null,
            decimal? amount = null)
        {
            if (at >= request.DurationSeconds) return;
            ctx.ScheduleEvent(new CombatEvent { TimeSeconds = at, Type = CombatEventType.RotationDecision,
                SourceActorKey = hunter.Key, TargetActorKey = target ?? boss.Key,
                EffectKey = effect, EncounterSequenceHitNumber = generation,
                Amount = amount, IsInternal = true });
        }
        private void status(SimulationActorState target, string key, decimal duration, string origin) {
            if (duration <= 0m) return;
            aura.ApplyAura(ctx, target, new AuraDefinition {
                Key = key, Name = key, DurationSeconds = duration
            }, hunter.Key, origin, "survival-status");
        }
        private bool IsMelee(decimal now) =>
            hunter.ActiveAuras.Any(a => a.Definition.Key == "hunter-melee-stance" && a.IsActiveAt(now));
        private void ApplyStance(string key, decimal now) =>
            aura.ApplyAura(ctx, hunter, new AuraDefinition {
                Key = key, Name = key, DurationSeconds = request.DurationSeconds - now
            }, hunter.Key, key, "survival-stance");
        private void SwitchToRanged(decimal now)
        {
            if (request.CombatMode == "weave" || IsMelee(now))
                _lastMeleeDepartureAt = now;
            if (hunter.AutoAttacks.TryGetValue("melee-auto", out var swing))
                _mainHandReadyAt = swing.NextSwingAtSeconds ?? now;
            autos.Stop(ctx, hunter.Key, "melee-auto");
            autos.Stop(ctx, hunter.Key, "offhand-auto");
            aura.RemoveAuras(ctx, hunter, "hunter-melee-stance", hunter.Key, "ranged excursion");
            if (request.CombatMode != "weave" || request.WeaveTravelSeconds <= 0m) {
                ApplyStance("hunter-ranged-stance", now);
                autos.Start(ctx, hunter.Key, boss.Key, rangedAuto, HunterProjectileTiming.FirstAutoImpact(request.ProjectileDistanceYards));
            } else schedule(now + request.WeaveTravelSeconds, "hunter-weave-arrive-ranged");
        }
        private void SwitchToMelee(decimal now)
        {
            autos.Stop(ctx, hunter.Key, "auto-shot");
            aura.RemoveAuras(ctx, hunter, "hunter-ranged-stance", hunter.Key, "returning to melee");
            if (request.WeaveTravelSeconds <= 0m) {
                ArriveMelee(now);
            } else schedule(now + request.WeaveTravelSeconds, "hunter-weave-arrive-melee");
        }
        public void Process(SimulationContext context, CombatEvent ev)
        {
            var now = context.CurrentTimeSeconds;
            if (ev.Type == CombatEventType.AbilityCastCompleted &&
                ev.SourceActorKey == hunter.Key && ev.AbilityKey == "raptor-strike") {
                var replacement = new NextSwingReplacementDefinition {
                    Key = "raptor-strike", Name = "Raptor Strike", WeaponHandKey = WeaponHandKeys.MainHand,
                    ResourceCosts = [new AbilityResourceCost { ResourceKey = "mana",
                        Amount = 100m * (1m - .30m * talents.Rank("resourcefulness")) }],
                    DamageEffect = new AbilityEffectDefinition {
                        Key = "raptor-queued-impact", EffectType = AbilityEffectTypes.DirectDamage,
                        TargetType = AbilityTargetTypes.Enemy, SchoolKey = "physical",
                        WeaponHandKey = WeaponHandKeys.MainHand, ResolutionType = CombatResolutionTypes.Melee,
                        MitigationType = DamageMitigationTypes.Armor, CanMiss = true, CanCrit = true,
                        CanBeDodged = true, CanBeParried = true,
                        MinimumValue = t.MeleeWeaponMinDamage + t.RaptorStrikeBonusDamage,
                        MaximumValue = t.MeleeWeaponMaxDamage + t.RaptorStrikeBonusDamage,
                        ScalingStatKey = ForeverCombatStatKeys.AttackPower,
                        ScalingCoefficient = t.MeleeWeaponSpeedSeconds / 14m
                    }
                };
                autos.QueueNextSwingReplacement(ctx, hunter.Key, "melee-auto", replacement);
            }
            if (ev.Type == CombatEventType.AuraApplied && ev.SourceActorKey == hunter.Key &&
                ev.TargetActorKey == hunter.Key && ev.AbilityKey == "rapid-fire") {
                RapidFireCasts++;
                if (request.UseRaidRotation) return;
                var hasteBefore = hunter.Stats.Get(ForeverCombatStatKeys.HastePercent);
                _rapidEnds = now + 15m;
                hunter.Stats.Set(ForeverCombatStatKeys.HastePercent, hasteBefore + 40m);
                autos.RescheduleForHasteChange(ctx, hunter.Key, hasteBefore, hasteBefore + 40m);
            }
            if (ev.Type == CombatEventType.AuraRemoved && ev.SourceActorKey == hunter.Key &&
                ev.TargetActorKey == hunter.Key && ev.AbilityKey == "rapid-fire" && !request.UseRaidRotation && now >= _rapidEnds) {
                var hasteBefore = hunter.Stats.Get(ForeverCombatStatKeys.HastePercent);
                var hasteAfter = Math.Max(0m, hasteBefore - 40m);
                hunter.Stats.Set(ForeverCombatStatKeys.HastePercent, hasteAfter);
                autos.RescheduleForHasteChange(ctx, hunter.Key, hasteBefore, hasteAfter);
            }
            if (ev.Type == CombatEventType.ResourceChanged && ev.SourceActorKey == hunter.Key &&
                ev.ResourceKey == "mana" && ev.Amount < 0m)
                _lastManaSpent = now;
            if (request.UseRaidRotation && ev.AbilityKey == "resourcefulness" &&
                ev.Type is CombatEventType.AuraApplied or CombatEventType.AuraRemoved)
                regen.RefreshRate(context);
            Effects.Process(context, ev);
            if (ev.Type == CombatEventType.Damage && ev.SourceActorKey == hunter.Key &&
                ev.TargetActorKey is not null && ev.Amount > 0m) {
                // Resourcefulness is only caused by critical melee/ranged abilities,
                // never auto attacks, traps, or periodic ticks (Oct 16 update).
                if (ev.IsCritical && !ev.IsPeriodic && talents.Rank("resourcefulness") > 0 &&
                    ev.AbilityKey is not ("melee-auto" or "offhand-auto" or "auto-shot" or "explosive-trap" or
                        "immolation-trap" or "lacerating-strikes" or "wound" or "flame-lash") &&
                    (decimal)ctx.Random.NextDouble()*100m < 50m*talents.Rank("resourcefulness")) {
                    // A refresh extends the existing window without adding a second regen stream.
                    var end = Math.Min(now + 30m, request.DurationSeconds);
                    ResourcefulnessSeconds += end - Math.Max(now, _resourcefulExpires);
                    _resourcefulExpires = end;
                    ResourcefulnessProcs++;
                    status(hunter, "hunter-resourcefulness", 30m, "resourcefulness");
                    if (!request.UseRaidRotation && !_resourceTickPending) {
                        _resourceTickPending = true;
                        schedule(now + 1m,"hunter-resourcefulness-regen");
                    }
                }
            }
            if (ev.Type != CombatEventType.RotationDecision || !ev.IsInternal || ev.SourceActorKey != hunter.Key)
                return;
            if (ev.EffectKey == "hunter-observed-expose-prey")
            {
                if (boss.IsAlive && boss.ActiveAuras.Any(a =>
                        a.Definition.Key == "hunters-mark" && a.IsActiveAt(now)))
                    Effects.GrantExposePrey(boss.Key, now);
                return;
            }
            if (ev.EffectKey is "hunter-wisdom-return" or "hunter-blessing-return")
            {
                var mana = hunter.Resources["mana"];
                mana.AdvanceTo(now);
                var gain = mana.Gain(ev.Amount!.Value);
                ctx.EmitEvent(new CombatEvent {
                    Type = CombatEventType.ResourceChanged, TimeSeconds = now, SourceActorKey = hunter.Key,
                    TargetActorKey = hunter.Key, ResourceKey = "mana",
                    AbilityKey = ev.EffectKey == "hunter-wisdom-return" ? "judgement-of-wisdom" : "blessing-of-wisdom",
                    Amount = gain, ResourceTotalAfter = mana.Current
                });
                return;
            }
            if (ev.EffectKey == "hunter-enter-window")
            {
                if (!hunter.IsCastReady(now)) executor.TryCancelCurrentCast(ctx, hunter.Key);
                SwitchToMelee(now);
                return;
            }
            if (ev.EffectKey == "hunter-leave-window")
            {
                WeaveExcursions++;
                SwitchToRanged(now);
                return;
            }
            if (ev.EffectKey == "hunter-frenzy-end") {
                hunter.Stats.Add("hunter-ranged-attack-power", -80m);
                hunter.Stats.Add(ForeverCombatStatKeys.AttackPower, -80m);
                return;
            }
            if (ev.EffectKey == "hunter-phase-ranged") {
                SwitchToRanged(now);
                return;
            }
            if (ev.EffectKey == "hunter-weave-evaluate") {
                schedule(now + .5m, "hunter-weave-evaluate");
                // On cleave, Multi-Shot is the reason to leave melee. Do not
                // require Aimed Shot to be enabled for those excursions.
                var desiredRangedAbility = request.AdditionalTargets > 0 && request.UseMultiShot
                    ? "multi-shot"
                    : request.UseAimedShot ? "aimed-shot" : null;
                if (desiredRangedAbility is null)
                    return;
                var rangedAbility = hunter.Abilities[desiredRangedAbility];
                var rangedManaCost = rangedAbility.Definition.ResourceCosts
                    .Where(cost => cost.ResourceKey == "mana").Sum(cost => cost.Amount);
                if (_weaveInTransit || !IsMelee(now) ||
                    now - _weaveLastReturned < request.WeaveMinimumMeleeSeconds ||
                    hunter.Resources["mana"].Current < rangedManaCost + request.WeaveManaReserve ||
                    now + request.WeaveTravelSeconds * 2m + request.WeaveRangedSeconds >= request.DurationSeconds ||
                    !rangedAbility.IsReady(now) ||
                    !hunter.IsSharedCooldownReady("hunter-aimed-multi", now))
                    return;
                _weaveInTransit = true;
                WeaveExcursions++;
                SwitchToRanged(now);
                schedule(now + request.WeaveTravelSeconds + request.WeaveRangedSeconds, "hunter-weave-return");
                return;
            }
            if (ev.EffectKey == "hunter-weave-arrive-ranged") {
                ApplyStance("hunter-ranged-stance", now);
                autos.Start(ctx, hunter.Key, boss.Key, rangedAuto, HunterProjectileTiming.FirstAutoImpact(request.ProjectileDistanceYards));
                return;
            }
            if (ev.EffectKey == "hunter-weave-return") {
                if (request.UseRaidRotation && !hunter.IsCastReady(now))
                {
                    schedule(now + .1m, "hunter-weave-return");
                    return;
                }
                SwitchToMelee(now);
                return;
            }
            if (ev.EffectKey == "hunter-weave-arrive-melee") {
                ArriveMelee(now);
                return;
            }
            if (ev.EffectKey == "hunter-scripted-avoidance") {
                ScriptedAvoids++;
                var isDodge = ScriptedAvoids % 2 == 1;
                if (isDodge || talents.Rank("counterattack") > 0)
                    hunter.GrantReactiveOpportunity(isDodge ? "hunter-mongoose-ready" : "hunter-counterattack-ready",
                        boss.Key, now, isDodge ? 10m : 5m);
                ctx.EmitEvent(new CombatEvent { TimeSeconds = now,
                    Type = CombatEventType.ReactiveOpportunityGranted,
                    SourceActorKey = hunter.Key, TargetActorKey = boss.Key,
                    AbilityKey = isDodge ? "mongoose-bite" : "counterattack",
                    ResultKey = isDodge ? "dodge" : "parry",
                    Description = "Scripted boss attack was " + (isDodge ? "dodged" : "parried") + "." });
                return;
            }
            if (ev.EffectKey == "hunter-resourcefulness-regen") {
                _resourceTickPending = false;
                if (now >= _resourcefulExpires) return;
                if (now < _lastManaSpent + 5m) {
                    var mana = hunter.Resources["mana"];
                    mana.AdvanceTo(now);
                    var before = mana.Current;
                    mana.Gain(t.SpiritRegenPerSecond * .5m);
                    var actual = mana.Current - before;
                    ResourcefulnessMana += actual;
                    if (actual > 0m) ctx.EmitEvent(new CombatEvent { TimeSeconds = now,
                        Type = CombatEventType.ResourceChanged, SourceActorKey = hunter.Key,
                        TargetActorKey = hunter.Key, AbilityKey = "resourcefulness",
                        ResourceKey = "mana", Amount = actual, ResourceTotalAfter = mana.Current,
                        Description = "Resourcefulness restored Mana during casting." });
                }
                _resourceTickPending = now + 1m < request.DurationSeconds;
                if (_resourceTickPending) schedule(now + 1m,"hunter-resourcefulness-regen");
                return;
            }

        }
    }
}
