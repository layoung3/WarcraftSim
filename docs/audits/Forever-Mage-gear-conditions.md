# Mage gear and encounter assumptions

The equipment tab lists equipped sets, thresholds and known gaps. The solo Mage simulator evaluates sets again after every change. The equipped item IDs determine set membership, including variants with identical names.

The [live Sorcerer's Regalia tooltip](https://bindonforever.com/item/226929) applies to set 1671, IDs 226929–226944. Its DPS thresholds grant 8 MP5 at three pieces, a 5% chance of restoring 200 mana at four, and 23 spell power at six. Seven and eight pieces do not add further set benefits. The proc rolls once per completed Mage spell with a base mana cost and caps at maximum mana. The two-piece resistances are character stats. The five-piece freeze against attackers does not execute in solo DPS. [Set 517](https://foreverchanges.pro/sets/517/sorcerers-regalia) has different thresholds and never contributes to the live set count.

Other supported thresholds and source URLs are recorded in ForeverMageGearSets.cs and forever-mage-set-stats.json. The latter contains 50 static thresholds extracted from individual Bind on Forever item tooltips for build 1.60.1.71346. A modeled threshold does not establish that all higher thresholds are implemented. Some set members are reference-only. Armor, spell penetration and resistance totals do not imply a complete target mitigation model.

## Conditional stats

The encounter sets the enemy type, biome and custom modifiers for the whole fight. A subtype such as orc also matches humanoid. Equipment snapshots may include the maximum conditional amount in the aggregate row. The resolver splits known biome totals into their normal and conditional portions before computing stat contributions. For example, [Briarwood Reed](https://bindonforever.com/item/12930) grants 15 spell power normally and 30 in marsh or swamp. [Rune of the Dawn](https://bindonforever.com/item/19812) grants 46 only against undead. The two community raid drops and Scale of the Gods use the [community item database](https://xnwlk.github.io/WarlockSIM/data/item-db.js) and [conditional effects](https://xnwlk.github.io/WarlockSIM/data/trinkets.js) as provisional sources.

Custom bonuses are user assumptions. Each row adds stats to a matching equipped item if every nonempty condition matches. They stack with catalog stats. A bonus persists when the item is unequipped so that a bulk candidate can activate it. A scenario with multiple target species currently uses the single encounter enemy type for equipment calculations throughout.
