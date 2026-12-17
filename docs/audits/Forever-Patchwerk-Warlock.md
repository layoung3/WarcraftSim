# Warlock Patchwerk comparison

All six controlled rotations finished within 0.72% of WoWSims Forever. These measurements isolate spells and mana under matched priorities. They do not validate the full default rotations, gear choices or raid-log performance.

## Results

500 runs per engine per row. Paired values show WoWSims first and WarcraftSim second. The gap is relative to WoWSims. Mana spent excludes the Imp.

| Spec | MP5 | Mean DPS | Gap | Mean owner mana spent | Mean Life Taps |
|---|---:|---:|---:|---:|---:|
| Affliction | 100 | 662.34 / 665.01 | +0.40% | 11,311 / 11,215 | 5.05 / 5.05 |
| Demonology | 100 | 669.67 / 668.54 | −0.17% | 19,323 / 19,145 | 19.04 / 19.04 |
| Destruction | 100 | 510.10 / 512.83 | +0.53% | 22,877 / 22,895 | 21 / 21 |
| Affliction | 600 | 668.98 / 672.04 | +0.46% | 11,519 / 11,496 | 0 / 0 |
| Demonology | 600 | 653.39 / 656.54 | +0.48% | 22,521 / 22,349 | 0 / 0 |
| Destruction | 600 | 602.51 / 598.26 | −0.71% | 26,951 / 26,952 | 3 / 3 |

Demonology loses DPS at high MP5 in both engines. With no Life Taps, Demonic Energies stops feeding the Imp. It casts only 49 Firebolts in each engine, down from 90 / 89 at 100 MP5. Each costs 115 mana. The lower MP5 run has one extra reference Firebolt at the 180-second boundary. Searing Pain differs by roughly one cast in both conditions at 168 mana each.

## Findings

- **Affliction.** A paid six-second Wrack previously allowed Spirit regeneration in its last second. The Warlock now suppresses out-of-cast regeneration until the later of channel end and five seconds after payment. A 200-Spirit, 100-MP5 test gains 120 mana while channeling a paid Wrack and 307.5 for a free one. Life Taps rose from 4.06 to 5.05 at 100 MP5. Normal Wrack ticks averaged 317.85 / 317.80. The timing rule follows [EV-0107](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0107-mana-regen-ticks-249.md). Independent live confirmation of this particular channel remains open.
- **Demonology.** The demon now inherits spell hit including Suppression once. Orc Command applies to permanent demon damage and Brand. The Imp uses Fire power for Brand, which can crit independently without rolling another miss, consistent with [EV-0201](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0201-demonic-brand-hit-never-misses-and-crits.md). At 100 MP5, normal Firebolt damage moved from 212.85 to 229.90 against 229.82. Normal Brand moved from 172.44 to 181.06 against 181.07.
- **Destruction.** Decisions at the instant Immolate lands now see its aura. Mean Immolate casts fell from 14.13 to 10.26 against 10.21 at 100 MP5. Both engines averaged 519.09 direct and 173.03 periodic damage on ordinary hits. Incinerate remains the largest ordinary hit difference at 600 MP5 (1,068.82 / 1,052.05). The sample alone does not establish whether every cast saw the same Immolate bonus.

Remaining differences include end-of-fight accounting, continuous versus tick-based regeneration and random sampling. The harness independently reconciles each engine's DPS to its per-spell damage. It prints ordinary hits, ticks, casts, spell DPS and mana spending per ability.

## Reproduction

From the repository root with the API running and the WoWSims Forever v1.0.80 CLI available, run

```sh
python3 tools/patchwerk/warlock.py http://localhost:5414 /path/to/wowsimcli
```

Each run starts from seed 41001, with consecutive local seeds. A level 60 Orc faces one stationary level 63 target with 10 million health at zero distance for 180 seconds. Latency and reaction time are zero. Only Curse of Elements is maintained. No gear, consumables, armor buffs, sacrifices, prepull, movement or execute phases are modeled here. The enlarged health pool allows unassisted Life Tap at or below 30% mana.

The inputs normalize 330 Intellect, 200 Spirit, 100 hit rating, 42 crit rating, 700 spell power before Demonic Knowledge (760 with the Imp), and 6,026 mana after talents. The Imp starts immediately with 2,180.4 mana and 19.8 mana per second. Trainer ranks use Corruption VI (57 per tick, 290 mana) and Immolate VII (146 direct, 52 per tick, 370 mana). These rank and pet resource settings are benchmark overrides.

The SIML fixtures carry the [51-point WoWSims builds](https://github.com/wowsims/forever/tree/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/warlock/dps/builds). Below Life Tap in priority order, the shared actions are

- **Affliction, 35/11/5** — maintain Corruption, Bane of Agony and Siphon Life, then full Wrack channels. No demon or Nightfall Shadow Bolt.
- **Demonology, 2/31/18** — maintain Immolate and fill with Searing Pain. The Imp uses Firebolt.
- **Destruction, 18/0/33** — maintain Immolate, use Conflagrate on an affected target and fill with Incinerate. No demon.
