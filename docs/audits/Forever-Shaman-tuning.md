# Shaman tuning for build 71427

See the [updated 99th-percentile comparison](Forever-Caster-spell-comparison.md) for current results. Earlier benchmark tables below are historical.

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
| [Ancient of Decay](https://forever.warcraftlogs.com/reports/Dc3WbwNZ2L4mCpQ9#fight=21&source=4) | 753.72 | 902.31 | +19.71% | 49 / 14 | 60.94 / 15.96 | 1217 / 1151 |
| [Gharalis](https://forever.warcraftlogs.com/reports/LWcMzQKG8R6TNFPt#fight=43&source=21) | 748.08 | 822.87 | +10.00% | 69 / 1 | 69.36 / 17.56 | 1149 / 1038 |
| [Amethrax](https://forever.warcraftlogs.com/reports/823YcPMwmWFtv6JC#fight=25&source=11) | 753.42 | 794.23 | +5.42% | 91 / 2 | 74.18 / 19.86 | 1033 / 1020 |
| [Old Gloomlurker](https://forever.warcraftlogs.com/reports/DFaAWnyg8RvJd39x#fight=44&source=8), one target | 959.34 | 681.31 | −28.98% | 29 / 19 | 55.74 / 11.32 | 971 / 939 |
| Same fight, three targets | 959.34 | 943.74 | −1.63% | 29 / 19 | 46.62 / 18.96 | 971 / 939 |

Normal Bolt uses rank 10 noncritical hits before partial resists. Gloomlurker cast counts include lower ranks. Its two static cases illustrate sensitivity to cleave. Neither reconstructs the changing target windows or Magma Totem.

### Chain Lightning timing and player downtime

Chain Lightning starts its six-second cooldown at successful completion. On Ancient the shortest repeated intervals outside Lightning Mastery were 7.948–7.966 seconds for roughly 1.96-second casts. On Gloomlurker the intervals inside Mastery fell to 1.95–2.02 seconds. The implementation defers personal charge consumption for Chain alone. Instant casts and shared cooldowns retain their existing behavior.

On Ancient the previous unrestricted run averaged 56.90 Bolts and 20.02 Chains. The corrected cooldown produces 60.94 and 15.96. The player used 49 and 14. The cooldown explains much of the split, while total cast count depends on time available.

The direct Elemental API accepts optional ordered `rotationPauses` with inclusive `start` and exclusive `end` in seconds. Existing casts complete and mana regeneration, procs and damage continue. The default is uninterrupted play. Append `--pauses` to the benchmark to block new rotation actions during observed gaps of at least 1.5 seconds from offensive completion or instant GCD end to the next start. Utility, movement and player choices all contribute. The three Cure Disease casts on Ancient occupy time but do not consume mana in this approximation.

| Fight | DPS with pauses | Gap | Bolt / Chain casts | Mana left |
|---|---:|---:|---:|---:|
| Ancient | 765.02 | +1.50% | 47.06 / 15.92 | 3,672 |
| Gharalis | 725.24 | −3.05% | 58.94 / 16.00 | 1,896 |
| Amethrax | 779.17 | +3.42% | 72.20 / 19.82 | 1,023 |
| Gloomlurker, one target | 594.27 | −38.05% | 42.14 / 12.96 | 316 |
| Gloomlurker, three targets | 845.98 | −11.82% | 32.34 / 19.52 | 272 |

Adding `--bolt-filler` disables Chain on Gharalis and Amethrax to approximate the observed one and two uses. The resulting 74.92 and 92 Bolts yield 719.13 and 769.60 DPS. This comparison leaves the default adaptive priorities intact.

Adding `--observed-regen` tests an inferred passive mana source. For each rank 10 Bolt followed by a cast 1.85–2.10 seconds later, take the mana difference, add the discounted Bolt cost, subtract recorded gains and divide by elapsed time. The median rates were 22.3, 17.6, 19.6 and 24.3 mana/s across 22, 41, 55 and 9 intervals respectively in the order above. After removing expected Spirit regeneration with Mindfulness, the residuals are approximately 24.9, 9.3, 24.3 and 35.6 MP5. Clearcasts and small samples limit precision. No passive bonus was added to class defaults.

**Elemental remains provisional.** Ancient ends with 2,432 mana uninterrupted, 3,672 with pauses and 4,326 with pauses and inferred regeneration, against 4,960 observed late in combat. The normal Bolt still hits about 5.4% low. These comparisons cannot separate every player decision from encounter downtime or independently verify gear and buff effects.
