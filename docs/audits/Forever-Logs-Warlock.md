# Warlock • Chillhowl before the December 15 hotfix

Each row compares one Barrow Deeps kill with the mean of 100 adaptive simulations at its observed duration. The encounter is single-target. Log DPS comes from the character ranking. The difference is 100 × (sim / log − 1). A high-ranked kill can include unusually favorable criticals or procs. These three kills do not establish a class ranking.

| Spec and report | Percentile | Seconds | Log DPS | Sim DPS | Sim SD | Difference |
|---|---:|---:|---:|---:|---:|---:|
| [Affliction](https://forever.warcraftlogs.com/reports/Zrvh7Qyj9XtFDAJV#fight=7&type=damage-done&source=2) | 99 | 123.66 | 916.48 | 828.44 | 34.05 | -9.6% |
| [Demonology](https://forever.warcraftlogs.com/reports/Qkx8RjWX6GhYJbnH#fight=9&type=damage-done&source=3) | 99 | 195.802 | 850.71 | 743.66 | 23.81 | -12.6% |
| [Destruction](https://forever.warcraftlogs.com/reports/NBhVgFXcd24Pqja1#fight=7&type=damage-done&source=1) | 98 | 146.741 | 731.34 | 744.30 | 33.44 | +1.8% |

## Inputs and checks

- Only kills ending before 2026-12-15 00:00 UTC qualify. The [WoWSims Forever comparison](https://github.com/wowsims/forever/compare/5524c17...c7f4e7e) showed no Warlock implementation changes or changed spell IDs for these casts. No historical damage multiplier was applied.
- The local snapshots identify the actor, talent nodes, ranks, equipped items and enchants. The three builds spend 35/11/5, 2/31/18 and 7/11/33 respectively. All DPS gear slots resolved, including both Flaming Bands. Their Intellect suffixes contribute via combatant Intellect. The two omitted Demonology enchants are Nature Mantle of the Dawn (2486) and Boots – Speed (8737). Neither adds stationary damage. Movement is outside this model.
- Shadow Bolt 11661, Immolate 11668 and Corruption 11672 use their logged trainer ranks. All three have Greater Arcane Elixir, Shadow Power and Supreme Power. Well Fed 1249520 is approximated with Baked Salmon. Mongoose is present on Affliction and Destruction. Demonology has Headmaster’s Charge. Additional primary stat bonuses are included through observed Intellect and Spirit, without assigning unknown buff sources.
- All three cast Curse of the Elements. Judgement of Wisdom is assumed maintained where observed. Blessing of Wisdom and the fight-average Mana Spring return apply to Affliction and Destruction. Major Spellblasting timings are 6.154s for Affliction and 15.779s / 137.753s for Demonology. Destruction uses Restore Mana 17531 at 122.765s, modeled as Major Mana Potion.
- Sacrifices are inferred by damage school. Affliction uses Imp, the fire builds use Sayaad, and Demonology keeps a live Imp with Demonic Pact. The first Decimation proc at 127.468s approximates the execute threshold. Touch of the Grave identifies both Undead players. Human is assumed for Destruction. Racial damage, explosives, pre-casts and exact trinket timings are not reproduced. This is a stationary rotation comparison, not an event replay.
- Maximum mana now uses the Warlock base of 1,373 plus one per first 20 Intellect and 15 thereafter. Fel Vitality brings all simulated caps within one point of observed values (6,622 / 6,622 / 7,605). Estimated spend adjusts nominal logged costs for Cataclysm. It is not a direct reading of resource loss.
- Death Coil 17926 previously used flat rank damage. [Effect 696431](https://github.com/wowsims/forever/blob/5524c17/sim/core/spelldata/spells_auto_gen.go) grants 454 at level 58, +3 per level and 21.4% spell power. Only one hit per fire build is available, so validation of the coefficient relies on the spell data.

## Remaining differences

Pairs show **log / simulation**. Spell power compares the first owner cast with estimated highest-school power at pull. I left unexplained power differences in place.

| Spec | Spell power | Mana spent | Life Taps | Tap mana | Judgement mana |
|---|---:|---:|---:|---:|---:|
| Affliction | 796 / 775.0 | 10,015 / 10,310.8 | 3 / 2.9 | 2,361 / 2,290.8 | 1,003 / 1,058.5 |
| Demonology | 825 / 825.0 | 20,445 / 21,016.7 | 15 / 19.3 | 9,900 / 12,738.0 | 3,068 / 2,622.0 |
| Destruction | 755 / 724.0 | 20,033 / 20,834.7 | 11 / 13.0 | 7,381 / 8,420.8 | 1,298 / 1,937.0 |

**Affliction** remains low. The removal of Amplify Curse 2.8s into the kill confirms a prepared opener. Enabling it on pull lifted simulated DPS from 818.33 to 828.44. Mean noncritical Wrack ticks are 431 / 409 and Corruption ticks 355 / 332. Touch of the Grave, Dense Dynamite and Goblin Sapper Charge account for another 17 logged DPS. Neither these effects nor the unresolved 21 spell power fully explain the gap.

**Demonology** needs the most work. Searing Pain contributes 66,466 / 48,858 total damage, with 71 / 61.4 casts and 796 / 768 mean noncritical hits. Extra Life Taps, Immolates (8 / 11.6) and a second Death Coil displace filler. Life Tap itself returns 660 in both. Imp Firebolt hits average 227 / 226, while total pet damage including Brand is 30,674 / 33,393. Check pet uptime and mana planning before revising coefficients.

**Destruction** is close on total DPS. Incinerate casts are 30 / 29.8, landed noncritical hits 1,532 / 1,484 and Conflagrate casts 11 / 11.0. Extra Judgement returns, excess taps, a second Death Coil and the missing Soul Fire opener still prevent an exact rotation match. The 31 spell power difference needs independent verification.

## Reproduction

Run the updated API, then use the local normalized snapshots. No Warcraft Logs requests or credentials are needed for the replay. The report includes mean noncritical landed damage, totals, casts, resource gains and run-to-run DPS standard deviation.

```sh
python3 tools/real_raid/warlock.py /path/to/snapshots --host http://127.0.0.1:5539 --seeds 100
```
