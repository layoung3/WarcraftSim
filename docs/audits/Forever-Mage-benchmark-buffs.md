# Mage raid benchmark support

Merge the object for `arcane`, `fire` or `frost` in [mage_benchmark_buffs.json](../../tools/mage_benchmark_buffs.json) into a level-60 Mage request. The caller controls gear, talents, rotation, offensive opener, latency and encounter. If other self buffs are prepared, merge by spell and cast Mage Armor once. Use encounters up to 900 seconds because food expires then.

## Matching individual kills

The standalone presets below supply defaults for testing. The [benchmark driver](../../tools/mage_benchmark.cjs) replaces the default consumables and inventory for **every** player kill using [the matching helper](../../tools/mage_benchmark_consumes.cjs). The downloadable builds include each row’s own modifiers, quantities and timings.

* Recorded main-hand temporary enchant 2627 maps to Wizard Oil (20750, spell 25121, +24 spell power) in 138 of 142 kills. The remaining four had no main-hand oil. Each imported build keeps the oil alongside the permanent enchant.
* Pull aura IDs identify Flask of Supreme Power in 142/142 kills, Greater Arcane Elixir in 131, Mongoose in 117 and spell damage Well Fed in 135. Baked Salmon represents the recorded spell damage food effect. Grilled Squid represents the one crit food effect. Exact recipes are unknown. Greater Mageblood and Phalanx are absent from the pull snapshots and omitted.
* [Forever spell data](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) supports Kreeg’s Stout Beatdown (22790, +25 Spirit and −5 Intellect), Gordok Green Grog (22789, +10 Stamina) and the party aura Headmaster’s Charge (18264, +20 Intellect). Kreeg’s appears together with Rumsey Rum or Gordok Grog on two pulls. It occupies a separate group. A snapshot establishes presence at the pull only, so the benchmark assumes sustained aura uptime. Arcane Intellect, Mark, Fortitude, Mage Armor and Curse of the Elements remain assumptions because player aura exports omit some raid effects and cannot establish target coverage.
* Each modeled item gets only as many charges as the log shows uses. No spare gems or unobserved mana potions are added. Spellblasting potions use the logged request times. The published run uses `--schedule-mana` to request mana potions, gems and runes at the recorded times as well. Omit this flag to compare automatic timing with identical inventory. Each request still needs a legal cooldown, room for the maximum gain and sufficient health. A future request does not block the robe until due. The robe itself uses the equipped item's automatic policy.
* For explosives the first recorded use sets the earliest start. The engine still chooses subsequent timing and targets. Engineering skill is set to the minimum required for logged engineering items. Holy Water requires an undead target and is not forced against an unclassified boss. Healing and protection effects may be unused or absent when there is no incoming damage. Spell 11903 in one kill has no mapped mana item. Unsupported effects receive no substitute.

## Standalone defaults

The [WoWSims Forever Mage defaults](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/mage/dps/presets.ts#L64-L111) inform the selections supported by the [local catalog](../../WarcraftSim.Api/Simulation/ForeverExternalModifierCatalog.cs). Modifier values remain provisional.

| Selection | Treatment |
| --- | --- |
| Arcane Intellect, Mark of the Wild and Power Word Fortitude | Intellect rises by 47 before talent multipliers. |
| Curse of the Elements | An external caster maintains 10% magic vulnerability on the primary target, refreshing every 300 seconds. |
| Flask of Supreme Power, Greater Arcane Elixir, Baked Salmon | 150 + 35 + 28 spell power. The local catalog lacks Lobster Stew. Items 13935 and 13933 each grant 28 spell power in the [reference database](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/assets/database/db.json). |
| Elixir of the Mongoose, Greater Mageblood Elixir and Elixir of the Phalanx | The catalog supplies 25 Agility and two percentage points of spell crit, 20 MP5, and defensive stats respectively. |
| Mage Armor | Cast at −45 seconds to allow mana recovery and leave room for a separate opener. Timing is a benchmark choice. |
| Mana inventory | One each of Ruby, Citrine, Jade and Agate follows the [reference gem inventory](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/mage/mana_gems.go). Five Major Mana Potions are available. The local scheduler requires room for the full potential restore and enforces cooldowns. Gems become eligible at 70% mana, potions at any deficit large enough. These are local assumptions. A smaller gem may be used first if a larger one would overfill the pool. |

Prayer of Spirit, Moonkin Aura, Mana Spring, Mana Tide, Dark Inspiration, Greater Blessings of Kings and Wisdom are absent from the supported external selection. Judgement of Wisdom is optional and excluded from the main comparison because uptime varies. No additional stats compensate for missing buffs. The standalone caller selects weapon imbues. The standalone preset excludes engineering explosives. The benchmark adds Dark Rune and Demonic Rune charges for recorded uses only, with a 40% threshold and a 1,200 health reserve after the maximum cost. See the [snapshot audit](Forever-Mage-combatant-buffs.md).

The Mage target debuff list also supports Judgement of Wisdom. This profile leaves it off because continuous uptime is unverified. See the [paired mana comparison](Forever-Mage-Arcane-cashflow.md) for results with that assumption enabled.

## Mana priority

Robe of the Archmage is available only with item 14152 equipped. It waits while any shorter mana consumable is pending or off cooldown and safe, even if a larger deficit is needed for that consumable. A future manual request reserves priority only when due. An exhausted inventory, shared cooldown or unsafe rune does not block the robe. It requires 625 missing mana and then restores 375–625 with a 300-second cooldown. Long fights can permit another use. This ordering applies to mana items, independently of Evocation.

## Cooldowns

The [reference priority lists](https://github.com/wowsims/forever/tree/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/mage/dps/apls) inform these choices. The runner gates learned spells on talent ranks. Manual priorities retain control over offensive spell selection.

| Spec | Enabled cooldowns | Evocation threshold |
| --- | --- | --- |
| Arcane | Arcane Power and Presence of Mind | 10%, matching arcane.apl.json |
| Fire | Combustion | 10%, approximating the variable Pyroblast mana-cost check in deepFire.apl.json |
| Frost | Cold Snap and Ice Barrier when learned | 5%, matching frost.apl.json |

## Standalone API check

For each spec, fetch `GET /api/sim/mage/defaults?spec={spec}`, set target maximum health to 10,000,000, and compare `POST /api/sim/mage/run` before and after the top-level merge at 120 and 360 seconds. All twelve requests returned HTTP 200 on ports 5213 and 5224. Each profile gained 213 spell power. Maximum mana rose by 775.5 for Arcane and 705 for Fire and Frost. All three used one Ruby and one Major Mana Potion in 120 seconds. At 360 seconds each used Ruby, Citrine, Jade and three potions, with Curse of the Elements reapplied at 300 seconds. These checks use illustrative API defaults to verify execution. They do not estimate raid DPS.
