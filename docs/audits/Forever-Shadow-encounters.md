# Shadow Priest raid comparisons

Run `python tools/shadow_encounters.py http://localhost:5080` against a rebuilt API. The four public report rankings each confirmed a 99th-percentile Shadow kill. The script checks the 95th-percentile floor, reconciles damage totals against report DPS, checks mana caps and rejects any death or early kill. Each scenario uses seeds 1–100, Death on cooldown and the same fight duration. The DPS column without Vampiric Embrace measures the opportunity cost of maintaining it, while the players used it selectively.

| Encounter | Seconds | Log DPS | Previous regen, maintain Embrace | Meditation, maintain Embrace | Meditation, skip Embrace | Skip gap |
|---|---:|---:|---:|---:|---:|---:|
| [Ancient of Decay](https://forever.warcraftlogs.com/reports/C9avxGN8DpLcRtTk#fight=6&source=21) | 179.318 | 802.33 | 760.08 | 760.08 | 795.21 | −0.89% |
| [Old Gloomlurker](https://forever.warcraftlogs.com/reports/QFZDK1VAGzWCBxgr#fight=6&source=42) | 139.201 | 872.82 | 751.80 | 751.80 | 789.10 | −9.59% |
| [Gharalis the Abyssal](https://forever.warcraftlogs.com/reports/4Pj2XmwBGhfH1Wc6#fight=35&source=14) | 221.017 | 792.20 | 747.25 | 747.25 | 786.11 | −0.77% |
| [Amethrax](https://forever.warcraftlogs.com/reports/xkHtX2Pq16VY8Lcw#fight=3&source=5) | 175.396 | 807.39 | 652.93 | 742.01 | 783.41 | −2.97% |

## Resource model

The Shadow API defaults to the [Forever Spirit curve](https://github.com/wowsims/forever/blob/7f10bcf/sim/core/mana.go). The first 50 Spirit restore 0.25 mana per point per second, then each further point restores 0.125. Explicit linear overrides remain available. [Meditation](https://github.com/wowsims/forever/blob/7f10bcf/sim/priest/talents_discipline.go) uses [spell 14521](https://github.com/wowsims/forever/blob/7f10bcf/sim/core/spelldata/spells_auto_gen.go), restoring 17%, 33% or 50% while casting. The independent casting fraction and talent contribution sum to at most 100%. The historical benchmark sets 0.075 per Spirit and 15% while casting. This diagnostic assumes 3/3 Meditation with a partial 15/0/36 build. Exact talent matching remains open.

The script uses pull Intellect, Spirit, crit rating, spell power and health. It averages recorded Spellblasting windows and actual mana gains from Blessing of Wisdom, Judgement of Wisdom, Mana Spring, Mana Tide and Sudden Insight where present. It assumes maintained Curse of the Elements, 99% total spell hit and automatic Inner Focus only in fights where the player cast it. This single-target API does not replay gear, support timing, utility casts, damage windows or boss swaps.

## Interpreting each gap

* Ancient had enough mana with either model. The log used Embrace once. See the [original analysis](Forever-Shadow-offense.md) for the Death timing comparison.
* On Gloomlurker the priest dealt 37,351 of 121,497 logged damage to secondary enemies. Pain did 41,037 over 14 casts compared with 19,916 over 6.09 simulated starts without Embrace. A single-target result cannot validate multi-DoT play.
* Gharalis includes 45,226 damage to a second actor and six Embrace casts. Without Embrace, 26.26 simulated Blast starts against 19 logged partially compensate for lower damage per cast. The close total conceals that difference.
* Amethrax is the clearest mana check. At 240 Spirit, casting regeneration rises from 2.70 to 18.125 mana per second. With Embrace maintained, mean ending mana rose from 85 to 841. Without Embrace, the simulator averaged 7.09 Pain starts and 9 Death starts against 7 and 9 logged. Touch of the Grave contributed 1,587 damage outside the simulated kit. The player used Embrace once and Fade three times.

One kill per encounter cannot establish general accuracy. Isolate multi-target support, per-cast damage and resource timing before using these gaps to change coefficients.
