# Mage mana audit

Compared the level 60 spellbook with [WoWSims Forever generated spell data at 7f10bcf](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go). Matching base costs in mana before talents and temporary effects include the following.

| School | Spells |
| --- | --- |
| Arcane | Arcane Blast 15% of base mana (182 per step), Arcane Wrath 395, Arcane Missiles 655, Arcane Explosion 390 |
| Fire | Fireball 410, Pyroblast 440, Fire Blast 340, Scorch 150, Blast Wave 545, Flamestrike 990 |
| Frost and hybrid | Frostbolt 290, Frostfire Bolt 370, Ice Lance 160, Cone of Cold 555, Frost Nova 145, Blizzard 1400 |
| Utility | Mage Armor 490, Mana Shield 140, Ice Block 15, Ice Barrier 480 |

## Frost Channeling

The mana modifier on talent 11160 includes family flag 0x80000 on both Ice Barrier (13033) and Ice Block (11958). Both previously charged full price. Both now use the existing 5% reduction per rank. WoWSims Forever v1.0.80 debug logs for a Gnome casting Ice Barrier followed by Ice Block showed these exact debits.

| Rank | Ice Barrier | Ice Block |
| ---: | ---: | ---: |
| 0 | 480 | 15 |
| 1 | 456 | 14.25 |
| 2 | 432 | 13.50 |
| 3 | 408 | 12.75 |

The regression test in MageIceBarrierTests checks actual combat timeline payments at ranks zero and three. Priorities and user settings are unchanged. The comparison covers base costs and these two talent interactions. Frost Blast 1326055 has no matching row in this snapshot and retains the 90 mana cost from the [historical client audit](CP166-coverage-matrix.md). Live server rounding and combinations of temporary buffs were outside this check.
