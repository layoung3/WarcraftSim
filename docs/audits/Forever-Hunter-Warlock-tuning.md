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

## December talent curves

The [generated spell rows and talent curves](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) support these corrections. These are data comparisons. They do not establish exact server rounding or proc timing.

* Hunter Improved Stings (1310661) increases Serpent Sting's tick base and ranged attack power contribution by 6%, 13% or 20%. All three starting specializations apply the selected rank.
* Efficiency (19416) reduces mana costs by 3% per rank. Its class masks include Volley (14295, first word 8192) and Summon Hawk (1293527, third word 8192) in addition to Aimed, Arcane, Multi, Scatter and Sniper Shots and Serpent Sting. Rapid Fire keeps its original cost.
* Rapid Killing (415405) reduces Rapid Fire's cooldown by 60 seconds per rank. Improved Arcane Shot (19454) reduces Arcane Shot's cooldown by 0.3 seconds per rank. Both apply across all three starting specializations. The model assumes category 1173 locks for the duration of the spell just used, so a Hawk cast still locks for six seconds. Live interaction between these two spells remains unverified. This change covers the cooldown portion of Rapid Killing. The kill-triggered buff remains specific to the Marksmanship runner.
* Warlock Cataclysm (17778) reduces Destruction mana costs by 3%, 6% or 10%. At rank two, Conflagrate costs 239.7 mana before other modifiers. The simulator preserves fractional mana.
