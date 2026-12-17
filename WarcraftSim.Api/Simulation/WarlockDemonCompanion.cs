using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Auras;
using WarcraftSim.Core.Rotations;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Simulation.Companions;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Core.Stats;
using WarcraftSim.Data.Forever.Warlock;
using WarcraftSim.Data.Forever.Combat;

namespace WarcraftSim.Api.Simulation;

/// <summary>Warlock-specific companion lifecycle. All attacks, casts, resources and
/// auras are processed by the normal SimulationEngine and shared companion actor.</summary>
public sealed class WarlockDemonCompanion : ICombatEventProcessor
{
    private readonly WarlockSimRequest _request;
    private readonly SimulationContext _context;
    private readonly SimulationActorState _owner, _target;
    private readonly AuraManager _auras;
    private readonly AutoAttackProcessor _autos;
    private readonly AbilityExecutor _executor;
    private readonly AbsorbManager _absorbs;
    private readonly ForeverWarlockDemonProfile _family;
    private readonly ForeverWarlockDemonTuning _tuning;
    private readonly AutoAttackDefinition? _melee;
    private readonly decimal _activeDelay, _ownerSpirit;
    private bool _knowledgeApplied;
    private readonly bool _isReplacement;
    private decimal _engagedAt=-1m,_totalUptime;
    private decimal _lastManaSample,_spentSinceSample,_lastManaSampleAt;
    private bool _inactive;
    public SimulationActorState Actor { get; }
    public bool IsActive => !_inactive && _engagedAt>=0m && Actor.IsAlive;
    public decimal Uptime => _totalUptime+(_engagedAt>=0m?Math.Max(0m,_context.CurrentTimeSeconds-_engagedAt):0m);
    public bool Died {get;private set;}
    public bool Sacrificed {get;private set;}
    public int SpecialCasts {get;private set;}
    public int FireShieldProcs {get;private set;}
    public int VoidwalkerShields {get;private set;}
    public decimal BonusThreat {get;private set;}
    public decimal SpellDamage {get;private set;}
    public decimal AutoDamage {get;private set;}
    public decimal CriticalHits {get;private set;}
    public decimal Misses {get;private set;}
    public ForeverWarlockDemonProfile Family => _family;
    public WarlockDemonCompanion(WarlockSimRequest request,SimulationContext context,
        SimulationActorState owner,SimulationActorState target,AuraManager auras,
        AutoAttackProcessor autos,AbilityExecutor executor,
        decimal ownerInitialSpellPower,decimal ownerSpirit,
        string actorKey="warlock-pet",string? demonType=null,
        decimal startAtSeconds=0m,bool isReplacement=false,
        AbsorbManager? absorbs=null)
    {
        _request=request;_context=context;_owner=owner;_target=target;
        _auras=auras;_autos=autos;_executor=executor;
        _absorbs=absorbs??new AbsorbManager();
        _family=ForeverWarlockDemons.Get(demonType??request.PetType);
        _isReplacement=isReplacement;
        _tuning=request.DemonTuning;
        _activeDelay=startAtSeconds+_tuning.DemonEngagementDelaySeconds;
        _ownerSpirit=ownerSpirit;
        var ap=200m+Math.Max(0m,owner.Stats.Get("intellect"))*request.Tuning.PetAttackPowerFromIntellect;
        // Existing baseline scaling is retained; the shared factory owns
        // actor registration and optional owner inheritance.
        var (actor,_) = CompanionActorFactory.Create(context,owner,new CompanionDefinition {
            Key=actorKey,OwnerKey=owner.Key,Name="Warlock "+_family.Key,
            // Announced Nov 2: 2 Health per point of the current owner's
            // effective Stamina, instead of the older 7.5 conversion.
            // Applies at actual summon (including replacements) without
            // inventing an unmodeled temporary owner-stat buff source.
            FamilyKey=_family.Key,
            BaseHealth=_tuning.BaseHealth+2m*Math.Max(0m,owner.Stats.Get("stamina")),
            FamilyHealthMultiplier=_family.HealthMultiplier*
                (1m+(_family.IsTemporary?0m:.05m*request.Talents.Rank("fel-vitality"))),
            BaseArmor=_tuning.BaseArmor,FamilyArmorMultiplier=_family.ArmorMultiplier,
            BaseAttackPower=ap*_family.AttackPowerMultiplier,
            OwnerHealthCoefficient=_tuning.OwnerHealthInheritance,
            OwnerArmorCoefficient=_tuning.OwnerArmorInheritance,
            BaseResource=_tuning.BaseMana*_family.ManaMultiplier*
                (1m+(_family.IsTemporary?0m:.05m*request.Talents.Rank("fel-vitality"))),
            ResourceKey="mana",ResourceRegenPerSecond=_tuning.ManaRegenPerSecond
        });
        Actor=actor;
        // Official Forever notes reserve brand bonus threat for tanking demons.
        Actor.Stats.Set("demonic-brand-tank-threat",_family.Key=="voidwalker"?1m:0m);
        _lastManaSample=Actor.Resources["mana"].Current;
        var schoolPower = Math.Max(owner.Stats.Get("fire-spell-power"),
            owner.Stats.Get("shadow-damage") + owner.Stats.Get("shadow-spell-power"));
        Actor.Stats.Set("spell-power",(owner.Stats.Get("spell-power") + schoolPower)*_tuning.OwnerSpellPowerInheritance+
            Warlock70425DamageModifiers.DemonicKnowledgeSpellPower(
                request.Talents.Rank("demonic-knowledge"),owner.Level,true));
        Actor.Stats.Set("intellect",owner.Stats.Get("intellect"));
        foreach(var ability in ForeverWarlockDemonSpellbook.Create(_family,_tuning,
            request.Talents.Rank("improved-felhunter"),
            request.Talents.Rank("improved-imp"),
            request.Talents.Rank("improved-sayaad")))Actor.AddAbility(ability);
        if(_family.HasMeleeAuto)
        {
            var apScale=Actor.Stats.Get("attack-power")*request.Tuning.PetSwingSeconds/14m;
            // Unholy Power is applied to all eligible demon damage at impact
            // by the Warlock roll resolver, avoiding double application.
            _melee=new AutoAttackDefinition {
                Key="pet-melee",Name=_family.Key+" melee",
                SwingIntervalSeconds=request.Tuning.PetSwingSeconds*_family.SwingMultiplier,
                DamageEffect=new AbilityEffectDefinition {
                    Key="damage",EffectType=AbilityEffectTypes.DirectDamage,
                    TargetType=AbilityTargetTypes.Enemy,SchoolKey="physical",
                    ResolutionType=ForeverCombatResolutionTypes.CreatureMeleeAuto,
                    MitigationType=DamageMitigationTypes.Armor,
                    CanMiss=true,CanCrit=true,CanBeDodged=true,CanBeParried=true,
                    MinimumValue=(request.Tuning.PetBaseDamage+apScale),
                    MaximumValue=(request.Tuning.PetBaseDamage+apScale*1.1m)
                }
            };
            // A demon is a creature companion, not a player weapon user.
            // Use the shared creature-auto hit table without claiming an
            // unverified pet-crushing or glancing rule against raid bosses.
            ForeverMeleeAttackProfiles.Apply(_melee.DamageEffect,
                ForeverMeleeAttackProfiles.CreatureAuto);
            _melee.DamageEffect.CanCrush=false;
        }
    }
    /// <summary>
    /// Live owner-derived deltas, without re-inheriting permanent gear or
    /// modifying unrelated demon self-buffs. Existing demon coefficients and
    /// family-specific inheritance rules remain authoritative.
    /// </summary>
    public void ApplyOwnerDynamicDelta(IReadOnlyDictionary<string,decimal> delta)
    {
        if(_inactive || !Actor.IsAlive)return;
        var spell=delta.GetValueOrDefault("spell-power")*
            _tuning.OwnerSpellPowerInheritance;
        if(spell!=0m)
            Actor.Stats.Set("spell-power",Actor.Stats.Get("spell-power")+spell);
        var intellect=delta.GetValueOrDefault("intellect");
        if(intellect!=0m)
            Actor.Stats.Set("intellect",Actor.Stats.Get("intellect")+intellect);
        var attack=intellect*_request.Tuning.PetAttackPowerFromIntellect*
            _family.AttackPowerMultiplier;
        if(attack!=0m)
        {
            Actor.Stats.Set("attack-power",Actor.Stats.Get("attack-power")+attack);
            if(_melee is not null)
            {
                var perSwing=attack*_request.Tuning.PetSwingSeconds/14m;
                _melee.DamageEffect.MinimumValue+=perSwing;
                _melee.DamageEffect.MaximumValue+=perSwing*1.1m;
            }
        }
        var armor=delta.GetValueOrDefault("armor")*
            _tuning.OwnerArmorInheritance*_family.ArmorMultiplier;
        if(armor!=0m)
            Actor.Stats.Set("armor",Actor.Stats.Get("armor")+armor);
        // Nov 2 announced 2 pet Health per point of effective owner
        // Stamina. Preserve the pet's existing health deficit across both
        // temporary buff application and expiration; Fel Vitality and family
        // scaling are the same multipliers used at initial summon.
        var stamina=delta.GetValueOrDefault("stamina")*
            (1m+.03m*_request.Talents.Rank("demonic-embrace"));
        var familyHealth=_family.HealthMultiplier*
            (1m+(_family.IsTemporary?0m:.05m*_request.Talents.Rank("fel-vitality")));
        var changedHealth=(2m*stamina+
            (_tuning.OwnerHealthInheritance*(
                delta.GetValueOrDefault("health")+10m*stamina)))*familyHealth;
        if(changedHealth!=0m)
        {
            var maximum=Math.Max(1m,Actor.MaximumHealth+changedHealth);
            var current=Math.Clamp(Actor.CurrentHealth+changedHealth,0m,maximum);
            Actor.InitializeHealth(maximum,current);
        }
    }

    public ICombatEventProcessor Rotation()
    {
        var p=new RotationProfile {Name="Warlock "+_family.Key+" autocast",
            ClassKey="warlock-demon",RulesetKey="wow-forever",
            SimulationType=SimulationType.Dps};
        var priorities=_family.Key switch {
            "imp" => new[]{"demon-firebolt"},
            "voidwalker" => new[]{"demon-suffering","demon-torment"},
            "succubus" or "incubus" => _request.DemonTargetSusceptibleToSeduction ?
                new[]{"demon-seduction","demon-lash-of-pain"} : new[]{"demon-lash-of-pain"},
            "felhunter" => _request.DemonTargetIsCasting ?
                new[]{"demon-spell-lock","demon-shadow-bite"} :
                _request.DemonTargetHasMagicAura ?
                    new[]{"demon-devour-magic","demon-shadow-bite"} :
                    new[]{"demon-shadow-bite"},
            "infernal" => new[]{"demon-immolation"},
            "doomguard" => new[]{"demon-doom-bolt"},
            _ => Array.Empty<string>()
        };
        for(var i=0;i<priorities.Length;i++)
        {
            var entry=new RotationEntry {Priority=i,AbilityKey=priorities[i]};
            if(priorities[i]=="demon-devour-magic")
                entry.Conditions.Add(new RotationConditionDefinition {
                    ConditionType=RotationConditionTypes.TargetAuraActive,
                    Key="demon-test-magic-buff"
                });
            if(priorities[i]=="demon-seduction")
                entry.Conditions.Add(new RotationConditionDefinition {
                    ConditionType=RotationConditionTypes.TargetAuraMissing,Key="demon-seduction"
                });
            p.Entries.Add(entry);
        }
        return new PriorityRotationExecutor(p,Actor.Key,_target.Key,_executor,
            reactToTargetStateChanges:true,autoAttackProcessor:_autos);
    }
    public void Start(SimulationContext ctx)
    {
        if(!_isReplacement || !_request.ModelReplacementSummon)
            Schedule(ctx,_activeDelay,"demon-engage");
        if(_family.IsTemporary)
            Schedule(ctx,_activeDelay+_tuning.TemporaryDemonDurationSeconds,"demon-despawn");
        if(!_isReplacement){
            if(_request.DemonIncomingDamageAtSeconds.HasValue && _request.DemonIncomingDamageAmount>0m)
                Schedule(ctx,_request.DemonIncomingDamageAtSeconds.Value,"demon-incoming-hit-1");
            if(_request.DemonSecondIncomingDamageAtSeconds.HasValue && _request.DemonSecondIncomingDamageAmount>0m)
                Schedule(ctx,_request.DemonSecondIncomingDamageAtSeconds.Value,"demon-incoming-hit-2");
            if(_request.DemonDeathAtSeconds.HasValue)
                Schedule(ctx,_request.DemonDeathAtSeconds.Value,"demon-death");
            if(_request.DemonSacrificeAtSeconds.HasValue)
                Schedule(ctx,_request.DemonSacrificeAtSeconds.Value,"demon-sacrifice");
            if(_request.VoidwalkerSacrificeAtSeconds.HasValue)
                Schedule(ctx,_request.VoidwalkerSacrificeAtSeconds.Value,
                    "demon-voidwalker-sacrifice");
            if(_request.DemonReplacementAtSeconds.HasValue)
                Schedule(ctx,_request.DemonReplacementAtSeconds.Value,"demon-replaced");
        }
    }
    public void EngageAfterSuccessfulSummon(SimulationContext ctx,decimal completedAt)
    {
        if(!_isReplacement || !_request.ModelReplacementSummon)
            throw new InvalidOperationException("Explicit replacement cast was not configured.");
        Schedule(ctx,completedAt+_tuning.DemonEngagementDelaySeconds,"demon-engage");
    }
    private void Schedule(SimulationContext ctx,decimal time,string key)
    {
        if(time<0m||time>=_request.DurationSeconds)return;
        ctx.ScheduleEvent(new CombatEvent {
            TimeSeconds=time,Type=CombatEventType.RotationDecision,
            SourceActorKey=Actor.Key,TargetActorKey=_target.Key,
            EffectKey=key,IsInternal=true
        });
    }
    private void Engage(decimal now)
    {
        if(_inactive||!Actor.IsAlive||_engagedAt>=0m)return;
        _engagedAt=now;
        _lastManaSampleAt=now;
        RestorePetDependentSpellPower();
        if(_isReplacement)
        {
            // Without Pact, summoning cancels every Sacrifice. With Pact,
            // only resummoning the sacrificed family cancels that buff.
            WarlockSacrificeRules.CancelOnSummon(_context,_auras,_owner,
                _family.Key,_request.Talents.Rank("demonic-pact")>0);
        }
        _auras.ApplyAura(_context,Actor,new AuraDefinition {
            Key="warlock-demon-engaged",Name="Demon engaged",DurationSeconds=_request.DurationSeconds-now
        },_owner.Key,"demon-engage","demon-state");
        if(_family.Key=="imp" && _request.UseImpFireShield)
            _executor.TryStartAbility(_context,Actor.Key,_owner.Key,"demon-fire-shield");
        if(_melee is not null)_autos.Start(_context,Actor.Key,_context.DefaultBossKey,_melee,0m);
        Schedule(_context,now+1m,"demon-mana-regeneration-report");
    }
    private void RestorePetDependentSpellPower()
    {
        if(_knowledgeApplied)return;
        _knowledgeApplied=true;
        ApplyOwnerKnowledgeDelta(1m);
    }
    private void RemovePetDependentSpellPower()
    {
        if(!_knowledgeApplied)return;
        _knowledgeApplied=false;
        ApplyOwnerKnowledgeDelta(-1m);
    }

    private void ApplyOwnerKnowledgeDelta(decimal direction)
    {
        // A demon becomes eligible only when ENGAGED, and the same contribution
        // is removed exactly once when it leaves. Never rebuild all owner
        // effects from the original spell power: doing so overwrites timed
        // equipment buffs and reintroduces already converted live coefficients
        // into Agony and direct spells (double-dipping their spell power).
        var knowledge=Warlock70425DamageModifiers.DemonicKnowledgeSpellPower(
            _request.Talents.Rank("demonic-knowledge"),_owner.Level,true);
        if(knowledge<=0m)return;
        var delta=direction*knowledge;
        _owner.Stats.Add("spell-power",delta);
        // The demon receives Knowledge directly and inherits the owner's
        // resulting spell damage at the same rate as other power changes.
        Actor.Stats.Add("spell-power", delta * _tuning.OwnerSpellPowerInheritance);

        // Existing DoT snapshot definitions stay in the same engine; adjust
        // only the demon-dependent linear component. Effects already using
        // live spell-power stats read the updated owner value at impact/tick
        // and must NOT also receive a change to their base magnitude.
        var zero=ForeverWarlockDpsSpellbook.Create(_request.Specialization,
            _request.Talents,_request.Tuning,0m,_ownerSpirit);
        var one=ForeverWarlockDpsSpellbook.Create(_request.Specialization,
            _request.Talents,_request.Tuning,1m,_ownerSpirit)
            .ToDictionary(x=>x.Key,StringComparer.OrdinalIgnoreCase);
        foreach(var spell in zero)
        {
            if(!_owner.Abilities.TryGetValue(spell.Key,out var running) ||
               !one.TryGetValue(spell.Key,out var unit))continue;
            foreach(var bare in spell.Effects)
            {
                var live=running.Definition.Effects.FirstOrDefault(e=>e.Key==bare.Key);
                var modified=unit.Effects.FirstOrDefault(e=>e.Key==bare.Key);
                if(live is null || modified is null ||
                   !string.IsNullOrWhiteSpace(live.ScalingStatKey))continue;
                var diffMin=modified.MinimumValue-bare.MinimumValue;
                var diffMax=modified.MaximumValue-bare.MaximumValue;
                if(diffMin==0m && diffMax==0m)continue;
                live.MinimumValue=Math.Max(0m,live.MinimumValue+diffMin*delta);
                live.MaximumValue=Math.Max(0m,live.MaximumValue+diffMax*delta);
            }
        }
    }
    private void Leave(decimal now,string reason)
    {
        if(_inactive)return;
        _inactive=true;
        _executor.TryCancelCurrentCast(_context,Actor.Key);
        RemovePetDependentSpellPower();
        if(Sacrificed && _family.Key is "voidwalker" or "felhunter")
            Schedule(_context,now+4m,"demon-sacrifice-regeneration");
        if(_family.Key=="infernal")
            _auras.RemoveAuras(_context,_target,"infernal-immolation",Actor.Key,"demon despawned");
        if(_family.Key=="imp")
            _auras.RemoveAuras(_context,_owner,"warlock-imp-fire-shield",Actor.Key,
                "Imp became unavailable");
        if(_engagedAt>=0m){_totalUptime+=now-_engagedAt;_engagedAt=-1m;}
        _autos.Stop(_context,Actor.Key,"pet-melee");
        _auras.RemoveAuras(_context,Actor,"warlock-demon-engaged",_owner.Key,reason);
        _context.EmitEvent(new CombatEvent {
            TimeSeconds=now,Type=CombatEventType.AuraRemoved,SourceActorKey=Actor.Key,
            TargetActorKey=Actor.Key,AbilityKey=reason,
            Description="Warlock demon "+reason
        });
    }
    public void Process(SimulationContext context,CombatEvent ev)
    {
        var now=ev.TimeSeconds;
        if (ev.Type == CombatEventType.ScriptedTargetStateChanged && ev.EffectKey == SoloBossWindows.Change &&
            IsActive && _melee != null)
        {
            var attack = Actor.AutoAttacks.GetValueOrDefault(_melee.Key);
            var active = context.GetActor(context.DefaultBossKey)?.IsAlive == true;
            if (attack?.IsActive == true && (!active || attack.TargetActorKey != context.DefaultBossKey))
                _autos.Stop(context,Actor.Key,_melee.Key);
            if (active && attack?.IsActive != true)
                _autos.Start(context, Actor.Key, context.DefaultBossKey, _melee);
        }
        // The shared incoming-damage pipeline can kill a demon (Soul Link,
        // encounters, later raid effects). Immediately stop attacks, remove
        // owner-dependent bonuses and exclude all future pet actions.
        if(ev.Type==CombatEventType.ActorDied &&
           ev.TargetActorKey==Actor.Key && !_inactive)
        {
            Died=true;
            Leave(now,"demon-incoming-death");
            return;
        }
        if(ev.Type==CombatEventType.RotationDecision && ev.IsInternal &&
            ev.SourceActorKey==Actor.Key)
        {
            switch(ev.EffectKey){
                case "demon-engage":Engage(now);break;
                case "demon-despawn":Leave(now,"demon-despawn");break;
                case "demon-replaced":Leave(now,"demon-replaced");break;
                case "demon-voidwalker-sacrifice":
                    if(!IsActive || _family.Key!="voidwalker")break;
                    var shield=1930m*(1m+.10m*_request.Talents.Rank("improved-voidwalker"));
                    _absorbs.ApplyAbsorb(context,_owner,"warlock-voidwalker-sacrifice",
                        "Voidwalker Sacrifice",shield,30m,AbsorbStackingMode.Replace,
                        1,Actor.Key,"demon-voidwalker-sacrifice","sacrifice-shield");
                    VoidwalkerShields++;
                    Actor.TakeDamage(Actor.CurrentHealth);
                    Died=true;
                    Leave(now,"voidwalker-sacrifice");
                    context.EmitEvent(new CombatEvent{
                        TimeSeconds=now,Type=CombatEventType.ActorDied,
                        SourceActorKey=Actor.Key,TargetActorKey=Actor.Key,
                        AbilityKey="demon-voidwalker-sacrifice",
                        Description="Voidwalker was consumed to create its owner shield."
                    });
                    break;
                case "demon-sacrifice":
                    if(_request.Talents.Rank("demonic-sacrifice")>0 &&
                        _family.Key is "imp" or "voidwalker" or "succubus" or "incubus" or "felhunter")
                    {
                        Sacrificed=true;Leave(now,"demon-sacrifice");
                        WarlockSacrificeRules.Apply(context,_auras,_owner,
                            _family.Key,"demonic-sacrifice");
                    }
                    break;
                case "demon-mana-regeneration-report":
                    if(!IsActive)break;
                    var manaResource=Actor.Resources["mana"];
                    manaResource.AdvanceTo(now);
                    var currentMana=manaResource.Current;
                    // The source resource is advanced by SimulationContext
                    // before events are dispatched. Reconstruct the credited
                    // amount, but never report more than the regeneration rate
                    // could produce in this sampling interval. This prevents
                    // queued spend events from inflating Imp gains by a whole
                    // Firebolt cost (115 Mana) at boundary timestamps.
                    var elapsed=Math.Max(0m,now-_lastManaSampleAt);
                    var available=Math.Max(0m,currentMana-_lastManaSample+_spentSinceSample);
                    var regen=Math.Min(available,manaResource.RegenerationPerSecond*elapsed);
                    _spentSinceSample=0m;
                    _lastManaSample=currentMana;
                    _lastManaSampleAt=now;
                    if(regen>0m)context.EmitEvent(new CombatEvent {
                        TimeSeconds=now,Type=CombatEventType.ResourceChanged,
                        SourceActorKey=Actor.Key,TargetActorKey=Actor.Key,
                        AbilityKey="demon-mana-regeneration",ResourceKey="mana",
                        Amount=regen,ResourceTotalAfter=currentMana
                    });
                    Schedule(context,now+1m,"demon-mana-regeneration-report");
                    break;
                case "demon-sacrifice-regeneration":
                    if(!Sacrificed || !_owner.ActiveAuras.Any(a=>
                        a.Definition.Key=="demonic-sacrifice-"+_family.Key &&
                        a.IsActiveAt(now)))break;
                    if(_family.Key=="voidwalker"){
                        var mana=_owner.Resources["mana"];
                        var gained=mana.Gain(mana.Maximum*.02m);
                        if(gained>0m)context.EmitEvent(new CombatEvent{
                            TimeSeconds=now,Type=CombatEventType.ResourceChanged,
                            SourceActorKey=_owner.Key,TargetActorKey=_owner.Key,
                            AbilityKey="demonic-sacrifice",ResourceKey="mana",Amount=gained,
                            ResourceTotalAfter=mana.Current
                        });
                    }
                    if(_family.Key=="felhunter"){
                        var healed=_owner.Heal(_owner.MaximumHealth*.03m);
                        if(healed>0m)context.EmitEvent(new CombatEvent{
                            TimeSeconds=now,Type=CombatEventType.Healing,
                            SourceActorKey=_owner.Key,TargetActorKey=_owner.Key,
                            AbilityKey="demonic-sacrifice",Amount=healed
                        });
                    }
                    Schedule(context,now+4m,"demon-sacrifice-regeneration");
                    break;
                case "demon-incoming-hit-1":
                case "demon-incoming-hit-2":
                    if(!IsActive)break;
                    var configured=ev.EffectKey=="demon-incoming-hit-1"?
                        _request.DemonIncomingDamageAmount:_request.DemonSecondIncomingDamageAmount;
                    var masterRank=_request.Talents.Rank("master-demonologist");
                    var masterReduction=(_family.Key=="voidwalker" &&
                        _request.DemonIncomingDamageSchool=="physical" ||
                        _family.Key=="felhunter" &&
                        _request.DemonIncomingDamageSchool!="physical") ?
                        .02m*masterRank : 0m;
                    var mitigated=configured*(1m-masterReduction);
                    var inflicted=Actor.TakeDamage(mitigated);
                    context.EmitEvent(new CombatEvent {
                        TimeSeconds=now,Type=CombatEventType.Damage,
                        SourceActorKey=_target.Key,TargetActorKey=Actor.Key,
                        AbilityKey="scripted-demon-incoming-hit",
                        EffectKey=ev.EffectKey,SchoolKey=_request.DemonIncomingDamageSchool,
                        ResultKey="hit",Amount=inflicted,RawAmount=configured,
                        MitigatedAmount=configured-mitigated,
                        Description="Configured damage to active Warlock companion."
                    });
                    if(!Actor.IsAlive)
                    {
                        Died=true;
                        Leave(now,"demon-incoming-death");
                        context.EmitEvent(new CombatEvent {
                            TimeSeconds=now,Type=CombatEventType.ActorDied,
                            SourceActorKey=_target.Key,TargetActorKey=Actor.Key,
                            Description="Warlock companion died from configured damage."
                        });
                    }
                    else if(now+.01m<_request.DurationSeconds)
                        context.ScheduleEvent(new CombatEvent {
                            TimeSeconds=now+.01m,Type=CombatEventType.RotationDecision,
                            SourceActorKey=_owner.Key,TargetActorKey=_target.Key,
                            IsInternal=true,Description="Pet health changed"
                        });
                    break;
                case "demon-death":
                    if(Actor.IsAlive){Actor.TakeDamage(Actor.CurrentHealth);Died=true;}
                    Leave(now,"demon-death");
                    context.EmitEvent(new CombatEvent {
                        TimeSeconds=now,Type=CombatEventType.ActorDied,
                        SourceActorKey=_target.Key,TargetActorKey=Actor.Key,
                        Description="Scripted Warlock demon death"
                    });
                    break;
            }
        }
        // Fire Shield rank 5 (11771): only a real scripted physical hit to
        // the protected Warlock retaliates. The enemy remains the damage
        // target; this is not free periodic DPS against a passive dummy.
        if(IsActive && _family.Key=="imp" && ev.Type==CombatEventType.Damage &&
           ev.SourceActorKey==_target.Key && ev.TargetActorKey==_owner.Key &&
           ev.SchoolKey=="physical" && ev.ResultKey=="hit" && ev.Amount is >0m &&
           _owner.ActiveAuras.Any(a=>a.Definition.Key=="warlock-imp-fire-shield" &&
               a.SourceActorKey==Actor.Key && a.IsActiveAt(now)) && _target.IsAlive)
        {
            var improved=1m+.10m*_request.Talents.Rank("improved-imp");
            var permanentPower=WarlockSimRunner.PermanentDemonMultiplier(_request);
            var activeMaster=Warlock70425DamageModifiers.Multiplier(
                Actor.Key,"demon-fire-shield","fire",CombatEffectDeliveryType.Direct,
                false,_family.Key,
                _request.Talents.Rank("master-demonologist"),
                _request.Talents.Rank("soul-link")>0,0);
            var raw=13m*improved*permanentPower*activeMaster;
            var actual=_target.TakeDamage(raw);
            if(actual>0m)
            {
                FireShieldProcs++;
                context.EmitEvent(new CombatEvent {
                    TimeSeconds=now,Type=CombatEventType.Damage,
                    SourceActorKey=Actor.Key,TargetActorKey=_target.Key,
                    AbilityKey="demon-fire-shield",EffectKey="imp-fire-shield-reflect",
                    SchoolKey="fire",ResultKey="hit",RawAmount=raw,Amount=actual,
                    Description="Imp Fire Shield retaliated against a physical strike."
                });
            }
        }
        if(ev.SourceActorKey!=Actor.Key)return;
        // Count ability Mana spending when the completed cast reaches the
        // companion processor: AbilityExecutor has already deducted the cost.
        // Its ResourceChanged notification is queued separately and can arrive
        // AFTER the same-timestamp regeneration sampler. Tracking that later
        // event used to shift a 115-Mana Firebolt into the next interval.
        if(ev.Type==CombatEventType.AbilityCastCompleted &&
            ev.AbilityKey is not null &&
            Actor.Abilities.TryGetValue(ev.AbilityKey,out var finishedAbility))
            _spentSinceSample+=finishedAbility.Definition.ResourceCosts
                .Where(c=>c.ResourceKey=="mana").Sum(c=>c.Amount);
        if(ev.Type==CombatEventType.Damage)
        {
            if(ev.AbilityKey=="pet-melee")AutoDamage+=ev.Amount??0m;
            else SpellDamage+=ev.Amount??0m;
            if(ev.IsCritical)CriticalHits++;
            if(ev.ResultKey is "miss" or "dodge" or "parry")Misses++;
        }
        if(ev.Type==CombatEventType.AbilityCastCompleted)
        {
            SpecialCasts++;
            if(ev.AbilityKey is "demon-torment" or "demon-suffering")
            {
                var amount=ev.AbilityKey=="demon-torment"?
                    _tuning.VoidwalkerTormentThreat:_tuning.VoidwalkerSufferingThreat;
                // Current Forever 70532 Improved Voidwalker ranks 1-3:
                // 10/20/30% effectiveness of Torment and Suffering.
                amount*=1m+.10m*_request.Talents.Rank("improved-voidwalker");
                ThreatManipulator.Apply(context,_target,Actor,
                    ThreatManipulationOperationTypes.Add,amount);
                BonusThreat+=amount;
                context.EmitEvent(new CombatEvent {
                    TimeSeconds=now,Type=CombatEventType.ThreatChanged,
                    SourceActorKey=Actor.Key,TargetActorKey=_target.Key,
                    AbilityKey=ev.AbilityKey,Amount=amount,
                    Description="Voidwalker bonus threat"
                });
            }
            if(ev.AbilityKey=="demon-devour-magic" && _request.DemonTargetHasMagicAura)
            {
                // Rank-4 level-60 Devour Magic heals the Felhunter only if a
                // real magic effect was purged. The 70532 base value is 618.
                var devoured=_auras.RemoveAuras(context,_target,
                    "demon-test-magic-buff",_target.Key,"devoured");
                if(devoured>0)
                {
                    var rawHeal=618m*(1m+.10m*_request.Talents.Rank("improved-felhunter"));
                    var effective=Actor.Heal(rawHeal);
                    context.EmitEvent(new CombatEvent {
                        TimeSeconds=now,Type=CombatEventType.Healing,
                        SourceActorKey=Actor.Key,TargetActorKey=Actor.Key,
                        AbilityKey="demon-devour-magic",
                        EffectKey="devour-magic-pet-healing",
                        Amount=effective,RawAmount=rawHeal,
                        OverhealingAmount=rawHeal-effective,
                        Description="Felhunter Devour Magic restored health after an actual purge."
                    });
                }
            }
            if(ev.AbilityKey=="demon-seduction")
                _auras.ApplyAura(context,_target,new AuraDefinition {
                    Key="demon-seduction",Name="Seduction",
                    DurationSeconds=15m*(1m+.10m*_request.Talents.Rank("improved-sayaad"))
                },Actor.Key,"demon-seduction","demon-control");
            if(ev.AbilityKey=="demon-spell-lock")
                _auras.ApplyAura(context,_target,new AuraDefinition {
                    Key="demon-spell-lock",Name="Spell Lock",DurationSeconds=3m
                },Actor.Key,"demon-spell-lock","demon-silence");
        }
    }
}

public sealed class WarlockDemonThreat(int improvedHealthFunnelRank=0) : IThreatGenerationResolver
{
    // Reuse shared effective-healing threat distribution. Its 0.5 coefficient
    // is numerically provisional until Forever encounter logs establish it.
    private static readonly WarcraftSim.Core.Simulation.Healing.HealingThreatResolver HealingThreat = new();

    public IReadOnlyList<ThreatGenerationContribution> Resolve(SimulationContext ctx,CombatEvent e)
    {
        if(e.Type==CombatEventType.Healing && e.SourceActorKey=="warlock")
        {
            var factor=1m-(ctx.GetActor("warlock")?.Stats.Get(
                "warlock-suppression-threat-reduction") ?? 0m);
            return HealingThreat.Resolve(ctx,e).Select(x=>new ThreatGenerationContribution{
                ThreatOwnerActorKey=x.ThreatOwnerActorKey,
                ThreatSourceActorKey=x.ThreatSourceActorKey,
                Amount=x.Amount*factor*(e.AbilityKey=="health-funnel" ?
                    Math.Max(0m,1m-.5m*improvedHealthFunnelRank) : 1m)
            }).ToList();
        }
        if(e.Type!=CombatEventType.Damage||e.Amount is not >0m ||
            e.SourceActorKey is null||e.TargetActorKey is null ||
            ctx.GetActor(e.SourceActorKey)?.TeamKey!="raid" ||
            ctx.GetActor(e.TargetActorKey)?.TeamKey!="enemy")return [];
        return [new ThreatGenerationContribution {
            ThreatOwnerActorKey=e.TargetActorKey,ThreatSourceActorKey=e.SourceActorKey,
            // Current tooltip confirms high Searing Pain threat. The 2x legacy
            // multiplier remains provisional until measured in the Forever client.
            Amount=e.Amount.Value*
                (e.SourceActorKey=="warlock" ?
                    1m - (ctx.GetActor("warlock")?.Stats.Get("warlock-suppression-threat-reduction") ?? 0m) :
                    1m) *
                (e.SourceActorKey=="warlock" && e.AbilityKey=="searing-pain" ?
                2m * (1m - (ctx.GetActor("warlock")?.Stats.Get("demonic-brand-threat-reduction") ?? 0m)) :
                e.AbilityKey=="demonic-brand-shadow" &&
                    ctx.GetActor(e.SourceActorKey)?.Stats.Get("demonic-brand-tank-threat")>0m ? 2m : 1m)
        }];
    }
}
