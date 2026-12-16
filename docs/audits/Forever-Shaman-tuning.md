# Shaman tuning for build 71427

The [generated spell rows and rank curves](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) from push 115073 supply the values below. These are client-data assumptions except where combat evidence is cited. They supersede the corresponding pre-change observations in [the ability audit](Forever-all-class-abilities.md).

- Mana Tide rank 4 (1325257) restores 363 mana every three seconds. Four uncapped pulses total 1,452. [EV-0304](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0304-enrage-on-crits-taken.md) reports both 290 and 363 during the rollout. Set ManaTideManaPerTick to 290 for an older recording.
- Riptide rank 3 (1239243) costs 230 before talents. Five ticks each heal for 161 plus 20% of healing power. The cooldown is eight seconds. The first effect is a dummy. The [reference implementation](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/shaman/riptide.go) boosts Chain Heal by 50% when the primary target carries that caster’s Riptide. Bounces inherit the bonus. A positive RiptideDirectBase from an old restoration request still enables the legacy initial heal. Leave it at zero for current behavior.
- Tidal Focus (16179) uses the rank curve for 2% mana reduction per rank on Healing Wave, Lesser Healing Wave, Chain Heal and Riptide. Hit remains one percentage point per rank. Purification (16178) effect 3 shortens casts by 100 ms per rank for class mask 320. This matches Healing Wave (25357, mask 64) and Chain Heal (10623, mask 256). Lesser Healing Wave (10468, mask 128) retains its normal timing.
- Chain Lightning rank 4 (10605) costs 495 mana and takes 2.5 seconds before talents. The level-60 midpoint is 510 plus 3.3 for each level above 56, or 523.2, with a 0.714 spell coefficient. Flame Shock rank 6 (29228) costs 410 and deals 292 direct plus 80 per tick before scaling. These defaults apply to the elemental and class-wide routes. The standalone Elemental route now applies 30% falloff at each jump.

Saved explicit numeric overrides take precedence over defaults. Compare builds with matching ranks and tuning. These changes do not establish calibration of the entire Shaman spellbook.

## Elemental lightning and mana pass

For the standalone Elemental runner, the same build 71427 data gives the following level-60 midpoints before talents and spell power. Explicit request overrides remain available.

| Spell | ID | Base damage | Mana |
|---|---:|---:|---:|
| Lightning Bolt R10 | 15208 | 353 + 4 × 2.1 = 361.4 | 220 |
| Lightning Bolt R7 | 10391 | 194 + 5 × 1 = 199 (level 43 cap) | 135 |
| Earth Shock R7 | 10414 | 531 | 450 |

[EV-0137](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0137-lightning-overload-rolls-elemental-focus.md) records 273 Overloads from 894 landed Bolts at rank 3. The default chances for Lightning Bolt R10 are 10%, 20% and 30% by talent rank. Each landed Chain Lightning hit rolls one third of that chance. [Chain Lightning](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/shaman/chain_lightning.go) retains 70% of the preceding jump's power, so a full three-target hit before criticals deals 2.19 times its first hit. A half-damage overload starts on the target that triggered it and chains separately. It cannot trigger another Overload.

Elemental Focus rolls once per eligible completed cast including misses and overload launches when no charge is active. A charge lasts 15 seconds (16246). Overloads and utility casts preserve it. See [the reference talent implementation](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/shaman/talents_elemental.go).

The runner still assumes one to three persistent enemies, immediate Bolt impact, provisional downrank scaling. Lava Burst, mana regeneration, priority choices and raid-level DPS need independent validation. The separate class-wide Shaman runner uses its own tuning and proc rules.

## Ancient of Decay, 99th percentile

[Report Dc3WbwNZ2L4mCpQ9, fight 21, source 4](https://forever.warcraftlogs.com/reports/Dc3WbwNZ2L4mCpQ9#fight=21&source=4) recorded 753.72 ranked DPS over 169.964 seconds. The player completed 49 Lightning Bolts, 14 Chain Lightnings, eight rank 5 Flame Shocks, two Searing Totems, three Cure Diseases, one Earth Shock and no Lava Bursts. Lightning Mastery (16166) was already affecting early cast times and was cast at 123.796 s, shortly after Major Spellblasting Potion. The first eight Bolt completions were 1.47–1.49 seconds apart.

The standalone runner now uses the [71427 spell data](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) for Lightning Mastery's 120-second cooldown and zero GCD. The saved key remains elemental-mastery. Single-target adaptive Chain Lightning uses clearcasting or surplus mana outside Mastery. The reserve assumes Bolt filler at base talented cast speed and continuous MP5. Custom priorities retain explicit control. Rank 7 Bolt now triggers its own half-power Overload (408473).

Run `python tools/elemental_ancient.py http://localhost:5080` against the local API. Seeds 1–50 use the observed mana pool (5,995), cast-weighted spell power (49 casts at 721 and 30 at 768), rank 5 Flame Shock (10448), no Lava Burst and no mana potion. The historical raid-sustain talents, assumed 99% hit and 20% crit, and constant spell power approximate the player's build. The comparison isolates the effects of changing mana availability.

| Mana scenario | Previous mean DPS | Revised mean DPS | Revised Bolt / Chain / Flame Shock casts |
|---|---:|---:|---:|
| Visible returns only | 460.94 | 460.01 | 43.14 / 2.80 / 4.88 |
| Nominal cost sensitivity | 708.46 | 749.49 | 56.90 / 20.02 / 8.08 |

Visible returns sum Blessing of Wisdom, Mana Spring and Judgement of Wisdom (1,166 + 734 + 1,947 mana) into 113.17 MP5. The second scenario assumes all logged nominal costs through the penultimate cast were paid. Subtracting the observed 1,035 mana deficit from those 18,096 costs implies 510.49 effective MP5 through 167.103 s. This is a sensitivity test only. Actual spend reductions and passive regeneration remain unresolved. Neither value changes the defaults.

The close second result masks an important disagreement. Normal Bolt hits averaged 1,216.78 in the log and predict 933.38 before raid damage multipliers in this setup. Extra simulated casts compensate for low per-hit damage. Raid debuffs, school-specific bonuses, equipment effects, dispel downtime, projectile timing and actual mana accounting still need verification. Elemental has yet to pass raid calibration.
