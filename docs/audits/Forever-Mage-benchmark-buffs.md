# Mage raid benchmark support

Merge the object for `arcane`, `fire` or `frost` in [mage_benchmark_buffs.json](../../tools/mage_benchmark_buffs.json) into a level-60 Mage request. The caller controls gear, talents, rotation, offensive opener, latency and encounter. If other self buffs are prepared, merge by spell and cast Mage Armor once. Use encounters up to 900 seconds because food expires then.

## Matching individual kills

The standalone presets below supply defaults for testing. The [benchmark driver](../../tools/mage_benchmark.cjs) replaces the default consumables and inventory for **every** player kill using [the matching helper](../../tools/mage_benchmark_consumes.cjs). The downloadable builds include each row’s own modifiers, quantities and timings.

* Recorded main-hand temporary enchant 2627 maps to Wizard Oil (20750, spell 25121, +24 spell power) in 138 of 142 kills. The remaining four had no main-hand oil. Each imported build keeps the oil alongside the permanent enchant.
* Pull aura IDs identify Flask of Supreme Power in 142/142 kills, Greater Arcane Elixir in 131, Mongoose in 117 and spell damage Well Fed in 135. Baked Salmon represents the recorded spell damage food effect. Grilled Squid represents the one crit food effect. Exact recipes are unknown. Greater Mageblood and Phalanx are absent from the pull snapshots and omitted.
* [Forever spell data](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) supports Kreeg’s Stout Beatdown (22790, +25 Spirit and −5 Intellect), Gordok Green Grog (22789, +10 Stamina) and the party aura Headmaster’s Charge (18264, +20 Intellect). Kreeg’s appears together with Rumsey Rum or Gordok Grog on two pulls. It occupies a separate group. A snapshot establishes presence at the pull only, so the benchmark assumes sustained aura uptime. Arcane Intellect, Mark, Fortitude, Mage Armor and Curse of the Elements remain assumptions because player aura exports omit some raid effects and cannot establish target coverage.
* Each modeled item gets only as many charges as the log shows uses. No spare gems or unobserved mana potions are added. Spellblasting potions use the logged request times. The published run uses `--schedule-mana` to request mana potions, gems and runes at the recorded times as well. Omit this flag to compare automatic timing with identical inventory. Each request still needs a legal cooldown, room for the maximum gain and sufficient health. A future request does not block the robe until due. The robe itself uses the equipped item's automatic policy.
* For explosives the first recorded use sets the earliest start. The engine still chooses subsequent timing and targets. Engineering skill is set to the minimum required for logged engineering items. Holy Water requires an undead target and is not forced against an unclassified boss. Healing and protection effects may be unused or absent when there is no incoming damage. Spell 11903 in one kill has no mapped mana item. Unsupported effects receive no substitute.

## Kings and party effects

Across the 142 cached CombatantInfo records, all raids include at least one Paladin. None of the pull lists explicitly records Kings or Arcane Intellect. Only the four supplementary rows have an equipped comparison supporting the Kings inference. These use `inferredKings` separately from the recorded auras. Other rows leave Kings off unless 20217 or 25898 is recorded. All 39 cases of Headmaster’s Charge, four Cerebral Cortex Compound, two Gizzard Gum and one Lung Juice Cocktail match their individual simulation selections. See [the equipped audit](Forever-Mage-impact-audit.md) for the five personal pulls including the additional diagnostic kill.

## Standalone defaults

The [WoWSims Forever Mage defaults](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/mage/dps/presets.ts#L64-L111) inform the selections supported by the [local catalog](../../WarcraftSim.Api/Simulation/ForeverExternalModifierCatalog.cs). Modifier values remain provisional.

| Selection | Treatment |
| --- | --- |
| Arcane Intellect, Mark of the Wild and Power Word Fortitude | Intellect rises by 47 before talent multipliers. |
| Judgement of Wisdom | Maintained throughout the fight on the primary boss only. Each eligible direct hit, including each landed Arcane Missiles pulse, has a 50% chance to restore up to 59 mana. |
| Curse of the Elements | An external caster maintains 10% magic vulnerability on the primary target, refreshing every 300 seconds. |
| Flask of Supreme Power, Greater Arcane Elixir, Baked Salmon | 150 + 35 + 28 spell power. The local catalog lacks Lobster Stew. Items 13935 and 13933 each grant 28 spell power in the [reference database](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/assets/database/db.json). |
| Elixir of the Mongoose, Greater Mageblood Elixir and Elixir of the Phalanx | The catalog supplies 25 Agility and two percentage points of spell crit, 20 MP5, and defensive stats respectively. |
| Mage Armor | Cast at −45 seconds to allow mana recovery and leave room for a separate opener. Timing is a benchmark choice. |
| Mana inventory | One each of Ruby, Citrine, Jade and Agate follows the [reference gem inventory](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/mage/mana_gems.go). Five Major Mana Potions are available. The local scheduler requires room for the full potential restore and enforces cooldowns. Gems become eligible at 70% mana, potions at any deficit large enough. These are local assumptions. A smaller gem may be used first if a larger one would overfill the pool. |

Prayer of Spirit, Moonkin Aura, Mana Spring, Mana Tide, Dark Inspiration, Greater Blessing of Wisdom are absent from the supported external selection. No additional stats compensate for missing buffs. The standalone caller selects weapon imbues. The standalone preset excludes engineering explosives. The benchmark adds Dark Rune and Demonic Rune charges for recorded uses only, with a 40% threshold and a 1,200 health reserve after the maximum cost. See the [snapshot audit](Forever-Mage-combatant-buffs.md).

The [paired mana comparison](Forever-Mage-Arcane-cashflow.md) predates the switch to maintained Wisdom. Uptime is a raid assumption. The four supplementary kills include the reported Scroll of Cat Familiar (+12 Intellect, spell 1302303). Only the supplementary Ancient of Decay kill includes Potion of Elemental Purging (1252558) at −120 seconds. Neither selection can be inferred from those pull snapshots alone.
