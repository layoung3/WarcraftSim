# Mage pre-raid benchmark gear

Use the lowercase specialization key in [mage_benchmark_gear.json](../../tools/mage_benchmark_gear.json) as the entire `character.equipment` object of a Mage run request. Item IDs and slot order follow the Phase 1 “Preraid” presets for [WoWSims Forever Mage DPS](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/mage/dps/presets.ts). The [pinned gear directory](https://github.com/wowsims/forever/tree/7f10bcf381a8bcfce5163a0b66085293f05437fb/ui/specs/mage/dps/gear_sets) contains the following inputs.

| Key | Input | Equipped items | Changed permanent enchant |
| --- | --- | ---: | --- |
| arcane | preraid.gear.json | 17 | Weapon Spell Power (22749, +30) replaces Revelation (8217) |
| fire | preraidFire.gear.json | 16 | None |
| frost | preraidFrost.gear.json | 16 | Gloves Frost Power (25074, +20 Frost) replaces Minor Haste (931) |

Revelation and Minor Haste lack executable effects here. Their replacements change performance and do not approximate the original mechanics. Fire and Frost use a two-handed staff and omit the empty off-hand. All profiles wear six Sorcerer's Regalia pieces. Use an Alliance character for the Arcane reference because Songstone of Ironforge comes from Alliance quest 4363. These are fixed reference loadouts. Their acquisition paths, server availability, faction counterparts and optimality have not all been independently verified. A similar log may differ in gear, enchants, buffs and encounter conditions.

## Enchant translation

Match each preset enchant to `enchants[].effectId` in the [pinned database](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/assets/database/db.json), then select the application spell for WarcraftSim. The pairs below exclude the substitutions above. The profiles include no temporary weapon oils or additional consumables.

| Effect | Application spell | Enchant |
| ---: | ---: | --- |
| 1893 | 20028 | Major Intellect |
| 2544 | 22844 | Arcanum of Focus |
| 7647 | 1213626 | Arcane Power |
| 7661 | 1219579 | Wisdom |
| 7662 | 1219580 | Spellblasting |
| 7665 | 1220624 | Greater Spellpower |
| 8218 | 1249057 | Necklace Spell Power |
| 8492 | 1254770 | Mystic Rugged Armor Kit |

The two added provisional catalog entries use [the reference stat and item type definitions](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/proto/common.proto). Arcanum of Focus (item 18330) grants +8 spell power on head or legs. Mystic Rugged Armor Kit (252487) grants +6 spell power and +40 bonus armor on chest, hands, legs or feet. WarcraftSim counts the matching damage and healing values once as generic spell power. The character level for this comparison is 60. The reference lists level 50 for both enhancements and the shared enchant resolver does not enforce that minimum.

## API verification

Start with `GET /api/sim/mage/defaults?spec=<key>`, set `character.race` to `human`, enable `useProvisionalLevel60Baseline` and `captureTimeline`, insert the equipment object, then submit to `POST /api/sim/mage/run`. Using the 120-second defaults, the three requests reported 336, 367 and 350 generic spell power respectively. All three recorded Eye of the Beast and Robe of the Archmage activations in `run.customMetrics`. Arcane also activated Draconic Infused Emblem and both staff profiles activated Weakness Analyzer. Proc counts vary by seed. These checks establish that the loadouts resolve and trigger combat effects. They do not establish agreement with player logs.
