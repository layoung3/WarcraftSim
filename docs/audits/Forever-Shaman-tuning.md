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

## Current lightning build and offline raid checks

The original standalone profile used historical Lava Burst talents. The new `lightning` setup uses Call of Thunder in that slot. For raw API requests, select `call-of-thunder` instead of `lava-burst`. The historical key `elemental-mastery` still controls Lightning Mastery.

* [Spell 16120](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) adds five critical percentage points to lightning spells and halves mana cost after Convection. Ancient shows 5,929 mana before Bolt, then 5,840 after a 10-mana return, implying 99 spent. Chain shows 5,776 before and 5,590 after a 36-mana return, implying 222 spent. The simulator retains fractional costs of 99 and 222.75. Rank 5 Flame Shock with Shamanistic Focus costs 170.775 against an observed 171. No artificial mana income is required to explain those costs.
* [EV-0253](https://github.com/wowsims/forever/tree/main/docs/evidence) gives Spirit/4 per second up to 50, then 1/8 per additional point. The lightning setup enables `useSpiritManaRegen` and applies Mindfulness during casts. Historical profiles retain their configured regeneration rate. The benchmark adds logged resource gains as continuous MP5, including observed Mana Tide or Dark Rune when present. This smooths return timing and omits clipping.
* [Totem of the Storm](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/shaman/items.go) adds 33 flat lightning damage before Concussion and Overload scaling. The first three characters below wore it. Ancient also had Potion of Elemental Purging through 169.27 s. The benchmark weights its conditional 105 spell power by uptime.
* Normal Lightning Bolts in the Ancient snapshot have damage about 1.10 times their unmitigated value. The optional `maintainCurseOfElements` setting assumes continuous 10% magic vulnerability on the primary boss only. Chain jumps to adds receive no curse bonus. The event ratio supports the multiplier but does not identify its source.

Run `python tools/elemental_ancient.py http://localhost:5080` against the local API. The four cached kills ranked at the 99th percentile. Seeds 1–50 use each fight's length, observed mana cap, Spirit, cast-weighted spell power and rank 5 Flame Shock. Hit is assumed at 99%, base crit at 10% before talents. Builds use selected DPS ranks. Gear and buffs are approximated by aggregate stats. These tests measure uninterrupted rotation potential.

| Fight | Ranked DPS | Sim DPS | Gap | Bolt / Chain casts, log | Bolt / Chain casts, sim | Normal Bolt, log / sim |
|---|---:|---:|---:|---:|---:|---:|
| [Ancient of Decay](https://forever.warcraftlogs.com/reports/Dc3WbwNZ2L4mCpQ9#fight=21&source=4) | 753.72 | 906.96 | +20.33% | 49 / 14 | 56.90 / 20.02 | 1217 / 1151 |
| [Gharalis](https://forever.warcraftlogs.com/reports/LWcMzQKG8R6TNFPt#fight=43&source=21) | 748.08 | 823.61 | +10.10% | 69 / 1 | 65.88 / 20.90 | 1149 / 1038 |
| [Amethrax](https://forever.warcraftlogs.com/reports/823YcPMwmWFtv6JC#fight=25&source=11) | 753.42 | 798.70 | +6.01% | 91 / 2 | 69.60 / 24.56 | 1033 / 1020 |
| [Old Gloomlurker](https://forever.warcraftlogs.com/reports/DFaAWnyg8RvJd39x#fight=44&source=8), one target | 959.34 | 682.93 | −28.81% | 29 / 19 | 53.64 / 13.58 | 971 / 939 |
| Same fight, three targets | 959.34 | 960.66 | +0.14% | 29 / 19 | 45.28 / 21.52 | 971 / 939 |

Normal Bolt uses rank 10 noncritical hits before partial resists. Gloomlurker cast counts include lower ranks. Its two static cases illustrate sensitivity to cleave. Neither reconstructs the changing target windows or Magma Totem.

**Elemental remains provisional.** Ancient ends with 1,949 simulated mana on average against 4,960 observed late in the fight. The sim fits about 14 more lightning casts and omits three dispels. Its higher total DPS conceals lower per-hit damage. Gharalis needs transition and damage windows, and both Gharalis and Amethrax use far fewer Chains than the adaptive priority. These comparisons cannot establish full rotation or resource accuracy.
