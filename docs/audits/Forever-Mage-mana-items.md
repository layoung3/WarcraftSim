# Mage mana equipment

The [WoWSims Forever item database](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/assets/database/db.json) supplies item cooldowns and shared category 2554. [Spell rows](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) and the [energize implementation](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/common/shared/spell_data_energize.go) inform the following client-based assumptions. They await independent combat-log verification.

| Item and spell | Effect | Personal cooldown |
| --- | --- | --- |
| Celestial Orb 7515 · 9253 | Instant 800 midpoint. The existing seeded equipment roll approximates variance 1 with a continuous 400–1,200 range. | 30 min |
| Second Wind 11819 · 15604 | 63 mana each second for 10 seconds, doubled in the Mountainous biome | 15 min |
| Mindtap Talisman 18371 · 1302205, 1302206 | 125 mana each second for 10 seconds, −60 Intellect for 120 seconds | 7 min |
| Earthen Sigil 20525 · 24884 | 40 mana each second for 10 seconds | 3 min |

The policy waits for enough missing mana to fit the full potential gain. Mindtap also reserves room for the reduced maximum mana. It lowers Intellect up to the amount available. Its estimated mana penalty uses Arcane Mind and the simulator's level-60 threshold of 20 Intellect. Expiration restores capacity without refilling the bar. Other stats and spells snapshotted at setup, including armor and maximum-mana spell scaling, can remain unchanged.

Second Wind, Mindtap and Burst of Knowledge share a 10-second lockout in category 2554. Damage trinkets in category 1141 have a separate lockout. Ticks begin one second after activation and count only actual gains before the encounter ends. Encounter duration, other mana effects and changing resource caps can lower total returns. The equipment metrics record activations and mana gained per slot. The older Second Wind entry 227967 remains outside this model.
