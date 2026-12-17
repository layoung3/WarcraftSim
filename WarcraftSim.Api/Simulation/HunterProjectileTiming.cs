using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

internal static class HunterProjectileTiming
{
    // Build 71427 missile speeds (yards/s). Auto Shot is a background attack
    // on a stationary target, so shift the impact stream by a single flight.
    internal static decimal FirstAutoImpact(decimal yards) => .5m + yards / 40m;

    internal static void Configure(SimulationActorState hunter, decimal yards)
    {
        if (yards is < 0m or > 100m)
            throw new ArgumentOutOfRangeException(nameof(yards), "Hunter projectile distance must be 0–100 yards.");
        foreach (var (key, state) in hunter.Abilities)
        {
            var speed = key switch
            {
                "arcane-shot" or "aimed-shot" or "serpent-sting" => 40m,
                "multi-shot" => 30m,
                "sniper-shot" => 60m,
                _ => 0m
            };
            if (speed == 0m) continue;
            foreach (var effect in state.Definition.Effects)
                effect.TravelTimeSeconds = yards / speed;
        }
    }
}
