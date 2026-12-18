using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Rotations;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Data.Forever.Shaman;

namespace WarcraftSim.Api.Simulation;

/// <summary>
/// Builds the default priority from talents, fight length, target count and resource budget.
/// A user-defined list overrides it. No special-case priority is needed in the generic engine.
/// </summary>
public static class ElementalAdaptiveRotation
{
    private static readonly HashSet<string> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        "mana-spring-totem", "searing-totem", "magma-totem", "stoneskin-totem", "elemental-mastery", "flame-shock",
        "lava-burst", "chain-lightning", "earth-shock", "fire-nova", "call-of-elements", "call-of-ancestors", "call-of-spirits", "totemic-recall", "lightning-shield", "lightning-bolt", "lightning-bolt-rank7"
    };

    public static RotationProfile Build(ElementalShamanSimRequest request, decimal spellPower,
        decimal natureBonus = 0m, decimal fireBonus = 0m, IReadOnlyList<AbilityDefinition>? spells = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.RotationPolicy is not ("adaptive" or "legacy"))
            throw new ArgumentException("RotationPolicy must be 'adaptive' or 'legacy'.");
        if (request.FlameShockPolicy is not ("auto" or "always" or "never"))
            throw new ArgumentException("FlameShockPolicy must be 'auto', 'always', or 'never'.");
        if (request.TargetCount is < 1 or > 3)
            throw new ArgumentException("TargetCount must be 1, 2, or 3.");
        var t=request.Talents;
        var rotation=new RotationProfile
        {
            Name=$"Elemental {request.RotationPolicy} ({request.TargetCount} target(s))",
            ClassKey="shaman",RulesetKey="wow-forever",SimulationType=SimulationType.Dps
        };
        var keys=new List<string>();
        if (request.CustomPriority.Count>0)
        {
            foreach (var suppliedKey in request.CustomPriority)
            {
                // Membership, learned-action gates and per-action conditions must
                // use the same canonical identity. Preserve caller input isolation.
                var key=suppliedKey?.ToLowerInvariant()??"";
                if (!Allowed.Contains(key) || (key=="lava-burst" && t.Rank("lava-burst")==0) ||
                    (key=="elemental-mastery" && t.Rank("elemental-mastery")==0) ||
                    (key=="lightning-bolt-rank7" && !request.AllowDownranking))
                    throw new ArgumentException($"Unsupported Elemental custom priority ability: {key}.");
                if (!keys.Contains(key,StringComparer.OrdinalIgnoreCase)) keys.Add(key);
            }
        }
        else if (request.UseRaidRotation) ElementalRaidBuild.Priorities(request, keys);
        else
        {
            if (request.UseStoneskinTotem) keys.Add("stoneskin-totem");
            if (request.UseCallOfElements) keys.Add("call-of-elements");
            if (request.UseCallOfAncestors) keys.Add("call-of-ancestors");
            if (request.UseCallOfSpirits) keys.Add("call-of-spirits");
            if (request.UseTotemicRecall) keys.Add("totemic-recall");
            if (request.UseLightningShield) keys.Add("lightning-shield");
            if (request.UseManaSpringTotem) keys.Add("mana-spring-totem");
            if (request.UseMagmaTotem) keys.Add("magma-totem");
            else if (request.UseSearingTotem) keys.Add("searing-totem");
            if (request.UseFireNova) keys.Add("fire-nova");
            if (request.UseElementalMastery && t.Rank("elemental-mastery")>0) keys.Add("elemental-mastery");
            if (request.UseFlameShock && (request.RotationPolicy=="legacy" ||
                 request.FlameShockPolicy=="always" ||
                 request.FlameShockPolicy=="auto" && ShouldUseFlameShock(request,spellPower,natureBonus,fireBonus,spells)))
                keys.Add("flame-shock");
            if (request.UseLavaBurst && t.Rank("lava-burst")>0) keys.Add("lava-burst");
            if (request.UseEarthShock) keys.Add("earth-shock");
            if (request.UseChainLightning)
                keys.Add("chain-lightning");
            keys.Add("lightning-bolt");
            if (request.AllowDownranking) keys.Add("lightning-bolt-rank7");
        }
        var order=0;
        if (keys.Contains("searing-totem") && keys.Contains("magma-totem"))
            throw new ArgumentException("Choose one maintained Fire totem in the Elemental priority.");
        foreach (var key in keys)
        {
            var entry=new RotationEntry {Priority=order++,AbilityKey=key};
            if (request.UseRaidRotation && request.CustomPriority.Count == 0)
                ElementalRaidBuild.Conditions(entry, !request.HasCleaveTargets && keys.Contains("flame-shock"));
            if (key is "call-of-elements" or "call-of-ancestors" or "call-of-spirits")
                entry.Conditions.Add(new RotationConditionDefinition
                {ConditionType=RotationConditionTypes.SourceAuraMissing,
                    Key=ForeverShamanTotemCalls.SelectedPresetAura(key switch {
                        "call-of-ancestors"=>request.CallOfAncestorsTotems,
                        "call-of-spirits"=>request.CallOfSpiritsTotems,
                        _=>request.CallOfElementsTotems
                    })});
            if (key=="totemic-recall")
                entry.Conditions.Add(new RotationConditionDefinition
                {ConditionType=RotationConditionTypes.SourceAuraActive,Key="shaman-strength-of-earth-totem"});
            if (key=="stoneskin-totem")
                entry.Conditions.Add(new RotationConditionDefinition
                {ConditionType=RotationConditionTypes.SourceAuraMissing,Key="shaman-stoneskin-totem"});
            if (key=="lightning-shield")
                entry.Conditions.Add(new RotationConditionDefinition
                {ConditionType=RotationConditionTypes.SourceAuraMissing,Key="shaman-lightning-shield"});
            if (key=="mana-spring-totem")
                entry.Conditions.Add(new RotationConditionDefinition
                {ConditionType=RotationConditionTypes.SourceAuraMissing,Key=key});
            if (key is "searing-totem" or "magma-totem")
                entry.Conditions.Add(new RotationConditionDefinition
                {ConditionType=RotationConditionTypes.TargetAuraMissing,Key=key});
            if (key=="flame-shock")
                entry.Conditions.Add(new RotationConditionDefinition
                {ConditionType=RotationConditionTypes.TargetAuraMissing,Key=key});
            if (key=="chain-lightning" && request.HasCleaveTargets ||
                key=="fire-nova" && request.AddWindows.Count>0 && request.CustomPriority.Count==0)
                entry.Conditions.Add(new RotationConditionDefinition
                {ConditionType=RotationConditionTypes.ActiveEnemyCount,Value=2m});
            // Keep the lowest rank for the end of the fight only, never spam it ahead of max rank.
            rotation.Entries.Add(entry);
        }
        return rotation;
    }

    public static bool ShouldUseFlameShock(ElementalShamanSimRequest req, decimal sp,
        decimal natureBonus = 0m, decimal fireBonus = 0m, IReadOnlyList<AbilityDefinition>? spells = null)
    {
        if (req.FlameShockPolicy=="always") return true;
        if (req.FlameShockPolicy=="never") return false;
        // Price the actual learned ranks, including Call of Thunder and Shamanistic Focus.
        spells ??= ForeverElementalShamanSpellbook.Create(req.Talents, req.Tuning, sp,
            natureBonus: natureBonus, fireBonus: fireBonus);
        var shock = spells.Single(a => a.Key == "flame-shock");
        var bolt = spells.Single(a => a.Key == "lightning-bolt");
        var dot = shock.Effects.Single(e => e.Key == "flame-shock-tick");
        if (req.DurationSeconds < dot.DurationSeconds) return false;
        var expected = shock.Effects.Single(e => e.Key == "flame-shock-impact").MinimumValue
            + dot.MinimumValue * (dot.DurationSeconds / dot.TickIntervalSeconds);
        if (req.UseLavaBurst && spells.FirstOrDefault(a => a.Key == "lava-burst") is { } lava)
            expected += lava.Effects.Single().MinimumValue * req.Tuning.LavaBurstFlameShockBonusPercent / 100m
                * (dot.DurationSeconds / lava.CooldownSeconds);
        // Allow a 10% efficiency margin for the instant cast. Cross multiplication
        // also keeps zero-cost overrides valid without dividing by zero.
        return expected * bolt.ResourceCosts.Single().Amount >=
            bolt.Effects.Single().MinimumValue * shock.ResourceCosts.Single().Amount * .90m;
    }
}
