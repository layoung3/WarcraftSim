# CP175 caster DPS follow-up

Starting revision `031926c5c330a031c87ca482931d45ded0e0041e` on `cp175-shared-character-simulation`. This checkpoint covers the existing level-60 simulation paths. The reference is the project's historical Forever implementation at `1cc5ae1e9abdbf941b7326d2d90421822dce31ba`. Elemental uses the later class-wide Shaman spell data for shared ranks.

## Elemental

[Chain Lightning](https://github.com/gunba/wow-forever-sim/blob/1cc5ae1e9abdbf941b7326d2d90421822dce31ba/sim/shaman/chain_lightning.go) uses a 0.70 bounce multiplier. Both paths now use the actual resolved target order. For a base of 100 and 100 spell power, a non-critical cast without damage talents produces 157.1, 109.97 and 76.979. A duplicate starts its own sequence at half damage under the existing local Overload model. It generates no threat. Both paths now use the same base damage and Overload rates.

The direct runner now rolls Overload once on the first landed eligible hit per cast. Elemental Focus follows the class-wide completion trigger, including misses. The next eligible damage spell can consume the charge within 15 seconds. Totem placement, shield casts and passive copies are excluded.

The [70888 Shaman review](CP175-shaman-core-talents.md) supplies the shared defaults. Lightning Bolt uses 353 damage and 220 Mana, Chain Lightning 510 damage and 495 Mana, Earth Shock 531 damage and 450 Mana, and Flame Shock 292 impact plus 80 per tick for 410 Mana. Both lightning spells start at 2.5 seconds before Elemental Alacrity. Overload rolls at 10%, 20% and 30% by rank. Partial tuning overrides retain the other shared defaults. Explicitly serialized old values remain overrides. Rank 7 downranking and Lava Burst remain provisional.

## Balance

[Hurricane rank 3](https://github.com/gunba/wow-forever-sim/blob/1cc5ae1e9abdbf941b7326d2d90421822dce31ba/sim/druid/hurricane.go) starts immediately and defaults to 1,495 Mana before Moonglow. At level 60 its ten base one-second ticks each use 132 + 0.03 × spell power. Prepared cast haste and active Nature's Grace shorten the interval and duration together. Each eligible secondary target rolls independently even on a primary miss. Only landed secondary hits count. The simulation retains its existing channel hit and crit model.

The [Druid talent source](https://github.com/gunba/wow-forever-sim/blob/1cc5ae1e9abdbf941b7326d2d90421822dce31ba/sim/druid/talents.go) gives Eclipse reductions of 170, 330 and 500 ms and Reflection fractions of 17%, 33% and 50%. Explicit custom Eclipse rates stay linear. Nature's Grace divides hardcast time by 1.10 and multiplies the global cooldown by 0.90. Genesis now includes Hurricane. Custom Hurricane base damage and cost remain available.

[Moonfire rank 10](https://github.com/gunba/wow-forever-sim/blob/1cc5ae1e9abdbf941b7326d2d90421822dce31ba/sim/druid/moonfire.go) uses the midpoint 139.5 of the historical 128–151 range. The four ticks deal 60 each before modifiers. At 100 spell power the impact and each tick deal 154.5 and 73 respectively before critical hits or talents. The original precombat regression fixture supplies its old 135 and 15 values explicitly.

[Omen of Clarity](https://github.com/gunba/wow-forever-sim/blob/1cc5ae1e9abdbf941b7326d2d90421822dce31ba/sim/druid/omen_of_clarity.go) uses the historical 20% spell estimate. The reference cites 691 proc windows and estimates 18–23% per cast. The model uses one roll on eligible landed direct spells or successful Insect Swarm and Faerie Fire applications. Periodic damage, Hurricane ticks and passive reflections do not roll. Moonkin Form adds three points of spell crit and does not double the estimate. The 10-second cooldown permits refreshing the single 15-second charge. Wrath, Faerie Fire and zero-cost actions cannot consume it.

[Thorns 9910](https://github.com/gunba/wow-forever-sim/blob/1cc5ae1e9abdbf941b7326d2d90421822dce31ba/sim/core/buffs.go#L847) uses 18 plus 6% of the provider's spell and Nature power before Naturalist and Moonfury. This supersedes the older Balance-only base of 45. The scripted incoming hit model does not independently simulate the reflected hit table. Improved Thorns and external providers remain outside this solo model.

## Shadow Priest

The [Priest talent tree](https://github.com/gunba/wow-forever-sim/blob/1cc5ae1e9abdbf941b7326d2d90421822dce31ba/ui/core/talents/trees/priest.json) adds 18 Discipline and 17 Holy nodes to the existing 13 Shadow nodes. Strict builds count earlier rows, require full parent ranks and enforce the combined 51-point budget. The starter retains 36 Shadow points. A tested 14/1/36 allocation adds five Twin Disciplines, five Mental Strength, three Meditation, Inner Focus and one Twilight Focus.

[Shadow-relevant effects](https://github.com/gunba/wow-forever-sim/blob/1cc5ae1e9abdbf941b7326d2d90421822dce31ba/sim/priest/talents.go) include Mental Strength before Mana and crit derivation, Meditation at 17/33/50% instead of the fallback casting fraction, Silent Resolve threat reduction, Twin Disciplines on Pain, Plague, Death and Flay, Mental Agility on eligible instant costs, and Spiritual Guidance at 1/3/5/6/8% Spirit as spell damage. Solo DPS activates learned Inner Focus and Power Infusion. Other off-tree nodes are labeled allocation-only in this rotation. Penance unlocks Power Infusion but adds no attack to the Shadow priority.

## Solo DPS workflow

Elemental, Balance and Shadow support 1–100 runs. The distribution uses consecutive seeds. The report identifies the sample closest to the median for ability totals and timeline replay. Disabling timeline capture also applies to the representative run.

The Solo DPS picker offers reviewed Augur belt and bracers (19829 and 19830) for Elemental and dragonhide wrists (18434) for eligible Balance characters. The server checks race, class, slot and static enchant compatibility. All three casters also share Flarecore Wraps (18263), Belt of the Archmage (18405) and Runed Stygian Belt (20539). Their [historical gear records](https://github.com/gunba/wow-forever-sim/blob/1cc5ae1e9abdbf941b7326d2d90421822dce31ba/assets/db_inputs/forever_gear_catalog.json) are build 1.60.1.69893 with positive class mask 1535, no active effects, sets or skill requirements. The shared resolver applies slot, class, level, faction, duplicate and enchant checks before class-specific stat calculations. Additional slots and dynamic gear effects remain unavailable on these prepared paths.

Shadow supports static self buffs, consumables and recovery inventory on the prepared path. Preview and execution use the same stat preparation. Each run starts with fresh charges. The fixed toggle-driven rotation and 36-point starting allocation remain in place.

## Remaining caster work before Warrior

- Remaining source uncertainty includes downranking, Lava Burst and Omen rates. The 35-point Balance and 36-point Shadow presets are starting allocations. Further expansion includes dynamic equipment, target debuffs and other rotations.
- The [Warlock audit](CP175-F3C-warlock-talent-coverage.md) records no outstanding category A stationary solo DPS gaps. It tracks 16 partial and four unmodeled talents across wider scenarios. Recheck the [Mage audit](CP175-F3B-mage-talent-coverage.md) for residual core DPS issues before leaving casters.
- Continue with the [Warrior audit](CP175-F3A-warrior-talent-coverage.md) once the caster work is closed.

## Local verification

The full .NET suite passed 8,496 tests. The prepared-class and class-wide HTTP suites passed 199 and 82 checks. The Elemental, Balance, Shadow, Enhancement, Feral and Rogue JavaScript contract suites passed. Chromium passed 31 Elemental, 30 Balance and 37 Shadow checks. Live-server calibration and remote CI remain unverified.
