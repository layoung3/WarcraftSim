using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

internal static class HunterRaidShots
{
    // WoWSims Forever trains Aspect of the Hawk VI (14322). Rank VII
    // requires the book and is not included in the matched raid presets.
    public const decimal HawkPower = 110m;

    public static void Configure(SimulationActorState hunter)
    {
        if (hunter.Abilities.TryGetValue("aspect-of-the-hawk", out var hawk))
            hawk.Definition.ResourceCosts.Single(c => c.ResourceKey == "mana").Amount = 110m;
    }
}
