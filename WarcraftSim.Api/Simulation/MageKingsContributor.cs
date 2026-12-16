using WarcraftSim.Core.Characters;
using WarcraftSim.Core.Simulation.Building;
using WarcraftSim.Core.Stats;

namespace WarcraftSim.Api.Simulation;

// Kings and Arcane Mind multiply the unrounded total. Floor once before
// deriving crit, armor, mana and regeneration from the primary attributes.
internal sealed class MageKingsContributor(int? mindRanks = null) : ICharacterSimulationStatContributor
{
    public decimal? TappedMindLoss { get; private set; }
    public string Key => "mage-blessing-of-kings";
    public int Order => CharacterSimulationStatContributorOrders.Derived - 1;
    public static bool Active(StatCollection stats) => stats.Get("kings-percent") > 0m;

    public void Contribute(CharacterProfile profile, StatCollection stats)
    {
        if (!Active(stats) || !string.Equals(profile.ClassKey, "mage", StringComparison.OrdinalIgnoreCase)) return;
        var ranks = mindRanks ?? profile.Talents?.Selections?
            .Where(t => string.Equals(t.TalentKey, "arcane-mind", StringComparison.OrdinalIgnoreCase))
            .Sum(t => t.Rank) ?? 0;
        if (ranks is < 0 or > 5) throw new ArgumentException("Invalid Arcane Mind rank.");
        var multiplier = 1m + stats.Get("kings-percent") / 100m;
        foreach (var key in new[] { "strength", "agility", "stamina", "intellect", "spirit" })
        {
            var talent = key == "intellect" ? 1m + ranks * .02m : 1m;
            var raw = stats.Get(key);
            var effective = decimal.Floor(raw * multiplier * talent);
            if (key == "intellect")
                TappedMindLoss = effective - decimal.Floor(Math.Max(0m, raw - 60m) * multiplier * talent);
            stats.Set(key, effective);
        }
    }
}
