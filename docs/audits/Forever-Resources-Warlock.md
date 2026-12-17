# Warlock mana costs at level 60

Checked Affliction, Demonology and Destruction against the [Forever spell rows](https://github.com/wowsims/forever/blob/7f10bcf/sim/core/spelldata/spells_auto_gen.go), [base stats](https://github.com/wowsims/forever/blob/7f10bcf/sim/core/base_stats_auto_gen.go) and [mana cost calculation](https://github.com/wowsims/forever/blob/7f10bcf/sim/core/mana.go#L601-L607). These are reference calculations. Live combat logs have not confirmed the rounding.

| Ability | Previous mana | Revised mana before talents | Evidence |
| --- | ---: | ---: | --- |
| Bane of Havoc | 43 | 69 | 1225228 uses 5% of 1,373. Its fourth class mask word overlaps Cataclysm 17778, so rank three charges 62.1. |
| Summon Imp | 1,100.8 | 1,098 | 688 uses 80% of 1,373 rounded before discounts. |
| Other permanent summons | 1,376 | 1,373 | 697, 691, 712 and 713 each use 100% of Warlock base mana. |
| Torment VI | 60 | 145 | 11775 |
| Suffering IV | 100 | 600 | 17752 |
| Spell Lock II | 120 | 200 | 19647 |
| Seduction | 120 | 256 | 6358 uses 24% of the [Sayaad base pool](https://github.com/wowsims/forever/blob/7f10bcf/sim/warlock/pets.go#L123-L135) of 1,066. |

The remaining checked base costs matched the selected ranks. These include Corruption 340, Agony 215, Doom 300, Wrack 200, Drain Life 300, Drain Soul 290, Drain Mana 310, Siphon Life 365, Death Coil 600, Elements 200, Recklessness 115, Shadow Bolt 380, Immolate 380, Incinerate 325, Conflagrate 255, Shadowburn 365, Soul Fire 335, Searing Pain 168, Rain of Fire 1,185, Hellfire 1,300, Firebolt 115, Fire Shield 165, Lash of Pain 160 and Devour Magic 215.

The [book rank convention](Forever-Hunter-Warlock-tuning.md) and [Life Tap conversion](Forever-Warlock-mana.md) are unchanged. Shadow Bite and Doom Bolt remain provisional because corresponding cost rows were unavailable in the reference Warlock spell list. No priority changes were needed. Tests in `ForeverWarlockManaAndPriority` check actual Havoc debits, summon rounding and demon utility costs.
