using WarcraftSim.Core.Abilities;
using WarcraftSim.Core.Simulation;
using WarcraftSim.Data.Forever.Mage;

namespace WarcraftSim.Data.Forever.Mage;

/// <summary>Modeled level-60 Mage spells. All beta ranks and coefficients are explicit
/// tuning assumptions. CP132's specialization processor handles stateful procs.</summary>
public static class ForeverMageDpsSpellbook
{
    // Triggered missiles 10274 (trained rank 7) and 25346 (book rank 8).
    public const decimal ArcaneMissilesPowerPerTick = .286m;

    // Rank 6 direct spells 10202, 10216 and triggered ticks 1279949, 1279990.
    public const decimal ArcaneExplosionPower = .143m;
    public const decimal FlamestrikePower = .157m;
    public const decimal FlamestrikeTickPower = .032m;
    public const decimal BlizzardTickPower = .042m;

    // EV-0253, including Mage observations at 36 and 136 Spirit.
    public static decimal SpiritManaPerSecond(decimal spirit) =>
        Math.Clamp(spirit,0m,50m)/4m + Math.Max(0m,spirit-50m)/8m;

    public static decimal EvocationManaPerTick(decimal spirit) => 2m * 16m * SpiritManaPerSecond(spirit);

    public static IReadOnlyList<AbilityDefinition> Create(ForeverMageTalentBuild t, ForeverMageTuning tuning, decimal sp, decimal spirit = 0m, decimal maximumMana = 0m,
        decimal firePowerBonus = 0m, decimal frostPowerBonus = 0m, decimal arcanePowerBonus = 0m, decimal manaShieldBonus = 0m)
    {
        // Forever Arcane Instability increases ALL spell damage, not Arcane
        // damage alone. Fire Power remains a separate dynamic target modifier.
        decimal globalSpellDamage = 1m + t.Rank("arcane-instability") * .01m;
        var arcaneSp = sp + arcanePowerBonus;
        var fireSp = sp + firePowerBonus;
        var frostSp = sp + frostPowerBonus;
        // A dual-school spell receives one school bonus, never both.
        var frostfireSp = sp + Math.Max(firePowerBonus, frostPowerBonus);
        decimal fire = globalSpellDamage;
        // Piercing Ice is removed in current Forever (build 70532).
        // Do not apply the obsolete Classic Frost-damage passive.
        decimal frost = globalSpellDamage;
        decimal arcane = globalSpellDamage;
        static AbilityEffectDefinition hit(string key, string school, decimal raw, decimal multiplier = 1m) => new()
        {
            Key = key, EffectType = AbilityEffectTypes.DirectDamage,
            TargetType = AbilityTargetTypes.Enemy, SchoolKey = school,
            ResolutionType = CombatResolutionTypes.Spell,
            MitigationType = DamageMitigationTypes.None,
            CanMiss = true, CanCrit = true, MinimumValue = raw, MaximumValue = raw,
            DamageMultiplier = multiplier
        };
        static AbilityEffectDefinition dot(string key, string aura, string school, decimal tick,
            decimal duration, decimal interval) => new()
        {
            Key = key, EffectType = AbilityEffectTypes.PeriodicDamage,
            TargetType = AbilityTargetTypes.Enemy, SchoolKey = school,
            ResolutionType = CombatResolutionTypes.Spell,
            MitigationType = DamageMitigationTypes.None, CanMiss = true, CanCrit = true,
            MinimumValue = tick, MaximumValue = tick, AuraKey = aura,
            DurationSeconds = duration, TickIntervalSeconds = interval,
            IncludeExpirationBoundaryTick = true
        };
        static AbilityDefinition spell(string key, string name, decimal mana, decimal cast, params AbilityEffectDefinition[] effects) => new()
        {
            Key = key, Name = name, ClassKey = "mage", CastTimeSeconds = cast,
            GlobalCooldownSeconds = 1.5m,
            ResourceCosts = mana > 0 ? [new AbilityResourceCost { ResourceKey = "mana", Amount = mana }] : [],
            Effects = effects.ToList()
        };
        decimal frostfireMult = Math.Max(fire, frost); // Provisional dual-school talent benefit.
        var fireball = spell("fireball", "Fireball", tuning.FireballMana,
            Math.Max(1m, tuning.FireballCastSeconds - .1m * t.Rank("accelerant")),
            hit("fireball-impact", "fire", tuning.FireballDamage + fireSp * 1m, fire),
            dot("fireball-dot-tick","fireball-dot","fire",
                tuning.FireballDotTick*fire,8m,2m));
        // Level-60 rank 12: the 60-damage/8s DoT is attached only when
        // direct Fireball lands; missed spells apply neither component.
        fireball.Effects[1].DependsOnEffectKey="fireball-impact";
        fireball.Effects[1].CanMiss=false;
        // Unlike a direct Fireball impact, the legacy 2-second damage
        // component does not have independently confirmed crit eligibility.
        // Keep it non-critical pending a current-client proc-mask source.
        fireball.Effects[1].CanCrit=false;
        var frostbolt = spell("frostbolt", "Frostbolt", tuning.FrostboltMana,
            Math.Max(1m,tuning.FrostboltCastSeconds - .1m*t.Rank("improved-frostbolt")),
            hit("frostbolt-impact", "frost", tuning.FrostboltDamage + frostSp * .814m, frost),
            new AbilityEffectDefinition {
                Key="frostbolt-chill",EffectType=AbilityEffectTypes.ApplyAura,
                TargetType=AbilityTargetTypes.Enemy,SchoolKey="frost",
                AuraKey="mage-frostbolt-chill",
                DurationSeconds=9m*(1m+.11m*t.Rank("permafrost")),
                DependsOnEffectKey="frostbolt-impact",
                ResolutionType=CombatResolutionTypes.AlwaysHits,
                CanMiss=false,CanCrit=false
            });
        var frostfire = spell("frostfire-bolt", "Frostfire Bolt", tuning.FrostfireBoltMana,
            Math.Max(1m, 3m - t.Rank("accelerant") * .1m),
            hit("frostfire-impact", "fire", tuning.FrostfireBoltDamage + frostfireSp * .814m, frostfireMult),
            dot("frostfire-tick", "frostfire-dot", "fire",
                (tuning.FrostfireDotTick + frostfireSp * .08m) * frostfireMult, 9m, 3m));
        frostfire.Effects.Single(e => e.Key == "frostfire-tick")
            .DependsOnEffectKey = "frostfire-impact";
        // Current Forever Frostfire Bolt counts as both Fire and Frost and
        // applies a 40% Chill on a landed impact. No simulated boss motion.
        frostfire.Effects.Add(new AbilityEffectDefinition {
            Key="frostfire-chill",EffectType=AbilityEffectTypes.ApplyAura,
            TargetType=AbilityTargetTypes.Enemy,SchoolKey="frost",
            AuraKey="mage-frostfire-chill",
            DurationSeconds=9m*(1m+.11m*t.Rank("permafrost")),
            DependsOnEffectKey="frostfire-impact",
            ResolutionType=CombatResolutionTypes.AlwaysHits,
            CanMiss=false,CanCrit=false
        });
        // 70425: 1.5s, 40% less damage and coefficient, granting timed Int-based Spell Damage stacks.
        var arcaneBlast = spell("arcane-blast", "Arcane Blast", tuning.ArcaneBlastMana, 1.5m,
            hit("arcane-blast-impact", "arcane", tuning.ArcaneBlastDamage * .6m + arcaneSp * .429m, arcane));
        var arcaneWrath = spell("arcane-wrath", "Arcane Wrath", tuning.ArcaneWrathMana, 3.5m,
            hit("arcane-wrath-impact", "arcane",
                tuning.ArcaneWrathDamage + (arcaneSp + maximumMana * .05m) * 1m, arcane));
        // Accelerant was expanded in 70685 to Arcane Wrath as well.
        arcaneWrath.CastTimeSeconds=Math.Max(1m,
            arcaneWrath.CastTimeSeconds-.1m*t.Rank("accelerant"));
        arcaneWrath.CooldownSeconds = 6m;
        // October 2026 Forever Frost Channeling: -5% Frost spell mana/rank.
        // The cost mask on 11160 includes Frostfire Bolt and the Frost
        // defensives Ice Block and Ice Barrier (family flag 0x80000).
        var frostCostMultiplier = 1m - .05m * t.Rank("frost-channeling");
        foreach (var frostSpell in new[] { frostbolt, frostfire })
            foreach (var cost in frostSpell.ResourceCosts.Where(c => c.ResourceKey == "mana"))
                cost.Amount *= frostCostMultiplier;
        // Utility slow replaces extreme Frostbolt downranking, not a default raid filler.
        var frostBlast = spell("frost-blast", "Frost Blast", tuning.FrostBlastMana,
            Math.Max(1m,1.5m-.1m*t.Rank("improved-frostbolt")),
            hit("frost-blast-impact", "frost", tuning.FrostBlastDamage + frostSp * tuning.FrostBlastSpellPowerCoefficient, frost),
            new AbilityEffectDefinition {
                Key="frost-blast-chill",EffectType=AbilityEffectTypes.ApplyAura,
                TargetType=AbilityTargetTypes.Enemy,SchoolKey="frost",
                AuraKey="mage-frost-blast-chill",
                DurationSeconds=9m*(1m+.11m*t.Rank("permafrost")),
                DependsOnEffectKey="frost-blast-impact",
                ResolutionType=CombatResolutionTypes.AlwaysHits,
                CanMiss=false,CanCrit=false
            });
        foreach (var cost in frostBlast.ResourceCosts.Where(c => c.ResourceKey == "mana"))
            cost.Amount *= frostCostMultiplier;
        var missilesEffect = hit("arcane-missiles-tick", "arcane",
            (tuning.ArcaneMissilesTick + arcaneSp * ArcaneMissilesPowerPerTick) * arcane);
        missilesEffect.ApplyOnChannelTick = true;
        var missiles = spell("arcane-missiles", "Arcane Missiles", tuning.ArcaneMissilesMana, 0m,
            missilesEffect);
        missiles.ChannelDurationSeconds = 5m;
        missiles.ChannelTickIntervalSeconds = 1m;
        // 70630 level-60 Pyroblast rank 8: 520-646 direct and 212 over 12s
        // (53 per 3-second tick). Both components require landed direct impact.
        // Exact spell-power distribution between the two effects is provisional.
        var pyro = spell("pyroblast", "Pyroblast", tuning.PyroblastMana, 6m,
            hit("pyroblast-impact", "fire", tuning.PyroblastDamage + fireSp * 1m, fire),
            dot("pyroblast-dot-tick", "pyroblast-dot", "fire",
                (tuning.PyroblastDotTick + fireSp * tuning.PyroblastDotPowerPerTick) * fire,
                12m, 3m));
        pyro.Effects[1].DependsOnEffectKey = "pyroblast-impact";
        pyro.Effects[1].CanMiss = false;
        // Forever client 70630 rank 7: 166-196 Fire damage, 150 Mana, 1.5s cast.
        // The 1.5/3.5 direct-spell coefficient follows existing caster conventions.
        var scorch = spell("scorch", "Scorch", tuning.ScorchMana, 1.5m,
            hit("scorch-impact", "fire", tuning.ScorchDamage + fireSp * .429m, fire));
        var fireblast = spell("fire-blast", "Fire Blast", tuning.FireBlastMana, 0m,
            hit("fire-blast-impact", "fire", tuning.FireBlastDamage + fireSp * .429m, fire));
        // Current 70532 Improved Fire Blast: -1/-2 seconds; additional
        // range is encounter geometry, not bonus damage.
        fireblast.CooldownSeconds = 8m - t.Rank("improved-fire-blast");
        // Client 70707: Ice Lance ranks 1-6 share Fire Blast category 19,
        // with an eight-second base lockout. Anara casts repeat at six
        // seconds with Improved Fire Blast. Use the initiating spell's
        // cooldown for the group (cross-spell timing remains provisional).
        fireblast.SharedCooldownGroupKey="mage-fire-blast-ice-lance";
        fireblast.SharedCooldownSeconds=fireblast.CooldownSeconds;
        var lance = spell("ice-lance", "Ice Lance", tuning.IceLanceMana, 0m,
            hit("ice-lance-impact", "frost", tuning.IceLanceDamage + frostSp * .115m, frost));
        lance.CooldownSeconds=8m;
        lance.SharedCooldownGroupKey="mage-fire-blast-ice-lance";
        lance.SharedCooldownSeconds=8m;
        foreach (var cost in lance.ResourceCosts.Where(c => c.ResourceKey == "mana"))
            cost.Amount *= frostCostMultiplier;
        // Build 70532 Cone of Cold rank 5: 325-355 Frost, 555 Mana,
        // 10-second cooldown. Stationary solo target is assumed in the cone;
        // slow geometry and target cap remain encounter-dependent.
        var cone = spell("cone-of-cold", "Cone of Cold", 555m *
            frostCostMultiplier, 0m,
            hit("cone-of-cold-impact", "frost", 340m + frostSp * .129m,
                frost*(1m+(t.Rank("improved-cone-of-cold") switch {
                    1=>.12m, 2=>.23m, 3=>.35m, _=>0m }))));
        cone.CooldownSeconds = 10m;
        // Cone of Cold is a frontal AoE. Solo geometry is represented by
        // explicit configured enemies only, never invented movement/range.
        cone.Effects[0].MaxTargets=9;
        // Level-60 Frost Nova rank 4, spell 10230 (70685):
        // 69.11-76.89 Frost, average 73, 145 Mana, 25s CD.
        // Explicit enemy targets receive damage; roots and melee-range
        // geometry are encounter-only and not granted to training bosses.
        var frostNova=spell("frost-nova","Frost Nova",145m*frostCostMultiplier,0m,
            hit("frost-nova-impact","frost",73m, frost));
        frostNova.Effects[0].MaxTargets=9;
        frostNova.CooldownSeconds=25m-2m*t.Rank("improved-frost-nova");
        // Provisional 70707: rank 1/2 reduces cooldown by 2/4 seconds.
        var igniteTick = dot("ignite-tick", "mage-ignite", "fire", 0m, 4m, 2m);
        igniteTick.SnapshotIncludesTargetVulnerabilities = true;
        igniteTick.CanMiss = false; igniteTick.CanCrit = false;
        var ignite = spell("mage-ignite", "Ignite (reactive)", 0m, 0m, igniteTick);
        ignite.IsOffGlobalCooldown = true; ignite.GlobalCooldownSeconds = 0m;
        // Spell 12051 restores full Spirit regeneration plus 1500%.
        // The runner pauses ordinary Spirit recovery while these ticks own it.
        var evocationTick = EvocationManaPerTick(spirit);
        var evocationEffect = new AbilityEffectDefinition
        {
            Key = "evocation-mana", EffectType = AbilityEffectTypes.ResourceChange,
            TargetType = AbilityTargetTypes.Self,
            ResourceChangeOperation = ResourceChangeOperationTypes.Gain,
            ResourceKey = "mana", ResolutionType = CombatResolutionTypes.AlwaysHits,
            MinimumValue = evocationTick, MaximumValue = evocationTick,
            CanMiss = false, CanCrit = false, ApplyOnChannelTick = true
        };
        var evocation = spell("evocation", "Evocation", 0m, 0m, evocationEffect);
        evocation.ChannelDurationSeconds = 8m;
        evocation.ChannelTickIntervalSeconds = 2m;
        evocation.CooldownSeconds = 480m;

        // CP175: shared CombatUseItemProcessor registers the potion once.
        // Current 70532 client rank data: Arcane Explosion R6 232-252, 390 Mana;
        // Blizzard R6 1168 damage over eight ticks, 1400 Mana. Ground
        // geometry is an explicit target-set approximation (up to nine enemies).
        // Base points include level gain through the rank cap at level 60.
        var arcaneExplosion = spell("arcane-explosion", "Arcane Explosion", 390m, 0m,
            hit("arcane-explosion-impact", "arcane", 248.5m + arcaneSp * ArcaneExplosionPower, arcane));
        arcaneExplosion.Effects[0].MaxTargets = 9;
        var blizzardTick = hit("blizzard-tick", "frost", 146m + frostSp * BlizzardTickPower, frost);
        blizzardTick.MaxTargets = 9;
        blizzardTick.ApplyOnChannelTick = true;
        var blizzard = spell("blizzard", "Blizzard", 1400m * frostCostMultiplier, 0m, blizzardTick);
        blizzard.ChannelDurationSeconds = 8m;
        blizzard.ChannelTickIntervalSeconds = 1m;
        // Forever 70532 rank 6: 375-459 direct Fire and 332 over eight seconds.
        // Only one target-area ground effect is intentionally allowed in the
        // solo rotation; the engine resolves each configured enemy independently.
        var flamestrike = spell("flamestrike", "Flamestrike", 990m, 3m,
            hit("flamestrike-impact", "fire", 423.8m + fireSp * FlamestrikePower, fire),
            dot("flamestrike-ground-tick", "flamestrike", "fire",
                (83m + fireSp * FlamestrikeTickPower) * fire, 8m, 2m));
        flamestrike.Effects[0].MaxTargets = 9;
        flamestrike.Effects[0].BonusCriticalChancePercent =
            5m * t.Rank("improved-flamestrike");
        flamestrike.Effects[1].MaxTargets = 9;
        flamestrike.Effects[1].CanMiss = false;
        flamestrike.Effects[1].DependsOnEffectKey = "flamestrike-impact";
        flamestrike.ForbiddenTargetAuraKeys.Add("flamestrike");
        // Current Forever 70630 rank 5 Blast Wave: 453-533 Fire, 545 Mana,
        // instant with a 45s cooldown and 6s movement-speed daze.
        // Distance/radius remains caller-supplied through explicit enemy sets.
        var blastWaveDamage=hit("blast-wave-impact","fire",493m+fireSp*.129m,fire);
        blastWaveDamage.MaxTargets=9;
        var blastWaveSlow=new AbilityEffectDefinition {
            Key="blast-wave-daze",EffectType=AbilityEffectTypes.ApplyAura,
            TargetType=AbilityTargetTypes.Enemy,AuraKey="mage-blast-wave-daze",
            DurationSeconds=6m,MaxTargets=9,
            DependsOnEffectKey="blast-wave-impact",
            ResolutionType=CombatResolutionTypes.AlwaysHits,
            CanMiss=false,CanCrit=false
        };
        var blastWave=spell("blast-wave","Blast Wave",545m,0m,
            blastWaveDamage,blastWaveSlow);
        blastWave.CooldownSeconds=45m;
        // Trainer spells belong to every Mage; medal-talent abilities must
        // only exist when their owner invested the corresponding talent point.
        var spells = new List<AbilityDefinition> {arcaneExplosion, blizzard, flamestrike,
            fireball, frostbolt, frostfire, frostBlast, frostNova, missiles, scorch, fireblast, cone,
            ignite, evocation};
        if (t.Rank("blast-wave")>0) spells.Add(blastWave);
        if (t.Rank("arcane-blast")>0) spells.Add(arcaneBlast);
        if (t.Rank("arcane-wrath")>0) spells.Add(arcaneWrath);
        if (t.Rank("pyroblast")>0) spells.Add(pyro);
        if (t.Rank("ice-lance")>0) spells.Add(lance);
        if (t.Rank("presence-of-mind") > 0)
        {
            var pom = spell("presence-of-mind", "Presence of Mind", 0m, 0m,
                new AbilityEffectDefinition {
                    Key = "presence-of-mind-buff", EffectType = AbilityEffectTypes.ApplyAura,
                    TargetType = AbilityTargetTypes.Self, AuraKey = "mage-presence-of-mind",
                    DurationSeconds = 1201m, ResolutionType = CombatResolutionTypes.AlwaysHits,
                    CanMiss = false, CanCrit = false
                });
            pom.CooldownSeconds = 180m;
            pom.IsOffGlobalCooldown = true;
            pom.GlobalCooldownSeconds = 0m;
            pom.ForbiddenSourceAuraKeys.Add("mage-presence-of-mind");
            spells.Add(pom);
        }
        if (t.Rank("arcane-power") > 0)
        {
            var power = spell("arcane-power", "Arcane Power", 0m, 0m,
                new AbilityEffectDefinition {
                    Key = "arcane-power-buff", EffectType = AbilityEffectTypes.ApplyAura,
                    TargetType = AbilityTargetTypes.Self, AuraKey = "mage-arcane-power",
                    DurationSeconds = 15m, ResolutionType = CombatResolutionTypes.AlwaysHits,
                    CanMiss = false, CanCrit = false
                });
            power.CooldownSeconds = 180m;
            power.IsOffGlobalCooldown = true;
            power.GlobalCooldownSeconds = 0m;
            power.ForbiddenSourceAuraKeys.Add("mage-arcane-power");
            spells.Add(power);
        }
        // Mage Armor rank 3: 490 Mana, 30 minutes, +15 all magic
        // resistances and 50% Spirit regeneration while casting.
        // Arcane Shielding strengthens only the resistance component.
        var armor=spell("mage-armor","Mage Armor",490m,0m,
            new AbilityEffectDefinition {
                Key="mage-armor-aura",EffectType=AbilityEffectTypes.ApplyAura,
                TargetType=AbilityTargetTypes.Self,AuraKey="mage-armor",
                DurationSeconds=1800m,ResolutionType=CombatResolutionTypes.AlwaysHits,
                CanMiss=false,CanCrit=false
            });
        spells.Add(armor);
        // Current 70532 Ice Block rank 1: 15 Mana, ten seconds
        // invulnerable to incoming damage and unable to cast, 5-minute CD.
        if(t.Rank("ice-block")>0)
        {
            var iceBlock=spell("ice-block","Ice Block",15m * frostCostMultiplier,0m,
                new AbilityEffectDefinition {
                    Key="ice-block-aura",EffectType=AbilityEffectTypes.ApplyAura,
                    TargetType=AbilityTargetTypes.Self,AuraKey="mage-ice-block",
                    DurationSeconds=10m,ResolutionType=CombatResolutionTypes.AlwaysHits,
                    CanMiss=false,CanCrit=false
                });
            iceBlock.CooldownSeconds=300m;
            spells.Add(iceBlock);
        }
        // Current 70707 Ice Barrier rank 4: 480 Mana, 819+10% Frost SP absorbed,
        // 60s duration, 30s cooldown. The shared AbsorbManager handles
        // damage depletion and expiration; no artificial DPS contribution.
        if(t.Rank("ice-barrier")>0)
        {
            var barrier=spell("ice-barrier","Ice Barrier",480m * frostCostMultiplier,0m,
                new AbilityEffectDefinition {
                    Key="ice-barrier-absorb",EffectType=AbilityEffectTypes.Absorb,
                    TargetType=AbilityTargetTypes.Self,AbsorbKey="mage-ice-barrier",
                    DurationSeconds=60m,
                    MinimumValue=(819m+sp*.10m)*(1m+.10m*t.Rank("frost-warding")),
                    MaximumValue=(819m+sp*.10m)*(1m+.10m*t.Rank("frost-warding")),
                    ResolutionType=CombatResolutionTypes.AlwaysHits,
                    CanMiss=false,CanCrit=false
                });
            // Client 70707: one-minute +15% Frost damage persists even
            // after the absorb is depleted; an additional +5% requires the
            // actual active Ice Barrier absorb. The roll resolver reads both.
            barrier.Effects.Add(new AbilityEffectDefinition {
                Key="ice-barrier-frost-offense",
                EffectType=AbilityEffectTypes.ApplyAura,
                TargetType=AbilityTargetTypes.Self,
                AuraKey="mage-ice-barrier-frost-offense",
                DurationSeconds=60m,
                ResolutionType=CombatResolutionTypes.AlwaysHits,
                CanMiss=false,CanCrit=false
            });
            barrier.CooldownSeconds=30m;
            spells.Add(barrier);
        }
        // Provisional Forever rank 6 Mana Shield: 140 Mana, 570 physical
        // damage absorbed for 60s, 2 Mana per point absorbed.
        var manaShield=spell("mana-shield","Mana Shield",140m,0m,
            new AbilityEffectDefinition {
                Key="mana-shield-absorb",EffectType=AbilityEffectTypes.Absorb,
                TargetType=AbilityTargetTypes.Self,AbsorbKey="mage-mana-shield",
                DurationSeconds=60m,MinimumValue=570m+manaShieldBonus,MaximumValue=570m+manaShieldBonus,
                ResolutionType=CombatResolutionTypes.AlwaysHits,
                CanMiss=false,CanCrit=false
            },
            new AbilityEffectDefinition {
                Key="mana-shield-maintenance",EffectType=AbilityEffectTypes.ApplyAura,
                TargetType=AbilityTargetTypes.Self,AuraKey="mage-mana-shield-maintenance",
                DurationSeconds=60m,ResolutionType=CombatResolutionTypes.AlwaysHits,
                CanMiss=false,CanCrit=false
            });
        manaShield.ForbiddenSourceAuraKeys.Add("mage-mana-shield-maintenance");
        spells.Add(manaShield);
        // Forever 70532: no GCD or Mana, 10-minute Cold Snap resets other Frost cooldowns.
        if (t.Rank("cold-snap") > 0)
            spells.Add(new AbilityDefinition {
                Key = "cold-snap", Name = "Cold Snap", ClassKey = "mage",
                CooldownSeconds = 600m, IsOffGlobalCooldown = true,
                GlobalCooldownSeconds = 0m
            });
        // Forever 70532: each landed direct Fire hit grants +10% subsequent Fire crit
        // until the third direct Fire critical strike. No fixed aura duration.
        if (t.Rank("combustion") > 0) {
            var combustion = spell("combustion", "Combustion", 0m, 0m,
                new AbilityEffectDefinition {
                    Key = "combustion-buff", EffectType = AbilityEffectTypes.ApplyAura,
                    TargetType = AbilityTargetTypes.Self, AuraKey = "mage-combustion",
                    DurationSeconds = 1201m, ResolutionType = CombatResolutionTypes.AlwaysHits,
                    CanMiss = false, CanCrit = false
                });
            combustion.CooldownSeconds = 180m;
            combustion.GlobalCooldownSeconds = 0m;
            combustion.IsOffGlobalCooldown = true;
            combustion.ForbiddenSourceAuraKeys.Add("mage-combustion");
            spells.Add(combustion);
        }
        // The current Ice Block aura prevents any offensive cast, recovery
        // or other spell while active. The Ice Block ability itself cannot
        // be reused until its cooldown ends.
        foreach(var learned in spells)
            if(learned.Key!="ice-block")
                learned.ForbiddenSourceAuraKeys.Add("mage-ice-block");
        return spells;
    }
}

public sealed class ForeverMageTuning
{
    // Illustrative level-60 values. Not verified against final game spell ranks.
    // Forever 1.60.1.70532 rank 12, also confirmed in 70634:
    // 425-541 direct (483 average), 60 Fire DoT over 8s, 410 Mana.
    public decimal FireballDamage { get; set; } = 483m;
    public decimal FireballDotTick { get; set; } = 15m;
    public decimal FireballMana { get; set; } = 410m;
    public decimal FireballCastSeconds { get; set; } = 3.5m;
    // Rank 11, 70685 spell 25304: ~457-493 Frost, average 475.
    public decimal FrostboltDamage { get; set; } = 475m;
    public decimal FrostboltMana { get; set; } = 290m;
    public decimal FrostboltCastSeconds { get; set; } = 3m;
    // Keep custom tuning inputs on the original pre-reduction scale.
    public decimal ArcaneBlastDamage { get; set; } = 236m / .6m;
    // EV-0190 observes 182 per charge step (15% of 1213, rounded).
    public decimal ArcaneBlastMana { get; set; } = 182m;
    // Retained for backwards-compatible old JSON; no longer used as a release bonus.
    public decimal ArcaneBlastBonusDamagePerStackPercent { get; set; } = 10m;
    public decimal ArcaneWrathDamage { get; set; } = 451m; // 70425 rank-4 406-496 average.
    public decimal ArcaneWrathMana { get; set; } = 395m; // 70425 rank-4.
    public decimal FrostBlastDamage { get; set; } = 77m; // 70425 rank-3 73-81 average.
    public decimal FrostBlastMana { get; set; } = 90m; // Rank 3, spell 1326055.
    // Numerically unresolved across 70532/70630/70634 derived exports.
    // 70630 reports 27.1%, others 34.3%. The prior simulator's 42.9%
    // remains a clearly provisional DEFAULT, not a 70685 measurement.
    public decimal FrostBlastSpellPowerCoefficient { get; set; } = .429m;
    // Historical serialization only: 70707 removes channel-hit proc eligibility.
    public decimal MissileBarrageArcaneMissileChancePercentPerRank { get; set; } = 5m;
    // Provisional client 1.60.1.70707: +100% of base cost per stack, rather than 175%.
    public decimal ArcaneBlastExtraManaPerStackPercent { get; set; } = 100m;
    // Rank 8, 70685 spell 25345: 209 Arcane damage each second.
    public decimal ArcaneMissilesTick { get; set; } = 209m;
    public decimal ArcaneMissilesMana { get; set; } = 655m;
    public decimal PyroblastDamage { get; set; } = 583m; // 70630 rank 8: (520+646)/2.
    public decimal PyroblastMana { get; set; } = 440m; // 70630 rank 8.
    public decimal PyroblastDotTick { get; set; } = 53m; // 212/4 over 12 sec.
    public decimal PyroblastDotPowerPerTick { get; set; } = .15m; // 70630 guide; provisional server value.
    public decimal ScorchDamage { get; set; } = 181.4m; // Rank 7 including level scaling.
    public decimal ScorchMana { get; set; } = 150m; // 70532 rank 7.
    // Rank 7, spell 10199 including level scaling.
    public decimal FireBlastDamage { get; set; } = 453m;
    public decimal FireBlastMana { get; set; } = 340m;
    // Rank 3, 70685 spell 1237313: 270-314 Frostfire (292 average).
    public decimal FrostfireBoltDamage { get; set; } = 292m;
    public decimal FrostfireBoltMana { get; set; } = 370m;
    // Rank 3 deals 57 over nine seconds (three 3-second ticks).
    public decimal FrostfireDotTick { get; set; } = 19m;
    public decimal IceLanceDamage { get; set; } = 148.6m;
    public decimal IceLanceMana { get; set; } = 160m;
    public decimal MissileBarrageArcaneBlastChancePercent { get; set; } = 40m; // Rank 2; rank 1 is half.
    public decimal MissileBarrageOtherChancePercent { get; set; } = 20m;
    // Forever 70532: fixed 15% for both talent ranks; rank governs charges.
    // Retain the serialized property name for compatibility with existing exports.
    public decimal FingersOfFrostChancePercentPerRank { get; set; } = 15m;
    /// <summary>Optional passive Spirit rate override. Null derives it from effective Spirit.
    /// MP5 and Evocation use their own effects even in controlled scenarios.</summary>
    public decimal? ManaRegenPerSecond { get; set; }
}
