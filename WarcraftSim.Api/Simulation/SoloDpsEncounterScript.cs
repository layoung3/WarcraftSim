using WarcraftSim.Core.Simulation.Engine;

namespace WarcraftSim.Api.Simulation;

/// <summary>Opt-in time-driven boss health for Solo DPS. Scripted health
/// percentages drive execute conditions independent of actual damage;
/// ordinary raid and survivability actors keep real HP semantics.</summary>
public sealed class SoloDpsEncounterScript
{
    // The profile is provenance. Timing remains editable after applying a preset.
    public string? Profile { get; set; }
    public List<SoloBossWindow> BossWindows { get; set; } = [];
    public List<BossDamageWindow> DamageWindows { get; set; } = [];
    public bool Enabled { get; set; }
    public decimal StartingHealthPercent { get; set; } = 100m;
    public List<SoloDpsHealthMilestone> BossHealthMilestones { get; set; } = [];
    // Optional timed adds already materialized by the typed class runner.
    // All specified health milestones are absolute encounter times.
    public List<SoloDpsAddWindow> AddWindows { get; set; } = [];


    public ScriptedTargetHealthTimeline Build(decimal duration)
    {
        if(duration is <=0m or >1200m || StartingHealthPercent is <=0m or >100m ||
           BossHealthMilestones is null || BossHealthMilestones.Count>30)
            throw new ArgumentException("Invalid solo DPS health milestone configuration.");
        BossDamageWindow.Validate(DamageWindows, duration);
        var checkpoints=new List<ScriptedTargetHealthCheckpoint> {new(0m,StartingHealthPercent)};
        decimal lastTime=0m,lastHp=StartingHealthPercent;
        foreach(var m in BossHealthMilestones)
        {
            if(m is null || m.TimeSeconds<=lastTime || m.TimeSeconds>duration ||
               m.HealthPercent<0m || m.HealthPercent>lastHp ||
               m.HealthPercent==0m && m.TimeSeconds!=duration)
                throw new ArgumentException("Boss milestones must increase in time, preserve or decrease HP, and reach 0 only at fight end.");
            if(m.TimeSeconds<duration)checkpoints.Add(new(m.TimeSeconds,m.HealthPercent));
            // The final zero-health marker is a display endpoint, not a kill.
            lastTime=m.TimeSeconds;lastHp=m.HealthPercent;
        }
        return new ScriptedTargetHealthTimeline(checkpoints);
    }
    public void Apply(SimulationContext context,string targetKey="target")
    {
        if(Enabled)context.SetScriptedTargetHealth(targetKey,Build(context.Options.DurationSeconds));
    }
}
public sealed class SoloDpsHealthMilestone
{
    public decimal TimeSeconds { get; set; }
    public decimal HealthPercent { get; set; }
}

public sealed class SoloDpsAddWindow
{
    // 0 is with the boss. Positive numbers are separate packs.
    public int? CleaveGroup { get; set; }
    public bool PreferCleaveGroup { get; set; }
    public string? WarlockAoe { get; set; }
    internal int Pack => CleaveGroup ?? (MageAoe?.ExcludeBoss == true ? 1 : 0);
    public MageWavePlan? MageAoe { get; set; }
    public string TargetKey { get; set; } = "";
    public decimal SpawnTimeSeconds { get; set; }
    public decimal DespawnTimeSeconds { get; set; }
    public decimal StartingHealthPercent { get; set; } = 100m;
    // false=absolute encounter seconds; true=seconds after SpawnTimeSeconds.
    public bool HealthMilestonesRelativeToSpawn { get; set; }
    public List<SoloDpsHealthMilestone> HealthMilestones { get; set; } = [];
}


// Forever spell descriptions from metammo.com/wow-forever/raids/hyjal-summit.
// Spell coefficients are server-owned. The timeline is an explicit assumption.
public sealed class BossDamageWindow
{
    public int SpellId { get; set; }
    public bool IsTransition { get; set; }
    public decimal Start { get; set; }
    public decimal End { get; set; }

    internal static void Validate(List<BossDamageWindow> windows, decimal duration)
    {
        if (windows is null || windows.Count > 30)
            throw new ArgumentException("At most thirty boss damage windows are supported.");
        decimal previousEnd = 0;
        foreach (var window in windows)
        {
            if (window is null || window.Start < previousEnd || window.End <= window.Start ||
                window.End > duration || (window.IsTransition && window.SpellId!=1287664) ||
                !BossDamageWindow.Supports(window.SpellId))
                throw new ArgumentException("Check boss spell IDs and times. Damage windows must be ordered, non-overlapping and within the fight.");
            previousEnd = window.End;
        }
    }

    public static bool Supports(int id) => id is 1272794 or 1287664 or 1293889 or 1294510;

    public decimal Multiplier(decimal now, string? school) =>
        now < Start || now >= End ? 1m : IsTransition ? 0m : SpellId switch
        {
            1272794 => .01m, // Elune's Grace
            1287664 => 1.20m, // Unstable Possession
            1293889 when school == "fire" => 1.25m, // Crystallize
            1294510 => 0m, // Kingly Conviction
            _ => 1m
        };
}
