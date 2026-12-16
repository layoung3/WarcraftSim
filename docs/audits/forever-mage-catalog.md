# Mage equipment snapshot

[Caster equipment](Forever-Mage-cast-items.md) covers the additional 14 dynamic items and links to 16 reviewed weapons in the spell-only Mage model.

[The 71427 pass](Forever-Mage-71427.md) enables 18 pairs of gloves, Prism of Duality and Soulrip Staff. Items with unresolved effects remain available for inspection.

The embedded catalog uses [The Forever Era item index](https://theforeverera.com/data/items/meta.json) for 1.60.1.71346, generated December 10, 2026. The source has 19,683 identities including items that are not gear. The Mage import considers armor, accessories, held items, staves, one-handed swords, daggers and wands up to level 60. It retains 6,265 candidates before reconciling existing IDs. Existing curated IDs and approved local overrides keep their own stats and effects.

The API lists records with one of these snapshot statuses in addition to earlier reviewed records.

| Verification status | Meaning |
| --- | --- |
| observed | Source has a server observation. The observation may be from an earlier build. |
| client | Published client value without an observation marker. This does not certify availability. |
| era-fallback | Only an Era reference exists. Disabled for simulation. |
| pending | Unknown stat, suspected developer item, unresolved restriction or incomplete evidence. Disabled for simulation. |

Snapshot items marked `implementationStatus=static` enter the resolver, as do [dynamic trinkets](Forever-Mage-gear-conditions.md#mage-trinket-effects) with all referenced effects modeled. Items with unsupported effects remain searchable for reference. Briarwood Reed's non-damage tracking immunity is recorded separately. Crit and hit use the source's percentage points. Generic crit and hit apply to spells in the Mage slice. Ratings are never substituted for percentage points. Conditional stat splits and set thresholds run after import. Unknown set thresholds are explicitly unmodeled. The raw 71346 candidates include 4,253 static candidates before reconciliation with earlier curated records.

The simulation scope is Mage only. A published class mask must allow Mage when present. If a mask is absent, the importer assumes Mage proficiency from the item type and notes this in the record. Faction hints for named PvP ranks are conservative. The data cannot establish every reputation, faction, profession, quest, unique category or random suffix requirement. Dungeon and raid labels are suggestions derived from zones, including historical drop tables. Verify actual acquisition in game. Compare duplicate names by numeric ID. The observed Sorcerer's set uses 226929–226936, separate from set 517 with IDs 22062–22069.

The December 14 [raid hotfix](https://www.wowhead.com/forever/news/384226) overlays published replacement values by ID and name. [Community transcription](https://xnwlk.github.io/WarlockSIM/tools/item-patch-2026-12-14.json) and [December 15 drop index](https://xnwlk.github.io/WarlockSIM/data/item-db.js) provide changes and raid labels. The importer treats 10 hit rating and 14 critical strike rating as one percentage point for these level-60 rows, consistent with the published percentages. Eventide Blade's additional undead damage comes from its [71427 tooltip](https://foreverchanges.pro/item/278221/eventide-blade). These changes cover supported static fields only. The base snapshot build stays visible.

To reproduce the gear asset, place the two linked community files item-patch-2026-12-14.json and item-db.js in the snapshot directory, then download meta.json and each chunk-N.json in its chunks list from the same data/items directory into a local directory. Verify the SHA-256 digest of each chunk against sourceSha256 in the asset. Run the following from the repository root with the matching 71346 snapshot.

```sh
python tools/ForeverEquipmentImportCli/mage_catalog.py path/to/snapshot > WarcraftSim.Api/Catalog/forever-mage-71346.json
```

## Enchants

The [ForeverChanges enchanting table](https://foreverchanges.pro/professions/enchanting) for 1.60.1.71427 supplies English effect text and target groups. Exact unambiguous English spell names from [Bind on Forever](https://bindonforever.com/data/search.json) for 1.60.1.71346 supply spell IDs. The two source digests are in forever-enchants-71427.json. Existing curated entries retain precedence. Enchant Bracer - Agility had two possible IDs and was omitted. Of 116 additional rows, 83 support static application, including the three Mage glove school bonuses. The other 33 are discoverable and disabled. Five weapon oils from the 71346 item snapshot bring the total to 175 entries. Blessed Wizard Oil adds 60 spell damage only against undead. Mana oils model mana regeneration only. Profession effects, on-hit effects, and movement benefits require separate modeling. A static non-DPS attribute may have no impact on a particular rotation.


## December 16 eligibility review

The [pinned Forever item table](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/assets/database/db.json) supplied 23 explicit non-Mage masks for snapshot records, four missing legacy armor types, Astralthorn Dagger and Bracers of the Unmade King. The dagger adds 28 spell damage against Elementals. Client records remain provisional. The compatible catalog checks each hand separately. Inspect-only browsing still shows incompatible items.

6,306 items are listed. A Human Mage at level 60 can select 4,201, including 2,882 with a listed requirement of 1–59. This includes leveling gear and is independent of which items appeared in the sampled raids. 770 records still reference unmodeled effects. A catalog entry cannot guarantee a current drop source, faction, profession or reputation requirement.
