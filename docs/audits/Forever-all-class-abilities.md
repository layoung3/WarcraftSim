# Forever ability audit across all nine classes

This historical comparison records WarcraftSim at `123462b` before the subsequent balance fixes. For the current working tree, omit `--local-revision 123462b` from the command below.

Compared on 16 December 2026 against [WoWSims Forever 30719d8](https://github.com/wowsims/forever/tree/30719d894e2140f8041bc0dbc976c8dfafbecade), the public HEAD observed during this audit. Its generated spell data include [the December class tuning](https://github.com/wowsims/forever/pull/1613). The comparison starts immediately before that merge. [Full numeric comparison](Forever-ability-values.md) includes the changed spell fields and talent curves, selected runtime constants, nine Mage coefficients and 91 automatically paired defaults. Of those 91, 46 equal the selected non-book or book value. **The other 45 require review.** Several defaults are transformed or replaced before execution. No runtime changes were made in this audit.

## Changes since the audit

The first corrections cover [Mage](Forever-Mage-71427.md), [Druid and Rogue](Forever-Druid-Rogue-71427.md), [Hunter and Warlock](Forever-Hunter-Warlock-tuning.md), [Paladin](CP175-paladin-source-ledger.md), [Priest](Forever-priest-tuning.md) and [Shaman](Forever-Shaman-tuning.md). Warrior commit `3939471` updates Mortal Strike, Spearing Strike, Enrage and the Iron Will rank cap. Spearing Strike rage on plain misses and Enrage refresh behavior remain provisional. Iron Will crowd-control duration remains unmodeled.

## Recent balance changes

The strongest evidence concerns build 1.60.1.71427, push 115073. It rolled out at different times across realms on December 15. For mixed reports, a 363 Mana Tide tick is better evidence of the new behavior than a calendar cutoff. Log evidence below comes from the linked WoWSims investigations. Other figures compare simulator code and generated game data, without independent combat-log confirmation.

| Class and mechanic | WarcraftSim | Current reference and significance |
|---|---|---|
| Warrior · Mortal Strike 21553 | Normalized main-hand damage + 160 | [EV-0101](https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/docs/evidence/EV-0101-holy-strike-tooltip-range.md) supports 1.5 × (normalized damage + 160). The flat contribution becomes 240. Apply the multiplier once to the whole attack. |
| Warrior · Spearing Strike 1310222 | Costs 15 rage, 20 s cooldown, 40% weapon damage or 120% against qualifying targets | Free, **grants 15 rage**, 15 s cooldown. A 30-rage swing before capping. [EV-0305](https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/docs/evidence/EV-0305-spearing-strike-rage-on-avoided-strikes.md) supports rage on dodges and parries. Plain misses remain uncertain. WoWSims uses 75% or 150% against Giants and Dragonkin. The damage discrepancy predates this push. |
| Warrior · Enrage 12317 and Iron Will 12962 | 30% proc on damage, +2% physical per rank. Iron Will listed as five ranks, unmodeled | [EV-0304](https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/docs/evidence/EV-0304-enrage-on-crits-taken.md) supports 100% activation on crits taken with zero physical bonus, 30% on ordinary hits. Bonus replacement on refresh remains uncertain. Iron Will now has three ranks at 5/10/15%. |
| Shaman · Mana Tide 1325257 | 290 per pulse | 363 per pulse. Four uncapped pulses restore 1,452 instead of 1,160. See EV-0304 for cross-realm observations. |
| Shaman · Riptide 1239243 | Class-wide route uses 230 mana, 161 per tick, 12 s cooldown, 0.10 healing coefficient and 25% Chain Heal bonus | Mana and base tick agree. Reference has 8 s, 0.20 and 50%. The separate restoration route also has a 385-mana default, a direct heal and 6 s cooldown. |
| Shaman · Tidal Focus 16179 and Purification 16178 | 1% mana reduction per rank. Purification increases healing by 2% per rank | Tidal Focus now reduces eligible costs by 2% per rank. Hit curves stay unchanged. Purification gains a −100 ms per rank cast-time modifier on mask 320. Verify its exact spell scope before applying. |
| Paladin · Holy Shock 25903 and Light's Vigil 1311595 | Heal midpoint 320, Vigil costs 1,340 | Rank 4 heal base doubled from 384 to 768. This change applies to the heal. Vigil now costs 1,070. |
| Paladin · Oath of Light 1328548 and Illumination 20210 | Costs 8% base mana, lasts 300 s, bonuses 400/115/229 to Holy Light, Flash of Light and Holy Shock. Refund 50% | Oath has no power cost row, lasts 3,600 s and gives 600/350/600 at level 60. Illumination refunds 70% at each rank when it procs. Use the generated rank curve because the unadjusted effect still says 50. |
| Paladin · Infusion of Light 437063 | 0.5 s reduction per rank, 15 s duration | The proc field disappeared on the triggered buff. WoWSims still registers a separate trigger. A zero in the generated diff does not imply the mechanic stopped working. |
| Priest · Penance 1316991 and Soul Warding 402000 | Healing default 280 per bolt with 0.143 coefficient. Shield cost reduced 15% | Rank 4 healing bolt base doubled from 425 to 850 with 0.19 raw coefficient before any heal scaling. Shield cost reduction is now 60%. Damage bolts are distinct. |
| Priest · Power Infusion 10060 | Self-only, 20% bonus | WoWSims applies the 20% bonus to both priest and selected recipient. Application to shield absorption is explicitly provisional upstream. |

Local verification paths include `WarcraftSim.Data/Forever/Abilities/Warrior/Forever{MortalStrike,SpearingStrike}Factory.cs`, `Shaman/ForeverRestorationShaman.cs`, `Shaman/ForeverShamanClassSpellbook.cs`, `Paladin/ForeverPaladinSourceData.cs`, `Priest/ForeverPriestHealingSpellbook.cs` and `Priest/ForeverPriestMajorCooldowns.cs` under the same data root. In `WarcraftSim.Api/Simulation` check WarriorIncomingTalentProcessor, ForeverWarriorTalentCatalog, RestorationShamanCombatProcessor, PaladinSpellbook, PaladinCombatProcessor and PaladinResolution.

## Other classes and earlier discrepancies

No changes to the selected class fields for the five classes below were identified in the December tuning merge. These are separate findings at level 60.

| Class | Local values and comparison |
|---|---|
| Mage | Book Fireball 25306 agrees on 483 base, 410 mana and 15 per tick. Its direct coefficient is 0.857 locally versus 1.0 in the reference, a 71.5 pre-multiplier gap at 500 spell power. Arcane Wrath 1326082 agrees on 451 base and 5% maximum mana as bonus power, but also uses 0.857 versus 1.0. Frostfire Bolt is 0.857 versus 0.814, Pyroblast 1.15 versus 1, Ice Lance 0.143 versus 0.115. Fire Blast is 438 versus 453 and Scorch 178 versus 181.4 after level gain. Arcane Blast's local 394 is multiplied by 0.6, giving **236.4 versus 236**. Check both the spellbook and the runner's per-cast coefficient adjustments. |
| Druid | Balance Moonfire 9835 has 15 versus 60 damage per tick and 135 versus 139.6 direct. Insect Swarm agrees at 31 per tick and 160 mana. Starfire uses book mana 340 but 381 base versus book 533. Verify Restoration downranking before interpreting Healing Touch's 610 versus 755 trained or 840 book. |
| Hunter | Arcane Shot 14287 is 280 locally versus 196 before ranged AP. Aimed Shot agrees on 350 bonus and 310 mana. Serpent Sting 135 per tick matches book 25295, while the lower trainer rank gives 100. |
| Rogue | Garrote 11290 has 65 versus 109 per tick. Sinister Strike agrees on +68. Backstab uses 1.5 × weapon + 85 locally, while raw flat bonuses are 140 trained and 150 book. Confirm weapon multiplier order and weapon normalization before replacing flats. |
| Warlock | Shadow Bolt has book base 268 with 360 mana versus 370 trained or 380 book. Conflagrate agrees at 282 and 255 mana. Incinerate has 320 versus 217 base and 365 versus 325 mana. Check conditional bonuses independently. |

For Shaman the reviewed class-wide initializer overrides the elemental defaults. It sets Chain Lightning to **510/495** damage/mana versus reference **523.2/495**, and Flame Shock to **292/80/410** direct/tick/mana, matching the book. The generated defaults table shows the earlier standalone values.

## Reproduction and limits

From the WarcraftSim root with Python 3.10+ and a local clone of [WoWSims Forever](https://github.com/wowsims/forever) containing both commits, run

```sh
python tools/audit_forever_abilities.py /path/to/forever --local-revision 123462b > comparison.md
diff -u docs/audits/Forever-ability-values.md comparison.md
```

The script uses read-only Git access. It compares selected numeric fields of common spell IDs in `sim/core/spelldata/spells_auto_gen.go`, then the generated talent curves. Numbered components are zero-based effect indices. Missing numeric fields read as zero, including newly added effects. Rage fields are tenths, time fields are milliseconds, PPL is gain per level and SPCoef is the raw spell power coefficient. A coefficient on a non-damage effect alone says nothing about actual damage scaling.

The defaults pass joins literal decimal properties under `WarcraftSim.Data/Forever` to same-name WoWSims class ladders. It selects the last eligible non-book row and any separately listed book row, using `book_ranks.go`. “Trained” here includes talent ranks and does not establish availability. Base damage follows `effect.go` level gain and single-precision arithmetic. Only identifiable flat mana, direct damage, periodic damage and weapon bonus fields are included. Ambiguous local defaults, nonliteral expressions, alternate spell names, nested triggers and unsupported fields need manual review. The targeted rows cover additional constants in inline factories. The audit covers selected values across all nine classes. Talent choices, gear, mitigation, downranking, runtime overrides, travel and actual logs can change observed outcomes.
