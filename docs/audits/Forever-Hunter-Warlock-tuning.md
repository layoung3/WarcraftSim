# Hunter and Warlock level 60 tuning

This update follows the [all-class audit](Forever-all-class-abilities.md). Source values come from [WoWSims Forever 30719d8 spell rows](https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/sim/core/spelldata/spells_auto_gen.go). The amounts below precede talents, critical hits and target modifiers. Saved builds with explicit tuning values retain them.

## Hunter

Arcane Shot rank 8 (14287) uses 196 + 10.5% ranged attack power across all three trees. [EV-0068](https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/docs/evidence/EV-0068-hunter-shot-shares-and-volley-levels-34-36.md) compares four level 60 Hunters around the December 4 hotfix. Their median damage ratio was 0.692, close to the 0.700 implied by reducing both terms by 30%. The cost row is 11% of base mana. The local default base mana is provisional and Marksmanship retains a flat override.

Lone Wolf (415370) increases owner damage by 15% without an active pet. The shared damage paths keep their existing pet transitions. [WoWSims also divides pet damage](https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/sim/hunter/talents_marksmanship.go#L154) based on observations from a level 30 cat at the old 20% value. That separate pet adjustment remains unverified here.

## Warlock

The simulator retains the book rank convention for Shadow Bolt, Immolate and Corruption. WoWSims registers the trained ranks only. For comparison, the trained bases and costs are Shadow Bolt 251/370, Immolate 146 plus 52 per tick for 370 mana, and Corruption 57 per tick for 290 mana. Availability of each book must be checked separately. The values below use the generated rank rows and level gains. They have not been checked against independent Warlock logs.

| Spell | ID | Base damage | Mana |
| --- | ---: | ---: | ---: |
| Shadow Bolt | 25307 | 268 | 380 |
| Immolate | 25309 | 158 plus 55 per tick | 380 |
| Corruption | 25311 | 73 per tick | 340 |
| Wrack | 1316697 | 60.2 per tick | 200 |
| Incinerate | 1293813 | 217 | 325 |
| Soul Fire | 17924 | 438.6 | 335 |
| Shadowburn | 18871 | 273.2 | 365 |
| Searing Pain | 17923 | 116.4 | 168 |

Corruption and Wrack use 0.20 and 0.2002 spell power per tick respectively. Wrack's interaction with other periodic damage remains approximate. Incinerate retains a single 25% multiplier while the caster's Immolate is present. [The upstream implementation](https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/sim/warlock/incinerate.go) also flags the application of this multiplier to spell power as provisional.
