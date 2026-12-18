using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Core.Simulation.Healing;

/// <summary>
/// Class-neutral continuous-rate approximation of the five-second rule.
/// Spirit regen is suppressed for five seconds after a completed mana spell;
/// Mp5 is always available; talents can retain some Spirit regen while casting.
/// In the future, discrete 2-second mana ticks can replace this approximation.
/// </summary>
public sealed class FiveSecondManaRegenerationProcessor : ICombatEventProcessor
{
    public const string WakeKey = "five-second-mana-rule-expiry";
    private readonly string _actorKey;
    private readonly decimal _spiritPerSecond;
    private readonly Func<decimal>? _additionalSpiritPerSecond;
    private readonly decimal _mp5PerSecond;
    private readonly decimal _castingSpiritFraction;
    // Optional class-specific additive casting regen (e.g. Improved
    // Stormstrike). Null preserves every existing caster's five-second rule.
    private readonly Func<decimal>? _additionalCastingSpiritFraction;
    // Optional external talent buff that increases the Spirit regeneration
    // rate itself, rather than the fraction retained while casting.
    private readonly Func<decimal>? _spiritRegenMultiplier;
    // Opt-in for classes whose paid channels retain the casting rate past 5s.
    public bool SuppressDuringPaidChannels { get; init; }
    // WoWSims Forever buffs_auto_gen.go, 29166 AllManaRegen. Older profiles
    // retain their Spirit-only multiplier.
    public bool InnervateIncludesMp5 { get; init; }
    // Energized affects both MP5 and Spirit and is replaced by Innervate.
    public Func<decimal>? ManaRegenMultiplier { get; init; }
    private decimal InnervatedMp5PerSecond => _mp5PerSecond * (InnervateIncludesMp5 ? 5m : 1m);
    private Guid? _paidChannel;
    private string? _lastPaidAbility;
    private decimal _lastSpendAt = decimal.MinValue;

    public FiveSecondManaRegenerationProcessor(string actorKey, decimal spiritRegenPerSecond,
        decimal mp5, decimal castingSpiritFraction,
        Func<decimal>? additionalCastingSpiritFraction = null,
        Func<decimal>? spiritRegenMultiplier = null, Func<decimal>? additionalSpiritPerSecond = null)
    {
        ValidateConfiguration(actorKey, spiritRegenPerSecond, mp5, castingSpiritFraction);
        _actorKey = actorKey;
        _spiritPerSecond = spiritRegenPerSecond;
        _mp5PerSecond = mp5 / 5m;
        _castingSpiritFraction = castingSpiritFraction;
        _additionalCastingSpiritFraction = additionalCastingSpiritFraction;
        _spiritRegenMultiplier=spiritRegenMultiplier;
        _additionalSpiritPerSecond=additionalSpiritPerSecond;
    }

    public static void ValidateConfiguration(string actorKey, decimal spiritRegenPerSecond,
        decimal mp5, decimal castingSpiritFraction)
    {
        if (string.IsNullOrWhiteSpace(actorKey) || spiritRegenPerSecond < 0m || mp5 < 0m ||
            castingSpiritFraction is < 0m or > 1m)
            throw new ArgumentException("Invalid five-second rule configuration.");
    }

    public decimal NormalRate { get; private set; }
    public decimal InnervatedRate { get; private set; }

    public void Initialize(SimulationContext context)
    {
        var mana = context.GetActor(_actorKey)?.Resources.GetValueOrDefault("mana");
        if (mana is not null) mana.RegenerationPerSecond = NormalRate = _mp5PerSecond + _spiritPerSecond;
        InnervatedRate = InnervatedMp5PerSecond + 5m * _spiritPerSecond;
    }

    public void RefreshRate(SimulationContext context)
    {
        var mana = context.GetActor(_actorKey)?.Resources.GetValueOrDefault("mana");
        if (mana is null) return;
        mana.AdvanceTo(context.CurrentTimeSeconds);
        var insideFiveSecondRule = _paidChannel.HasValue || context.CurrentTimeSeconds < _lastSpendAt + 5m;
        var fraction = insideFiveSecondRule
            ? Math.Clamp(_castingSpiritFraction +
                (_additionalCastingSpiritFraction?.Invoke() ?? 0m), 0m, 1m)
            : 1m;
        // Innervate also overrides the five-second rule.
        var innervate = context.GetActor(_actorKey)?.ActiveAuras.Any(a =>
            a.Definition.Key == "druid-innervate" &&
            a.IsActiveAt(context.CurrentTimeSeconds)) == true;
        var spirit = Math.Max(0m, _spiritPerSecond + (_additionalSpiritPerSecond?.Invoke() ?? 0m));
        var multiplier = Math.Max(0m, _spiritRegenMultiplier?.Invoke() ?? 1m);
        NormalRate = (_mp5PerSecond + spirit * fraction * multiplier) * (ManaRegenMultiplier?.Invoke() ?? 1m);
        InnervatedRate = InnervatedMp5PerSecond + spirit * 5m * multiplier;
        var rate = innervate ? InnervatedRate : NormalRate;
        if (rate != mana.RegenerationPerSecond)
        {
            mana.SettleThrough(context.CurrentTimeSeconds);
            mana.RegenerationPerSecond = rate;
        }
    }

    public void Process(SimulationContext context, CombatEvent e)
    {
        if (e.Type is CombatEventType.AuraApplied or CombatEventType.AuraRemoved &&
            string.Equals(e.TargetActorKey, _actorKey, StringComparison.OrdinalIgnoreCase) &&
            (string.Equals(e.AbilityKey, "innervate", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(e.AbilityKey, "soul-harvest", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(e.AbilityKey, "mage-armor", StringComparison.OrdinalIgnoreCase)))
        {
            RefreshRate(context);
            return;
        }
        if (!string.Equals(e.SourceActorKey, _actorKey, StringComparison.OrdinalIgnoreCase)) return;
        var mana = context.GetActor(_actorKey)?.Resources.GetValueOrDefault("mana");
        if (mana is null) return;

        // A channel's debit is emitted before ChannelStarted at the same time.
        // Free channels never prolong the rule, and clipping ends the extension.
        if (SuppressDuringPaidChannels && e.AbilityExecutionId is Guid id)
        {
            if (e.Type == CombatEventType.AbilityChannelStarted && e.AbilityKey is not null &&
                e.AbilityKey == _lastPaidAbility && _lastSpendAt == context.CurrentTimeSeconds)
                _paidChannel = id;
            if (_paidChannel == id && e.Type is CombatEventType.AbilityChannelCompleted or CombatEventType.AbilityChannelCancelled)
            {
                _paidChannel = null;
                RefreshRate(context);
            }
        }
        if (e.Type == CombatEventType.ResourceChanged &&
            string.Equals(e.ResourceKey, "mana", StringComparison.OrdinalIgnoreCase) &&
            e.Amount < 0m)
        {
            // Refresh BEFORE changing the rate so the preceding interval is
            // accounted for at its old rate. Executor already paid the spell.
            mana.AdvanceTo(context.CurrentTimeSeconds);
            _lastSpendAt = context.CurrentTimeSeconds;
            _lastPaidAbility = e.AbilityKey;
            RefreshRate(context);
            var wakeAt = context.CurrentTimeSeconds + 5m;
            if (wakeAt < context.Options.DurationSeconds)
                context.ScheduleEvent(new CombatEvent
                {
                    TimeSeconds = wakeAt, Type = CombatEventType.RotationDecision,
                    SourceActorKey = _actorKey, EffectKey = WakeKey, IsInternal = true
                });
        }
        else if (e.Type == CombatEventType.RotationDecision && e.IsInternal &&
            e.EffectKey == WakeKey && context.CurrentTimeSeconds >= _lastSpendAt + 5m)
        {
            RefreshRate(context);
        }
    }
}
