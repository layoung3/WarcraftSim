# Mage gear and encounter assumptions

The equipment tab lists equipped sets, thresholds and known gaps. The solo Mage simulator evaluates sets again after every change. The equipped item IDs determine set membership, including variants with identical names.

The [live Sorcerer's Regalia tooltip](https://bindonforever.com/item/226929) applies to set 1671, IDs 226929–226944. Its DPS thresholds grant 8 MP5 at three pieces, a 5% chance of restoring 200 mana at four, and 23 spell power at six. Seven and eight pieces do not add further set benefits. The proc rolls once per completed Mage spell with a base mana cost and caps at maximum mana. The two-piece resistances are character stats. The five-piece freeze against attackers does not execute in solo DPS. [Set 517](https://foreverchanges.pro/sets/517/sorcerers-regalia) has different thresholds and never contributes to the live set count.

Other supported thresholds and source URLs are recorded in ForeverMageGearSets.cs and forever-mage-set-stats.json. The latter contains 50 static thresholds extracted from individual Bind on Forever item tooltips for build 1.60.1.71346. A modeled threshold does not establish that all higher thresholds are implemented. Some set members are reference-only. Armor, spell penetration and resistance totals do not imply a complete target mitigation model.

## Conditional stats

The encounter sets the enemy type, biome and custom modifiers for the whole fight. A subtype such as orc also matches humanoid. Equipment snapshots may include the maximum conditional amount in the aggregate row. The resolver splits known biome totals into their normal and conditional portions before computing stat contributions. For example, [Briarwood Reed](https://bindonforever.com/item/12930) grants 15 spell power normally and 30 in marsh or swamp. [Rune of the Dawn](https://bindonforever.com/item/19812) grants 46 only against undead. The two community raid drops and Scale of the Gods use the [community item database](https://xnwlk.github.io/WarlockSIM/data/item-db.js) and [conditional effects](https://xnwlk.github.io/WarlockSIM/data/trinkets.js) as provisional sources.

Custom bonuses are user assumptions. Each row adds stats to a matching equipped item if every nonempty condition matches. They stack with catalog stats. A bonus persists when the item is unequipped so that a bulk candidate can activate it. A scenario with multiple target species currently uses the single encounter enemy type for equipment calculations throughout.

## Trinket checks against build 1.60.1.71427

These four trinkets have no random combat proc, no on-use effect and no cooldown. The chance on Jewel refers to ordinary spell crit. For the same seed and unchanged cast sequence, Commission and Seal give the same Mage damage as an empty slot.

| Item and tooltip | Combat behavior |
| --- | --- |
| [Jewel of the Guard Captain](https://foreverchanges.pro/item/270225/jewel-of-the-guard-captain) | +0.5% crit, +8 spell power normally, +24 total in forest or grassland. Unique-equipped. The older Bind on Forever display of 0.4% conflicts with the later confirmed tooltip and catalog value of 0.5%. |
| [Argent Dawn Commission](https://foreverchanges.pro/item/12846/argent-dawn-commission) | Unique badge. The tooltip lists no combat stats. |
| [Rune of the Dawn](https://foreverchanges.pro/item/19812/rune-of-the-dawn) | +46 spell power against undead only. |
| [Seal of the Dawn](https://foreverchanges.pro/item/13209/seal-of-the-dawn) | +78 attack power against undead only. Does not increase Mage spell damage. |

Rune and Seal share the unique-equipped group Trinket of the Dawn. Either can occupy one trinket slot. Equipping both fails validation. Collecting Scourgestones is outside combat simulation. The raw item snapshot contains doubled aggregate values for Rune and Seal, corrected during catalog registration.

## Mage trinket effects

The following IDs use the 71346 snapshot tooltips and [WoWSims Forever item data](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/assets/database/db.json) with [spell data](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go). Durations and amounts are source-backed. Auto-use and proc eligibility remain simulation assumptions pending Mage log verification. Client-only entries do not certify that a boss or item is currently available.

| Item ID | Effect in Mage DPS | Personal cooldown | Shared trinket lockout |
| --- | --- | --- | --- |
| Weakness Analyzer 272438 | +18 passive spell power and +5% spell crit until first direct crit or 20s | 360s | 20s |
| Eye of the Beast 13968 | +1% passive crit and +7% spell hit for 20s on use (1287840) | 300s | 20s |
| Heart of the Primeval 274615 | +19 spell power for 30s (1295233) | 360s | 30s |
| Eye of Moam 21473 | +50 spell power and +100 spell penetration for 30s (26166) | 180s | 30s |
| Warmth of Forgiveness 23027 | +10 MP5 and 500 mana on use (28760) | 180s | None |
| Draconic Infused Emblem 22268 | 8% chance per direct damaging spell hit, Arcane Missiles start or landed missile to gain 35 spell power for 10s, or 70 against Dragonkin (1318931 → 1318930) | None | None |

The first ready trinket in loadout order activates at combat start. Others wait for their shared category and personal cooldowns. Warmth waits until at least 500 mana is missing. Heart uses the category and cooldown in spell 1295233. Penetration has no damage impact while the Mage simulator assumes no mitigation. Timed spell power uses the existing live direct spell scaling path. Periodic effects keep their existing snapshots.

The [Emblem proc check](Forever-Mage-logs.md) supports 8%. A second proc refreshes the buff. Direct hits on multiple targets each qualify. Other channel ticks, periodic damage and casts with no damage event are excluded. Blizzard cast-time rolls and duplicate Emblems remain unsupported. The encounter-wide enemy type controls the doubling.


Headmaster’s Charge 13937 adds 90 passive spell power. Its on-use grants the wearer 20 Intellect for 900s on a 600s cooldown. It activates at combat start. The simulator does not model party coverage, pre-buff weapon swapping or interactions with other Intellect auras. The activation increases capacity without filling the new mana. Weakness Analyzer consumes on direct spell crits, excluding periodic and channel ticks. See [spell tooltips](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/assets/database/tooltips.json) for 18264 and 1291101.
