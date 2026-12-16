using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Core.Simulation.Engine;
using WarcraftSim.Data.Forever.Items;

namespace WarcraftSim.Api.Simulation;

/// <summary>
/// Shared solo item policy. It never manufactures resources directly: successful
/// uses execute real AbilityDefinition effects in the same encounter event queue.
/// The normal ability engine enforces item cooldown groups and actor input locks.
/// Only equipped/prepared inventory is counted; each run has fresh state.
/// </summary>
public sealed class CombatUseItemProcessor : ICombatEventProcessor
{
    private readonly CombatUseItemsOptions _options;
    private readonly AbilityExecutor _executor;
    private readonly string _actorKey;
    private readonly string _targetKey;
    private readonly bool _timedCaster;
    private sealed record TimedChoice(string Key, decimal Mean, decimal HealthCost, decimal Threshold,
        decimal[] Times, decimal SpellPower = 0m);
    private readonly List<TimedChoice> _timedChoices = [];
    private readonly HashSet<decimal> _manaWakeups = [];
    private string? _pendingTimedItem;
    private const string ManaWake = "combat-use-mana-ready";
    private readonly decimal _potionMultiplier;
    private readonly Dictionary<string, int> _remaining = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _uses = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, decimal> _maximumRestoration = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, int> Uses => _uses;
    public IReadOnlyDictionary<string, int> Remaining => _remaining;
    public IReadOnlyList<string> SelectionReasons => _selectionReasons;
    private readonly List<string> _selectionReasons = [];

    public CombatUseItemProcessor(CombatUseItemsOptions options, AbilityExecutor executor,
        SimulationActorState actor, string targetKey, string classKey, string? enemyType = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
        _actorKey = actor.Key;
        _targetKey = targetKey;
        _options.Validate(classKey.ToLowerInvariant());
        Add(ForeverCombatItemCatalog.ManaRuby, options.ManaRubyCharges);
        Add(ForeverCombatItemCatalog.ManaCitrine, options.ManaCitrineCharges);
        Add(ForeverCombatItemCatalog.ManaJade, options.ManaJadeCharges);
        Add(ForeverCombatItemCatalog.ManaAgate, options.ManaAgateCharges);
        Add(ForeverCombatItemCatalog.MajorSpellblastingPotion, options.MajorSpellblastingPotionCharges);
        Add(ForeverCombatItemCatalog.SuperiorSpellblastingPotion, options.SuperiorSpellblastingPotionCharges);
        Add(ForeverCombatItemCatalog.MajorManaPotion, options.MajorManaPotionCharges);
        Add(ForeverCombatItemCatalog.SuperiorManaPotion, options.SuperiorManaPotionCharges);
        Add(ForeverCombatItemCatalog.SuperiorHealingPotion, options.SuperiorHealingPotionCharges);
        Add(ForeverCombatItemCatalog.MinorHealthstone, options.MinorHealthstoneCharges);
        Add(ForeverCombatItemCatalog.LesserHealthstone, options.LesserHealthstoneCharges);
        Add(ForeverCombatItemCatalog.Healthstone, options.HealthstoneCharges);
        Add(ForeverCombatItemCatalog.GreaterHealthstone, options.GreaterHealthstoneCharges);
        Add(ForeverCombatItemCatalog.MajorHealthstone, options.MajorHealthstoneCharges);
        Add(ForeverCombatItemCatalog.DarkRune, options.DarkRuneCharges);
        Add(ForeverCombatItemCatalog.DemonicRune, options.DemonicRuneCharges);
        Add(ForeverCombatItemCatalog.MightyRagePotion, options.MightyRagePotionCharges);
        Add(ForeverCombatItemCatalog.MajorHealingPotion, options.MajorHealingPotionCharges);
        Add(ForeverCombatItemCatalog.ThoriumGrenade, options.ThoriumGrenadeCharges);
        Add(ForeverCombatItemCatalog.IronGrenade, options.IronGrenadeCharges);
        Add(ForeverCombatItemCatalog.CrystalCharge, options.CrystalChargeCharges);
        if (string.Equals(enemyType, "undead", StringComparison.OrdinalIgnoreCase))
            Add(ForeverCombatItemCatalog.StratholmeHolyWater, options.StratholmeHolyWaterCharges);
        Add(ForeverCombatItemCatalog.DenseDynamite, options.DenseDynamiteCharges);
        Add(ForeverCombatItemCatalog.GoblinSapperCharge, options.GoblinSapperCharges);
        var mage = classKey.Equals("mage", StringComparison.OrdinalIgnoreCase);
        _timedCaster = mage || classKey.Equals("warlock", StringComparison.OrdinalIgnoreCase);
        _potionMultiplier = mage &&
            actor.Stats.Get(ForeverMageCasterEquipment.PotionBonus) == 20m ? 1.20m : 1m;
        var catalog = ForeverCombatItemCatalog.CreateAll();
        foreach (var definition in catalog.Where(a => _remaining.ContainsKey(a.Key)))
        {
            // Each call to CreateAll returns fresh abilities. Scale once,
            // before the scheduler records the no-overcap thresholds.
            if (definition.Key is ForeverCombatItemCatalog.MajorManaPotion or
                ForeverCombatItemCatalog.SuperiorManaPotion or ForeverCombatItemCatalog.MajorHealingPotion or
                ForeverCombatItemCatalog.SuperiorHealingPotion)
                foreach (var effect in definition.Effects)
                {
                    effect.MinimumValue *= _potionMultiplier;
                    effect.MaximumValue *= _potionMultiplier;
                }
            // Pull the maximum directly from executable ability data. Avoid
            // maintaining a competing set of potion/gem ranges in the scheduler.
            foreach(var effect in definition.Effects.Where(x=>
                x.EffectType==AbilityEffectTypes.ResourceChange &&
                x.ResourceChangeOperation==ResourceChangeOperationTypes.Gain ||
                x.EffectType==AbilityEffectTypes.DirectHealing))
                _maximumRestoration[definition.Key]=Math.Max(
                    _maximumRestoration.GetValueOrDefault(definition.Key),effect.MaximumValue);
            var gain = definition.Effects.FirstOrDefault(e => e.ResourceKey == "mana" &&
                e.EffectType == AbilityEffectTypes.ResourceChange &&
                e.ResourceChangeOperation == ResourceChangeOperationTypes.Gain);
            var power = ForeverCombatItemCatalog.SpellblastingPower(definition.Key);
            var times = options.ManaItemTimings.Where(t => t.ItemKey == definition.Key)
                .Select(t => t.TimeSeconds).Order().ToArray();
            if (power > 0m)
                _timedChoices.Add(new(definition.Key,0m,0m,100m,times,power));
            else if (gain != null)
            {
                var threshold = definition.Key switch {
                    ForeverCombatItemCatalog.MajorManaPotion => options.MajorManaPotionBelowManaPercent,
                    ForeverCombatItemCatalog.SuperiorManaPotion => options.SuperiorManaPotionBelowManaPercent,
                    ForeverCombatItemCatalog.DarkRune or ForeverCombatItemCatalog.DemonicRune => options.RuneBelowManaPercent,
                    _ => options.ManaRubyBelowManaPercent
                };
                var cost = definition.Effects.FirstOrDefault(e => e.EffectType == AbilityEffectTypes.HealthChange);
                _timedChoices.Add(new(definition.Key,(gain.MinimumValue+gain.MaximumValue)/2m,
                    cost == null ? 0m : (cost.MinimumValue+cost.MaximumValue)/2m,threshold,times));
            }
            actor.AddAbility(definition);
        }
    }

    private void Add(string key, int charges)
    {
        if (charges > 0 && !_options.DisabledItemKeys.Contains(key, StringComparer.OrdinalIgnoreCase))
            _remaining.Add(key, charges);
    }

    // Item effectiveness values are expectations from the current catalog's
    // fixed damage/resource ranges, not unverified live-server hit estimates.
    // Scoring is performed for every decision, after checking cooldown and inventory.
    private bool Available(string key, SimulationActorState actor, decimal now)
    {
        if (!_remaining.TryGetValue(key, out var count) || count <= 0 ||
            !actor.Abilities.TryGetValue(key, out var state))
            return false;
        var definition = state.Definition;
        return state.IsReady(now) &&
            actor.IsSharedCooldownReady(definition.SharedCooldownGroupKey, now);
    }

    // Reserve the next deficit for shorter cooldowns, even before their
    // full roll fits. An unsafe rune or an exhausted manual plan cannot block
    // the robe. The shared cooldown also covers unused lower-rank gems.
    internal bool ReserveManaForConsumables(SimulationActorState actor, decimal now)
    {
        if (_pendingTimedItem != null) return true;
        foreach (var choice in _timedChoices)
        {
            if (choice.SpellPower > 0m || !Available(choice.Key,actor,now) ||
                _maximumRestoration[choice.Key] > actor.Resources["mana"].Maximum) continue;
            if (choice.HealthCost > 0m && actor.CurrentHealth <= _options.MinimumHealthToUseRune + 1000m)
                continue;
            if (choice.Times.Length > 0)
            {
                var used = _uses.GetValueOrDefault(choice.Key);
                if (used >= choice.Times.Length || choice.Times[used] > now) continue;
            }
            return true;
        }
        return false;
    }

    // Wake the item scheduler independently of spell priority. A Mage can run
    // out of mana with no future cast to wake the rotation at cooldown expiry.
    private void Wake(SimulationContext context, decimal at)
    {
        if (at >= context.Options.DurationSeconds || !_manaWakeups.Add(at)) return;
        context.ScheduleEvent(new CombatEvent {
            TimeSeconds=at, Type=CombatEventType.EquipmentEffectActivation,
            SourceActorKey=_actorKey, EffectKey=ManaWake, IsInternal=true
        });
    }

    public void Process(SimulationContext context, CombatEvent ev)
    {
        if (_actorKey == "warlock" && ev.TargetActorKey == _actorKey && ev.AbilityKey != null &&
            ev.Type is CombatEventType.AuraApplied or CombatEventType.AuraRemoved)
        {
            var power = ForeverCombatItemCatalog.SpellblastingPower(ev.AbilityKey);
            if (power > 0m)
                context.GetActor(_actorKey)!.Stats.Add("spell-power", ev.Type == CombatEventType.AuraApplied ? power : -power);
        }
        if (_timedCaster && _timedChoices.Count > 0 && ev.Type == CombatEventType.SimulationStarted)
        {
            foreach (var choice in _timedChoices)
                foreach (var time in choice.Times) Wake(context,time);
            return;
        }
        if (!string.Equals(ev.SourceActorKey, _actorKey, StringComparison.OrdinalIgnoreCase)) return;
        if (_timedCaster && _timedChoices.Count > 0 && ev.Type == CombatEventType.ResourceChanged &&
            ev.ResourceKey == "mana" && ev.Amount < 0m)
        {
            // The deficit can first become large enough on a spend that
            // leaves the actor unable to cast anything else.
            Wake(context,context.CurrentTimeSeconds);
            return;
        }
        if (_pendingTimedItem != null && ev.AbilityKey == _pendingTimedItem &&
            ev.Type is CombatEventType.AbilityCastCompleted or CombatEventType.AbilityCastCancelled)
        {
            _pendingTimedItem = null;
            Wake(context,context.CurrentTimeSeconds);
            return;
        }
        var manaOnly = ev.Type == CombatEventType.EquipmentEffectActivation && ev.EffectKey == ManaWake;
        if (manaOnly) _manaWakeups.Remove(context.CurrentTimeSeconds);
        if (!manaOnly && ev.Type != CombatEventType.RotationDecision) return;
        var actor = context.GetActor(_actorKey);
        if (actor is null || !actor.IsAlive) return;
        var now = context.CurrentTimeSeconds;
        actor.Resources.TryGetValue("mana", out var mana);
        decimal deficit = mana is null ? 0m : Math.Max(0m, mana.Maximum - mana.Current);
        decimal manaPercent = mana is { Maximum: > 0m } ? mana.Current * 100m / mana.Maximum : 100m;
        decimal rage = actor.Resources.TryGetValue("rage", out var rageState) ? rageState.Current : 100m;
        bool FitsMaximum(string item,decimal missing) =>
            _options.RestorationPolicy=="legacy-half-mean" ||
            missing>=_maximumRestoration.GetValueOrDefault(item,decimal.MaxValue);

        // Rank due manual uses first. Recheck every candidate against actual
        // capacity, including potion amplification, after the last gain settles.
        if (_pendingTimedItem != null) return;
        if (mana != null && _timedChoices.Count > 0)
        {
            var candidates = new List<(TimedChoice Choice, decimal Due, decimal Useful)>();
            foreach (var choice in _timedChoices)
            {
                var key = choice.Key;
                if (_remaining[key] <= 0 || !actor.Abilities.TryGetValue(key,out var state)) continue;
                var used = _uses.GetValueOrDefault(key);
                var manual = choice.Times.Length != 0;
                if (manual ? used >= choice.Times.Length || choice.Times[used] > now
                    : manaPercent > choice.Threshold) continue;
                if (choice.HealthCost > 0m && actor.CurrentHealth <= _options.MinimumHealthToUseRune + 1000m)
                    continue;
                var useful = Math.Min(deficit,choice.Mean);
                if (choice.SpellPower == 0m && (_timedCaster || _options.RestorationPolicy != "legacy-half-mean"))
                {
                    if (deficit < _maximumRestoration[key]) continue;
                }
                else if (useful < choice.Mean / 2m) continue;
                if (_timedCaster)
                {
                    var next = Math.Max(Math.Max(actor.CastReadyAtSeconds,actor.OffGlobalCooldownInputReadyAtSeconds),
                        Math.Max(state.GetNextReadyTime(now),
                            actor.GetSharedCooldownReadyAt(state.Definition.SharedCooldownGroupKey,now)));
                    if (next > now) { Wake(context,next); continue; }
                }
                if (Available(key,actor,now))
                    candidates.Add((choice,manual ? choice.Times[used] : decimal.MaxValue,useful));
            }
            foreach (var (choice,due,useful) in candidates.OrderBy(c=>c.Due)
                .ThenByDescending(c=>c.Choice.SpellPower).ThenByDescending(c=>c.Useful).ThenBy(c=>c.Choice.HealthCost)
                .ThenBy(c=>c.Choice.Key,StringComparer.Ordinal))
            {
                var timing = due == decimal.MaxValue ? "automatic" : $"requested at {due:0.###}s";
                var reason = choice.SpellPower > 0m
                    ? $"{timing}, +{choice.SpellPower} spell damage for 30s"
                    : $"{timing}, mana deficit {deficit:0}, expected useful recovery {useful:0}, health cost expectation {choice.HealthCost:0}";
                if (!Try(choice.Key,true,context,reason))
                    continue;
                // Multiple simultaneous requests must never spend against
                // the same pre-restoration balance.
                if (_timedCaster) _pendingTimedItem = choice.Key;
                return;
            }
        }
        if (manaOnly) return;

        // The strongest prepared Healthstone that fits; cooldown category is
        // shared with mana gems but independent of the combat-potion group.
        var healthMissing=Math.Max(0m,actor.MaximumHealth-actor.CurrentHealth);
        if(actor.MaximumHealth>0m &&
           actor.CurrentHealth*100m/actor.MaximumHealth<=_options.HealthstoneBelowHealthPercent)
        {
            foreach(var key in new[]{ForeverCombatItemCatalog.MajorHealthstone,
                ForeverCombatItemCatalog.GreaterHealthstone,
                ForeverCombatItemCatalog.Healthstone,
                ForeverCombatItemCatalog.LesserHealthstone,
                ForeverCombatItemCatalog.MinorHealthstone})
                if(Available(key,actor,now) && FitsMaximum(key,healthMissing) &&
                   Try(key,true,context,
                       "Health deficit "+healthMissing.ToString("0")+"; "+_options.RestorationPolicy))
                    return;
        }
        if (actor.MaximumHealth > 0m && Try(ForeverCombatItemCatalog.MajorHealingPotion,
                actor.CurrentHealth * 100m / actor.MaximumHealth <=
                    _options.MajorHealingPotionBelowHealthPercent &&
                actor.MaximumHealth-actor.CurrentHealth >= 1050m * _potionMultiplier &&
                (FitsMaximum(ForeverCombatItemCatalog.MajorHealingPotion,
                    actor.MaximumHealth-actor.CurrentHealth) ||
                    _options.AllowEmergencyHealingOvercap),context,
                "Health deficit "+(actor.MaximumHealth-actor.CurrentHealth).ToString("0")+
                "; "+_options.RestorationPolicy+
                (_options.AllowEmergencyHealingOvercap?" (emergency exception enabled)":""))) return;
        if (actor.MaximumHealth > 0m && Try(ForeverCombatItemCatalog.SuperiorHealingPotion,
                actor.CurrentHealth * 100m / actor.MaximumHealth <=
                    _options.SuperiorHealingPotionBelowHealthPercent &&
                actor.MaximumHealth-actor.CurrentHealth >= 700m * _potionMultiplier &&
                (FitsMaximum(ForeverCombatItemCatalog.SuperiorHealingPotion,
                    actor.MaximumHealth-actor.CurrentHealth) ||
                    _options.AllowEmergencyHealingOvercap),context,
                "Health deficit "+(actor.MaximumHealth-actor.CurrentHealth).ToString("0")+
                "; "+_options.RestorationPolicy)) return;
        if (rageState is not null && Try(ForeverCombatItemCatalog.MightyRagePotion,
                rage <= _options.MightyRageBelowRage &&
                FitsMaximum(ForeverCombatItemCatalog.MightyRagePotion,
                    Math.Max(0m,rageState.Maximum-rage)),
                context,"Rage deficit "+(rageState.Maximum-rage).ToString("0")+
                "; "+_options.RestorationPolicy)) return;

        if (now < _options.FirstExplosiveUseSeconds) return;
        // Expected single-target damage; shared engine cooldown guarantees
        // at most one explosive activation. Sapper has an additional personal
        // 5 minute cooldown and a self-damage safety requirement.
        var explosives = new List<(string Key,decimal ExpectedDamage)>();
        if (Available(ForeverCombatItemCatalog.GoblinSapperCharge,actor,now) &&
            actor.CurrentHealth > _options.MinimumHealthToUseSapper + 625m)
            explosives.Add((ForeverCombatItemCatalog.GoblinSapperCharge,600m));
        if (Available(ForeverCombatItemCatalog.ThoriumGrenade,actor,now))
            explosives.Add((ForeverCombatItemCatalog.ThoriumGrenade,400m));
        if (Available(ForeverCombatItemCatalog.IronGrenade,actor,now))
            explosives.Add((ForeverCombatItemCatalog.IronGrenade,175m));
        if (Available(ForeverCombatItemCatalog.CrystalCharge,actor,now))
            explosives.Add((ForeverCombatItemCatalog.CrystalCharge,450m));
        if (Available(ForeverCombatItemCatalog.StratholmeHolyWater,actor,now))
            explosives.Add((ForeverCombatItemCatalog.StratholmeHolyWater,500m));
        if (Available(ForeverCombatItemCatalog.DenseDynamite,actor,now))
            explosives.Add((ForeverCombatItemCatalog.DenseDynamite,400m));
        foreach(var choice in explosives.OrderByDescending(x=>x.ExpectedDamage)
                     .ThenBy(x=>x.Key,StringComparer.Ordinal))
            if(Try(choice.Key,true,context,
                $"expected damage per target {choice.ExpectedDamage:0}; shared explosive cooldown; health safety checked"))
                return;
    }

    private bool Try(string key, bool condition, SimulationContext context, string? reason = null)
    {
        if (!condition || !_remaining.TryGetValue(key, out var count) || count <= 0)
            return false;
        var result = _executor.TryStartAbility(context, _actorKey, _targetKey, key);
        if (!result.Success) return false;
        _remaining[key] = count - 1;
        _uses[key] = _uses.GetValueOrDefault(key) + 1;
        if(reason is not null) _selectionReasons.Add($"{context.CurrentTimeSeconds:0.###}s {key}: {reason}");
        return true;
    }
}
