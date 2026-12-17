namespace WarcraftSim.Core.Abilities;

public sealed class AbilityAdditionalResourceConsumption
{
    public string ResourceKey { get; set; } = "";

    // When set, spend once on the first landed direct damage from this effect.
    // The ordinary cost remains payable even if the attack is avoided.
    public string? OnLandedEffectKey { get; set; }

    // Null consumes all resource remaining after the ability's ordinary
    // costs are paid. A value caps how much of the remaining resource may be
    // consumed. Zero is valid and consumes nothing.
    public decimal? MaximumAmount { get; set; }
}
