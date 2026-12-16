namespace WarcraftSim.Core.Simulation.Engine;

public sealed class CombatEvent
{
    [System.Text.Json.Serialization.JsonIgnore]
    public Guid? RequiredChannelExecutionId { get; init; }
    internal Abilities.AbilityEffectDefinition? LaunchedEffect { get; init; }
    public decimal TimeSeconds { get; set; }
    public CombatEventType Type { get; set; }
    public string? SourceActorKey { get; set; }
    public string? TargetActorKey { get; set; }
    public string? AbilityKey { get; set; }
    public Guid? AbilityExecutionId { get; set; }
    public Guid? AutoAttackInstanceId { get; set; }
    public string? EffectKey { get; set; }
    public Guid? AuraInstanceId { get; set; }
    public Guid? AbsorbInstanceId { get; set; }
    public Guid? ForcedTargetInstanceId { get; set; }
    public string? ForcedTargetActorKey { get; set; }
    public string? EncounterPhaseKey { get; set; }
    public string? EncounterEventKey { get; set; }
    public int? EncounterSequenceHitNumber { get; set; }
    public List<string> EncounterSequenceSelectedActorKeys { get; set; } = [];
    public string? SchoolKey { get; set; }
    public string? ResolutionType { get; set; }
    public string? WeaponHandKey { get; set; }
    public string? MitigationType { get; set; }
    public string? ResultKey { get; set; }
    public decimal? RawAmount { get; set; }
    public decimal? MitigatedAmount { get; set; }
    public decimal? MitigationPercent { get; set; }
    public decimal? BlockedAmount { get; set; }
    public decimal? AbsorbedAmount { get; set; }
    public decimal? Amount { get; set; }
    // Captured when a resource event is emitted, rather than when the queue
    // dispatches it. This gives an unambiguous delta + resulting resource total.
    public string? ResourceKey { get; set; }
    public decimal? ResourceTotalAfter { get; set; }
    public decimal? OverhealingAmount { get; set; }
    public bool IsCritical { get; set; }

    public CombatEffectDeliveryType EffectDeliveryType { get; set; } =
        CombatEffectDeliveryType.Direct;

    public bool IsPeriodic =>
        EffectDeliveryType ==
        CombatEffectDeliveryType.Periodic;

    public bool IsChannelTick =>
        EffectDeliveryType ==
        CombatEffectDeliveryType.ChannelTick;

    public bool IsInternal { get; set; }
    public string? Description { get; set; }
}
