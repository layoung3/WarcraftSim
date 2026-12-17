namespace WarcraftSim.Api.Simulation;

public sealed record WarriorRaidPreset(string Id, string Name, string Preset, bool DualWield,
    string TalentString, IReadOnlyDictionary<string, int> TalentRanks)
{
    public bool IsTwoHanded => !DualWield;
    public bool UseRaidRotation => true;
    public string RotationMode => "automatic";
    public string TalentMode => "tree";
    public bool EnableStanceDancing => true;
    public string StartingStance => "berserker";
    public int StanceSwitchGlobalCooldownSeconds => 1;
    public int MaximumRageForOverpowerDance => 25;
    public bool UseRend => Preset == "arms";
    public bool UseSlam => !DualWield;
    public bool UseBloodrage => true;
    public bool UseHeroicStrike => true;
    public bool UseExecute => true;
    public int HeroicStrikeMinimumRage => 50;
    public int ExecutePhaseDurationSeconds => 36;
}

// WoWSims Forever 7f10bcf, ui/sim/talents/trees/warrior.json and
// ui/specs/warrior/dps/presets.ts. Keep older saved trees on their original rules.
public static class ForeverWarriorRaidTalents
{
    public const string Version = "wowsims-forever-7f10bcf";
    public static IReadOnlyList<WarriorTalentDefinition> Talents { get; } = BuildTree();
    public static IReadOnlyList<WarriorRaidPreset> Presets { get; } =
    [
        BuildPreset("arms", "Arms · Two-handed", "arms", false, "30303213132215201-05050005012-1"),
        BuildPreset("fury-2h", "Fury · Two-handed", "fury", false, "30303213032-050500350122110231"),
        BuildPreset("fury-dual", "Fury · Dual wield", "fury", true, "30303213102-050530035122100231")
    ];

    private static WarriorRaidPreset BuildPreset(string id, string name, string preset, bool dualWield, string talentString)
    {
        var ranks = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var parts = talentString.Split('-');
        string[] trees = ["arms", "fury", "protection"];
        for (var i = 0; i < parts.Length; i++)
        {
            var tree = Talents.Where(t => t.Tree == trees[i]).ToArray();
            for (var j = 0; j < parts[i].Length; j++)
            {
                var rank = parts[i][j] - '0';
                if (rank != 0) ranks.Add(tree[j].Id, rank);
            }
        }
        return new(id, name, preset, dualWield, talentString, ranks.AsReadOnly());
    }

    private static WarriorTalentDefinition[] BuildTree()
    {
        var current = ForeverWarriorTalentCatalog.Talents.Select(t => t.Id switch
        {
            "improved-tactical-mastery" => t with { MaxRank = 3, Description = "Retain 5 additional Rage per rank when switching stances." },
            "improved-overpower" => t with { Column = 4 },
            "anger-management" => t with { Column = 2, Description = "Gain 1.5 Rage every 5 seconds in combat." },
            "impale" => t with { RequiredPrerequisiteRank = 3, Description = "Increases the critical damage of abilities." },
            "bloodthrill" => t with { MaxRank = 2, Description = "Main-hand hits on targets afflicted by Rend have a 10% chance per rank to enable Overpower." },
            "booming-voice" or "lingering-rage" => t with { Column = 2 },
            "enrage" => t with { Row = 3, Column = 4 },
            "raging-blows" => new WarriorTalentDefinition("reckless-swings", "Reckless Swings", "fury",
                1, 4, 2, null, "modeled", "Spend 25% of base health to gain 5 Rage per qualifying swing, up to four times in 8 seconds. Includes Heroic Strike and Cleave."),
            "gore-drinker" => t with { Row = 5, PrerequisiteId = "blood-craze" },
            "flurry" => t with { Column = 3, MaxRank = 3, PrerequisiteId = null,
                Description = "Increases attack speed by 10% per rank for three swings after a melee critical strike." },
            "bloodthirst" => t with { PrerequisiteId = "death-wish" },
            "improved-revenge" or "improved-shield-bash" or "bastion" => t with { Column = 3 },
            _ => t
        }).Append(new WarriorTalentDefinition("improved-whirlwind", "Improved Whirlwind", "fury",
            2, 6, 1, null, "modeled", "Each rank reduces Whirlwind cooldown by 1 second and increases damage to the first enemy by 15%."));

        // Talent strings count nonempty slots in row-major order within each tree.
        return current.OrderBy(t => t.Tree, StringComparer.Ordinal).ThenBy(t => t.Row).ThenBy(t => t.Column)
            .Select(t => t with { SourceBuild = Version }).ToArray();
    }
}
