# Balance raid rotation and mana audit

The 33/0/18 build matched WoWSims Forever v1.0.80 within 0.37% DPS and 0.05% gross mana spending over two 500-fight comparisons. Each API iteration checked that every completed Starfire was empowered by Eclipse. Both engines cast self Innervate once in every baseline fight and skipped it throughout the supported fights.

| Setup | WarcraftSim DPS | WoWSims DPS | Gap | Mana spent in WarcraftSim / WoWSims |
| --- | ---: | ---: | ---: | ---: |
| 700 spell power, 100 MP5 | 793.20 | 795.89 | −0.34% | 14,759.01 / 14,765.79 |
| 800 spell power, 600 MP5 | 872.64 | 875.81 | −0.36% | 14,880.92 / 14,882.33 |

## Reproduction

Run `python3 tools/patchwerk/bal_raid.py http://localhost:5516 /path/to/wowsimcli` against a running API. The script checks the returned `/api/sim/balance-druid/defaults?raid=true` talents against [the comparison profile](../../tools/patchwerk/balance-raid.siml). The existing `raidBuild=true` query also works. The talent string `5532220115001321--5553` comes from [the upstream Balance default](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/druid/balance/defaults.siml). Tree totals, tier gates and both Balance prerequisites are checked by the current talent validator. Dreamstate does not add another mana return on self Innervate.

Level 60 Night Elf, 330 Intellect after Heart of the Wild, 200 Spirit, 6,026 mana, 100 hit rating, 42 crit rating, maintained Curse of the Elements and a stationary level 63 target at 20 yards. Each fight lasts 180 seconds with no added latency, starting seed 41001. The supported run adds fixed spell power and mana regeneration. Both omit equipment, consumables, precasts, party effects and proactive conservation to isolate combat mechanics.

Use Innervate below 40% mana. Refresh Moonfire X and Insect Swarm V above eight seconds remaining. Spend Eclipse on Starfire VI and otherwise cast Wrath VIII. Use Moonfire for the last 2.5 seconds even when the DoT remains active.

## Ability measurements

Pairs show WarcraftSim / WoWSims. Counts are completed casts. Damage excludes critical hits. Insect Swarm shows one tick. Mana costs apply to paid casts, with a free cast costing zero.

| Spell | Cost | Base casts | Supported casts | Supported hit | Supported DPS |
| --- | ---: | ---: | ---: | ---: | ---: |
| Wrath | 45 | 24.15 / 24.10 | 24.38 / 24.33 | 737.11 / 737.15 | 131.71 / 133.27 |
| Starfire | 236.25 | 44.91 / 44.97 | 45.25 / 45.32 | 1,700.22 / 1,700.42 | 486.55 / 488.02 |
| Moonfire | 281.25 | 13.10 / 13.12 | 13.32 / 13.33 | 380.08 / 380.01 | 138.44 / 138.54 |
| Insect Swarm | 120 | 11.37 / 11.35 | 11.39 / 11.43 | 230.45 / 230.45 | 115.94 / 115.97 |
| Innervate | 62 | 1.00 / 1.00 | 0 / 0 | — | — |

Supported Moonfire ticks averaged 264.12 in both. Small differences remain in critical hit rolls and cast counts. WarcraftSim uses fixed average base damage, continuous mana regeneration and a class-specific queue check. WoWSims rolls damage ranges, settles mana on a 100 ms grid and evaluates its own queue. This comparison does not validate live raid performance or every alternate talent choice.

## Corrections

- Wrath now rolls at release and reuses that result on impact. At 20 yards the first reference Wrath completed at 4.50 seconds and hit at 5.50. Eclipse starts on a landed release. Nature's Grace and Omen roll on impact. The raid priority only anticipates the first Eclipse charges during Wrath when hit capped.
- Eclipse reduces the pre-haste cast time used for Starfire's Omen chance, including its last empowered cast. An eligible new proc can refresh Clearcasting once the cooldown expires.
- WoWSims marks spell 29166 with `AllManaRegen` in `sim/core/buffs/buffs_auto_gen.go`. Current Balance self Innervate multiplies Spirit and flat MP5 by five for 20 seconds. Historical profiles retain their previous behavior. Nature's Grace applies only its haste factor to Innervate's global cooldown.
