using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Simulation;

namespace WarcraftSim.Data.Forever.Shaman;

/// <summary>Selected level-60 Forever Elemental talents. Unmodeled filler is represented
/// by points spent, never awarded as an unimplemented benefit.</summary>
public sealed class ForeverElementalShamanTalents
{
    public int ElementalPointsSpent { get; set; } = 31;
    public int EnhancementPointsSpent { get; set; } = 7;
    public int RestorationPointsSpent { get; set; } = 13;
    public Dictionary<string, int> Ranks { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["convection"]=5, ["concussion"]=5, ["call-of-flame"]=3,
        ["elemental-alacrity"]=3, ["lightning-overload"]=3,
        ["elemental-fury"]=5, ["lava-burst"]=1,
        ["elemental-focus"]=1, ["elemental-mastery"]=1,
        ["tidal-focus"]=5, ["mindfulness"]=3, ["thundering-strikes"]=5
    };
    private static readonly Dictionary<string, (string Tree, int Maximum)> Supported = new(StringComparer.OrdinalIgnoreCase)
    {
        ["convection"] = ("elemental", 5), ["concussion"] = ("elemental", 5),
        ["call-of-flame"] = ("elemental", 3),
        ["elemental-alacrity"] = ("elemental", 3), ["lightning-overload"] = ("elemental", 3),
        ["elemental-fury"] = ("elemental", 5), ["lava-burst"] = ("elemental", 1),
        ["elemental-mastery"] = ("elemental", 1), ["call-of-thunder"] = ("elemental", 1),
        ["elemental-focus"] = ("elemental", 1), ["elemental-devastation"] = ("elemental", 3),
        ["reverberation"] = ("elemental", 5), ["elemental-precision"] = ("elemental", 3),
        ["tidal-mastery"] = ("restoration", 5),
        ["tidal-focus"] = ("restoration", 5), ["mindfulness"] = ("restoration", 3),
        ["totemic-focus"] = ("restoration", 5), ["restorative-totems"] = ("restoration", 5),
        ["natural-grace"] = ("restoration", 3), ["improved-healing-wave"] = ("restoration", 5),
        ["thundering-strikes"] = ("enhancement", 5), ["ancestral-knowledge"] = ("enhancement", 5),
        ["improved-ghost-wolf"] = ("enhancement", 2),
        ["shamanistic-focus"] = ("enhancement", 1),
        ["earthbound"] = ("elemental", 1), ["water-shield"] = ("restoration", 1),
        ["mana-tide-totem"] = ("restoration", 1),
        ["elemental-warding"] = ("elemental", 3), ["eye-of-the-storm"] = ("elemental", 3),
        ["elemental-reach"] = ("elemental", 2), ["trial-by-fire"] = ("elemental", 2)
    };
    public static IReadOnlyList<(string Key,string Tree,int MaxRank)> SupportedTalentMetadata =>
        Supported.Select(x=>(x.Key,x.Value.Tree,x.Value.Maximum)).ToArray();

    public int Rank(string key) => Ranks?.GetValueOrDefault(key) ?? 0;
    public void Validate()
    {
        if (Ranks is null || ElementalPointsSpent < 0 || EnhancementPointsSpent < 0 || RestorationPointsSpent < 0 ||
            ElementalPointsSpent + EnhancementPointsSpent + RestorationPointsSpent > 51)
            throw new ArgumentException("Elemental talents require at most 51 allocated points.");
        var totals = new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, rank) in Ranks)
        {
            if (!Supported.TryGetValue(key, out var allowed) || rank < 0 || rank > allowed.Maximum)
                throw new ArgumentException($"Unsupported Elemental talent rank: {key}={rank}.");
            totals[allowed.Tree] = totals.GetValueOrDefault(allowed.Tree) + rank;
        }
        if (totals.GetValueOrDefault("elemental") > ElementalPointsSpent ||
            totals.GetValueOrDefault("restoration") > RestorationPointsSpent ||
            totals.GetValueOrDefault("enhancement") > EnhancementPointsSpent)
            throw new ArgumentException("Elemental selected ranks exceed allocated tree points.");
        if (Rank("call-of-thunder") > 0 && (Rank("lava-burst") > 0 || ElementalPointsSpent < 21))
            throw new ArgumentException("Call of Thunder needs 21 Elemental points and replaces legacy Lava Burst.");
        if (Rank("lava-burst") > 0 && ElementalPointsSpent < 21)
            throw new ArgumentException("Lava Burst needs 21 Elemental points.");
        if (Rank("lightning-overload") > 0 && Rank("elemental-alacrity") < 3)
            throw new ArgumentException("Lightning Overload requires 3/3 Elemental Alacrity.");
        if (Rank("lightning-overload") > 0 && ElementalPointsSpent < 21)
            throw new ArgumentException("Lightning Overload needs at least 21 Elemental points.");
        if (Rank("elemental-mastery") > 0 && (ElementalPointsSpent < 31 || Rank("lava-burst") + Rank("call-of-thunder") == 0))
            throw new ArgumentException("Elemental Mastery requires 31 Elemental points and Call of Thunder or legacy Lava Burst.");
        if (Rank("elemental-fury") > 0 && Rank("lightning-overload") < 3)
            throw new ArgumentException("Elemental Fury requires 3/3 Lightning Overload (Oct 16 tree).");
    }
}

/// <summary>Explicit assumptions for level-60 spell ranks until Forever combat logs confirm values.</summary>
public sealed class ForeverElementalShamanTuning
{
    public decimal LightningBoltDamage { get; set; } = 361.4m; // 15208 at 60: 353 + 4 × 2.1
    public decimal LightningBoltMana { get; set; } = 220m;
    public decimal Rank7LightningBoltDamage {get;set;}=199m; // 10391 caps at level 43: 194 + 5 × 1
    public decimal Rank7LightningBoltMana {get;set;}=135m;
    public decimal Rank7SpellPowerRetention {get;set;}=.75m; // provisional low-rank penalty
    public decimal ChainLightningDamage { get; set; } = 523.2m; // 10605 at 60: 510 + 4 × 3.3
    public decimal ChainLightningMana { get; set; } = 495m;
    public decimal EarthShockDamage { get; set; } = 531m; // 10414 at level 60
    public decimal EarthShockMana { get; set; } = 450m;
    public decimal FlameShockDirectDamage { get; set; } = 292m;
    public decimal FlameShockTickDamage { get; set; } = 80m;
    public decimal FlameShockMana { get; set; } = 410m;
    public decimal LavaBurstDamage { get; set; } = 220m; // provisional Lv60 new rank; verify when indexed
    public decimal LavaBurstMana { get; set; } = 265m; // provisional new rank-4 cost
    public decimal ManaRegenPerSecond { get; set; } = 6m;
    public decimal LightningOverloadChancePercentRank1 { get; set; } = 10m;
    public decimal LightningOverloadChancePercentRank2 { get; set; } = 20m;
    public decimal LightningOverloadChancePercentRank3 { get; set; } = 30m;
    public decimal LavaBurstFlameShockBonusPercent { get; set; } = 20m;
}

public static class ForeverElementalShamanSpellbook
{
    public static IReadOnlyList<AbilityDefinition> Create(ForeverElementalShamanTalents t,
        ForeverElementalShamanTuning v, decimal spellPower, bool totemOfTheStorm = false,
        decimal natureBonus = 0m, decimal fireBonus = 0m, bool raid = false, int searingRank = 6)
    {
        ArgumentNullException.ThrowIfNull(t); ArgumentNullException.ThrowIfNull(v);
        if (spellPower < 0m) throw new ArgumentException("Spell power cannot be negative.");
        static AbilityEffectDefinition impact(string key, string school, decimal damage) => new()
        {
            Key=key, EffectType=AbilityEffectTypes.DirectDamage, TargetType=AbilityTargetTypes.Enemy,
            SchoolKey=school, ResolutionType=CombatResolutionTypes.Spell, MitigationType=DamageMitigationTypes.None,
            CanMiss=true, CanCrit=true, MinimumValue=damage, MaximumValue=damage
        };
        static AbilityDefinition spell(string key, string name, decimal mana, decimal cast, decimal cd,
            params AbilityEffectDefinition[] effects) => new()
        {
            Key=key, Name=name, ClassKey="shaman", SpecializationKey="elemental",
            CastTimeSeconds=cast, GlobalCooldownSeconds=1.5m, CooldownSeconds=cd,
            ResourceCosts=[new AbilityResourceCost {ResourceKey="mana", Amount=Math.Max(0m,mana)}],
            Effects=effects.ToList()
        };
        decimal[] alacrityReductions = [0m, .17m, .33m, .5m];
        var alacrityReduction = alacrityReductions[t.Rank("elemental-alacrity")];
        var convection = 1m - .02m*t.Rank("convection");
        var naturePower = spellPower + natureBonus;
        var firePower = spellPower + fireBonus;
        var nature = 1m + .01m*t.Rank("concussion");
        var fire = 1m + .05m*t.Rank("call-of-flame");
        // Totem of the Storm (23199, aura 28857) adds flat base damage before
        // Concussion and the half-damage Overload multiplier.
        var stormBonus = totemOfTheStorm ? 33m : 0m;
        var bolt = spell("lightning-bolt", "Lightning Bolt", v.LightningBoltMana * convection,
            Math.Max(1m,2.5m-alacrityReduction),0m,
            impact("lightning-bolt-impact", "nature", (v.LightningBoltDamage+stormBonus+naturePower*.714m)*nature));
        var chainEffect=impact("chain-lightning-impact","nature",(v.ChainLightningDamage+stormBonus+naturePower*.714m)*nature);
        chainEffect.MaxTargets=3;
        var chain = spell("chain-lightning", "Chain Lightning",v.ChainLightningMana*convection,
            Math.Max(1m,2.5m-alacrityReduction),6m,chainEffect);
        chain.CooldownOnCastCompletion = true;
        var rank7=spell("lightning-bolt-rank7","Lightning Bolt Rank 7",v.Rank7LightningBoltMana*convection,
            Math.Max(1m,2.5m-alacrityReduction),0m,
            impact("rank7-impact","nature",(v.Rank7LightningBoltDamage+stormBonus+naturePower*.714m*v.Rank7SpellPowerRetention)*nature));
        var shockDot = new AbilityEffectDefinition
        {
            Key="flame-shock-tick", EffectType=AbilityEffectTypes.PeriodicDamage,
            TargetType=AbilityTargetTypes.Enemy, SchoolKey="fire", ResolutionType=CombatResolutionTypes.Spell,
            MitigationType=DamageMitigationTypes.None, CanMiss=false, CanCrit=true,
            AuraKey="flame-shock", DurationSeconds=12m+3m*t.Rank("call-of-flame"), TickIntervalSeconds=3m,
            IncludeExpirationBoundaryTick=true,
            // Flame Shock's DoT follows the landed direct Shock hit.
            DependsOnEffectKey="flame-shock-impact",
            MinimumValue=(v.FlameShockTickDamage+firePower*.10m)*fire,
            MaximumValue=(v.FlameShockTickDamage+firePower*.10m)*fire
        };
        // Historical Enhancement Shamanistic Focus: Shock and Lightning Shield
        // spells cost 45% less Mana (not a current-client certification).
        var shockFocusMultiplier=t.Rank("shamanistic-focus")>0?.55m:1m;
        var flameShock = spell("flame-shock","Flame Shock",v.FlameShockMana*convection*shockFocusMultiplier,0m,6m-.2m*t.Rank("reverberation"),
            impact("flame-shock-impact","fire",(v.FlameShockDirectDamage+firePower*.214m)*fire),shockDot);
        var earthShock = spell("earth-shock", "Earth Shock",
            v.EarthShockMana * convection * shockFocusMultiplier, 0m,
            6m - .2m * t.Rank("reverberation"),
            impact("earth-shock-impact", "nature", (v.EarthShockDamage + naturePower * .386m) * nature));
        earthShock.SharedCooldownGroupKey = "shaman-shocks";
        earthShock.SharedCooldownSeconds = earthShock.CooldownSeconds;
        flameShock.SharedCooldownGroupKey = "shaman-shocks";
        flameShock.SharedCooldownSeconds = flameShock.CooldownSeconds;
        var lava = spell("lava-burst", "Lava Burst",v.LavaBurstMana*convection,
            Math.Max(1m,2.5m-alacrityReduction),10m,
            impact("lava-burst-impact","fire",(v.LavaBurstDamage+firePower*.714m)*fire));
        // Forever 10437 / 10438 summon attacks 10435 / 10436 respectively.
        if (searingRank is not (5 or 6)) throw new ArgumentOutOfRangeException(nameof(searingRank));
        var searingDuration = searingRank == 5 ? 50m : 55m;
        var searingBase = searingRank == 5 ? 39m : 47m;
        var searing=spell("searing-totem",$"Searing Totem Rank {searingRank}",(searingRank == 5 ? 145m : 170m)*(1m-.05m*t.Rank("totemic-focus")),0m,0m,
            new AbilityEffectDefinition {
                Key="searing-totem-tick",EffectType=AbilityEffectTypes.PeriodicDamage,
                TargetType=AbilityTargetTypes.Enemy,SchoolKey="fire",ResolutionType=CombatResolutionTypes.Spell,
                MitigationType=DamageMitigationTypes.None,CanMiss=false,CanCrit=true,
                AuraKey="searing-totem",DurationSeconds=searingDuration,TickIntervalSeconds=2m,
                MinimumValue=(searingBase+firePower*.017m)*(1m+.05m*t.Rank("call-of-flame")),
                MaximumValue=(searingBase+firePower*.017m)*(1m+.05m*t.Rank("call-of-flame"))
            });
        // Forever 70532 Fire Nova R5: 239 base + 5 levels × 1.3 (408428), 375 Mana,
        // 10-second base cooldown. Requires a live source-owned Fire totem.
        // Historical-provisional Trial by Fire (ImprovedFireNova in the pinned
        // source) gives +10% damage and -2 seconds per rank, independently of
        // Call of Flame: gunba/wow-forever-sim@1cc5ae1e, sim/shaman/talents.go
        // and fire_totems.go.
        var trialByFireRank=t.Rank("trial-by-fire");
        var novaEffect=impact("fire-nova-impact","fire",
            (245.5m+firePower*.143m)*fire*(1m+.1m*trialByFireRank));
        novaEffect.MaxTargets=9;
        var nova=spell("fire-nova","Fire Nova",375m,0m,10m-2m*trialByFireRank,novaEffect);
        nova.RequiredSourceAuraKeys.Add("shaman-fire-totem-active");
        // Elemental Mastery uses a source aura; a separate event processor applies the cast-time
        // adjustment during its 15-second active window without touching shared timing logic.
        var mastery=spell("elemental-mastery","Lightning Mastery",0m,0m,120m,
            new AbilityEffectDefinition{Key="elemental-mastery-buff",EffectType=AbilityEffectTypes.ApplyAura,
                TargetType=AbilityTargetTypes.Self,ResolutionType=CombatResolutionTypes.AlwaysHits,
                AuraKey="elemental-mastery",DurationSeconds=15m,CanMiss=false,CanCrit=false});
        // 16166 has no global cooldown. Keep the saved priority key for compatibility.
        mastery.IsOffGlobalCooldown=true;
        mastery.GlobalCooldownSeconds=0m;
        var extraBolt = spell("lightning-overload-bolt", "Lightning Overload: Lightning Bolt",0m,0m,0m,
            impact("overload-bolt-impact","nature",(v.LightningBoltDamage+stormBonus+naturePower*.714m)*nature*.5m));
        var extraRank7 = spell("lightning-overload-bolt-rank7", "Lightning Overload: Lightning Bolt Rank 7",0m,0m,0m,
            impact("overload-rank7-impact","nature",rank7.Effects.Single().MinimumValue*.5m));
        var extraChain = spell("lightning-overload-chain", "Lightning Overload: Chain Lightning",0m,0m,0m,
            impact("overload-chain-impact","nature",(v.ChainLightningDamage+stormBonus+naturePower*.714m)*nature*.5m));
        extraChain.Effects.Single().MaxTargets=3;
        // 16120 effects 693374 and 1377281. Apply once in the shared spellbook,
        // after Convection. Triggered copies have their own critical rolls.
        if (t.Rank("call-of-thunder") > 0)
        {
            foreach (var lightning in new[] { bolt, rank7, chain, extraBolt, extraRank7, extraChain })
            {
                lightning.ResourceCosts.Single().Amount *= .5m;
                lightning.Effects.Single().BonusCriticalChancePercent += 5m;
            }
        }
        // Self-targeted party totem approximation (solo actor only). 10 Mana/2 sec,
        // 300-second duration, 100 Mana placement cost; no phantom MP5 multiplier.
        var manaSpring = spell("mana-spring-totem", "Mana Spring Totem", 100m, 0m, 0m,
            new AbilityEffectDefinition
            {
                Key="mana-spring-totem-tick", EffectType=AbilityEffectTypes.PeriodicResourceChange,
                TargetType=AbilityTargetTypes.Self, ResourceChangeOperation=ResourceChangeOperationTypes.Gain,
                ResourceKey="mana", ResolutionType=CombatResolutionTypes.AlwaysHits,
                AuraKey="mana-spring-totem", DurationSeconds=300m, TickIntervalSeconds=2m,
                MinimumValue=10m, MaximumValue=10m, CanMiss=false, CanCrit=false
            });
        foreach (var extra in new[] {extraBolt,extraRank7,extraChain})
        { extra.IsOffGlobalCooldown=true; extra.GlobalCooldownSeconds=0m; }
        var shield=ForeverShamanSharedAbilities.CreateLightningShield();
        shield.ResourceCosts.Single(c=>c.ResourceKey=="mana").Amount*=shockFocusMultiplier;
        var earthTotem=ForeverShamanTotemCalls.StrengthOfEarth();
        var stoneskinTotem=ForeverShamanTotemCalls.Stoneskin();
        var windfuryTotem=ForeverShamanSharedAbilities.CreateWindfuryTotem();
        List<AbilityDefinition> book = [bolt,rank7,chain,flameShock,earthShock,searing,nova,
            extraBolt,extraRank7,extraChain,manaSpring,shield,earthTotem,stoneskinTotem,windfuryTotem];
        if (raid)
        {
            // Spell 10392 caps at 49. The level gain is 5 x 1.5 with the full .714 coefficient.
            var damage = (247.5m + stormBonus + naturePower * .714m) * nature;
            var rank8 = spell("lightning-bolt-rank8", "Lightning Bolt Rank 8", 160m * convection,
                bolt.CastTimeSeconds, 0m, impact("rank8-impact", "nature", damage));
            var extra = spell("lightning-overload-bolt-rank8", "Lightning Overload: Lightning Bolt Rank 8",
                0m, 0m, 0m, impact("overload-rank8-impact", "nature", damage * .5m));
            extra.IsOffGlobalCooldown = true;
            extra.GlobalCooldownSeconds = 0m;
            if (t.Rank("call-of-thunder") > 0)
            {
                rank8.ResourceCosts[0].Amount *= .5m;
                rank8.Effects[0].BonusCriticalChancePercent = extra.Effects[0].BonusCriticalChancePercent = 5m;
            }
            book.Add(rank8);
            book.Add(extra);

            // Use the default trained Strength rank (10442). Fire attacks and water
            // regeneration are driven by their slot auras in ElementalRaidTotems.
            var discount = 1m - .05m * t.Rank("totemic-focus");
            earthTotem.ResourceCosts[0].Amount = 225m;
            searing.GlobalCooldownSeconds = manaSpring.GlobalCooldownSeconds = 1m;
            searing.Effects[0] = aura("searing-totem-tick", "searing-totem", searingDuration, AbilityTargetTypes.Enemy);
            manaSpring.Effects[0] = aura("mana-spring-totem-tick", "mana-spring-totem", 300m);
            if (t.Rank("mana-tide-totem") > 0)
            {
                var tide = spell("mana-tide-totem", "Mana Tide Totem", 60m * discount, 0m, 300m,
                    aura("mana-tide-aura", "mana-tide-active", 13m));
                tide.GlobalCooldownSeconds = 1m;
                book.Add(tide);
            }
            if (t.Rank("water-shield") > 0)
                book.Add(spell("water-shield", "Water Shield", 0m, 0m, 0m, aura("water-shield-aura", "water-shield", 600m)));

            static AbilityEffectDefinition aura(string key, string name, decimal duration, string target = AbilityTargetTypes.Self) =>
                new() { Key = key, EffectType = AbilityEffectTypes.ApplyAura, TargetType = target,
                    AuraKey = name, DurationSeconds = duration, ResolutionType = CombatResolutionTypes.AlwaysHits,
                    CanMiss = false, CanCrit = false };
        }
        if (t.Rank("lava-burst") > 0) book.Add(lava);
        if (t.Rank("lava-burst") > 0 || t.Rank("elemental-mastery") > 0) book.Add(mastery);
        return book;
    }
}
