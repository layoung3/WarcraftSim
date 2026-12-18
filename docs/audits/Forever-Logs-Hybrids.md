# Chillhowl melee hybrids before the December 15 hotfix

See the [updated five-spec Chillhowl replay](Forever-Chillhowl-Followup.md) for the latest simulation results. The original findings below are retained for comparison.

Three separate Barrow Deeps kills, each with a 99th-percentile ranking. These are individual case studies. They cannot establish the class ranking or a typical 99th-percentile gap. The comparison is provisional.

## Reproduction

Run the local API and supply the frozen snapshots and a WoWSims Forever checkout at `7f10bcf`.

```sh
python3 tools/real_raid/hybrids.py http://127.0.0.1:5539 /path/to/real /path/to/wow --iterations 50
```

The adapter reads private Feral, Enhancement and Retribution JSON files. Each contains fight, player, sourceID, info, events, reportStart, actors and abilities. No live queries are needed. It checks identity, spec, boss, kill, rank ≥95, end before 2026-12-15 00:00 UTC and damage reconciliation to within 0.1 DPS. Only damage to Chillhowl counts, including owned Magma Totem and excluding self-damage. Seeds 41001–41050 use the exact kill durations and automatic rotations. Current simulation mechanics are retained. The WoWSims spell-data diff from `5524c17` to `c7f4e7e` did not show a direct rank change for the main attacks compared here.

## What is matched

* All 51 talent points per character are mapped from inferred Forever node blocks to WoWSims definitions and checked by the local runners. Tree totals are 8/33/10 Cat, 17/34/0 Enhancement and 12/8/31 Retribution.
* The adapter uses opening weapon data and sums static hit rating from gear and permanent enchants. It uses logged crit rating and estimated primary-stat conversions. The human Retribution baseline is provisional. No racial active is inferred.
* Effective AP and spell power are averages over the player's own resource records, excluding target stats on damage events. Cat uses AP only. Armor is the mean observed on boss melee records. Cat adds 505 before its own Faerie Fire. Snapshot averages weight busy windows more heavily. No scaling is fit to observed damage.
* Maximum mana comes from the player. External returns are spread evenly over the encounter, before waste. Wisdom delivered 4,602 / 4,248 / 3,186 mana respectively. Cat also received Mana Spring and Mana Tide. Enhancement received Mana Spring and Greater Blessing of Wisdom. Sanctified Judgement stays in the Paladin engine. Cast-event costs are nominal and sometimes absent on free casts. The sim records actual signed spend after reductions. Comparing raw sums can falsely suggest resource bugs.
* All three players had Windfury Totem damage (10610). The adapter assumes continuous coverage using the existing 20% proc and 246 AP model. External totem support is opt-in for Cat and Enhancement via `raidWindfuryTotem`. It can coexist with Windfury Weapon. For both Pummeler users the script schedules one observed activation via `manualCrowdPummelerAtSeconds`. Item 9449, spell 13494, grants 50% melee haste for 30 s, preserving swing progress. The effect starts at 2.758 s for Cat and 0.553 s for Enhancement.
* All three show Juju Power, Mongoose and Well Fed. Cat and Enhancement also show Winterfall Firewater. Enhancement and Retribution show Supreme Power. Other observed effects include Mighty Rage and Restore Energy for Cat, Greater Arcane Elixir for Enhancement and Potion of Beast Slaying for Retribution. These are reflected only where visible in aggregate stats. The snapshot does not establish all raid buffs or exact uptime. The script reports aura names, casts, normal-hit samples, nominal costs, simulated spend and DPS by source.

## Results

The spread is one simulation standard deviation. The gap uses the ranked log as denominator.

| Spec | Seconds | Log DPS | Mean sim DPS | Spread | Gap |
|---|---:|---:|---:|---:|---:|
| Feral | 97.136 | 896.00 | 954.60 | 50.59 | +6.5% |
| Enhancement | 125.837 | 900.74 | 712.01 | 38.20 | −21.0% |
| Retribution | 126.519 | 856.89 | 730.27 | 60.49 | −14.8% |

### Remaining discrepancies

* **Cat** used 11 Shifting Powers at 684 mana apiece, versus 11.9 at the same cost in simulation. Shred counts were close (27 vs 27.66). The model has too many white swings (113 vs 99), fewer Faerie Fires (3.34 vs 9), and high normal Rake ticks (318 vs 252). The log includes 22 DPS from Chili, Flame Lash and engineering. Check bleed multipliers and movement before accepting the total.
* **Enhancement** shows strong evidence of a weapon swap. Immediately after Pummeler fades, unmitigated white damage jumps from about 280 to 600 and swings settle near 2.69 s with Flurry. The replacement weapon ID is unavailable. Keeping Pummeler for the full sim and omitting two 14-second swing gaps produces 88 swings vs 58 observed. Stormstrike costs 122 mana in both, with 14.96 vs 13 uses. Normal Earth Shock is 796 vs 1,026 and Lightning Bolt 1,334 vs 1,688. Chili, Flame Lash, Shadow Bolt and Lightning Shield account for another 60 logged DPS.
* **Retribution** shows 16 Judgements in both runs, but the initial Seal of the Crusader and subsequent holy vulnerability are unresolved. Normal Judgement of Command hits for 485 vs 737, while the Seal of Command proc is close (918 vs 906). The sim casts 14.28 Consecrations vs 10. Logged Abysswalker Greathammer is item level 65 with roughly 3.5 s observed swings. The database provides level 70 at 3.6 s, used here as a proxy. There are 36 simulated swings vs 31 and 66 logged DPS from Chili, Flame Lash, Shadow Bolt and Light in the Dark absent from the model.

These probes use continuous boss access. Reconstructing movement, swap timing, target modifiers and active equipment effects takes priority over changing coefficients to fit one fast kill.
