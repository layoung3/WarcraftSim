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
/// CP157: first Hunter specialization. Fixed-position, no-pet Marksmanship uses
/// the shared ability, auto-attack, aura, GCD, cooldown and summary engines.
/// </summary>
public sealed class MarksmanshipHunterSimRunner
{
    public MarksmanshipHunterSimResponse Run(MarksmanshipHunterSimRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.UseRaidRotation) HunterRaidBuilds.Validate(request);
        // The cross-tree normalizer moves ranked keys between typed tree owners.
        // Work on a request copy: callers must be able to replay the identical
        // build with the same seed without losing selected off-tree ranks.
        request=System.Text.Json.JsonSerializer.Deserialize<MarksmanshipHunterSimRequest>(
            System.Text.Json.JsonSerializer.Serialize(request))!;
        request=ForeverExternalHunterStatAdapter.Apply(
            ForeverEquipmentStatBridge.Resolve(
                ForeverLevel60HunterObservationAdapter.Apply(request)));
        if (request.Talents is null || request.Tuning is null ||
            request.DurationSeconds is <= 0m or > 1200m ||
            request.TargetMaximumHealth <= 0m || request.AdditionalTargets is < 0 or > 8 ||
            request.AdditionalTargetMaximumHealth is <= 0m ||
            request.PetTuning is null || request.PetTalents is null ||
            request.PetAbilityPriority is null ||
            request.PetEngagementDelaySeconds < 0m ||
            request.PetIncomingHitDamage < 0m ||
            request.PetIncomingHitEverySeconds <= 0m ||
            request.TrapTriggerDelaySeconds < 0m || request.TrapAttackPowerCoefficient < 0m ||
            request.FireTrapKind is not ("explosive" or "immolation") ||
            request.FrostTrapKind is not ("frost" or "freezing") ||
            request.ScriptedParryEverySeconds is <=0m)
            throw new ArgumentException("Invalid level-60 Marksmanship pet encounter configuration.");
        // F3D4: a starting Marksmanship preset may include legally learned
        // Beast Mastery and the supported Survival Improved Tracking passive.
        // Transfer modeled ranks into the existing pet/Survival handlers.
        // Never copy aggregate tree point totals into executable ranks.
        request.SurvivalTalents ??= new ForeverSurvivalHunterTalents();
        var beastKeys=ForeverBeastMasteryHunterTalents.SupportedTalentMetadata
            .Where(x=>x.Tree=="beast-mastery")
            .Select(x=>x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach(var key in request.Talents.Ranks.Keys
            .Where(beastKeys.Contains).ToArray())
        {
            var rank=request.Talents.Ranks[key];
            if(request.PetTalents.Ranks.TryGetValue(key,out var existing) && existing!=rank)
                throw new ArgumentException($"Conflicting Beast Mastery rank: {key}.");
            request.PetTalents.Ranks[key]=rank;
            request.Talents.Ranks.Remove(key);
        }
        var survivalKeys=ForeverSurvivalHunterTalents.SupportedTalentMetadata
            .Select(x=>x.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach(var key in request.Talents.Ranks.Keys
            .Where(survivalKeys.Contains).ToArray())
        {
            var rank=request.Talents.Ranks[key];
            if(request.SurvivalTalents.Ranks.TryGetValue(key,out var existing) && existing!=rank)
                throw new ArgumentException("Conflicting Survival rank: "+key);
            request.SurvivalTalents.Ranks[key]=rank;
            request.Talents.Ranks.Remove(key);
        }
        // The shared MM companion executes pet damage, survival, Focus,
        // Frenzy, Wrath and Intimidation; unlike BM's runner it does not
        // have Deadly Aspects, Mend dispels or a temporary Hawk controller.
        // Reject those selected active/combat talents rather than silently
        // accepting an inert legal allocation.
        var unsupportedBm=new[]{
            "improved-mend-pet",
            "improved-aspect-of-the-monkey","pathfinding"
        };
        if(unsupportedBm.Any(key=>request.PetTalents.Rank(key)>0))
            throw new ArgumentException(
                "Selected Beast Mastery talent has no Marksmanship runtime implementation.");
        request.Talents.Validate();
        request.SurvivalTalents.Validate();
        if(request.Talents.Ranks.Values.Sum()+
           request.PetTalents.Ranks.Values.Sum()+
           request.SurvivalTalents.Ranks.Values.Sum()>51)
            throw new ArgumentException("Combined Hunter talent allocation exceeds 51 actual ranks.");
        request.Tuning.Validate();
        request.PetTuning.Validate();
        request.PetTalents.Validate();
        if(request.PetTalents.Ranks.Values.Sum()>request.Talents.BeastMasteryPointsSpent ||
           request.SurvivalTalents.Ranks.Values.Sum()>request.Talents.SurvivalPointsSpent)
            throw new ArgumentException("Off-tree ranks exceed their actual allocated tree points.");
        var family=request.HasPet?ForeverHunterPetFamilies.Get(request.PetFamily):null;
        var t = request.Tuning;
        var supplies = HunterRangedSupplies.Resolve(request.AmmunitionItemId, request.QuiverItemId,
            t.WeaponSpeedSeconds, request.UseRaidRotation && !request.UseMeleeAuto);
        t.WeaponMinDamage += supplies.Damage;
        t.WeaponMaxDamage += supplies.Damage;
        var talents = request.Talents;
        var ap = t.RangedAttackPower + t.Intellect * talents.Rank("careful-aim") * .20m;
        // Trueshot Aura's rank-5 bonus is applied through its real aura
        // lifecycle, so replacement and removal cannot leave phantom RAP.
        var stats = new StatCollection();
        stats.Set(ForeverCombatStatKeys.AttackPower, ap);
        stats.Set(ForeverCombatStatKeys.HastePercent, supplies.Haste);
        stats.Set("companion-attack-power",ap);
        // Live owner armor is consumed by the shared companion inheritance.
        stats.Set("armor",request.PetTuning.HunterArmor);
        stats.Set("ranged-hit-bonus-percent",request.PetTuning.HunterRangedHitBonusPercent);
        stats.Set("ranged-critical-chance-percent",t.CriticalChancePercent+talents.Rank("lethal-attacks"));
        stats.Set("melee-critical-chance-percent",request.PetTuning.HunterMeleeCriticalPercent+talents.Rank("lethal-attacks"));
        stats.Set("hunter-melee-attack-power",request.PetTuning.MeleeAttackPower);
        SurvivalHunterAgilityStats.InitializeRanged(stats,t.Agility,
            request.SurvivalTalents.Rank("lightning-reflexes"));
        stats.Set(ForeverCombatStatKeys.DodgeReductionPercent,request.PetTuning.HunterExpertisePercent);
        stats.Set(ForeverCombatStatKeys.ParryReductionPercent,request.PetTuning.HunterExpertisePercent);
        var context = new SimulationContext(new SimulationRunOptions {
            Seed = request.Seed, DurationSeconds = request.DurationSeconds,
            PrimaryActorKey = "hunter", CaptureTimeline = request.CaptureTimeline,
            MaximumProcessedEvents = 50000, CancellationToken = cancellationToken
        });
        var hunter = new SimulationActorState {
            Key = "hunter", Name = "Marksmanship Hunter", TeamKey = "raid", Level = 60,
            MaximumHealth = t.MaximumHealth, Stats = stats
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
        var boss = new SimulationActorState {
            Key = "target", Name = "Level 63 training boss", TeamKey = "enemy",
            Level = 63, MaximumHealth = request.TargetMaximumHealth
        };
        if(request.SoloEncounter?.Enabled==true)
            boss.MaximumHealth=1_000_000_000_000_000_000m;
        boss.InitializeHealth(boss.MaximumHealth);
        context.AddActor(hunter);
        context.AddActor(boss);
        request.SoloEncounter?.Apply(context);
        for (var i = 1; i <= request.AdditionalTargets; i++) {
            var extra = new SimulationActorState {
                Key = $"add-{i}", Name = $"Additional enemy {i}", TeamKey = "enemy",
                Level = 63, MaximumHealth = request.AdditionalTargetMaximumHealth ?? request.TargetMaximumHealth
            };
            extra.InitializeHealth(extra.MaximumHealth);
            context.AddActor(extra);
        }
        var petTuning=request.PetTuning;
        var petTarget=context.GetActor(request.PetTargetKey);
        if(request.HasPet && (petTarget is null || petTarget.TeamKey!="enemy"))
            throw new ArgumentException("Pet target must be a configured enemy actor.");
        SimulationActorState? pet=null;
        if(family is not null)
            pet=HunterCompanionComposition.Create(context,hunter,family,petTuning,
                request.PetTalents.Rank("endurance-training"),
                request.PetTalents.Rank("bestial-discipline"), request.UseRaidRotation);
        var hawks=request.PetTalents.Rank("summon-hawk")>0?
            HunterSharedHawkRuntime.Create(context,hunter):
            new List<SimulationActorState>();
        // Keep native and imported owner spells unbaked. Lone Wolf is resolved
        // once against the live active-pet state in HunterArmor, including traps.
        foreach (var spell in ForeverMarksmanshipHunterSpellbook.Create(talents, t, ap,
            hasPet:true))
            hunter.AddAbility(spell);
        var meleeTuning=new ForeverSurvivalHunterTuning {
            BaseMana=t.BaseMana,MaximumMana=t.MaximumMana,
            MeleeAttackPower=request.PetTuning.MeleeAttackPower,RangedAttackPower=t.RangedAttackPower,
            MeleeWeaponMinDamage=request.PetTuning.HunterWeaponMin,
            MeleeWeaponMaxDamage=request.PetTuning.HunterWeaponMax,
            MeleeWeaponSpeedSeconds=request.PetTuning.HunterWeaponSpeed,
            TrapAttackPowerCoefficient=request.TrapAttackPowerCoefficient
        };
        HunterOffTreeMeleeActions.Attach(hunter,request.SurvivalTalents,meleeTuning);
        if(pet is not null || hawks.Count>0)
        {
            var bmSpells=ForeverBeastMasteryHunterSpellbook.Hunter(
                request.PetTalents,petTuning,t.BaseMana);
            if(hawks.Count>0)
            {
                var summonHawk=bmSpells.Single(a=>a.Key=="summon-hawk");
                ForeverHunterSharedAbilities.ApplyShotTalents(summonHawk, talents);
                hunter.AddAbility(summonHawk);
                if(hunter.Abilities.TryGetValue("arcane-shot",out var arcane))
                {
                    arcane.Definition.SharedCooldownGroupKey="hunter-arcane-hawk";
                    arcane.Definition.SharedCooldownSeconds=arcane.Definition.CooldownSeconds;
                }
            }
            if(pet is not null)
            {
                foreach(var key in new[]{"bestial-wrath","intimidation"})
                    if(bmSpells.FirstOrDefault(a=>a.Key==key) is { } spell)
                        hunter.AddAbility(spell);
                if(request.UseRevivePet)
                    hunter.AddAbility(bmSpells.Single(a=>a.Key=="revive-pet"));
            }
        }
        if (request.UseRaidRotation) HunterRaidShots.Configure(hunter);
        var aura = new AuraManager();
        var marksmanship = new HunterReactiveProcessor("hunter", hunter, t, talents,
            request.PetTalents.Rank("deadly-aspects"), aura, request.UseRaidRotation);
        var aspects = new HunterAspectProcessor(hunter, aura, raid: request.UseRaidRotation);
        HunterProjectileTiming.Configure(hunter, request.ProjectileDistanceYards);
        var executor = new AbilityExecutor(aura, new HunterRolls(t, talents, marksmanship, petTuning,request.PetTalents,request.SurvivalTalents),
            new HunterArmor(t.TargetArmor, marksmanship, talents, family,request.PetTalents,
                request.TargetIsTracked,request.SurvivalTalents.Rank("improved-tracking"), request.UseRaidRotation),
            abilityTimingProvider: request.UseRaidRotation ? HunterRaidTiming.Instance : null);
        var combatItems=new CombatUseItemProcessor(request.CombatItems,executor,hunter,"target","hunter");
        var auto = new AutoAttackProcessor(executor, new ForeverAutoAttackTimingProvider());
        marksmanship.AttachAuto(auto);
        var scatter=new HunterScatterShotProcessor(aura,auto);
        var survivalEffects=new HunterSurvivalEffectProcessor(context,hunter,boss,aura,executor,
            request.SurvivalTalents,meleeTuning,request.TriggerTraps,request.TriggerRangedTraps,
            request.TrapTriggerDelaySeconds,request.BossImmuneToRoots,
            rangedAttackPowerStat:"attack-power");
        var hawkRuntime=hawks.Count>0?
            new HunterSharedHawkRuntime(hunter,boss,hawks,aura,executor,auto,petTuning):null;
        var trueshot=new HunterTrueshotAuraProcessor(
            hunter,pet,petTuning,t.TrueshotAttackPower);
        var petRuntime=pet is not null && family is not null ?
            new HunterSharedCompanionRuntime(hunter,pet,petTarget!,family,petTuning,
                aura,auto,HunterCompanionComposition.Melee(family,petTuning,request.UseRaidRotation),
                request.DurationSeconds,request.UsePetSpecial,
                request.PetEngagementDelaySeconds/
                    (request.PetTalents.Rank("bestial-swiftness")>0?1.3m:1m),
                request.PetIncomingHitDamage,request.PetIncomingHitEverySeconds,
                request.UseRevivePet,request.PetTalents.Rank("improved-revive-pet"),
                request.PetTalents.Rank("frenzy"),
                request.PetTalents.Rank("spirit-bond")) : null;
        var autoEffect = new AbilityEffectDefinition {
            Key = "ranged-auto-impact", EffectType = AbilityEffectTypes.DirectDamage,
            TargetType = AbilityTargetTypes.Enemy, WeaponHandKey=WeaponHandKeys.Ranged,
            ResolutionType = CombatResolutionTypes.Melee,
            SchoolKey = "physical", MitigationType = DamageMitigationTypes.Armor,
            CanMiss = true, CanCrit = true,
            MinimumValue = t.WeaponMinDamage, MaximumValue = t.WeaponMaxDamage,
            ScalingStatKey = ForeverCombatStatKeys.AttackPower,
            ScalingCoefficient = t.WeaponSpeedSeconds / 14m
        };
        var meleeAuto=new AutoAttackDefinition {
            Key="melee-auto",Name="Hunter melee auto",
            WeaponHandKey=WeaponHandKeys.MainHand,
            SwingIntervalSeconds=petTuning.HunterWeaponSpeed,
            DamageEffect=new AbilityEffectDefinition {
                Key="hunter-melee-impact",EffectType=AbilityEffectTypes.DirectDamage,
                TargetType=AbilityTargetTypes.Enemy,SchoolKey="physical",
                ResolutionType=CombatResolutionTypes.Melee,
                MitigationType=DamageMitigationTypes.Armor,
                WeaponHandKey=WeaponHandKeys.MainHand,
                CanMiss=true,CanCrit=true,CanBeDodged=true,CanBeParried=true,
                MinimumValue=petTuning.HunterWeaponMin,
                MaximumValue=petTuning.HunterWeaponMax,
                ScalingStatKey="hunter-melee-attack-power",
                ScalingCoefficient=petTuning.HunterWeaponSpeed/14m
            }
        };
        var autoShot = new AutoAttackDefinition {
            Key = "auto-shot", Name = "Auto Shot", WeaponHandKey = WeaponHandKeys.MainHand,
            SwingIntervalSeconds = t.WeaponSpeedSeconds,
            DamageEffect = autoEffect
        };
        var parry=new HunterScriptedParryProcessor("hunter","target",
            request.ScriptedParryEverySeconds??0m);
        var regen = new FiveSecondManaRegenerationProcessor("hunter",
            t.SpiritRegenPerSecond, t.ManaPerFiveSeconds,
            request.PetTalents.Rank("bestial-discipline")*.25m,
            additionalCastingSpiritFraction: request.UseRaidRotation ? () => marksmanship.CastingSpiritFraction : null);
        if (request.UseRaidRotation) marksmanship.AttachRegen(regen);
        var resourcefulness=new HunterResourcefulnessProcessor(hunter,aura,
            request.SurvivalTalents.Rank("resourcefulness"),t.SpiritRegenPerSecond);
        var rotation = BuildRotation(request, hunter);
        SoloDpsPriorityConditionBridge.Apply(rotation,request.PriorityConditions,request.CustomPriority,context.Actors.Keys);
        if(pet is not null && request.UseRevivePet)
            rotation.Entries.Insert(0,new RotationEntry {
                Priority=-1,AbilityKey="revive-pet"
            });
        var priority = new PriorityRotationExecutor(rotation, "hunter", "target", executor,
            autoAttackProcessor: auto, reactToTargetStateChanges: true)
        {
            PriorityQueueWindowSeconds = request.UseRaidRotation && request.CustomPriority.Count == 0 ? .4m : 0m
        };
        // Owner and pet share the same executor, event clock, autos and auras.
        var equipmentEffects=new ForeverEquipmentEffectProcessor(
            request.Equipment,"hunter","target",aura,executor,request.Seed,auto,
            classKey:"hunter",
            onStatDelta:(ctx,actor,delta)=>SurvivalHunterAgilityStats.ApplyRuntimeDelta(
                ctx,actor,pet,request.PetTuning,request.SurvivalTalents.Rank("lightning-reflexes"),
                delta,rangedPrimary:true));
        var racialActive=new ForeverRacialActiveProcessor(
            "hunter",request.Race,request.UseRacialActive,aura,
            onStatDelta:(ctx,actor,delta)=>SurvivalHunterAgilityStats.ApplyRuntimeDelta(
                ctx,actor,pet,request.PetTuning,request.SurvivalTalents.Rank("lightning-reflexes"),
                delta,rangedPrimary:true),autoAttacks:auto);
        var externalDebuffs=new ForeverExternalTargetDebuffProcessor(
            request.ExternalModifiers,60,aura);
        var processors=new List<ICombatEventProcessor> {
            new SoloDpsAddLifecycleProcessor(request.SoloEncounter,"hunter"),executor,aura,combatItems,equipmentEffects,racialActive,externalDebuffs,aspects,auto,marksmanship,scatter,trueshot,new ReactiveAbilityOpportunityProcessor(),survivalEffects,parry,regen,resourcefulness
        };
        HunterRaidHaste? raidHaste = null;
        if (request.UseRaidRotation)
        {
            raidHaste = new HunterRaidHaste(hunter, aura, auto, request.PetTalents.Rank("deadly-aspects"));
            processors.Add(raidHaste);
            processors.Add(HunterRaidTiming.Instance);
            processors.Add(new HunterRaidMark(hunter));
        }
        if(hawkRuntime is not null)processors.Add(hawkRuntime);
        if(petRuntime is not null && pet is not null && family is not null)
        {
            processors.Add(petRuntime);
            processors.Add(HunterCompanionComposition.Autocast(pet, family, request.UsePetSpecial,
                request.UsePetBite, request.UsePetClaw, request.PetAbilityPriority, petTarget!.Key,
                executor, auto, request.UseRaidRotation));
        }
        processors.Add(new ThreatManager(request.HasPet || hawkRuntime is not null?
            new HunterOwnerAndPetThreatResolver() : new SoloDamageThreatResolver("hunter")));
        processors.Add(priority);
        var engine = new SimulationEngine(processors);
        regen.Initialize(context);
        var run = engine.Run(context, started => {
            if (request.ApplyHuntersMark && request.UseRaidRotation)
                HunterRaidTiming.ApplyMark(started, aura, hunter, boss);
            else if(request.ApplyHuntersMark)
                aura.ApplyAura(started,boss,new AuraDefinition {
                    Key="hunters-mark",Name="Hunter's Mark",DurationSeconds=request.DurationSeconds
                },hunter.Key,"hunters-mark","precast-mark");
            // The primary Marksmanship preset stays ranged by default.
            // Explicit melee engagement permits learned Survival strikes
            // without pretending they are ranged attacks.
            if(request.UseMeleeAuto)
                aura.ApplyAura(started,hunter,new AuraDefinition {
                    Key="hunter-melee-stance",Name="Melee engagement",
                    DurationSeconds=request.DurationSeconds
                },hunter.Key,"hunter-melee-stance","controlled-melee-engagement");
            if(!auto.Start(started,"hunter","target",
                request.UseMeleeAuto?meleeAuto:autoShot,
                request.UseMeleeAuto ? 0m : HunterProjectileTiming.FirstAutoImpact(request.ProjectileDistanceYards)))
                throw new InvalidOperationException("Hunter auto attack did not start.");
            parry.Start(started);
            petRuntime?.Start(started,executor);
            if (talents.Rank("trueshot-aura") > 0)
                aura.ApplyAura(started, hunter, new AuraDefinition {
                    Key = "hunter-trueshot-aura", Name = "Trueshot Aura", DurationSeconds = 3600m
                }, hunter.Key, "trueshot-aura", "precast-raid-aura");
        });
        var report = run.Summary.ActorSummaries["hunter"];
        var petReport=pet is not null?run.Summary.ActorSummaries[pet.Key]:null;
        var petDamage=petReport?.DamageDone??0m;
        var hawkDamage=hawks.Sum(x=>run.Summary.ActorSummaries[x.Key].DamageDone);
        var breakdown=new Dictionary<string,decimal>(report.DamageDoneByAbility,
            StringComparer.OrdinalIgnoreCase);
        if(petReport is not null)
            foreach(var pair in petReport.DamageDoneByAbility)
                breakdown["pet:"+pair.Key]=pair.Value;
        foreach(var hawk in hawks)
            foreach(var pair in run.Summary.ActorSummaries[hawk.Key].DamageDoneByAbility)
                breakdown[hawk.Key+":"+pair.Key]=pair.Value;
        run.CustomMetrics["hunter-resourcefulness-procs"]=resourcefulness.Procs;
        run.CustomMetrics["hunter-resourcefulness-mana"]=resourcefulness.ManaRestored;
        run.CustomMetrics["hunter-hawk-summons"]=hawkRuntime?.Summons??0;
        run.CustomMetrics["hunter-deadly-aspects-procs"] = raidHaste?.DeadlyAspectsProcs ?? marksmanship.DeadlyProcs;
        run.CustomMetrics["hunter-serpent-sting-applications"] = marksmanship.SerpentApplications;
        run.CustomMetrics["hunter-rapid-fire-casts"] = marksmanship.RapidFireCasts;
        if (request.UseRaidRotation)
            run.CustomMetrics["hunter-rapid-recuperation-uptime-seconds"] = marksmanship.RecuperationUptime(context.CurrentTimeSeconds);
        else run.CustomMetrics["hunter-rapid-recuperation-mana"] = marksmanship.RecuperationMana;
        run.CustomMetrics["hunter-rapid-killing-procs"] = marksmanship.RapidKillingProcs;
        run.CustomMetrics["hunter-rapid-killing-consumes"] = marksmanship.RapidKillingConsumes;
        run.CustomMetrics["hunter-scatter-shot-auto-stops"]=scatter.AutoShotStops;
        run.CustomMetrics["hunter-scatter-shot-disorient-breaks"]=scatter.DisorientsBroken;
        run.CustomMetrics["hunter-trueshot-aura-applications"]=trueshot.Applications;
        run.CustomMetrics["hunter-trueshot-aura-removals"]=trueshot.Removals;
        run.CustomMetrics["hunter-no-pet-lone-wolf"] = talents.Rank("lone-wolf") > 0 &&
            (!request.HasPet || pet is { IsAlive:false }) ? 1m : 0m; // end-of-fight aura expiry is not pet death
        equipmentEffects.WriteMetrics(run);
        survivalEffects.WriteMetrics(run);
        racialActive.WriteMetrics(run);
        run.CustomMetrics["hunter-hawk-applications"] = aspects.HawkApplications;
        return new MarksmanshipHunterSimResponse {
            Dps = (report.DamageDone+petDamage+hawkDamage) / request.DurationSeconds,
            DamageDone = report.DamageDone+petDamage+hawkDamage,HunterDamage=report.DamageDone,
            PetDamage=petDamage,HawkDamage=hawkDamage,PetFocus=pet?.Resources["focus"].Current??0m,
            PetThreat=pet is null?0m:petTarget!.ThreatTable.GetThreat(pet.Key),
            PetUptimeSeconds=petRuntime?.UptimeSeconds??0m,
            PetDied=petRuntime?.Died??false,EndingMana = hunter.Resources["mana"].Current,
            MaximumMana = t.MaximumMana, RangedAttackPower = hunter.Stats.Get(ForeverCombatStatKeys.AttackPower),
            RapidFireCasts = marksmanship.RapidFireCasts,
            SerpentStingApplications = marksmanship.SerpentApplications,
            DamageByAbility = breakdown, CombatItemUses=combatItems.Uses.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase),
            CombatItemDecisionReasons=combatItems.SelectionReasons.ToList(),
            Run=run,OwnerPriority=rotation.Entries.ToList(),
            ModelingNotes = [
                ..HunterOffTreeMeleeActions.UnsupportedTalentNotes(request.SurvivalTalents),
                "CP169 optional shared-engine pet family, independent damage/focus/death; movement geometry is deferred.",
                request.UseRaidRotation
                    ? "Raid mode uses trained Aspect of the Hawk VI (+110 ranged AP, 110 mana). The optional pre-pull Mark lasts 98 seconds, with 90 ranged AP excluded from pet inheritance."
                    : "CP167 Hawk: opt-in rank-7 +120 ranged Attack Power and 120 Mana via exclusive source aura. Volley: 6x Arcane area pulses on configured fixed enemies; 8-yard geometry remains unmodeled.",
                "Aimed Shot and Multi-Shot use the shared engine cooldown; Arcane Shot is independent.",
                "Lone Wolf, Careful Aim, level-60 Trueshot Aura, improved stings, Barrage, Sniper Shot, Rapid Fire, Rapid Killing, and 15-second conditional recuperation are connected.",
                $"Rank defaults: Aimed Shot 2s/350 rank-6 bonus, Sniper Shot rank-3 590 bonus/365 Mana, Trueshot Aura {t.TrueshotAttackPower} RAP, Arcane Shot rank-8 196 + 10.5% RAP (EV-0068) and Serpent Sting rank-9 135/tick + 5% RAP; dynamic coefficients and encounters still require live logs.",
                "Rapid Killing is supported on eligible owner kills and source-owned Serpent Sting target deaths; raid-party kill attribution is encounter-limited.",
                "Scatter Shot spell 19503: real weapon/AP damage, 8% base Mana, 30s cooldown, landed 4s damage-break disorient, Auto Shot stop. The 15-yard range and enemy disorientation AI are not simulated.",
                $"Trueshot Aura grants {t.TrueshotAttackPower} live RAP by source-owned aura application, with clean reversal and pet inheritance; raid-wide distribution is not represented. Ammo, trap geometry and range remain deferred."
            ]
        };
    }

    // A death while the hunter's Sting remains active grants Rapid Killing even
    // when a different party member lands the killing blow. Do not count a
    // different hunter's Sting or an expired application as ownership.
    public static bool QualifiesRapidKillingDeath(SimulationContext context,
        CombatEvent ev, string hunterKey)
    {
        if(ev.Type!=CombatEventType.ActorDied ||
           ev.TargetActorKey is not { } dead || dead==hunterKey ||
           context.GetActor(dead) is not { TeamKey: "enemy" } defeated)
            return false;
        return ev.SourceActorKey==hunterKey ||
            defeated.ActiveAuras.Any(a=>a.Definition.Key=="serpent-sting" &&
                a.SourceActorKey==hunterKey &&
                a.IsActiveAt(context.CurrentTimeSeconds));
    }

    private static RotationProfile BuildRotation(MarksmanshipHunterSimRequest req, SimulationActorState hunter)
    {
        var rotation = new RotationProfile {
            Name = req.UseRaidRotation ? "Marksmanship raid" : "CP157 Marksmanship stationary Lone Wolf",
            ClassKey = "hunter", RulesetKey = "wow-forever", SimulationType = SimulationType.Dps
        };
        var order = 0;
        void add(bool enabled, string key, params RotationConditionDefinition[] conditions) {
            if (!enabled || !hunter.Abilities.ContainsKey(key)) return;
            rotation.Entries.Add(new RotationEntry {
                Priority = ++order, AbilityKey = key, Conditions = conditions.ToList()
            });
        }
        if (req.CustomPriority is null)
            throw new ArgumentException("Marksmanship custom priority cannot be null.");
        if(req.CustomPriority.Count>0)
        {
            foreach(var key in req.CustomPriority.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (key is not ("aspect-of-the-hawk" or "aspect-of-the-beast" or
                    "rapid-fire" or "bestial-wrath" or "intimidation" or "summon-hawk" or
                    "serpent-sting" or "sniper-shot" or "scatter-shot" or
                    "strider-kick" or "counterattack" or "deterrence" or
                    "mongoose-bite" or "wing-clip" or "explosive-trap" or "immolation-trap" or
                    "frost-trap" or "freezing-trap" or
                    "multi-shot" or "aimed-shot" or "arcane-shot" or "volley") ||
                    !hunter.Abilities.ContainsKey(key))
                    throw new ArgumentException($"Unsupported Marksmanship priority: {key}");
                var conditions=key switch {
                    "serpent-sting" => new[] {new RotationConditionDefinition {
                        ConditionType=RotationConditionTypes.TargetAuraMissing,
                        Key="serpent-sting",RequireSourceOwnership=true
                    }},
                    "strider-kick" or "counterattack" or "mongoose-bite" or "wing-clip" => new[]{
                        new RotationConditionDefinition {
                            ConditionType=RotationConditionTypes.SourceAuraActive,
                            Key="hunter-melee-stance"
                        }
                    },
                    "aspect-of-the-hawk" => new[] {new RotationConditionDefinition {
                        ConditionType=RotationConditionTypes.SourceAuraMissing,
                        Key="hunter-aspect-hawk"
                    }},
                    "aspect-of-the-beast" => new[] {new RotationConditionDefinition {
                        ConditionType=RotationConditionTypes.SourceAuraMissing,
                        Key="hunter-aspect-beast"
                    }},
                    _ => Array.Empty<RotationConditionDefinition>()
                };
                rotation.Entries.Add(new RotationEntry {
                    Priority=++order,AbilityKey=key,Conditions=conditions.ToList()
                });
            }
            return rotation;
        }
        add(req.UseAspectOfTheHawk, "aspect-of-the-hawk", new RotationConditionDefinition {
            ConditionType = RotationConditionTypes.SourceAuraMissing, Key = "hunter-aspect-hawk"
        });
        if (req.UseRaidRotation && req.UseAspectOfTheHawk)
            add(req.UseRapidFire, "rapid-fire", new RotationConditionDefinition {
                ConditionType = RotationConditionTypes.CurrentTimeSeconds,
                ComparisonOperator = RotationComparisonOperators.GreaterThanOrEqual, Value = 1.5m
            });
        else add(req.UseRapidFire, "rapid-fire");
        add(req.UseFireTraps,req.FireTrapKind+"-trap");
        add(req.UseFrostTraps,req.FrostTrapKind+"-trap");
        if(req.UseMeleeAuto)
        {
            add(req.UseMongooseBite,"mongoose-bite");
            add(req.UseWingClip,"wing-clip",new RotationConditionDefinition {
                ConditionType=RotationConditionTypes.TargetAuraMissing,Key="hunter-wing-clip-slow"
            });
            add(true,"counterattack",new RotationConditionDefinition {
                ConditionType=RotationConditionTypes.SourceAuraActive,Key="hunter-melee-stance"
            });
            add(true,"strider-kick",new RotationConditionDefinition {
                ConditionType=RotationConditionTypes.SourceAuraActive,Key="hunter-melee-stance"
            });
        }
        add(req.PetTalents.Rank("summon-hawk")>0,"summon-hawk");
        add(req.HasPet && req.PetTalents.Rank("bestial-wrath")>0,"bestial-wrath");
        add(req.HasPet && req.PetTalents.Rank("intimidation")>0,"intimidation");
        add(req.UseVolley && req.AdditionalTargets > 0, "volley");
        add(!req.UseRaidRotation && req.UseMultiShot && req.AdditionalTargets > 0, "multi-shot");
        add(req.UseSerpentSting, "serpent-sting", new RotationConditionDefinition {
            ConditionType = RotationConditionTypes.TargetAuraMissing, Key = "serpent-sting"
        });
        add(req.UseArcaneShot, "arcane-shot");
        add(req.UseRaidRotation && req.UseMultiShot, "multi-shot");
        add(req.UseAimedShot, "aimed-shot");
        add(req.UseSniperShot, "sniper-shot");
        return rotation;
    }

    private sealed class HunterRolls(ForeverMarksmanshipHunterTuning t,
        ForeverMarksmanshipHunterTalents talents,HunterReactiveProcessor procs,
        ForeverBeastMasteryHunterTuning petTuning,
        ForeverBeastMasteryHunterTalents petTalents,ForeverSurvivalHunterTalents survivalTalents) : ICombatRollResolver
    {
        public CombatRollResult Resolve(SimulationContext ctx, SimulationActorState source,
            SimulationActorState target, AbilityDefinition spell, AbilityEffectDefinition effect) =>
            Resolve(ctx, source, target, spell, effect, CombatEffectDeliveryType.Direct);

        public CombatRollResult Resolve(SimulationContext ctx, SimulationActorState source,
            SimulationActorState target, AbilityDefinition spell, AbilityEffectDefinition effect,
            CombatEffectDeliveryType delivery)
        {
            if(source.Key=="hunter-pet" || source.Key.StartsWith("hawk-",StringComparison.Ordinal))
                return HunterCompanionComposition.Resolve(ctx,source,target,effect,petTuning,
                    petTalents.Rank("ferocity"),refreshOwnerStats:source.Key=="hunter-pet");
            // Consume on the Shot's first attack roll, including a miss. The damage
            // multiplier remains available to every target of the same Multi-Shot.
            procs.ConsumeRapidKillingForShot(ctx, spell.Key);
            var hit=Math.Clamp(t.HitChancePercent+survivalTalents.Rank("surefooted")+
                source.Stats.Get("hit-chance-percent")+
                HunterSurvivalEffectProcessor.TrapHitBonus(spell.Key,survivalTalents),0m,100m);
            if (effect.CanMiss && (decimal)ctx.Random.NextDouble() * 100m >= hit)
                return CombatRollResult.Miss();
            if (!effect.CanCrit) return CombatRollResult.Hit();
            // Owner rolls use the same live stats as companion inheritance.
            var meleeAbility=HunterOffTreeMeleeActions.IsMeleeAbility(spell.Key);
            var crit = Math.Clamp(source.Stats.Get(HunterOffTreeMeleeActions.IsMeleeAttack(spell.Key)
                    ?"melee-critical-chance-percent":"ranged-critical-chance-percent")+
                (meleeAbility?2m*survivalTalents.Rank("savage-strikes"):0m),0m,100m);
            if ((decimal)ctx.Random.NextDouble() * 100m >= crit) return CombatRollResult.Hit();
            // Forever Mortal Shots covers ranged spells and Serpent Sting, not only Physical damage.
            var isRangedHunter = (spell.ClassKey == "hunter" &&
                spell.SpecializationKey == "marksmanship") ||
                effect.Key == "ranged-auto-impact";
            var bonus = isRangedHunter ? talents.Rank("mortal-shots") * .06m : 0m;
            if(meleeAbility)bonus+=.06m*survivalTalents.Rank("predators-edge");
            return CombatRollResult.Critical(2m + bonus);
        }
    }

    private sealed class HunterArmor(decimal armor,HunterReactiveProcessor procs,
        ForeverMarksmanshipHunterTalents talents,ForeverHunterPetFamily? petFamily,
        ForeverBeastMasteryHunterTalents petTalents,
        bool tracked,int improvedTrackingRank, bool raid) : IDamageMitigationResolver
    {
        public DamageMitigationResult Resolve(SimulationContext context,
            SimulationActorState source, SimulationActorState target,
            AbilityDefinition ability, AbilityEffectDefinition effect, decimal rawAmount)
        {
            if(ability.Key=="lacerating-strikes")
                return DamageMitigationResult.Unmitigated(rawAmount);
            // The kill-empowered next Shot affects every target hit by the same cast.
            // Cast completion is processed before its impact events at the same timestamp.
            rawAmount *= procs.ShotMultiplier(ability.Key, context.CurrentTimeSeconds);
            // Selected first-tier Survival passive executes from an MM preset
            // against explicitly tracked training enemies, without applying
            // the bonus to a separately acting pet.
            if(source.Key=="hunter" && tracked && improvedTrackingRank>0)
                rawAmount*=1m+.01m*improvedTrackingRank;
            if(source.Key=="hunter-pet" && petFamily is not null)
                rawAmount*=HunterCompanionComposition.PetDamageFactor(ability.Key)*(1m+petFamily.DamageModifier)*
                    (1m+.03m*petTalents.Rank("unleashed-fury"));
            if(source.Key=="hunter-pet" &&
               source.ActiveAuras.Any(a=>a.Definition.Key=="bestial-wrath" &&
                   a.SourceActorKey=="hunter" && a.IsActiveAt(context.CurrentTimeSeconds)))
                rawAmount*=1.5m;
            var activePet = context.GetActor("hunter")?.ActiveAuras.Any(a=>
                a.Definition.Key=="hunter-pet-active" && a.IsActiveAt(context.CurrentTimeSeconds))==true &&
                context.GetActor("hunter-pet") is { IsAlive:true };
            if(petFamily is not null && activePet &&
               source.Key is ("hunter" or "hunter-pet"))
                rawAmount*=1m+.01m*petTalents.Rank("focused-fire");
            // One live owner multiplier covers native shots, melee attacks and
            // imported Survival traps whether a pet was never selected, has
            // not engaged, or has died. Lacerating Strikes returns above: its
            // snapshot already contains the originating Mongoose Bite bonus.
            // Positive class-attack eligibility preserves the consumable and
            // equipment-proc contract. Background trap impacts carry synthetic
            // definitions, so resolve their registered Hunter spell by key.
            // Item/enchant damage is not newly certified as talent-scaled.
            var ownerClassAttack=ability.Key is ("auto-shot" or "melee-auto" or "offhand-auto" or "ranged-auto") ||
                source.Abilities.TryGetValue(ability.Key,out var registered) &&
                registered.Definition.ClassKey=="hunter" && !registered.Definition.IsPassive;
            if(source.Key=="hunter" && ownerClassAttack && !activePet && talents.Rank("lone-wolf")>0)
                rawAmount*=1.15m;
            // WoWSims applies Ranged Weapon Specialization to ranged specials,
            // including the Arcane Shot impact and periodic Serpent Sting damage.
            if (effect.SchoolKey == "physical" &&
                ability.Key is ("auto-shot" or "aimed-shot" or "multi-shot" or "sniper-shot" or "scatter-shot")
                || raid && ability.Key is ("arcane-shot" or "serpent-sting"))
                rawAmount *= 1m + .01m*talents.Rank("ranged-weapon-specialization");
            if (effect.MitigationType != DamageMitigationTypes.Armor)
                return DamageMitigationResult.Unmitigated(rawAmount);
            var effectiveArmor=Math.Max(0m,armor+target.Stats.Get("armor"));
            var reduction = ForeverArmorMitigationMath.ClampArmorReductionFraction(
                effectiveArmor / (effectiveArmor + 400m + 85m * Math.Max(1, source.Level)));
            var actual = rawAmount * (1m - reduction);
            return new DamageMitigationResult {
                RawAmount = rawAmount, FinalAmount = actual,
                MitigatedAmount = rawAmount - actual, ReductionPercent = reduction * 100m,
                DefenseValue = effectiveArmor
            };
        }
    }

    private sealed class HunterReactiveProcessor(string hunterKey, SimulationActorState hunter,
        ForeverMarksmanshipHunterTuning t, ForeverMarksmanshipHunterTalents talents,
        int deadlyAspectsRank,AuraManager auras, bool raid) : ICombatEventProcessor
    {
        private AutoAttackProcessor? _autos;
        public void AttachAuto(AutoAttackProcessor autos) => _autos = autos;
        private FiveSecondManaRegenerationProcessor? _regen;
        public void AttachRegen(FiveSecondManaRegenerationProcessor regen) => _regen = regen;
        public decimal CastingSpiritFraction { get; private set; }
        private decimal _rapidEnds;
        private decimal _deadlyEnds;
        public int DeadlyProcs {get;private set;}
        private decimal _recuperationEnds;
        private decimal _recuperationStart;
        private decimal _recuperationElapsed;
        public decimal RecuperationUptime(decimal at) =>
            _recuperationElapsed + Math.Max(0m, Math.Min(at, _recuperationEnds) - _recuperationStart);

        private void StartRecuperation(SimulationContext context, decimal fraction)
        {
            _recuperationElapsed = RecuperationUptime(context.CurrentTimeSeconds);
            _recuperationStart = context.CurrentTimeSeconds;
            _recuperationEnds = _recuperationStart + 15m;
            CastingSpiritFraction = fraction;
            _regen!.RefreshRate(context);
            ScheduleRecuperation(context, _recuperationEnds);
        }

        private decimal _recuperationEmpoweredEnds;
        private bool _recuperationTickScheduled;
        private decimal _lastManaSpendAt = decimal.MinValue;
        private decimal _rapidKillingExpires;
        private decimal _empoweredShotAt = -1m;
        private string? _empoweredShotKey;
        public int RapidFireCasts { get; private set; }
        public int SerpentApplications { get; private set; }
        public int RapidKillingProcs { get; private set; }
        public int RapidKillingConsumes { get; private set; }
        public decimal RecuperationMana { get; private set; }

        // Exact timestamp guards keep an empowered Multi-Shot applied to all three
        // victims, without empowering a later unrelated cast of the same ability.
        public decimal ShotMultiplier(string key, decimal at) =>
            _empoweredShotAt == at &&
            string.Equals(_empoweredShotKey, key, StringComparison.OrdinalIgnoreCase)
                ? 1m + .10m * talents.Rank("rapid-killing") : 1m;

        public void ConsumeRapidKillingForShot(SimulationContext ctx, string key)
        {
            if (!IsShot(key) || _rapidKillingExpires <= ctx.CurrentTimeSeconds ||
                (_empoweredShotAt == ctx.CurrentTimeSeconds &&
                 string.Equals(_empoweredShotKey, key, StringComparison.OrdinalIgnoreCase)))
                return;
            _rapidKillingExpires = 0m;
            _empoweredShotAt = ctx.CurrentTimeSeconds;
            _empoweredShotKey = key;
            RapidKillingConsumes++;
            if (raid && talents.Rank("rapid-recuperation") > 0)
                StartRecuperation(ctx, .5m * talents.Rank("rapid-recuperation"));
            else if (talents.Rank("rapid-recuperation") > 0 &&
                _recuperationEnds > ctx.CurrentTimeSeconds)
                _recuperationEmpoweredEnds = _recuperationEnds;
            ctx.EmitEvent(new CombatEvent {
                TimeSeconds = ctx.CurrentTimeSeconds,
                Type = CombatEventType.ReactiveOpportunityGranted,
                SourceActorKey = hunterKey, TargetActorKey = hunterKey,
                AbilityKey = "rapid-killing", EffectKey = "hunter-rapid-killing-consumed",
                Description = "Rapid Killing was consumed by " + key + "."
            });
        }

        private static bool IsShot(string? key) => key is
            "aimed-shot" or "multi-shot" or "arcane-shot" or "sniper-shot" or "scatter-shot";

        public void Process(SimulationContext ctx, CombatEvent ev)
        {
            if (ev.SourceActorKey == hunterKey && ev.Type == CombatEventType.ResourceChanged &&
                ev.ResourceKey == "mana" && ev.Amount is < 0m)
                _lastManaSpendAt = ctx.CurrentTimeSeconds;

            // Legally learned off-tree Deadly Aspects uses real landed
            // Auto Shots under Aspect of the Hawk, with the existing aura
            // expiration processor and swing retiming (not a permanent haste).
            if(!raid && deadlyAspectsRank>0 && ev.Type==CombatEventType.Damage &&
               ev.SourceActorKey==hunterKey && ev.AbilityKey=="auto-shot" &&
               ev.Amount is >0m && ctx.CurrentTimeSeconds>=_deadlyEnds &&
               hunter.ActiveAuras.Any(a=>a.Definition.Key=="hunter-aspect-hawk" &&
                   a.IsActiveAt(ctx.CurrentTimeSeconds)) &&
               (decimal)ctx.Random.NextDouble()*100m<2m*deadlyAspectsRank)
            {
                _deadlyEnds=ctx.CurrentTimeSeconds+12m;
                var previous=hunter.Stats.Get(ForeverCombatStatKeys.HastePercent);
                hunter.Stats.Set(ForeverCombatStatKeys.HastePercent,previous+30m);
                _autos?.RescheduleForHasteChange(ctx,hunterKey,previous,previous+30m);
                DeadlyProcs++;
                auras.ApplyAura(ctx,hunter,new AuraDefinition{
                    Key="deadly-aspects",Name="Deadly Aspects",DurationSeconds=12m
                },hunterKey,"deadly-aspects","hunter-auto-haste");
            }
            if(!raid && ev.Type==CombatEventType.AuraRemoved &&
               ev.AbilityKey=="deadly-aspects" && ev.TargetActorKey==hunterKey &&
               ctx.CurrentTimeSeconds>=_deadlyEnds)
            {
                _deadlyEnds=0m;
                var previous=hunter.Stats.Get(ForeverCombatStatKeys.HastePercent);
                var next=Math.Max(0m,previous-30m);
                hunter.Stats.Set(ForeverCombatStatKeys.HastePercent,next);
                _autos?.RescheduleForHasteChange(ctx,hunterKey,previous,next);
            }

            if (ev.SourceActorKey == hunterKey && ev.Type == CombatEventType.AuraApplied &&
                ev.AbilityKey == "rapid-fire") {
                RapidFireCasts++;
                if (raid) return;
                _rapidEnds = ctx.CurrentTimeSeconds + t.RapidFireDurationSeconds;
                var previous = hunter.Stats.Get(ForeverCombatStatKeys.HastePercent);
                var updated = previous + t.RapidFireHastePercent;
                hunter.Stats.Set(ForeverCombatStatKeys.HastePercent, updated);
                _autos?.RescheduleForHasteChange(ctx, hunterKey, previous, updated);
            }
            if (!raid && ev.SourceActorKey == hunterKey && ev.Type == CombatEventType.AuraRemoved &&
                ev.AbilityKey == "rapid-fire" && ctx.CurrentTimeSeconds >= _rapidEnds)
            {
                var previous = hunter.Stats.Get(ForeverCombatStatKeys.HastePercent);
                var updated = Math.Max(0m, previous - t.RapidFireHastePercent);
                hunter.Stats.Set(ForeverCombatStatKeys.HastePercent, updated);
                _autos?.RescheduleForHasteChange(ctx, hunterKey, previous, updated);
            }

            if (talents.Rank("rapid-killing") > 0 &&
                QualifiesRapidKillingDeath(ctx,ev,hunterKey)) {
                _rapidKillingExpires = ctx.CurrentTimeSeconds + 20m;
                RapidKillingProcs++;
                ctx.EmitEvent(new CombatEvent {
                    TimeSeconds = ctx.CurrentTimeSeconds,
                    Type = CombatEventType.ReactiveOpportunityGranted,
                    SourceActorKey = hunterKey, TargetActorKey = hunterKey,
                    AbilityKey = "rapid-killing", EffectKey = "hunter-rapid-killing-ready",
                    Description = "Rapid Killing enabled the next Shot for 20 seconds."
                });
            }

            if (ev.SourceActorKey == hunterKey && ev.Type == CombatEventType.AuraApplied &&
                ev.AbilityKey == "serpent-sting" && ev.EffectKey == "serpent-sting-tick") {
                SerpentApplications++;
                if (talents.Rank("rapid-recuperation") > 0) {
                    if (raid)
                    {
                        StartRecuperation(ctx, .25m * talents.Rank("rapid-recuperation"));
                        return;
                    }
                    _recuperationEnds = ctx.CurrentTimeSeconds + 15m;
                    // A new Sting refreshes the window without multiplying scheduled ticks.
                    _recuperationEmpoweredEnds = 0m;
                    if (!_recuperationTickScheduled) {
                        _recuperationTickScheduled = true;
                        ScheduleRecuperation(ctx, ctx.CurrentTimeSeconds + 1m);
                    }
                }
            }
            if (ev.Type == CombatEventType.RotationDecision && ev.IsInternal &&
                ev.SourceActorKey == hunterKey && ev.EffectKey == "hunter-recuperation-tick") {
                if (raid)
                {
                    if (ctx.CurrentTimeSeconds >= _recuperationEnds)
                    {
                        CastingSpiritFraction = 0m;
                        _regen!.RefreshRate(ctx);
                    }
                    return;
                }
                _recuperationTickScheduled = false;
                if (ctx.CurrentTimeSeconds >= _recuperationEnds) return;
                // Spirit only continues inside the 5-second rule. FiveSecondManaRegenerationProcessor
                // already handles ordinary out-of-casting Spirit and MP5 separately.
                var mana = hunter.Resources["mana"];
                if (ctx.CurrentTimeSeconds < _lastManaSpendAt + 5m) {
                    mana.AdvanceTo(ctx.CurrentTimeSeconds);
                    var fraction = .25m * talents.Rank("rapid-recuperation") *
                        (_recuperationEmpoweredEnds > ctx.CurrentTimeSeconds ? 2m : 1m);
                    var before = mana.Current;
                    mana.Gain(t.SpiritRegenPerSecond * fraction);
                    var gained = mana.Current - before;
                    RecuperationMana += gained;
                    if (gained > 0m) ctx.EmitEvent(new CombatEvent {
                        TimeSeconds = ctx.CurrentTimeSeconds,
                        Type = CombatEventType.ResourceChanged,
                        SourceActorKey = hunterKey, TargetActorKey = hunterKey,
                        AbilityKey = "rapid-recuperation", ResourceKey = "mana", Amount = gained,
                        ResourceTotalAfter = mana.Current,
                        Description = "Rapid Recuperation restored Mana during casting."
                    });
                }
                var next = ctx.CurrentTimeSeconds + 1m;
                if (next < _recuperationEnds && next < ctx.Options.DurationSeconds) {
                    _recuperationTickScheduled = true;
                    ScheduleRecuperation(ctx, next);
                }
            }
        }

        private static void ScheduleRecuperation(SimulationContext ctx, decimal at) {
            if (at >= ctx.Options.DurationSeconds) return;
            ctx.ScheduleEvent(new CombatEvent {
                TimeSeconds = at, Type = CombatEventType.RotationDecision,
                SourceActorKey = "hunter", EffectKey = "hunter-recuperation-tick", IsInternal = true
            });
        }
    }
}
