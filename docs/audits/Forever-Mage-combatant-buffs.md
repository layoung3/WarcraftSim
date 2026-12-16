# Mage support in 138 accepted kills

All 138 original [benchmark entries](../../tools/mage_benchmark_kills.json) matched a cached CombatantInfo snapshot by report code, fight ID and source ID. Count each spell once per kill, using `auras[].ability` for pull effects and the second field in each recorded cast for actions. This audit excludes the four later entries marked `additionalSample`. The public fixture includes the casts and equipment. The aura counts below come from the original snapshots.

| Pull aura or action | Arcane / 57 | Fire / 43 | Frost / 38 | Total / 138 |
| --- | ---: | ---: | ---: | ---: |
| Supreme Power 17628 | 57 | 43 | 38 | 138 |
| Spell damage Well Fed 1249520 | 53 | 40 | 38 | 131 |
| Greater Arcane Elixir 17539 | 52 | 41 | 34 | 127 |
| Elixir of the Mongoose 17538 | 47 | 40 | 26 | 113 |
| Headmaster’s Charge 18264 | 20 | 13 | 5 | 38 |
| Mana Ruby 10058 | 42 | 36 | 27 | 105 |
| Major Mana Potion 17531 | 37 | 22 | 10 | 69 |
| Robe of the Archmage 18385 | 44 | 31 | 20 | 95 |
| Demonic Rune 16666 | 6 | 1 | 1 | 8 |
| Dark Rune 27869 | 5 | 3 | 1 | 9 |
| Evocation 12051 | 20 | 11 | 12 | 43 |

## Implications for the benchmark

Keep Supreme Power, Greater Arcane Elixir and spell damage food in a standard loadout. Well Fed does not identify an exact recipe. For a loadout reflecting the most common recorded effects, replace Whale with Mongoose. The [Forever spell data](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) assign distinct aura IDs and the same two percentage points of crit. Mongoose gives 25 Agility, Whale gives 25 Spirit. No snapshot lists Whale 1250981. Observed Agility falls in bands of 73–91 and 155–172 with Mongoose, versus 40–60 and 138–145 without it.

No snapshot lists Greater Mageblood 1250948, Phalanx 1250920, Arcane Intellect, Mark of the Wild, Fortitude or Mage Armor. Aura coverage may be incomplete. Treat these as [preset assumptions](Forever-Mage-benchmark-buffs.md). A player snapshot cannot establish target debuff uptime. Avoid inferring universal Headmaster’s Charge or Judgement of Wisdom.

Of 122 kills with item 14152 equipped, 95 show its mana restore. All 95 uses by kill came from wearers. Only 17 distinct kills show a rune. Keep robe eligibility tied to gear and make runes optional. Inventory limits are separate from observed usage.
