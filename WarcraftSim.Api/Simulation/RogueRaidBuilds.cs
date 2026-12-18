using WarcraftSim.Data.Forever.Rogue;

namespace WarcraftSim.Api.Simulation;

public static class RogueRaidBuilds
{
    public static RogueSimRequest Create(string spec)
    {
        // WoWSims Forever 7f10bcf, ui/specs/rogue/dps/presets.ts
        // Asn Muti, Combat SS and Death Mark with Slice.
        var allocation = spec switch
        {
            "assassination" => "00530311231251031-32030302020103-001",
            "combat" => "00530320201-3200132202012321551",
            "subtlety" => "00530301-320003-025210231321101151",
            _ => throw new ArgumentException("Unknown Rogue raid specialization.", nameof(spec))
        };

        var request = RogueSimRequest.CreatePreset(spec);
        request.UseRaidRotation = true;
        request.UseClassWideTalents = true;
        request.Talents = Decode(allocation);
        request.UseProvisionalLevel60Baseline = true;
        request.Character.Race = "night-elf";
        request.Character.Name = $"Raid {spec} Rogue";
        request.StartInStealth = false;
        request.DurationSeconds = 180;
        request.TargetArmor = 3500;
        request.TargetMaximumHealth = 10_000_000;
        return request;
    }

    private static ForeverRogueTalentBuild Decode(string allocation)
    {
        // Each digit addresses an occupied slot in row-major order. Trailing
        // zeros and empty trailing trees are omitted from the preset strings.
        string[] trees = ["assassination", "combat", "subtlety"];
        var ranks = new Dictionary<string, int>();
        foreach (var (tree, digits) in trees.Zip(allocation.Split('-')))
        {
            var nodes = ForeverRogueClassTalents.Entries.Where(t => t.Tree == tree)
                .OrderBy(t => t.Row).ThenBy(t => t.Column).ToArray();
            for (var i = 0; i < digits.Length; i++)
                if (digits[i] != '0') ranks.Add(nodes[i].Key, digits[i] - '0');
        }
        return ForeverRogueClassTalents.FromRanks(ranks);
    }
}
