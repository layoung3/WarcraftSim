using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Auras;
using WarcraftSim.Core.Rotations;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Simulation.Companions;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Core.Simulation.Healing;
using WarcraftSim.Core.Stats;
using WarcraftSim.Data.Forever.Combat;
using WarcraftSim.Data.Forever.Hunter;

namespace WarcraftSim.Api.Simulation;

/// <summary>CP163: One engine context, independent Hunter / pet / hawk actors.
/// Family tuning is separate from generic companion registration.</summary>
public sealed class BeastMasteryHunterSimRunner
{
    public static decimal DeadlyAspectsChancePercent(int rank) =>
        rank is >=0 and <=5 ? rank*2m : throw new ArgumentOutOfRangeException(nameof(rank));
    public BeastMasteryHunterSimResponse Run(BeastMasteryHunterSimRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.UseRaidRotation) HunterRaidBuilds.Validate(request);
        // Normalize off-tree ranks on a copy so a caller's seeded build can
        // be simulated or replayed repeatedly without losing its allocation.
        request=System.Text.Json.JsonSerializer.Deserialize<BeastMasteryHunterSimRequest>(
            System.Text.Json.JsonSerializer.Serialize(request))!;
        request=ForeverExternalHunterStatAdapter.Apply(
            ForeverEquipmentStatBridge.Resolve(
                ForeverLevel60HunterObservationAdapter.Apply(request)));
        if(request.Talents is null || request.Tuning is null ||
           request.DurationSeconds is <=0m or >1200m ||
           request.TargetMaximumHealth<=0m || request.AdditionalTargets is <0 or >8 ||
           request.PetUptimePercent is <0m or >100m || request.PetEngagementDelaySeconds<0m ||
           request.PetIncomingHitDamage<0m || request.PetIncomingHitEverySeconds<=0m ||
           request.TrapTriggerDelaySeconds < 0m || request.TrapAttackPowerCoefficient < 0m ||
            request.FireTrapKind is not ("explosive" or "immolation") ||
            request.FrostTrapKind is not ("frost" or "freezing") ||
            request.ScriptedParryEverySeconds is <=0m)
            throw new ArgumentException("Invalid Beast Mastery encounter options.");
        // Learned Marksmanship actions are available from a Beast Mastery
        // starting preset. Partition their real ranks before BM validation.
        var mmKeys=ForeverMarksmanshipHunterTalents.SupportedTalentMetadata
            .Select(x=>x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var mmRanks=request.Talents.Ranks.Where(x=>mmKeys.Contains(x.Key))
            .ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);
        foreach(var key in mmRanks.Keys)
            if(key is not ("lethal-attacks" or "improved-concussive-shot"))
                request.Talents.Ranks.Remove(key);
        var svKeys=ForeverSurvivalHunterTalents.SupportedTalentMetadata
            .Select(x=>x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var svRanks=request.Talents.Ranks.Where(x=>svKeys.Contains(x.Key))
            .ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);
        foreach(var key in svRanks.Keys)request.Talents.Ranks.Remove(key);
        var svTalents=new ForeverSurvivalHunterTalents{Ranks=svRanks};
        svTalents.Validate();
        var trackingRank=svTalents.Rank("improved-tracking");
        request.Talents.Validate();request.Tuning.Validate();
        if(request.Talents.Ranks.Values.Sum()+svRanks.Values.Sum()+
           mmRanks.Where(x=>x.Key is not ("lethal-attacks" or "improved-concussive-shot"))
             .Sum(x=>x.Value)>51)
            throw new ArgumentException("Combined Beast Mastery/Survival/MM ranks exceed 51.");
        var bmPoints=request.Talents.Ranks
            .Where(x=>!mmKeys.Contains(x.Key)).Sum(x=>x.Value);
        var mmTalents=new ForeverMarksmanshipHunterTalents {
            Ranks=mmRanks,MarksmanshipPointsSpent=mmRanks.Values.Sum(),
            BeastMasteryPointsSpent=bmPoints,SurvivalPointsSpent=svRanks.Values.Sum()
        };
        mmTalents.Validate();
        var talent=request.Talents; var t=request.Tuning;
        var meleeMin = t.HunterWeaponMin;
        var meleeMax = t.HunterWeaponMax;
        var supplies = HunterRangedSupplies.Resolve(request.AmmunitionItemId, request.QuiverItemId,
            t.HunterWeaponSpeed, request.UseRaidRotation && !request.UseMeleeAuto);
        t.HunterWeaponMin += supplies.Damage;
        t.HunterWeaponMax += supplies.Damage;
        if (request.UseRaidRotation)
        {
            var carefulAim = t.Intellect * .20m * mmTalents.Rank("careful-aim");
            t.RangedAttackPower += carefulAim;
            t.MeleeAttackPower += carefulAim;
        }
        var family=ForeverHunterPetFamilies.Get(request.PetFamily);
        var hunterStats=new StatCollection();
        hunterStats.Set("attack-power",t.RangedAttackPower);
        hunterStats.Set("companion-attack-power",Math.Max(t.RangedAttackPower,t.MeleeAttackPower));
        hunterStats.Set("hunter-melee-attack-power",t.MeleeAttackPower);
        hunterStats.Set("armor",t.HunterArmor);
        hunterStats.Set("haste-percent",supplies.Haste);
        hunterStats.Set("ranged-hit-bonus-percent",t.HunterRangedHitBonusPercent);
        // Keep the effective owner crit sources on the actor so companion
        // resolution can read updated stats instead of only request tuning.
        hunterStats.Set("ranged-critical-chance-percent",
            t.HunterCriticalPercent + talent.Rank("lethal-attacks"));
        hunterStats.Set("melee-critical-chance-percent",
            t.HunterMeleeCriticalPercent+talent.Rank("lethal-attacks"));
        SurvivalHunterAgilityStats.InitializeRanged(hunterStats,t.Agility,
            svTalents.Rank("lightning-reflexes"));
        hunterStats.Set(ForeverCombatStatKeys.DodgeReductionPercent,t.HunterExpertisePercent);
        hunterStats.Set(ForeverCombatStatKeys.ParryReductionPercent,t.HunterExpertisePercent);
        var ctx=new SimulationContext(new SimulationRunOptions {
            Seed=request.Seed,DurationSeconds=request.DurationSeconds,PrimaryActorKey="hunter",
            CaptureTimeline=request.CaptureTimeline,MaximumProcessedEvents=90000,
            CancellationToken=cancellationToken
        });
        var hunter=new SimulationActorState {
            Key="hunter",Name="Beast Mastery Hunter",TeamKey="raid",Level=60,
            MaximumHealth=t.HunterHealth,Stats=hunterStats
        };
        hunter.InitializeHealth(t.HunterHealth);
        hunter.AddResource(new ResourceState("mana",t.HunterMana,t.HunterMana));
        ForeverRacialPassives.ApplyHunterStats(hunter,request.Race);
        ForeverRacialPassives.ApplyResourcePassives(hunter,request.Race,
            observedManaAlreadyContainsRacial:(request.Level60Baseline?.IncludesRacialPassives ??
                !request.UseProvisionalLevel60Baseline) &&
                request.Level60Baseline?.ObservedUnbuffedMaximumMana is not null,
            observedHealthAlreadyContainsRacial:(request.Level60Baseline?.IncludesRacialPassives ??
                !request.UseProvisionalLevel60Baseline) &&
                request.Level60Baseline?.ObservedUnbuffedMaximumHealth is not null);
        var boss=new SimulationActorState {
            Key="target",Name="Level 63 training boss",TeamKey="enemy",Level=63,
            MaximumHealth=request.TargetMaximumHealth
        };
        if(request.SoloEncounter?.Enabled==true)
            boss.MaximumHealth=1_000_000_000_000_000_000m;
        boss.InitializeHealth(boss.MaximumHealth);
        ctx.AddActor(hunter);ctx.AddActor(boss);
        request.SoloEncounter?.Apply(ctx);
        for(int i=1;i<=request.AdditionalTargets;i++){
            var add=new SimulationActorState {
                Key=$"add-{i}",Name=$"Additional enemy {i}",TeamKey="enemy",Level=63,
                MaximumHealth=request.TargetMaximumHealth
            };
            add.InitializeHealth(add.MaximumHealth);ctx.AddActor(add);
        }

        SimulationActorState? pet=null;
        if(request.PetEnabled)
            pet=HunterCompanionComposition.Create(ctx,hunter,family,t,
                talent.Rank("endurance-training"),talent.Rank("bestial-discipline"), request.UseRaidRotation);
        foreach(var spell in ForeverBeastMasteryHunterSpellbook.Hunter(talent,t))
        {
            ForeverHunterSharedAbilities.ApplyShotTalents(spell, mmTalents);
            if (request.UseRaidRotation && spell.Key == "bestial-wrath")
            {
                spell.IsOffGlobalCooldown = true;
                spell.GlobalCooldownSeconds = 0m;
            }
            hunter.AddAbility(spell);
        }
        var meleeTuning=new ForeverSurvivalHunterTuning {
            BaseMana=t.HunterBaseMana,MaximumMana=t.HunterMana,
            MeleeAttackPower=t.MeleeAttackPower,RangedAttackPower=t.RangedAttackPower,
            MeleeWeaponMinDamage=meleeMin,MeleeWeaponMaxDamage=meleeMax,
            MeleeWeaponSpeedSeconds=t.HunterWeaponSpeed,
            TrapAttackPowerCoefficient=request.TrapAttackPowerCoefficient
        };
        HunterOffTreeMeleeActions.Attach(hunter,svTalents,meleeTuning);
        if(mmTalents.Rank("sniper-shot")>0 || mmTalents.Rank("scatter-shot")>0)
        {
            var mmTuning=new ForeverMarksmanshipHunterTuning {
                RangedAttackPower=t.RangedAttackPower,MaximumMana=t.HunterMana,
                BaseMana=t.HunterBaseMana,WeaponMinDamage=t.HunterWeaponMin,
                WeaponMaxDamage=t.HunterWeaponMax,WeaponSpeedSeconds=t.HunterWeaponSpeed,
                TargetArmor=t.TargetArmor,CriticalChancePercent=t.HunterCriticalPercent,
                HitChancePercent=t.HunterHitPercent
            };
            foreach(var spell in ForeverMarksmanshipHunterSpellbook.Create(
                mmTalents,mmTuning,t.RangedAttackPower,request.PetEnabled))
                if(spell.Key is "sniper-shot" or "scatter-shot")
                    hunter.AddAbility(spell);
        }
        if (request.UseRaidRotation) HunterRaidShots.Configure(hunter);
        var hawks=new List<SimulationActorState>();
        if(talent.Rank("summon-hawk")>0 && request.UseSummonHawk){
            for(int i=0;i<2;i++){
                var (bird,_) = CompanionActorFactory.Create(ctx,hunter,new CompanionDefinition {
                    Key=$"hawk-{i+1}",Name=$"Summoned Hawk {i+1}",OwnerKey=hunter.Key,
                    FamilyKey="summoned-hawk",BaseHealth=450m,BaseAttackPower=0m,
                    BaseArmor=0m,BaseResource=0m,ResourceRegenPerSecond=0m,
                    OwnerAttackPowerCoefficient=.05m
                });
                if (supplies.Haste > 0m) bird.Stats.Set("haste-percent", supplies.Haste);
                hawks.Add(bird);
            }
        }

        var aura=new AuraManager();
        var state=new BeastState(request,ctx,hunter,pet,hawks,boss,family,aura,
            talent,t,trackingRank,mmTalents);
        HunterProjectileTiming.Configure(hunter, request.ProjectileDistanceYards);
        var executor=new AbilityExecutor(aura,new BeastRolls(request,state,mmTalents,svTalents),new BeastMitigation(t,state,mmTalents),
            abilityTimingProvider: request.UseRaidRotation ? HunterRaidTiming.Instance : null);
        var combatItems=new CombatUseItemProcessor(request.CombatItems,executor,hunter,"target","hunter");
        var auto=new AutoAttackProcessor(executor,new ForeverAutoAttackTimingProvider());
        var scatter=new HunterScatterShotProcessor(aura,auto);
        var survivalEffects=new HunterSurvivalEffectProcessor(ctx,hunter,boss,aura,executor,
            svTalents,meleeTuning,request.TriggerTraps,request.TriggerRangedTraps,
            request.TrapTriggerDelaySeconds,request.BossImmuneToRoots,
            rangedAttackPowerStat:"attack-power");
        var parry=new HunterScriptedParryProcessor("hunter","target",
            request.ScriptedParryEverySeconds??0m);
        var aspect=new HunterAspectProcessor(hunter,aura, raid: request.UseRaidRotation);
        var trueshot=new HunterTrueshotAuraProcessor(hunter,pet,t,
            request.UseRaidRotation ? 90m : new ForeverMarksmanshipHunterTuning().TrueshotAttackPower);
        state.AttachAuto(auto);
        state.AttachExecutor(executor);
        var rangedAttack=new AutoAttackDefinition{
            Key="auto-shot",Name="Auto Shot",SwingIntervalSeconds=t.HunterWeaponSpeed,
            DamageEffect=new AbilityEffectDefinition {
                Key="ranged-impact",EffectType=AbilityEffectTypes.DirectDamage,
                TargetType=AbilityTargetTypes.Enemy,WeaponHandKey=WeaponHandKeys.Ranged,
                SchoolKey="physical",
                ResolutionType=CombatResolutionTypes.Melee,MitigationType=DamageMitigationTypes.Armor,
                CanMiss=true,CanCrit=true,MinimumValue=t.HunterWeaponMin,MaximumValue=t.HunterWeaponMax,
                ScalingStatKey="attack-power",ScalingCoefficient=t.HunterWeaponSpeed/14m
            }
        };
        var meleeAttack=new AutoAttackDefinition {
            Key="melee-auto",Name="Hunter melee auto attack",
            SwingIntervalSeconds=t.HunterWeaponSpeed,
            DamageEffect=new AbilityEffectDefinition {
                Key="melee-impact",EffectType=AbilityEffectTypes.DirectDamage,
                TargetType=AbilityTargetTypes.Enemy,SchoolKey="physical",
                ResolutionType=CombatResolutionTypes.Melee,MitigationType=DamageMitigationTypes.Armor,
                CanMiss=true,CanCrit=true,CanBeDodged=true,CanBeParried=true,
                MinimumValue=meleeMin,MaximumValue=meleeMax,
                ScalingStatKey="hunter-melee-attack-power",ScalingCoefficient=t.HunterWeaponSpeed/14m
            }
        };
        AutoAttackDefinition? petAttack=null;
        if(pet is not null)
        {
            petAttack=HunterCompanionComposition.Melee(family,t,request.UseRaidRotation);
            state.AttachPetAuto(petAttack);
        }
        // EV-0073 fits the hawk after 5/5 Unleashed Fury and 2/2 Focused Fire.
        // Strip those modifiers here so the actual build applies them once.
        const decimal hawkLogMultiplier = 1.15m * 1.02m;
        var hawkBase = .125m * 72.54349517822266m * 2.5m / hawkLogMultiplier;
        state.AttachHawkAuto(new AutoAttackDefinition{
            Key="hawk-auto",Name="Hawk Assault",SwingIntervalSeconds=request.UseRaidRotation ? 2.5m : t.HawkAttackInterval,
            DamageEffect=new AbilityEffectDefinition{
                Key="hawk-impact",EffectType=AbilityEffectTypes.DirectDamage,
                TargetType=AbilityTargetTypes.Enemy,SchoolKey="physical",
                MitigationType=DamageMitigationTypes.Armor,ResolutionType=CombatResolutionTypes.Melee,
                CanMiss=true,CanCrit=true,
                MinimumValue=request.UseRaidRotation ? hawkBase * .78m : t.HawkAttackDamage,
                MaximumValue=request.UseRaidRotation ? hawkBase * 1.22m : t.HawkAttackDamage,
                ScalingStatKey="attack-power",
                ScalingCoefficient=request.UseRaidRotation ? 2.5m / (112m * hawkLogMultiplier) : t.HawkAttackInterval/14m
            }
        });

        var rotations=new List<ICombatEventProcessor>();
        var ownerRotation=HunterRotation(request,hunter);
        SoloDpsPriorityConditionBridge.Apply(ownerRotation,request.PriorityConditions,request.CustomPriority,ctx.Actors.Keys);
        HunterRaidHaste? raidHaste = null;
        if (request.UseRaidRotation)
        {
            raidHaste = new HunterRaidHaste(hunter, aura, auto, talent.Rank("deadly-aspects"));
            rotations.Add(HunterRaidTiming.Instance);
            rotations.Add(raidHaste);
            rotations.Add(new HunterRaidMark(hunter));
            if (request.CustomPriority.Count == 0)
                rotations.Add(new BeastRaidPriority(ownerRotation, hunter));
        }
        rotations.Add(new PriorityRotationExecutor(ownerRotation,hunter.Key,boss.Key,executor,
            reactToTargetStateChanges:true,autoAttackProcessor:auto));
        if(pet is not null){
            rotations.Add(HunterCompanionComposition.Autocast(pet, family, request.UsePetSpecial,
                request.UsePetBite, request.UsePetClaw, request.PetAbilityPriority, boss.Key, executor, auto,
                request.UseRaidRotation));
        }
        var regen=new FiveSecondManaRegenerationProcessor(hunter.Key,t.HunterSpiritRegenPerSecond,
            t.HunterMp5,talent.Rank("bestial-discipline")*.25m);
        var resourcefulness=new HunterResourcefulnessProcessor(hunter,aura,
            svTalents.Rank("resourcefulness"),t.HunterSpiritRegenPerSecond);
        var equipmentEffects=new ForeverEquipmentEffectProcessor(
            request.Equipment,"hunter","target",aura,executor,request.Seed,auto,
            classKey:"hunter",
            onStatDelta:(ctx,actor,delta)=>SurvivalHunterAgilityStats.ApplyRuntimeDelta(
                ctx,actor,pet,t,svTalents.Rank("lightning-reflexes"),delta,rangedPrimary:true));
        var racialActive=new ForeverRacialActiveProcessor(
            "hunter",request.Race,request.UseRacialActive,aura,
            onStatDelta:(ctx,actor,delta)=>SurvivalHunterAgilityStats.ApplyRuntimeDelta(
                ctx,actor,pet,t,svTalents.Rank("lightning-reflexes"),delta,rangedPrimary:true),autoAttacks:auto);
        var externalDebuffs=new ForeverExternalTargetDebuffProcessor(
            request.ExternalModifiers,60,aura);
        var processors=new List<ICombatEventProcessor> { new SoloDpsAddLifecycleProcessor(request.SoloEncounter,"hunter"),executor,aura,combatItems,equipmentEffects,racialActive,externalDebuffs,aspect,auto,state,trueshot,regen,resourcefulness,
            scatter,new ReactiveAbilityOpportunityProcessor(),survivalEffects,parry,new ThreatManager(new CompanionThreat()) };
        processors.AddRange(rotations);
        var engine=new SimulationEngine(processors);
        regen.Initialize(ctx);
        var result=engine.Run(ctx,started=>{
            if (request.ApplyHuntersMark && request.UseRaidRotation)
                HunterRaidTiming.ApplyMark(started, aura, hunter, boss);
            else if(request.ApplyHuntersMark)
                aura.ApplyAura(started,boss,new AuraDefinition {
                    Key="hunters-mark",Name="Hunter's Mark",DurationSeconds=request.DurationSeconds
                },hunter.Key,"hunters-mark","precast-mark");
            if(mmTalents.Rank("trueshot-aura")>0)
                aura.ApplyAura(started,hunter,new AuraDefinition {
                    Key="hunter-trueshot-aura",Name="Trueshot Aura",DurationSeconds=3600m
                },hunter.Key,"trueshot-aura","offtree-precast-aura");
            // Cats enter the encounter stealthed if Prowl is enabled. The
            // executor owns its Focus cost, cooldown and cast reporting.
            if (pet is not null && request.UsePetSpecial && family.SpecialAbility == "prowl")
                executor.TryStartAbility(started, pet.Key, boss.Key, "pet-prowl");
            // The melee scenario opts into a real owner melee swing stream;
            // pet melee does not qualify as a Beast Deadly Aspects trigger.
            if(request.UseMeleeAuto)
                aura.ApplyAura(started,hunter,new AuraDefinition{
                    Key="hunter-melee-stance",Name="Melee engagement",
                    DurationSeconds=request.DurationSeconds
                },hunter.Key,"hunter-melee-stance","controlled-melee-engagement");
            auto.Start(started,hunter.Key,boss.Key,
                request.UseMeleeAuto ? meleeAttack : rangedAttack,
                request.UseMeleeAuto ? 0m : HunterProjectileTiming.FirstAutoImpact(request.ProjectileDistanceYards));
            parry.Start(started);
            if(pet is not null){
                var engage=request.PetEngagementDelaySeconds /
                    (talent.Rank("bestial-swiftness")>0 ? 1.3m:1m);
                state.Schedule(started,engage,"pet-engage");
                state.Schedule(started,Math.Max(1m,engage),"pet-focus-report");
                // Spirit Bond already has a periodic healer and self-reschedule
                // path; it must receive its first event to execute at all.
                if(talent.Rank("spirit-bond")>0)
                    state.Schedule(started,talent.Rank("spirit-bond")==2?5m:10m,
                        "spirit-bond-tick");
                if(request.PetIncomingHitDamage>0m)
                    state.Schedule(started,engage+request.PetIncomingHitEverySeconds,"pet-incoming-hit");
                if(request.PetUptimePercent<100m)
                    state.Schedule(started,engage+(request.DurationSeconds-engage)*request.PetUptimePercent/100m,
                        "pet-disengage");
            }
        });
        equipmentEffects.WriteMetrics(result);
        survivalEffects.WriteMetrics(result);
        racialActive.WriteMetrics(result);
        var hunterDamage=result.Summary.ActorSummaries[hunter.Key].DamageDone;
        var petReport=pet is null?null:result.Summary.ActorSummaries[pet.Key];
        var petDamage=petReport?.DamageDone??0m;
        var hawkDamage=hawks.Sum(x=>result.Summary.ActorSummaries[x.Key].DamageDone);
        var petAuto=petReport?.DamageDoneByAbility.GetValueOrDefault("pet-melee")??0m;
        var combined=hunterDamage+petDamage+hawkDamage;
        var breakdown=new Dictionary<string,decimal>(StringComparer.OrdinalIgnoreCase);
        foreach(var actor in new[]{hunter,pet}.Where(x=>x is not null).Cast<SimulationActorState>().Concat(hawks))
            foreach(var pair in result.Summary.ActorSummaries[actor.Key].DamageDoneByAbility)
                breakdown[actor.Key+":"+pair.Key]=pair.Value;
        result.CustomMetrics["hunter-resourcefulness-procs"]=resourcefulness.Procs;
        result.CustomMetrics["hunter-resourcefulness-mana"]=resourcefulness.ManaRestored;
        result.CustomMetrics["beast-pet-damage"]=petDamage;
        result.CustomMetrics["beast-hawk-damage"]=hawkDamage;
        result.CustomMetrics["beast-owner-damage"]=hunterDamage;
        result.CustomMetrics["beast-pet-uptime-seconds"]=state.PetActiveSeconds;
        result.CustomMetrics["beast-frenzy-procs"]=state.FrenzyProcs;
        result.CustomMetrics["beast-deadly-aspects-procs"]=raidHaste?.DeadlyAspectsProcs ?? state.DeadlyAspectsProcs;
        result.CustomMetrics["beast-family-special-casts"]=state.FamilySpecialCasts;
        result.CustomMetrics["beast-hawk-summons"]=state.HawkSummons;
        result.CustomMetrics["beast-offtree-trueshot-applications"]=trueshot.Applications;
        return new BeastMasteryHunterSimResponse{
            PetFamily=family.Key,HunterDamage=hunterDamage,PetDamage=petDamage,HawkDamage=hawkDamage,
            DamageDone=combined,Dps=combined/request.DurationSeconds,PetDps=petDamage/request.DurationSeconds,
            PetAutoDamage=petAuto,PetSpecialDamage=petDamage-petAuto,
            PetThreat=boss.ThreatTable.GetThreat(pet?.Key??"missing"),
            HunterThreat=boss.ThreatTable.GetThreat(hunter.Key),
            PetFocus=pet?.Resources["focus"].Current??0m,EndingMana=hunter.Resources["mana"].Current,
            PetActiveSeconds=state.PetActiveSeconds,PetInactiveSeconds=request.DurationSeconds-state.PetActiveSeconds,
            PetDied=pet is not null&&!pet.IsAlive,PetCriticalHits=state.PetCrits,PetMisses=state.PetMisses,
            DamageByAbility=breakdown,CombatItemUses=combatItems.Uses.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase),
            CombatItemDecisionReasons=combatItems.SelectionReasons.ToList(),
            Run=result,OwnerPriority=ownerRotation.Entries.ToList(),
            ModelingNotes=[
                ..HunterOffTreeMeleeActions.UnsupportedTalentNotes(svTalents),
                "CP163 full-actor Hunter + companion + two temporary hawk actors; all share one combat engine.",
                "Family percent modifiers and Forever talent descriptions are sourced from the October 2026 beta.",
                "Pet base weapon damage, focus regeneration, family special damage, hawk swing and threat multipliers remain configurable.",
                "Core Hound is in client family data, but player tameability is unconfirmed.",
                "Pet movement is engagement delay/uptime only, and incoming pet damage is optional scripted testing.",
                "Utility signatures apply simulation auras; full boss CC/defensive AI requires a later encounter model."
            ]
        };
    }

    private static RotationProfile HunterRotation(BeastMasteryHunterSimRequest req,SimulationActorState actor)
    {
        var rotation=new RotationProfile { Name="Forever Beast Mastery",ClassKey="hunter",
            RulesetKey="wow-forever",SimulationType=SimulationType.Dps };
        int n=0;
        void add(bool active,string key,params RotationConditionDefinition[] conditions){
            if(active&&actor.Abilities.ContainsKey(key))rotation.Entries.Add(new RotationEntry{
                Priority=++n,AbilityKey=key,Conditions=conditions.ToList()});
        }
        add(req.UseRevivePet && req.PetEnabled,"revive-pet");
        add(req.UseMendPet && req.PetEnabled,"mend-pet");
        add(req.UseAspectOfTheHawk,"aspect-of-the-hawk",new RotationConditionDefinition {
            ConditionType=RotationConditionTypes.SourceAuraMissing,Key="hunter-aspect-hawk"});
        add(req.UseAspectOfTheBeast && !req.UseAspectOfTheHawk,"aspect-of-the-beast",
            new RotationConditionDefinition {
                ConditionType=RotationConditionTypes.SourceAuraMissing,Key="hunter-aspect-beast"});
        add(req.UseVolley && req.AdditionalTargets>0,"volley");
        // A trained off-tree shot is eligible under the existing owner
        // spellbook's Mana, cooldown, cast and shared-combat rules.
        add(true,"sniper-shot");
        add(true,"scatter-shot");
        // Defensive Deterrence is legal when learned but never forced into
        // the automatic DPS priority without explicit custom selection.
        if(req.CustomPriority?.Contains("deterrence",StringComparer.OrdinalIgnoreCase)==true)
            add(true,"deterrence");
        bool selected(string key)=>req.CustomPriority?.Contains(key,StringComparer.OrdinalIgnoreCase)==true;
        foreach(var key in new[]{"explosive-trap","immolation-trap","frost-trap","freezing-trap"})
            add(selected(key) || (req.UseFireTraps && key==req.FireTrapKind+"-trap") ||
                (req.UseFrostTraps && key==req.FrostTrapKind+"-trap"),key);
        add(selected("mongoose-bite") || req.UseMeleeAuto && req.UseMongooseBite,"mongoose-bite");
        add(selected("wing-clip") || req.UseMeleeAuto && req.UseWingClip,"wing-clip",
            new RotationConditionDefinition {
                ConditionType=RotationConditionTypes.TargetAuraMissing,Key="hunter-wing-clip-slow"
            });
        if(req.UseMeleeAuto)
        {
            add(true,"counterattack");
            add(true,"strider-kick");
        }
        if (!req.UseRaidRotation) add(req.UseRapidFire,"rapid-fire");
        add(req.UseBestialWrath && req.PetEnabled,"bestial-wrath");
        if (req.UseRaidRotation) add(req.UseRapidFire, "rapid-fire");
        add(req.UseIntimidation && req.PetEnabled,"intimidation");
        if (!req.UseRaidRotation)
        {
            add(req.UseSummonHawk,"summon-hawk");
            add(req.UseMultiShot&&req.AdditionalTargets>0,"multi-shot");
        }
        add(req.UseSerpentSting,"serpent-sting",new RotationConditionDefinition{
            ConditionType=RotationConditionTypes.TargetAuraMissing,Key="serpent-sting"});
        if (req.UseRaidRotation) add(req.UseSummonHawk, "summon-hawk");
        add(req.UseArcaneShot,"arcane-shot");
        if (req.UseRaidRotation) add(req.UseMultiShot, "multi-shot");
        add(req.UseAimedShot,"aimed-shot");
        if(req.CustomPriority is null)
            throw new ArgumentException("Beast Mastery owner priority cannot be null.");
        if(req.CustomPriority.Count>0)
        {
            if(req.CustomPriority.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=
                req.CustomPriority.Count)
                throw new ArgumentException("Duplicate Beast Mastery owner priority.");
            var ranked=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            var index=0;
            foreach(var key in req.CustomPriority)
            {
                if(!rotation.Entries.Any(e=>e.AbilityKey==key))
                    throw new ArgumentException($"Unavailable Beast Mastery owner action: {key}");
                ranked[key]=++index;
            }
            foreach(var entry in rotation.Entries)
            {
                var prior=entry.Priority;
                entry.Priority=ranked.TryGetValue(entry.AbilityKey,out var value)
                    ?value:1000+prior;
            }
        }
        return rotation;
    }
    // The turret APL repeats Hawk, Hawk, Arcane. The two spells share one
    // cooldown. Advance only after the chosen step has actually been cast.
    private sealed class BeastRaidPriority(RotationProfile rotation, SimulationActorState hunter)
        : ICombatEventProcessor
    {
        private readonly RotationEntry? _hawk = rotation.Entries.Find(e => e.AbilityKey == "summon-hawk");
        private readonly RotationEntry? _arcane = rotation.Entries.Find(e => e.AbilityKey == "arcane-shot");
        private int _step;

        public void Process(SimulationContext context, CombatEvent ev)
        {
            if (ev.SourceActorKey != hunter.Key) return;
            if (ev.Type == CombatEventType.AbilityCastCompleted && ev.AbilityKey is "summon-hawk" or "arcane-shot")
            {
                _step = (_step + 1) % 3;
                // The next step can be a different spell. Wake on the shared
                // timer even when that spell's personal cooldown is ready.
                var shot = hunter.Abilities[ev.AbilityKey].Definition;
                var ready = hunter.GetSharedCooldownReadyAt(shot.SharedCooldownGroupKey, ev.TimeSeconds);
                if (ready > ev.TimeSeconds && ready < context.Options.DurationSeconds)
                    context.ScheduleEvent(new CombatEvent
                    {
                        TimeSeconds = ready, Type = CombatEventType.RotationDecision,
                        SourceActorKey = hunter.Key, TargetActorKey = "target",
                        IsInternal = true, EffectKey = "hunter-arcane-hawk-ready"
                    });
            }
            if (ev.Type != CombatEventType.RotationDecision) return;
            if (_hawk is not null && _arcane is not null)
            {
                _hawk.IsEnabled = _step != 2;
                _arcane.IsEnabled = _step == 2;
            }
            foreach (var entry in rotation.Entries)
                if (entry.AbilityKey is "bestial-wrath" or "rapid-fire")
                    entry.IsEnabled = hunter.IsGlobalCooldownReady(context.CurrentTimeSeconds);
        }
    }

    private sealed class CompanionThreat : IThreatGenerationResolver
    {
        public IReadOnlyList<ThreatGenerationContribution> Resolve(SimulationContext context, CombatEvent ev)
        {
            if(ev.Type!=CombatEventType.Damage || ev.Amount is not >0m || ev.SourceActorKey is null ||
               ev.TargetActorKey is null ||
               context.GetActor(ev.SourceActorKey)?.TeamKey!="raid" ||
               context.GetActor(ev.TargetActorKey)?.TeamKey!="enemy") return [];
            return [new ThreatGenerationContribution {
                ThreatOwnerActorKey=ev.TargetActorKey,ThreatSourceActorKey=ev.SourceActorKey,
                Amount=ev.Amount.Value
            }];
        }
    }
    private sealed class BeastRolls(BeastMasteryHunterSimRequest req,BeastState state,
        ForeverMarksmanshipHunterTalents mmTalents,ForeverSurvivalHunterTalents svTalents) : ICombatRollResolver
    {
        public CombatRollResult Resolve(SimulationContext ctx,SimulationActorState source,
            SimulationActorState target,AbilityDefinition ability,AbilityEffectDefinition effect) =>
            Resolve(ctx,source,target,ability,effect,CombatEffectDeliveryType.Direct);
        public CombatRollResult Resolve(SimulationContext ctx,SimulationActorState source,
            SimulationActorState target,AbilityDefinition ability,AbilityEffectDefinition effect,
            CombatEffectDeliveryType deliveryType)
        {
            var pet=source.Key=="hunter-pet";
            if (pet && req.UseRaidRotation)
                return HunterCompanionComposition.Resolve(ctx, source, target, effect, req.Tuning, req.Talents.Rank("ferocity"));
            if(pet)HunterCompanionComposition.RefreshOwnerStats(ctx,source,req.Tuning);
            var hawk=source.Key.StartsWith("hawk-",StringComparison.Ordinal);
            var owner=ctx.GetActor("hunter");
            var inherited=owner?.Stats.Get("ranged-hit-bonus-percent") ??
                req.Tuning.HunterRangedHitBonusPercent;
            var spell=string.Equals(effect.ResolutionType,CombatResolutionTypes.Spell,
                StringComparison.OrdinalIgnoreCase);
            var hit=pet||hawk
                ? req.Tuning.PetHitPercent ??
                    ForeverCompanionHitInheritance.FinalHit(
                        spell
                            ? ForeverCompanionHitInheritance.SpellBaseHit(source.Level,target.Level)
                            : ForeverCompanionHitInheritance.CreatureMeleeBaseHit(source.Level,target.Level),
                        spell
                            ? ForeverCompanionHitInheritance.HunterSpellBonus(inherited)
                            : ForeverCompanionHitInheritance.HunterMeleeBonus(inherited))
                : Math.Clamp(req.Tuning.HunterHitPercent+svTalents.Rank("surefooted")+
                    source.Stats.Get("hit-chance-percent")+
                    HunterSurvivalEffectProcessor.TrapHitBonus(ability.Key,svTalents),0m,100m);
            if (req.UseRaidRotation && (hawk || ability.Key == "summon-hawk"))
            {
                var ranged = owner!.Stats.Get("ranged-critical-chance-percent");
                if (ability.Key == "summon-hawk")
                    return (decimal)ctx.Random.NextDouble() * 100m < ranged
                        ? CombatRollResult.Critical(2m) : CombatRollResult.Hit();
                var inheritedCrit = Math.Max(ranged, owner.Stats.Get("melee-critical-chance-percent"));
                return HunterCompanionComposition.RaidSwingResult(ctx,
                    inheritedCrit + 2m * req.Talents.Rank("ferocity"), 100m - hit,
                    Math.Max(0m, req.Tuning.PetAvoidancePercent - req.Tuning.HunterExpertisePercent));
            }
            if(effect.CanMiss && (decimal)ctx.Random.NextDouble()*100m >= hit)
                return CombatRollResult.Miss();
            // Expertise reduces physical dodge/parry only, not a spell miss.
            var dodge=Math.Max(0m,req.Tuning.PetAvoidancePercent-
                (owner?.Stats.Get(ForeverCombatStatKeys.DodgeReductionPercent) ?? 0m));
            var parry=Math.Max(0m,req.Tuning.PetAvoidancePercent-
                (owner?.Stats.Get(ForeverCombatStatKeys.ParryReductionPercent) ?? 0m));
            if(pet && effect.CanBeDodged && (decimal)ctx.Random.NextDouble()*100m < dodge)
                return CombatRollResult.Dodge();
            if(pet && !req.Tuning.PetAttacksFromBehind && effect.CanBeParried && (decimal)ctx.Random.NextDouble()*100m < parry)
                return CombatRollResult.Parry();
            var ownerRangedCrit=owner?.Stats.Get("ranged-critical-chance-percent") ??
                req.Tuning.HunterCriticalPercent+req.Talents.Rank("lethal-attacks");
            var ownerMeleeCrit=owner?.Stats.Get("melee-critical-chance-percent") ??
                req.Tuning.HunterMeleeCriticalPercent;
            var meleeAbility=source.Key=="hunter" && HunterOffTreeMeleeActions.IsMeleeAbility(ability.Key);
            var crit=HunterOffTreeMeleeActions.IsMeleeAttack(ability.Key)?ownerMeleeCrit:ownerRangedCrit;
            if(meleeAbility)crit+=2m*svTalents.Rank("savage-strikes");
            if(pet||hawk)crit=Math.Max(ownerRangedCrit,
                ownerMeleeCrit)+req.Tuning.PetCriticalBonusPercent+
                2m*req.Talents.Rank("ferocity");
            if(pet&&state.IntimidationArmed)crit+=100m;
            if(effect.CanCrit&&(decimal)ctx.Random.NextDouble()*100m<crit)
            {
                // Owner ranged critical damage inherits learned Mortal Shots;
                // pet and summoned Hawk criticals must not receive it.
                var ranged=source.Key=="hunter" &&
                    ability.Key is ("ranged-auto" or "auto-shot" or "aimed-shot" or
                        "multi-shot" or "arcane-shot" or "serpent-sting" or
                        "sniper-shot" or "scatter-shot" or "volley");
                return CombatRollResult.Critical(2m+
                    (ranged?.06m*mmTalents.Rank("mortal-shots"):0m)+
                    (meleeAbility?.06m*svTalents.Rank("predators-edge"):0m));
            }
            return pet && effect.Key == "pet-melee-impact"
                ? HunterCompanionComposition.PetSwingResult(ctx, target.Level - source.Level)
                : CombatRollResult.Hit();
        }
    }
    private sealed class BeastMitigation(ForeverBeastMasteryHunterTuning t,BeastState state,
        ForeverMarksmanshipHunterTalents mmTalents) : IDamageMitigationResolver
    {
        public DamageMitigationResult Resolve(SimulationContext ctx,SimulationActorState source,
            SimulationActorState target,AbilityDefinition ability,AbilityEffectDefinition effect,decimal rawAmount)
        {
            if(ability.Key=="lacerating-strikes")
                return DamageMitigationResult.Unmitigated(rawAmount);
            rawAmount*=state.DamageMultiplier(source.Key,ctx.CurrentTimeSeconds,ability.Key);
            if (source.Key == "hunter-pet")
                rawAmount *= HunterCompanionComposition.PetDamageFactor(ability.Key);
            if(source.Key=="hunter" && effect.SchoolKey=="physical" &&
               ability.Key is ("auto-shot" or "aimed-shot" or "multi-shot" or
                   "sniper-shot" or "scatter-shot"))
                rawAmount*=1m+.01m*mmTalents.Rank("ranged-weapon-specialization");
            if(source.Key=="hunter" && ability.Key is
                ("aimed-shot" or "multi-shot" or "volley"))
                rawAmount*=1m+.05m*mmTalents.Rank("barrage");
            if(effect.MitigationType!=DamageMitigationTypes.Armor)
                return DamageMitigationResult.Unmitigated(rawAmount);
            var effectiveArmor=Math.Max(0m,t.TargetArmor+target.Stats.Get("armor"));
            var reduction=ForeverArmorMitigationMath.ClampArmorReductionFraction(
                effectiveArmor/(effectiveArmor+400m+85m*Math.Max(1,source.Level)));
            return new DamageMitigationResult{RawAmount=rawAmount,FinalAmount=rawAmount*(1m-reduction),
                MitigatedAmount=rawAmount*reduction,ReductionPercent=reduction*100m,
                DefenseValue=effectiveArmor};
        }
    }

    private sealed class BeastState(
        BeastMasteryHunterSimRequest req,SimulationContext ctx,SimulationActorState hunter,
        SimulationActorState? pet,List<SimulationActorState> hawks,SimulationActorState boss,
        ForeverHunterPetFamily family,AuraManager aura,
        ForeverBeastMasteryHunterTalents talents,ForeverBeastMasteryHunterTuning t,
        int trackingRank,ForeverMarksmanshipHunterTalents mmTalents) : ICombatEventProcessor
    {
        private AutoAttackProcessor? _auto;
        private AbilityExecutor? _executor;
        private AutoAttackDefinition? _petAuto;
        private AutoAttackDefinition? _hawkAuto;
        private decimal _petEngagedAt=-1m,_petDisengagedAt,_totalPetUptime;
        private decimal _wrathUntil,_frenzyUntil,_rapidUntil,_deadlyUntil,_wolfHowlUntil,_foxHasteUntil,_intimidationUntil;
        private bool _wolfHowlApplied;
        // Passive Focus regeneration can be advanced by ability eligibility
        // checks before our one-second sampler runs. Reconcile the actual
        // resource balance with recorded spending instead of relying on
        // AdvanceTo()'s delta alone.
        private decimal _focusLastSample=100m,_focusSpentSinceSample;
        private readonly Dictionary<string,decimal> _hawkExpires=new(StringComparer.Ordinal);
        public int FrenzyProcs {get;private set;}
        public int DeadlyAspectsProcs {get;private set;}

        public int FamilySpecialCasts {get;private set;}
        public int HawkSummons {get;private set;}
        public int PetCrits {get;private set;}
        public int PetMisses {get;private set;}
        public bool IntimidationArmed {get;private set;}
        public decimal PetActiveSeconds => _totalPetUptime+(_petEngagedAt<0m?0m:
            Math.Max(0m,req.DurationSeconds-_petEngagedAt));
        public void AttachAuto(AutoAttackProcessor auto)=>_auto=auto;
        public void AttachExecutor(AbilityExecutor executor)=>_executor=executor;
        public void AttachPetAuto(AutoAttackDefinition attack)=>_petAuto=attack;
        public void AttachHawkAuto(AutoAttackDefinition attack)=>_hawkAuto=attack;
        public void Schedule(SimulationContext context,decimal at,string effect,string? who=null)
        {
            if(at>=req.DurationSeconds || at<0m)return;
            context.ScheduleEvent(new CombatEvent{TimeSeconds=at,Type=CombatEventType.RotationDecision,
                SourceActorKey=who??hunter.Key,TargetActorKey=boss.Key,EffectKey=effect,IsInternal=true});
        }
        private void Buff(SimulationActorState who,string key,decimal duration)
        {
            aura.ApplyAura(ctx,who,new AuraDefinition {Key=key,Name=key,DurationSeconds=duration},
                hunter.Key,key,"pet-talent");
        }
        public decimal DamageMultiplier(string sourceKey,decimal now, string abilityKey)
        {
            var activePet=pet is not null && pet.IsAlive && _petEngagedAt>=0m &&
                (_petDisengagedAt==0m || now<_petDisengagedAt);
            if (req.UseRaidRotation && pet is { IsAlive: true } && _petDisengagedAt == 0m)
                activePet = true;
            var focused=activePet?1m+.01m*talents.Rank("focused-fire"):1m;
            if(sourceKey==hunter.Key)
                return focused*(req.TargetIsTracked?1m+.01m*trackingRank:1m)*
                    (!activePet && mmTalents.Rank("lone-wolf")>0?1.15m:1m);
            var petOrHawk=sourceKey==pet?.Key || sourceKey.StartsWith("hawk-",StringComparison.Ordinal);
            if(!petOrHawk)return 1m;
            var value=focused*(1m+.03m*talents.Rank("unleashed-fury"));
            if(sourceKey==pet?.Key)value*=1m+family.DamageModifier;
            if(pet is not null && sourceKey==pet.Key &&
               pet.ActiveAuras.Any(x=>x.Definition.Key=="pet-prowl-buff"&&x.IsActiveAt(now)))
                value*=1.50m; // Max-rank Prowl: +50% to the first strike only.
            if(sourceKey==pet?.Key && now<_wrathUntil)value*=1.5m;
            return value;
        }
        private void ApplyHaste(SimulationActorState who,decimal added)
        {
            if(_auto is null)return;
            var old=who.Stats.Get("haste-percent");
            var value=Math.Max(0m,old+added);
            who.Stats.Set("haste-percent",value);
            _auto.RescheduleForHasteChange(ctx,who.Key,old,value);
        }
        private decimal _diveDamage;
        private void SummonHawk(decimal now)
        {
            if(_auto is null || _hawkAuto is null || hawks.Count==0)return;
            // Two independent actors; a third call refreshes the oldest active hawk.
            var selected=hawks.OrderBy(x=>_hawkExpires.GetValueOrDefault(x.Key)).First();
            _auto.Stop(ctx,selected.Key,"hawk-auto");
            _hawkExpires[selected.Key]=now+18m;
            HawkSummons++;
            // The first swoop is a separate immediate strike. The summoned hawk
            // then attacks independently for the full 18-second duration.
            if(_executor is not null){
                var dive = req.UseRaidRotation ? _diveDamage : 108m + .05m * t.RangedAttackPower;
                if (req.UseRaidRotation)
                {
                    var mark = boss.ActiveAuras.Any(a => a.Definition.Key == "hunters-mark" && a.IsActiveAt(now));
                    var power = hunter.Stats.Get("attack-power") - (mark ? 90m : 0m);
                    selected.Stats.Set("attack-power", .8m * (power + req.HawkWeaponAttackPower));
                }
                _executor.ExecuteBackgroundDirectDamage(ctx,req.UseRaidRotation ? hunter : selected,boss,"summon-hawk",
                    "summon-hawk",new AbilityEffectDefinition {
                    Key="hawk-dive-impact",EffectType=AbilityEffectTypes.DirectDamage,
                    TargetType=AbilityTargetTypes.Enemy,SchoolKey="physical",
                    MitigationType=DamageMitigationTypes.Armor,
                    ResolutionType=CombatResolutionTypes.Melee,CanMiss=true,CanCrit=true,
                    MinimumValue=dive,MaximumValue=dive
                });
            }
            Buff(selected,"hawk-engaged",18m);
            _auto.Start(ctx,selected.Key,boss.Key,_hawkAuto,0m);
            Schedule(ctx,now+18m,"hawk-expire",selected.Key);
        }
        public void Process(SimulationContext context,CombatEvent ev)
        {
            var now=ev.TimeSeconds;
            if(pet is not null && ev.Type==CombatEventType.ResourceChanged &&
                ev.SourceActorKey==pet.Key && ev.ResourceKey=="focus" && ev.Amount is < 0m)
                _focusSpentSinceSample-=ev.Amount.Value;
            if(ev.Type==CombatEventType.AbilityCastCompleted && ev.SourceActorKey==hunter.Key){
                if (ev.AbilityKey == "summon-hawk")
                {
                    if (req.UseRaidRotation)
                    {
                        // WoWSims 1293527 logs 160.2 base with 1355 effective RAP.
                        _diveDamage = 106m + .04m * hunter.Stats.Get("attack-power");
                        Schedule(ctx, now + Math.Max(1m, req.ProjectileDistanceYards / 35m), "hawk-arrive");
                    }
                    else SummonHawk(now);
                }
                if(ev.AbilityKey=="bestial-wrath" && pet is not null && pet.IsAlive && _petEngagedAt>=0m){
                    _wrathUntil=now+18m;Buff(pet,"bestial-wrath",18m);
                }
                if(ev.AbilityKey=="intimidation" && pet is not null && pet.IsAlive){
                    IntimidationArmed=true;
                    var duration = req.UseRaidRotation ? 15m : 10m;
                    _intimidationUntil=now+duration;
                    Buff(pet,"intimidation-next-hit",duration);
                    Schedule(ctx,_intimidationUntil,"intimidation-expire");
                }
                if(ev.AbilityKey=="mend-pet" && pet is not null && pet.IsAlive){
                    aura.RemoveAuras(ctx,hunter,"pet-needs-mend",hunter.Key,"mend-started");
                    for(int i=1;i<=5;i++)Schedule(ctx,now+i*3m,"pet-mend-tick");
                }
                if(ev.AbilityKey=="revive-pet" && pet is not null && !pet.IsAlive){
                    aura.RemoveAuras(ctx,hunter,"pet-needs-revive",hunter.Key,"revived");
                    var health=.40m+.15m*talents.Rank("improved-revive-pet");
                    pet.InitializeHealth(pet.MaximumHealth,pet.MaximumHealth*health);
                    pet.Resources["focus"].SetCurrent(100m);
                    _petDisengagedAt=0m;
                    var reengageAt=now+.5m;
                    Schedule(ctx,reengageAt,"pet-engage");
                    // A pet death terminates the previous incoming-hit chain.
                    // Restart it when a revived companion resumes combat so
                    // repeated deaths/healing remain represented by the same
                    // fixed scripted encounter rather than granting immortality.
                    if(req.PetIncomingHitDamage>0m)
                        Schedule(ctx,reengageAt+req.PetIncomingHitEverySeconds,
                            "pet-incoming-hit");
                }
            }
            if(!req.UseRaidRotation && ev.Type==CombatEventType.AuraApplied && ev.AbilityKey=="rapid-fire" &&
                ev.SourceActorKey==hunter.Key && ev.TargetActorKey==hunter.Key){
                _rapidUntil=now+15m;ApplyHaste(hunter,40m);
                Schedule(ctx,now+15m,"rapid-expire");
            }
            if(!req.UseRaidRotation && ev.Type==CombatEventType.Damage && ev.SourceActorKey==hunter.Key &&
                ev.Amount is >0m && talents.Rank("deadly-aspects")>0 &&
                (ev.AbilityKey=="auto-shot" && hunter.ActiveAuras.Any(a=>
                    a.Definition.Key=="hunter-aspect-hawk" && a.IsActiveAt(now)) ||
                 ev.AbilityKey=="melee-auto" && hunter.ActiveAuras.Any(a=>
                    a.Definition.Key=="hunter-aspect-beast" && a.IsActiveAt(now))) &&
                now>=_deadlyUntil &&
                (decimal)ctx.Random.NextDouble()*100m <
                    DeadlyAspectsChancePercent(talents.Rank("deadly-aspects"))){
                _deadlyUntil=now+12m;ApplyHaste(hunter,30m);
                DeadlyAspectsProcs++;
                Buff(hunter,"deadly-aspects",12m);
                Schedule(ctx,now+12m,"deadly-expire");
            }
            if(pet is not null && ev.Type==CombatEventType.Damage && ev.SourceActorKey==pet.Key &&
                (ev.AbilityKey=="pet-melee" || ev.AbilityKey?.StartsWith("pet-",StringComparison.Ordinal)==true)){
                // The first outgoing attack (including a miss) breaks Prowl.
                // Resolve damage first so the hit can receive the stealth bonus.
                if(pet.ActiveAuras.Any(x=>x.Definition.Key=="pet-prowl-buff"&&x.IsActiveAt(now)))
                    aura.RemoveAuras(ctx,pet,"pet-prowl-buff",hunter.Key,"first attack broke Prowl");
                if(ev.ResultKey is "miss" or "dodge" or "parry")PetMisses++;
                if(ev.IsCritical && ev.Amount>0m){
                    PetCrits++;
                    if(talents.Rank("frenzy")>0 &&
                       (decimal)ctx.Random.NextDouble() <.20m*talents.Rank("frenzy")){
                        if(!req.UseRaidRotation && now>=_frenzyUntil)ApplyHaste(pet,30m);
                        _frenzyUntil=now+8m;FrenzyProcs++;
                        Buff(pet,"pet-frenzy",8m);
                        Schedule(ctx,now+8m,"frenzy-expire");
                    }
                }
                if(IntimidationArmed && now<_intimidationUntil && ev.Amount>0m){
                    _intimidationUntil=0m;
                    aura.RemoveAuras(ctx,pet,"intimidation-next-hit",hunter.Key,"consumed");
                    IntimidationArmed=false;
                    Buff(boss,"hunter-intimidation-stun",3m);
                    ThreatManipulator.Apply(ctx,boss,pet,
                        ThreatManipulationOperationTypes.Add,ev.Amount.Value);
                    // The shared ThreatManager already reports ordinary damage
                    // threat. Intimidation adds another, separate contribution;
                    // emit it so timelines and exported threat totals reconcile
                    // without changing the actual threat table or bonus amount.
                    ctx.EmitEvent(new CombatEvent {
                        TimeSeconds=now,Type=CombatEventType.ThreatChanged,
                        SourceActorKey=pet.Key,TargetActorKey=boss.Key,
                        AbilityKey="intimidation",Amount=ev.Amount.Value,
                        Description="Intimidation bonus pet threat (in addition to damage threat)."
                    });
                }
            }
            if(ev.Type==CombatEventType.AbilityCastCompleted && pet is not null && ev.SourceActorKey==pet.Key &&
                ev.AbilityKey=="pet-"+family.SpecialAbility){
                FamilySpecialCasts++;
                var special=family.SpecialAbility;
                if(special=="furious-howl"){
                    // This solo encounter models the wolf's own melee AP gain.
                    // The Hunter fires from ranged position (>15 yards), so
                    // an unsupported party-wide aura must not boost ranged DPS.
                    if(!_wolfHowlApplied){
                        pet.Stats.Set("attack-power",pet.Stats.Get("attack-power")+
                            t.WolfHowlMeleeAttackPowerBonus);
                        _wolfHowlApplied=true;
                    }
                    _wolfHowlUntil=now+60m;
                    Buff(pet,"wolf-furious-howl",60m);
                    Schedule(ctx,now+60m,"wolf-howl-expire");
                }
                if(special=="tricksters-dance"){
                    // A refreshed dance extends one haste effect; it must not stack
                    // another 30% or be removed by the original expiry event.
                    if(now>=_foxHasteUntil)ApplyHaste(pet,30m);
                    _foxHasteUntil=now+12m;
                    Schedule(ctx,_foxHasteUntil,"fox-haste-expire");
                }
                if(special is "scorpid-poison" or "savage-rend" or "tendon-rip" or "dismember" or
                    "pinch" or "web" or "sonic-blast" or "demoralizing-screech" or "dust-cloud" or
                    "mine" or "charge")
                    Buff(boss,"pet-"+special+"-debuff",special=="dismember"?6m:5m);
                if(special is "shell-shield" or "prowl" or "tricksters-dance")
                    Buff(pet,"pet-"+special+"-buff",
                        special=="prowl"?req.DurationSeconds: special=="tricksters-dance"?12m:8m);
            }
            if(ev.Type!=CombatEventType.RotationDecision || !ev.IsInternal ||
                ev.EffectKey is null)return;
            switch(ev.EffectKey){
                case "pet-engage":
                    if(pet is null||!pet.IsAlive||_petEngagedAt>=0m)return;
                    _petDisengagedAt=0m;
                    _petEngagedAt=now;Buff(pet,"pet-engaged",req.DurationSeconds-now);
                    Buff(hunter,"hunter-pet-active",req.DurationSeconds-now);
                    if(_auto is not null && _petAuto is not null)
                        _auto.Start(ctx,pet.Key,boss.Key,_petAuto,0m);
                    break;
                case "pet-disengage":
                    if(pet is null||_petDisengagedAt>0m)return;
                    IntimidationArmed=false;
                    _intimidationUntil=0m;
                    aura.RemoveAuras(ctx,pet,"intimidation-next-hit",hunter.Key,"pet-inactive");
                    if(!req.UseRaidRotation && _frenzyUntil>now)ApplyHaste(pet,-30m);
                    if(_foxHasteUntil>now)ApplyHaste(pet,-30m);
                    _frenzyUntil=0m;
                    _foxHasteUntil=0m;
                    _wrathUntil=0m;
                    aura.RemoveAuras(ctx,pet,"pet-frenzy",hunter.Key,"pet-inactive");
                    aura.RemoveAuras(ctx,pet,"pet-tricksters-dance-buff",hunter.Key,"pet-inactive");
                    aura.RemoveAuras(ctx,pet,"bestial-wrath",hunter.Key,"pet-inactive");
                    _petDisengagedAt=now;
                    if(_petEngagedAt>=0m)_totalPetUptime+=now-_petEngagedAt;
                    _petEngagedAt=-1m;
                    aura.RemoveAuras(ctx,pet,"pet-engaged",hunter.Key,"pet-inactive");
                    aura.RemoveAuras(ctx,hunter,"hunter-pet-active",hunter.Key,"pet-inactive");
                    _auto?.Stop(ctx,pet.Key,"pet-melee");
                    break;
                case "pet-mend-tick":
                    if(pet is not null && pet.IsAlive){
                        var heal=pet.Heal(pet.MaximumHealth*.035m);
                        if(heal>0m){
                            ctx.EmitEvent(new CombatEvent {
                                TimeSeconds=now,Type=CombatEventType.Healing,
                                SourceActorKey=hunter.Key,TargetActorKey=pet.Key,
                                AbilityKey="mend-pet",Amount=heal
                            });
                            var mendRank=talents.Rank("improved-mend-pet");
                            if(mendRank>0 && HunterMendPetDispel.HasEligibleDebuff(ctx,pet))
                                HunterMendPetDispel.TryCleanse(ctx,pet,aura,
                                    mendRank,(decimal)ctx.Random.NextDouble());
                        }
                    }
                    break;
                case "pet-focus-report":
                    if(pet is not null && pet.IsAlive){
                        pet.Resources["focus"].AdvanceTo(now);
                        var current=pet.Resources["focus"].Current;
                        var gain=Math.Max(0m,current-_focusLastSample+_focusSpentSinceSample);
                        _focusLastSample=current;
                        _focusSpentSinceSample=0m;
                        if(gain>0m)ctx.EmitEvent(new CombatEvent {
                            TimeSeconds=now,Type=CombatEventType.ResourceChanged,
                            SourceActorKey=pet.Key,TargetActorKey=pet.Key,
                            AbilityKey="pet-focus-regeneration",ResourceKey="focus",Amount=gain,
                            ResourceTotalAfter=current
                        });
                    }
                    Schedule(ctx,now+1m,"pet-focus-report");
                    break;
                case "spirit-bond-tick":
                    if(pet is not null && pet.IsAlive && _petEngagedAt>=0m && _petDisengagedAt==0m){
                        var healedHunter=hunter.Heal(hunter.MaximumHealth*.01m);
                        var healedPet=pet.Heal(pet.MaximumHealth*.01m);
                        if(healedHunter>0m) ctx.EmitEvent(new CombatEvent {
                            TimeSeconds=now,Type=CombatEventType.Healing,SourceActorKey=hunter.Key,
                            TargetActorKey=hunter.Key,AbilityKey="spirit-bond",Amount=healedHunter
                        });
                        if(healedPet>0m) ctx.EmitEvent(new CombatEvent {
                            TimeSeconds=now,Type=CombatEventType.Healing,SourceActorKey=hunter.Key,
                            TargetActorKey=pet.Key,AbilityKey="spirit-bond",Amount=healedPet
                        });
                    }
                    Schedule(ctx,now+(talents.Rank("spirit-bond")==2?5m:10m),"spirit-bond-tick");
                    break;
                case "pet-incoming-hit":
                    if(pet is null||!pet.IsAlive || _petDisengagedAt>0m)return;
                    var armor=pet.Stats.Get("armor");
                    var reduction=armor/(armor+400m+85m*63m);
                    var damage=req.PetIncomingHitDamage*(1m-reduction);
                    if(req.UseAspectOfTheMonkey){
                        var bonus=(8m+2m*talents.Rank("improved-aspect-of-the-monkey"))*.5m;
                        if((decimal)ctx.Random.NextDouble()*100m<bonus){
                            Schedule(ctx,now+req.PetIncomingHitEverySeconds,"pet-incoming-hit");
                            break;
                        }
                    }
                    if(pet.ActiveAuras.Any(x=>x.Definition.Key=="pet-tricksters-dance-buff"&&x.IsActiveAt(now)) &&
                       (decimal)ctx.Random.NextDouble()<.50m){
                        Schedule(ctx,now+req.PetIncomingHitEverySeconds,"pet-incoming-hit");
                        break;
                    }
                    if(boss.ActiveAuras.Any(x=>x.Definition.Key=="pet-demoralizing-screech-debuff"&&x.IsActiveAt(now)))
                        damage*=.85m;
                    if(pet.ActiveAuras.Any(x=>x.Definition.Key=="pet-shell-shield-buff"&&x.IsActiveAt(now)))
                        damage*=.50m;
                    if((decimal)ctx.Random.NextDouble()*100m>=t.PetAvoidancePercent){
                        var applied=pet.TakeDamage(damage);
                        if(applied>0m)ctx.EmitEvent(new CombatEvent{
                            TimeSeconds=now,Type=CombatEventType.Damage,
                            SourceActorKey=boss.Key,TargetActorKey=pet.Key,
                            AbilityKey="scripted-pet-incoming-hit",Amount=applied,
                            SchoolKey="physical",ResultKey="hit",
                            Description=$"{pet.Name} took {applied:F2} scripted incoming damage."
                        });
                    }
                    if(pet.IsAlive && req.UseMendPet &&
                        pet.CurrentHealth <pet.MaximumHealth*.55m &&
                        !hunter.ActiveAuras.Any(x=>x.Definition.Key=="pet-needs-mend"&&x.IsActiveAt(now)))
                        Buff(hunter,"pet-needs-mend",30m);
                    if(!pet.IsAlive){
                        if(_petEngagedAt>=0m)_totalPetUptime+=now-_petEngagedAt;
                        _petEngagedAt=-1m;
                        _petDisengagedAt=now;
                        if(req.UseRevivePet)Buff(hunter,"pet-needs-revive",30m);
                        _auto?.Stop(ctx,pet.Key,"pet-melee");
                        // A revived actor is the same pet instance. Explicitly end
                        // transient pet-only haste and wrath on death so neither
                        // stale events nor the next life inherit their bonuses.
                        if(_frenzyUntil>now){
                            ApplyHaste(pet,-30m);
                            _frenzyUntil=0m;
                        }
                        if(_foxHasteUntil>now){
                            ApplyHaste(pet,-30m);
                            _foxHasteUntil=0m;
                        }
                        _wrathUntil=0m;
                        IntimidationArmed=false;
                        _intimidationUntil=0m;
                        aura.RemoveAuras(ctx,pet,"intimidation-next-hit",hunter.Key,"pet-death");
                        aura.RemoveAuras(ctx,pet,"pet-frenzy",hunter.Key,"pet-death");
                        aura.RemoveAuras(ctx,pet,"pet-tricksters-dance-buff",hunter.Key,"pet-death");
                        aura.RemoveAuras(ctx,pet,"bestial-wrath",hunter.Key,"pet-death");
                        aura.RemoveAuras(ctx,pet,"pet-engaged",hunter.Key,"pet-death");
                        aura.RemoveAuras(ctx,hunter,"hunter-pet-active",hunter.Key,"pet-death");
                        ctx.EmitEvent(new CombatEvent{TimeSeconds=now,Type=CombatEventType.ActorDied,
                            SourceActorKey=boss.Key,TargetActorKey=pet.Key,
                            Description=$"{pet.Name} died from scripted incoming damage."});
                    }else Schedule(ctx,now+req.PetIncomingHitEverySeconds,"pet-incoming-hit");
                    break;
                case "intimidation-expire":
                    if(_intimidationUntil>0m && now>=_intimidationUntil){
                        IntimidationArmed=false;
                        _intimidationUntil=0m;
                        if(pet is not null)
                            aura.RemoveAuras(ctx,pet,"intimidation-next-hit",hunter.Key,"expired");
                    }
                    break;
                case "rapid-expire":if(now>=_rapidUntil)ApplyHaste(hunter,-40m);break;
                case "deadly-expire":if(now>=_deadlyUntil)ApplyHaste(hunter,-30m);break;
                case "frenzy-expire":
                    if(pet is not null && _frenzyUntil>0m && now>=_frenzyUntil){
                        if (!req.UseRaidRotation) ApplyHaste(pet,-30m);
                        _frenzyUntil=0m;
                    }
                    break;
                case "fox-haste-expire":
                    if(pet is not null && _foxHasteUntil>0m && now>=_foxHasteUntil){
                        ApplyHaste(pet,-30m);
                        _foxHasteUntil=0m;
                    }
                    break;
                case "wolf-howl-expire":
                    if(pet is not null && _wolfHowlApplied && now>=_wolfHowlUntil){
                        pet.Stats.Set("attack-power",Math.Max(0m,
                            pet.Stats.Get("attack-power")-t.WolfHowlMeleeAttackPowerBonus));
                        _wolfHowlApplied=false;
                    }
                    break;
                case "hawk-arrive":
                    SummonHawk(now);
                    break;
                case "hawk-expire":
                    var hawk=hawks.FirstOrDefault(x=>x.Key==ev.SourceActorKey);
                    if(hawk is not null && _hawkExpires.GetValueOrDefault(hawk.Key)<=now)
                        _auto?.Stop(ctx,hawk.Key,"hawk-auto");
                    break;
            }
        }
    }
}
