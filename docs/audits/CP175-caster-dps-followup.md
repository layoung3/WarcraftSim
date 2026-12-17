# CP175 caster DPS follow-up

Starting revision `031926c5c330a031c87ca482931d45ded0e0041e` on `cp175-shared-character-simulation`. This checkpoint covers the existing level-60 simulation paths. The reference is the project's historical Forever implementation at `1cc5ae1e9abdbf941b7326d2d90421822dce31ba`. The later class-wide Shaman rank data stays separate.

## Elemental

[Chain Lightning](https://github.com/gunba/wow-forever-sim/blob/1cc5ae1e9abdbf941b7326d2d90421822dce31ba/sim/shaman/chain_lightning.go) uses a 0.70 bounce multiplier. Both paths now use the actual resolved target order. For a base of 100 and 100 spell power, a non-critical cast without damage talents produces 157.1, 109.97 and 76.979. A duplicate starts its own sequence at half damage under the existing local Overload model. It generates no threat. The shared path retains its newer base damage and talent rates.

The direct runner now rolls Overload once on the first landed eligible hit per cast. Elemental Focus follows the class-wide completion trigger, including misses. The next eligible damage spell can consume the charge within 15 seconds. Totem placement, shield casts and passive copies are excluded.

## Balance

[Hurricane rank 3](https://github.com/gunba/wow-forever-sim/blob/1cc5ae1e9abdbf941b7326d2d90421822dce31ba/sim/druid/hurricane.go) starts immediately and defaults to 1,495 Mana before Moonglow. At level 60 its ten base one-second ticks each use 132 + 0.03 × spell power. Prepared cast haste and active Nature's Grace shorten the interval and duration together. Each eligible secondary target rolls independently even on a primary miss. Only landed secondary hits count. The simulation retains its existing channel hit and crit model.

The [Druid talent source](https://github.com/gunba/wow-forever-sim/blob/1cc5ae1e9abdbf941b7326d2d90421822dce31ba/sim/druid/talents.go) gives Eclipse reductions of 170, 330 and 500 ms and Reflection fractions of 17%, 33% and 50%. Explicit custom Eclipse rates stay linear. Nature's Grace divides hardcast time by 1.10 and multiplies the global cooldown by 0.90. Genesis now includes Hurricane. Custom Hurricane base damage and cost remain available.

[Moonfire rank 10](https://github.com/gunba/wow-forever-sim/blob/1cc5ae1e9abdbf941b7326d2d90421822dce31ba/sim/druid/moonfire.go) uses the midpoint 139.5 of the historical 128–151 range. The four ticks deal 60 each before modifiers. At 100 spell power the impact and each tick deal 154.5 and 73 respectively before critical hits or talents. The original precombat regression fixture supplies its old 135 and 15 values explicitly.

## Solo DPS workflow

Elemental, Balance and Shadow support 1–100 runs. The distribution uses consecutive seeds. The report identifies the sample closest to the median for ability totals and timeline replay. Disabling timeline capture also applies to the representative run.

The Solo DPS picker offers reviewed Augur belt and bracers (19829 and 19830) for Elemental and dragonhide wrists (18434) for eligible Balance characters. The server checks race, class, slot and static enchant compatibility. Other slots and dynamic gear effects remain unavailable.

Shadow supports static self buffs, consumables and recovery inventory on the prepared path. Preview and execution use the same stat preparation. Each run starts with fresh charges. The fixed toggle-driven rotation and 36-point starting allocation remain in place.

## Remaining caster work before Warrior

- Reconcile the historical Elemental preset with the newer class-wide Shaman workflow. Check differences in rank values and Overload child data against the intended client build.
- Review Balance talent coverage, Thorns and the provisional Omen proc rate. Expand verified gear coverage. The older Balance preset spends 35 points.
- Shadow Priest has a working restricted DPS path. Catalog gear, target debuffs and Discipline/Holy cross-tree support still need work.
- The [Warlock audit](CP175-F3C-warlock-talent-coverage.md) records no outstanding category A stationary solo DPS gaps. It tracks 16 partial and four unmodeled talents across wider scenarios. Recheck the [Mage audit](CP175-F3B-mage-talent-coverage.md) for residual core DPS issues before leaving casters.
- Continue with the [Warrior audit](CP175-F3A-warrior-talent-coverage.md) once the caster work is closed.

## Local verification

The full .NET suite passed 8,481 tests. The prepared-class and class-wide HTTP suites passed 199 and 82 checks. The Elemental, Balance, Shadow, Enhancement, Feral and Rogue JavaScript contract suites passed. Chromium passed 31 Elemental, 30 Balance and 35 Shadow checks. Live-server calibration and remote CI remain unverified.
