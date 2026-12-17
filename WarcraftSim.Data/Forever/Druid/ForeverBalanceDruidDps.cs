using System.Text.Json.Serialization;
using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Simulation;

namespace WarcraftSim.Data.Forever.Druid;

/// <summary>Modeled level-60 Balance talents; filler points have no phantom benefits.</summary>
public sealed class ForeverBalanceDruidTalents
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool UseBuild71427 { get; set; }

    public int BalancePointsSpent { get; set; } = 41;
    public int FeralPointsSpent { get; set; }
    public int RestorationPointsSpent { get; set; } = 10;
    public Dictionary<string,int> Ranks { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["improved-wrath"]=5, ["genesis"]=5, ["improved-moonfire"]=2,
        ["moonglow"]=3, ["natures-majesty"]=2, ["natures-reach"]=2,
        ["natures-splendor"]=1, ["insect-swarm"]=1, ["vengeance"]=5,
        ["eclipse"]=3, ["moonfury"]=5, ["moonkin-form"]=1
    };
    private static readonly Dictionary<string, (string Tree,int Maximum)> Supported = new(StringComparer.OrdinalIgnoreCase)
    {
        ["improved-wrath"]=("balance",5), ["genesis"]=("balance",5),
        ["improved-moonfire"]=("balance",2),["moonglow"]=("balance",3),
        ["natures-majesty"]=("balance",2),["natures-reach"]=("balance",2),
        ["natures-splendor"]=("balance",1),["insect-swarm"]=("balance",1),
        ["vengeance"]=("balance",5),["eclipse"]=("balance",3),
        ["moonfury"]=("balance",5),["moonkin-form"]=("balance",1),
        ["natures-grace"]=("balance",1),["starlight-wrath"]=("balance",5),
        ["improved-starfire"]=("balance",5),["naturalist"]=("restoration",5),
        ["subtlety"]=("restoration",3), ["reflection"]=("restoration",3),
        ["natures-focus"]=("restoration",5), ["furor"]=("restoration",5)
    };
    public static IReadOnlyList<(string Key,string Tree,int MaxRank)> SupportedTalentMetadata =>
        Supported.Select(x=>(x.Key,x.Value.Tree,x.Value.Maximum)).ToArray();

    public int Rank(string key)=>Ranks?.GetValueOrDefault(key)??0;
    // The historical solo builder allocates Improved Wrath and Improved Starfire
    // separately. Direct simulations may explicitly select Starlight Wrath (16814).
    public int WrathSpeedRank() => Rank("starlight-wrath") > 0 ? Rank("starlight-wrath") : Rank("improved-wrath");
    public int StarfireSpeedRank() => UseBuild71427 || Rank("starlight-wrath") > 0 ? Rank("starlight-wrath") : Rank("improved-starfire");

    // 71427 ladders 17069 and 17106. Historical profiles retain the old rates.
    public decimal NaturalistMultiplier() => 1m + Rank("naturalist") * (UseBuild71427 ? .02m : .01m);
    public decimal CastingRegenFraction() => UseBuild71427
        ? Rank("reflection") switch { 1 => .17m, 2 => .33m, 3 => .50m, _ => 0m }
        : Rank("reflection") * .5m / 3m;

    public void Validate()
    {
        if (Ranks is null || BalancePointsSpent<0 || FeralPointsSpent<0 || RestorationPointsSpent<0 ||
            BalancePointsSpent+FeralPointsSpent+RestorationPointsSpent>51)
            throw new ArgumentException("Balance talents require at most 51 allocated points.");
        if (UseBuild71427)
        {
            BalanceTalentTree71427.Validate(this);
            return;
        }
        var balance=0; var resto=0;
        foreach(var (key,rank) in Ranks)
        {
            if(!Supported.TryGetValue(key,out var allow)||rank<0||rank>allow.Maximum)
                throw new ArgumentException($"Unsupported Balance talent rank: {key}={rank}.");
            if(allow.Tree=="balance")balance+=rank;
            if(allow.Tree=="restoration")resto+=rank;
        }
        if (Rank("starlight-wrath") > 0 && (Rank("improved-wrath") > 0 || Rank("improved-starfire") > 0))
            throw new ArgumentException("Starlight Wrath cannot be combined with historical Improved Wrath or Improved Starfire.");
        if(balance>BalancePointsSpent||resto>RestorationPointsSpent)
            throw new ArgumentException("Balance talent ranks exceed allocated points.");
        if(Rank("eclipse")>0&&BalancePointsSpent<21)
            throw new ArgumentException("Eclipse needs 21 Balance points.");
        if(Rank("moonkin-form")>0&&BalancePointsSpent<31)
            throw new ArgumentException("Moonkin Form needs 31 Balance points.");
        if(Rank("insect-swarm")>0&&BalancePointsSpent<16)
            throw new ArgumentException("Insect Swarm needs 16 Balance points.");
        if(Rank("natures-splendor")>0&&Rank("natures-majesty")==0)
            throw new ArgumentException("Nature's Splendor requires Nature's Majesty.");
    }
}
public sealed class ForeverBalanceDruidTuning
{
    // Level 60, build 71427. Fixed damage uses base plus level growth,
    // without a random range. Starfire assumes the rank VII book.
    public decimal WrathDamage {get;set;}=97m;
    public decimal WrathMana {get;set;}=120m;
    public decimal StarfireDamage {get;set;}=533m;
    public decimal StarfireMana {get;set;}=340m;
    public decimal MoonfireDirectDamage {get;set;}=139.6m;
    public decimal MoonfireTickDamage {get;set;}=60m;
    public decimal MoonfireMana {get;set;}=375m;
    public decimal InsectSwarmTickDamage {get;set;}=31m;
    public decimal InsectSwarmMana {get;set;}=160m;
    // Hurricane rank III (17402) triggers 1278759 once per second.
    public decimal HurricaneMana {get;set;}=1495m;
    public decimal HurricaneTickDamage {get;set;}=132m;
    // Forever rank 4: 115 Mana, 505 armor reduction, 40 sec.
    public decimal FaerieFireMana {get;set;}=115m;
    public decimal FaerieFireArmorReduction {get;set;}=505m;
    public decimal ThornsBaseDamage {get;set;}=45m;
    public decimal ThornsSpellPowerCoefficient {get;set;}=.06m;
    public decimal ManaRegenPerSecond {get;set;}=7m;
    public decimal EclipseCastReductionPerRank {get;set;}=0.1666666666666666666666666667m;
}
public static class ForeverBalanceDruidSpellbook
{
    public static IReadOnlyList<AbilityDefinition> Create(ForeverBalanceDruidTalents t,
        ForeverBalanceDruidTuning v, decimal spellPower, decimal arcaneBonus = 0m, decimal natureBonus = 0m)
    {
        ArgumentNullException.ThrowIfNull(t);ArgumentNullException.ThrowIfNull(v);
        if(spellPower<0m)throw new ArgumentException("Spell power must be nonnegative.");
        var arcanePower = spellPower + arcaneBonus;
        var naturePower = spellPower + natureBonus;
        static AbilityEffectDefinition hit(string key,string school,decimal damage)=>new()
        {
            Key=key,EffectType=AbilityEffectTypes.DirectDamage,TargetType=AbilityTargetTypes.Enemy,
            SchoolKey=school,ResolutionType=CombatResolutionTypes.Spell,MitigationType=DamageMitigationTypes.None,
            CanMiss=true,CanCrit=true,MinimumValue=damage,MaximumValue=damage
        };
        static AbilityEffectDefinition dot(string key,string aura,string school,decimal damage,decimal duration,decimal interval=3m)=>new()
        {
            Key=key,EffectType=AbilityEffectTypes.PeriodicDamage,TargetType=AbilityTargetTypes.Enemy,
            SchoolKey=school,ResolutionType=CombatResolutionTypes.Spell,MitigationType=DamageMitigationTypes.None,
            // Once the DoT aura lands, each tick can crit but does not reroll spell hit.
            CanMiss=false,CanCrit=true,MinimumValue=damage,MaximumValue=damage,AuraKey=aura,
            DurationSeconds=duration,TickIntervalSeconds=interval,IncludeExpirationBoundaryTick=true
        };
        static AbilityDefinition spell(string key,string name,decimal mana,decimal cast,params AbilityEffectDefinition[] effects)=>new()
        {
            Key=key,Name=name,ClassKey="druid",SpecializationKey="balance",CastTimeSeconds=cast,
            GlobalCooldownSeconds=1.5m,
            ResourceCosts=[new AbilityResourceCost{ResourceKey="mana",Amount=Math.Max(0m,mana)}],
            Effects=effects.ToList()
        };
        var damageBonus = t.UseBuild71427
            ? 1m + .10m * t.Rank("moonkin-form")
            : 1m + t.Rank("moonfury") * .02m;
        // Skip the neutral factor to retain absent/zero-rank decimal serialization.
        if(t.Rank("naturalist")!=0)damageBonus*=t.NaturalistMultiplier();
        var dotBonus = 1m + t.Rank("genesis") * (t.UseBuild71427 ? .02m : .01m);
        var moonRank = t.Rank(t.UseBuild71427 ? "moon-and-stars" : "improved-moonfire");
        var moonBonus = 1m + moonRank * .05m;
        // Starlight Wrath scales the base cost before Moonglow. Historical
        // Improved Wrath instead shares one additive reduction with Moonglow.
        var moonglow=1m-(t.Rank("moonglow") switch {1=>.08m,2=>.17m,3=>.25m,_=>0.00m});
        var wrathMana=t.Rank("starlight-wrath")>0
            ? v.WrathMana*moonglow*(1m-t.WrathSpeedRank()*.1m)
            : v.WrathMana*(moonglow-t.WrathSpeedRank()*.1m);
        var durationBonus=t.Rank("natures-splendor")>0?3m:0m;
        var wrath=spell("wrath","Wrath",wrathMana,
            Math.Max(1m,2m-t.WrathSpeedRank()*.1m),
            hit("wrath-impact","nature",(v.WrathDamage+naturePower*.571m)*damageBonus));
        if (t.UseBuild71427)
            wrath.Effects[0].BonusCriticalChancePercent = BalanceTalentTree71427.EclipseWrathCrit(t.Rank("eclipse"));
        var starfire=spell("starfire","Starfire",v.StarfireMana*moonglow,
            Math.Max(1.5m,3.5m-t.StarfireSpeedRank()*.1m),
            hit("starfire-impact","arcane",(v.StarfireDamage+arcanePower*1m)*damageBonus));
        var moonfire=spell("moonfire","Moonfire",v.MoonfireMana*moonglow,0m,
            hit("moonfire-impact","arcane",(v.MoonfireDirectDamage+arcanePower*.15m)*damageBonus*moonBonus),
            dot("moonfire-tick","moonfire","arcane",
                (v.MoonfireTickDamage+arcanePower*.13m)*damageBonus*dotBonus*moonBonus,12m+durationBonus));
        // The DoT is attached to the direct Moonfire hit, not independently
        // reapplied after that initial spell is resisted.
        moonfire.Effects[1].DependsOnEffectKey = "moonfire-impact";
        foreach(var effect in moonfire.Effects)
            effect.BonusCriticalChancePercent=moonRank*5m;
        var swarm=spell("insect-swarm","Insect Swarm",v.InsectSwarmMana*moonglow,0m,
            dot("insect-swarm-tick","insect-swarm","nature",
                (v.InsectSwarmTickDamage+naturePower*.158m)*damageBonus*dotBonus,12m+(durationBonus>0m?2m:0m),2m));
        // A standalone DoT rolls spell hit on application. The executor
        // disables further miss rolls on periodic ticks.
        swarm.Effects[0].CanMiss = true;
        // Genesis effect 1291838 matches Hurricane trigger 1278759 (mask 4194304).
        var hurricaneBonus = t.UseBuild71427 ? damageBonus * dotBonus : damageBonus;
        var hurricane=spell("hurricane","Hurricane",v.HurricaneMana*moonglow,0m,
            hit("hurricane-tick","nature",
                (v.HurricaneTickDamage+naturePower*.03m)*hurricaneBonus));
        hurricane.Effects[0].ApplyOnChannelTick=true;
        hurricane.ChannelDurationSeconds=10m;
        hurricane.ChannelTickIntervalSeconds=1m;
        // Forever removed Hurricane's cooldown; never set a made-up cooldown.
        var faerieFire=spell("faerie-fire", "Faerie Fire",v.FaerieFireMana,0m,
            new AbilityEffectDefinition {
                Key="faerie-fire-armor",EffectType=AbilityEffectTypes.ApplyAura,
                TargetType=AbilityTargetTypes.Enemy,SchoolKey="nature",
                AuraKey="druid-faerie-fire",DurationSeconds=40m,
                ResolutionType=CombatResolutionTypes.AlwaysHits,CanMiss=false,CanCrit=false
            });
        var spells=new List<AbilityDefinition>{wrath,starfire,moonfire,hurricane,faerieFire};
        if(t.Rank("insect-swarm")>0)spells.Add(swarm);
        return spells;
    }
}
