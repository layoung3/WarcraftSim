# Mage weapons in spell-only encounters

The solo Mage rotation does not swing a melee weapon or shoot a wand. A weapon may therefore provide useful stats even when its special effect has zero eligible events. The equipment record retains each trigger with an explanation. These decisions apply only to the reviewed item IDs in the Mage snapshot. A future wand or melee rotation will need its own trigger handling.

The [pinned WoWSims Forever database](https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/assets/database/db.json) supplies the spell damage totals in the table. They use field 5 of the default scaling row. Field 4 can be healing, which differs on Staff of Westfall and Cleansed Ritual Kris. The original snapshot supplies the remaining stats, except for the Atiesh aura. Source values are provisional for the current realm.

| Weapon | Mage DPS contribution | Effect treatment |
| --- | --- | --- |
| Wit's Edge 276632 | 74 spell power, 4 Intellect, 5 penetration | 1300141 requires melee. Spell casts cannot proc Clearcasting from this sword. |
| Coldflame Saber 276631 | 32 spell power, 7 Intellect | 1300128 requires melee even against frozen enemies. |
| Shadowblade 2163, Yjn'raathma 278224, Secare'alas 278461 | 1%, 1.1%, 1.3% hit respectively | Their [weapon procs](https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/sim/common/forever/stat_bonus_procs_auto_gen.go) require weapon attacks. |
| White Obsidian Wand 274425, Mana Channeling Wand 18483 | 6 spell power and 2 MP5 respectively | Wand shots are required for the discount and mana restore. See [EV-0119](https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/docs/evidence/EV-0119-weapon-proc-rates-isolated-hits.md) and [EV-0136](https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/docs/evidence/EV-0136-proc-rates-from-the-warcraft-logs-sweep.md). |
| Key to the Kingdom 228166, Enchantresses' Spire 287025, Cleansed Ritual Kris 275647 | 98, 62, 32 spell power respectively | Opening locks, disenchant speed and poison removal from healing have no modeled DPS impact. |
| Rod of the Sleepwalker 1155, Staff of Westfall 2042, Kam's Walking Stick 2280, Hydrocane 9452, Gnarled Necromancer's Staff 251534 | 32, 16, 32, 36, 26 spell power respectively | The encounter does not resolve sleep, zone travel, slows or underwater breathing. |

## Atiesh availability

**Treat Mage Atiesh 22589 as hypothetical.** The client record lists a phase 2 reward from quest 9270. Current availability is unconfirmed. Acquisition stays unknown. [The wearer test](https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/sim/common/forever/items_party_test.go#L238) and [spell 28142](https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/sim/core/spelldata/spells_auto_gen.go) support 2 percentage points of spell crit for the wielder. This is separate from 2% hit and 150 spell power. No other party aura or portal benefit is assumed. The Warlock, Priest and Druid variants stay unavailable to Mages.
