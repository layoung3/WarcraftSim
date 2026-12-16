# Solo Mage caster equipment

The [WoWSims Forever database](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/assets/database/db.json) provides item IDs, uniqueness and effect links. The [generated spells](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) supply numeric values. These simulations use client data and require independent validation against current combat logs.

**Alchemist’s Stone** (13503, spell 17619) assumes profession eligibility. It increases the minimum and maximum rolls for Major and Superior mana and healing potions by 20%. The scheduler checks the increased maximum before spending a potion in conservative mode. A Major Mana Potion needs 2,700 missing mana and returns 1,620–2,700. Conjured gems, healthstones, runes and restorative equipment keep their own ranges. The Stone does not provide potion inventory. Prepare charges under Buffs & Consumables.

**Blackthorne Boots** (278501, spell 1306900) grant six additional percentage points of spell crit against enemies below 25% health, evaluated per target at impact. Scripted fights use the active health milestone. The [reference implementation](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/common/forever/items_armor.go) also applies the bonus to attacks. Solo Mage rotations do not swing weapons.

**The Restrained Essence of Sapphiron** (23046, spell 28779) grants 40 passive spell power. The simulator activates 130 extra spell power for 20 seconds on a 120-second cooldown. Check raid availability before planning around this item.

**Utility gear** retains the passive stats usable by solo Mage casts. For example, Mind Carver (18396) gives 72 spell power. Its enemy cast-time debuff does not alter scripted encounter events. Spire of the Stoneshaper (12532) gives 64 spell power. The DPS rotation leaves its defensive use off because it would prevent casting. The catalog distinguishes inactive effects from simulated combat bonuses. Crowd control, resurrection and movement utility require separate encounter models.
