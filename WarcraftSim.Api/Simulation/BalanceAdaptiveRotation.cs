using WarcraftSim.Core.Rotations;
using WarcraftSim.Core.Simulation;

namespace WarcraftSim.Api.Simulation;

/// <summary>Balance's default: meaningful priority resolved from equipped stats/talents and
/// re-evaluated at each decision by BalanceState; explicit user priorities take precedence.</summary>
public static class BalanceAdaptiveRotation
{
    private static readonly HashSet<string> Allowed=new(StringComparer.OrdinalIgnoreCase)
    {"moonfire","insect-swarm","starfire","wrath","hurricane","faerie-fire","innervate","barkskin"};
    public static RotationProfile Build(BalanceDruidSimRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if(request.RotationPolicy is not ("adaptive" or "legacy"))
            throw new ArgumentException("RotationPolicy must be 'adaptive' or 'legacy'.");
        if(request.CustomPriority is null)throw new ArgumentException("CustomPriority cannot be null.");
        var keys=new List<string>();
        if(request.CustomPriority.Count>0)
        {
            foreach(var suppliedKey in request.CustomPriority)
            {
                // Use one identity for membership, learned gates and conditions.
                var key=suppliedKey?.ToLowerInvariant()??"";
                if(!Allowed.Contains(key)||key=="insect-swarm"&&request.Talents.Rank("insect-swarm")==0)
                    throw new ArgumentException($"Unsupported Balance custom priority: {key}");
                if(!keys.Contains(key,StringComparer.OrdinalIgnoreCase))keys.Add(key);
            }
        }
        else
        {
            if(request.UseInnervate)keys.Add("innervate");
            if(request.UseBarkskin && request.IncomingBossHitDamage>0m)keys.Add("barkskin");
            if(request.UseFaerieFire)keys.Add("faerie-fire");
            if(request.UseMoonfire)keys.Add("moonfire");
            if(request.UseInsectSwarm&&request.Talents.Rank("insect-swarm")>0)keys.Add("insect-swarm");
            if(request.HurricaneAtSeconds.HasValue && request.UseHurricane)keys.Add("hurricane");
            if(request.UseStarfire)keys.Add("starfire");
            if(!request.HurricaneAtSeconds.HasValue && request.UseHurricane)keys.Add("hurricane");
            keys.Add("wrath");
        }
        if (request.HurricaneAtSeconds is decimal start &&
            (start < 0 || start >= request.DurationSeconds || !keys.Contains("hurricane")))
            throw new ArgumentException("Scheduled Hurricane must be in the rotation and within the fight.");
        if(request.InnervateAtSeconds is decimal at &&
            (at<0m || at>=request.DurationSeconds || !keys.Contains("innervate")))
            throw new ArgumentException("Scheduled Innervate requires a time within the encounter and Innervate in the rotation.");
        var rotation=new RotationProfile{Name=$"Balance {request.RotationPolicy}",ClassKey="druid",
            RulesetKey="wow-forever",SimulationType=SimulationType.Dps};
        var current = request.Talents.UseBuild71427 && request.RotationPolicy == "adaptive" && request.CustomPriority.Count == 0;
        for(var i=0;i<keys.Count;i++)
        {
            var entry=new RotationEntry{Priority=i,AbilityKey=keys[i]};
            if (keys[i] == "hurricane" && request.HurricaneAtSeconds is decimal time)
                entry.Conditions.Add(new RotationConditionDefinition {
                    ConditionType = RotationConditionTypes.CurrentTimeSeconds, Value = time });
            if(keys[i]=="innervate")
                entry.Conditions.Add(request.InnervateAtSeconds is decimal timing
                    ? new RotationConditionDefinition {
                        ConditionType=RotationConditionTypes.CurrentTimeSeconds,
                        ComparisonOperator=RotationComparisonOperators.GreaterThanOrEqual,Value=timing }
                    : new RotationConditionDefinition {
                    ConditionType=RotationConditionTypes.SourceResourcePercent,Key="mana",
                    ComparisonOperator=current ? RotationComparisonOperators.LessThan : RotationComparisonOperators.LessThanOrEqual,
                    Value=current ? 40m : 35m });
            if(keys[i] is "moonfire" or "insect-swarm" or "faerie-fire")
                entry.Conditions.Add(new RotationConditionDefinition
                {ConditionType=RotationConditionTypes.TargetAuraMissing,
                    Key=keys[i]=="faerie-fire" ? "druid-faerie-fire" : keys[i]});
            rotation.Entries.Add(entry);
        }
        return rotation;
    }
}
