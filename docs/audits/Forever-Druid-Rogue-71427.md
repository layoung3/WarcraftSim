# Balance Druid and Rogue mechanics for build 71427

See the [updated 99th-percentile comparison](Forever-Caster-spell-comparison.md) for current results. Earlier benchmark tables below are historical.

This update uses the [generated spell rows](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) and the rank ladders from the [talent audit](Forever-all-class-talents.md). These changes predate the December 16 class tuning.

## Balance Druid

Default level-60 Wrath VIII (9912) uses 97 base damage after level growth and 0.571 spell power. Starfire assumes the rank VII book (25298) at 533 damage and 340 mana. Moonfire X (9835) uses 139.6 direct and 60 per tick. Hurricane III (17402) costs 1,495 mana and triggers [1278759 every second](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/druid/hurricane.go) for ten seconds at 132 plus 0.03 spell power per tick. The simulator still uses fixed bases without the random damage ranges. Explicit damage and mana overrides remain in effect when loading a saved profile. Tick cadence and coefficients apply to all profiles.

A direct Balance request can use `starlight-wrath` (16814) at ranks 1–5. It reduces both Wrath and Starfire cast times by 0.1 s and Wrath cost by 10% per point. The old itemized builder retains its historical Improved Wrath and Improved Starfire ranks. Outside the explicit build 71427 profile, mixing either positive legacy rank with Starlight Wrath fails validation. No points move between keys.

### Explicit build 71427 profile

Use `GET /api/sim/balance-druid/defaults?build71427=true`, then send the result to `POST /api/sim/balance-druid/run`. The profile sets `talents.useBuild71427` and spends 31 Balance points, leaving 20 unspent. All 16 Balance nodes are recognized, including utility ranks. The profile requires canonical lowercase keys, named ranks totaling the declared Balance points, five points per prior tier in aggregate and full parent ranks. Feral and Restoration points are unsupported in this profile. The default endpoint without the query parameter and the solo builder keep their historical allocations.

The [generated talent ladders](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) give Genesis 2% per rank on Moonfire and Insect Swarm ticks. Moon and Stars adds 5% damage and 5 percentage points of crit per rank on both Moonfire components. Moonkin Form adds 10% Arcane and Nature damage. Improved Starfire has two ranks for the stun only. Stuns, Entangling Roots, ally Innervate through Dreamstate, Starfire pushback protection and defensive form effects are outside this solo model.

[Eclipse](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/druid/talents_balance.go) adds 7/13/20 percentage points of Wrath crit and reduces empowered Starfire casts by 170/330/500 ms. These timings replace the legacy linear tuning field for this profile. Disabling Eclipse removes both benefits. Only a landed Wrath generates charges. Starfire snapshots its speed on cast start and spends one charge at completion, including misses. A cast unfinished at the fight boundary no longer counts as empowered.

### Balance combat timing pass

All Balance profiles respect zero cast times for Moonfire, Insect Swarm, Hurricane channel start and instant cooldowns. Direct simulations previously introduced a one-second cast before these actions. [Insect Swarm](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/druid/insect_swarm.go) now rolls spell hit on application, with ticks every two seconds after a successful roll. This changes seeded outcomes as well as cast times. Moonfire continues to share the direct hit roll with its periodic component.

In the explicit 71427 profile, [Nature's Grace](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/druid/talents_balance.go) starts one [10 ms batch](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/constants.go) after a direct crit. It divides cast time by 1.10 and applies a further 10% reduction to the global cooldown, producing a 1.227 s GCD from 1.5 s. A Starfire queued immediately after a Wrath crit receives Eclipse and misses the new Grace window. Older profiles retain their historical immediate 10% time reduction.

The solo builder still uses historical ranks. Wrath still lands at cast completion. Split travel and hit timing and scripted adds remain open.

### Ancient of Decay, 99th percentile

[Report vQ26kbGZcRVp7jNK, fight 7, source 20](https://forever.warcraftlogs.com/reports/vQ26kbGZcRVp7jNK#fight=7&source=20) records 165,493 ranked spell damage across 202.622 seconds, or 816.76 DPS. Excluding 5,458 Mycosis damage reproduces that number. The first Insect Swarm applied at 1.213 seconds and ticked eight times through 17.210. The player had Nature's Splendor and [Swarming Idol](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/druid/item_idols.go#L76-L82). Item 272430 adds two seconds to the existing 14-second talented duration.

The build 71427 profile follows [Omen of Clarity](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/druid/omen_of_clarity.go) at two procs per minute, giving a 5% reference chance for 1.5 seconds. Moonkin doubles the chance and halves the 10-second cooldown. Landed Insect Swarm and Faerie Fire applications can proc it. Wrath cannot consume it. The simulation still applies Clearcasting immediately and does not roll refreshes while holding a proc. Precise batching remains open.

The initial single-target comparison used a fixed regeneration rate without a raid curse. The 40 seeds 134001–134040 use 6,154 mana, Starfire VI at 477.4 base and 315 mana, and average logged spell power of 740.86 from 727 plus 47 for 59.74 seconds. The scenario spreads 45 Wisdom returns of 59 mana and seven Nature's Bounty returns of 200 across the kill. It assumes 20 other MP5, 30 mana per second from Spirit, 92% base hit and 15% base crit.

| Measurement | Log | Previous | Revised |
|---|---:|---:|---:|
| DPS | 816.76 | 697.69 | 702.40 |
| Clearcasting applications | 11 | 7.68 | 10.43 |
| Starfire completions | 41 | 38.8 | 42.85 |
| Wrath completions | 22 | 45.98 | 39.53 |
| Moonfire completions | 23 | 12.25 | 12.30 |
| Insect Swarm completions | 13 | 13.33 | 12.28 |

The initial deficit was 14.0%. The log has eleven rank IX Moonfires alongside twelve rank X casts. Rank IX direct hits left the stronger DoT running. The sim uses rank X maintenance and extra Wraths. That comparison omitted raid damage amplification, exact gear and talents, and Dreamstate sharing with another player. The logged noncritical Starfire median was 1,690 versus a nominal 1,340 with Moonkin and the simulated average spell power. Investigate this discrepancy before attributing the gap to rotation alone.

### Four 99th-percentile snapshots with raid support

Run `python tools/balance_ancient.py http://localhost:5080` against the API. Append `--no-curse` for the control. The script uses cached aggregate inputs and makes no Warcraft Logs requests. It runs seeds 134001–134040 for each encounter. Each row compares one 99th-percentile kill with a mean across simulation seeds.

| Encounter and source | Log DPS | No curse | Maintained curse | Delta with curse | Mean mana left |
|---|---:|---:|---:|---:|---:|
| [Ancient of Decay](https://forever.warcraftlogs.com/reports/vQ26kbGZcRVp7jNK#fight=7&source=20) | 816.76 | 735.63 | 809.19 | −0.9% | 649 |
| [Old Gloomlurker](https://forever.warcraftlogs.com/reports/gcZ41CFmfQBz96kY#fight=21&source=24) | 870.80 | 712.58 | 783.84 | −10.0% | 119 |
| [Gharalis the Abyssal](https://forever.warcraftlogs.com/reports/9CXdhgPHz3JKAFaw#fight=19&source=39) | 775.66 | 749.11 | 824.02 | +6.2% | 2,621 |
| [Amethrax](https://forever.warcraftlogs.com/reports/nYRJNFKTVLW7jgMc#fight=31&source=4) | 793.68 | 744.18 | 818.60 | +3.1% | 855 |

The direct build 71427 defaults enable `useSpiritBasedManaRegen`. Level 60 Druids regenerate [6.25 + Spirit / 8](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/mana_regen_test.go) mana per second outside the five-second rule. Set the flag to false to use the manual tuning rate. Starfire conservation now budgets sustained casting regen. The previous forecast included all Spirit during continuous spending. Set `innervateAtSeconds` to allow a self-cast at the first eligible rotation decision from that time onward. A null value retains the 35% mana trigger. The comparison schedules the observed Innervate windows at 64.21, 138.96 and 93.93 seconds respectively and disables Innervate on Gloomlurker. This approximates any shared Dreamstate return as a full self-cast.

The script uses each kill's duration, maximum mana, Spirit, Spellblasting uptime, spell power, Starfire VI and Swarming Idol. Observed resource gains from Wisdom, Nature's Bounty and totems are spread across the fight on top of an assumed 20 MP5. Manual hit and crit remain at 92% and 15%. The optional `maintainCurseOfElements` uses the shared 10% primary-target debuff. The snapshots do not establish its uptime. Both runs use the same 31-point preset and a continuously attackable target. They omit Gharalis's vulnerability and transition, add damage, utility casts such as Rebirth, exact gear procs and rank IX Moonfire.

### Starfire and Spell Piercing

The Ancient snapshot has 26 noncritical Starfires with positive pre-mitigation damage. Dividing actual by unmitigated damage gives 23 at approximately 1.10, two at 1.21 and one at 1.32. These steps are consistent with a 10% target multiplier and occasional 10% or 20% piercing rolls. The training boss has zero resistance. Curse cannot lower that below zero. Following [WoWSims Forever EV-0142](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spell_resistances.go), the level-60 roll is centered on P / (P + 499) for P points of Spell Piercing, with shares under 1% ignored. Direct Wrath, Starfire, Moonfire impact and Insect Swarm ticks roll independently. Hurricane and Moonfire ticks are exempt.

The script uses 14, 6, 8 and 8 points of `spell-penetration` from equipment in table order. Balance also reads `arcane-power` and `nature-power` separately from generic `spell-power`. Ancient's glove enchant 7647 adds 20 Arcane damage. The benchmark assumes the displayed 727 includes that bonus, leaving 707 generic.

To isolate the remaining gap, select noncritical spell 9876 hits with positive `unmitigatedAmount` and the most recent Starfire cast reporting baseline spell power. Compare the median before target modifiers with the rank VI mean (477.4 + Arcane power) × 1.10 for Moonkin. Moonfire's most frequent baseline unmitigated tick provides a cross-check.

| Encounter | Power | Starfire log | Starfire model | Moonfire tick log | Tick model |
|---|---:|---:|---:|---:|---:|
| Ancient | 727 | 1,520.5 | 1,324.8 | 233 | 205.7 |
| Gloomlurker | 734 | 1,646.5 | 1,332.5 | 251 | 206.9 |
| Gharalis | 754 | 1,516 | 1,354.5 | 236 | 210.3 |
| Amethrax | 745 | 1,436 | 1,344.6 | 222 | 208.8 |

**Balance remains provisional.** The discrepancy varies by kill and also affects periodic damage. There is insufficient evidence to change Starfire's coefficient. On Ancient the sim averages 49 Starfires against 41 logged, compensating for lower per-hit damage. On Gloomlurker, the sim averages 29 Starfires and 47 Wraths versus 38 and 20 in the log. The last logged cast reports 1,506 mana while the sim ends near empty. These cast mixes and mana differences still need investigation even where total DPS looks close.

## Rogue

The shared class build uses [trained Backstab VIII](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/rogue/backstab.go) and [Ambush VI](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/rogue/ambush.go). Dagger attacks add live AP × 1.7 / 14 and the flat bonus to weapon damage before multiplying. Backstab uses 140 and 1.5×. Ambush uses 116 and 2.5×. Garrote VI starts at 109 per tick. Its AP share remains unresolved locally.

The new optional settings are `classWideBackstabBaseDamage`, `classWideAmbushBaseDamage` and `classWideGarroteTickDamage`. Set the first to 150 to represent the Backstab IX book. Historical solo flat bonuses follow their old post-multiplier convention. They do not supply the new pre-multiplier fields. For a prior shared build with custom flats, enter the desired current bases explicitly.

[EV-0261](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0261-rogue-dual-wield-specialization-off-hand-share.md) measured off-hand white swings at half damage without Dual Wield Specialization and full damage at two points. Spell 13715 supplies the intermediate three-quarter share. Applying the same multiplier to class-wide off-hand specials is provisional. Restricted historical solo builds retain their separate five-rank contract, including Seal Fate and Lethality. Class-wide validation still rejects excessive ranks.

Aggression (18427) adds 10/20/30% to Sinister Strike and Eviscerate. Backstab remains excluded. The existing additive treatment with Coup de Grace is retained.

[Mutilate III](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/rogue/talents_assassination.go) uses 100% normalized dagger damage plus 88 on both strikes (1241586 and 1241590). The off-hand weapon contribution is halved before adding 88. Dual Wield Specialization multiplies that sum. The flat value can be overridden with `classWideMutilateBonusDamagePerHand`. Spell 1241584 grants 50% bonus damage against poisoned targets. Following [EV-0223](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0223-mutilate-poison-bonus-reads-the-poisons-at-the-cast.md), the two strikes share poison state from cast start and one Cold Blood charge. The simulator assumes instant, non-overlapping strikes and accepts any source of a modeled poison aura. Historical solo Mutilate retains its 75% weapon coefficient, default +13 and 20% poison bonus at impact.

## Feral Druid

The direct Feral model now admits five ranks each of Rend and Tear (1223246) and Natural Reaction (417051). Existing scaling reaches 15% extra direct melee damage against bleeding targets, 10 percentage points of dodge and a guaranteed rage proc on dodge at full rank. Brutal Impact (16940) increases the Bash III (8983) stun by 500 ms per rank and shortens its cooldown by 15 seconds per rank. This changes the Bash aura duration without changing Pounce bleed duration. Separate Pounce stun behavior and boss immunity remain unverified. Historical strict Cat admission stays unchanged.
