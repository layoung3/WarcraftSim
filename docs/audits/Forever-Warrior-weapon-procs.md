# Warrior equipment procs

The native Warrior catalog now includes five weapons from [WoWSims Forever 30719d8](https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/assets/database/db.json). The weapon hand, speed, base damage, stats and procs per minute come from its default item rows. The [generated proc definitions](https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/sim/common/forever/stat_bonus_procs_auto_gen.go) link each weapon to the [spell table](https://github.com/wowsims/forever/blob/30719d894e2140f8041bc0dbc976c8dfafbecade/sim/core/spelldata/spells_auto_gen.go).

| Weapon | Hand | Spell | PPM | Effect |
| --- | --- | --- | ---: | --- |
| Destiny 647 | Two hands | 17152 | 1 | 200 Strength for 12 seconds, refreshes |
| Axe of the Deep Woods 811 | Main hand | 18104 | 1.9 | 105–147 Nature |
| Force of Magma 11803 | Two hands | 18086 | 2 | 182 Fire |
| Doombringer 13053 | Two hands | 18211 | 0.75 | 161–301 Shadow |
| Deathbringer 17068 | Either hand | 1305398 | 1.95 | 105–175 Shadow |

Each landed direct melee damage event carrying the matching hand rolls PPM × unmodified weapon speed in seconds ÷ 60. The effect triggers against the struck target. Events without a weapon hand, pet attacks, periodic damage and other equipment procs cannot trigger it. The existing Bloodthirst enchant rule stays specific to enchants.

The PPM estimates and game availability are provisional. The shared executor rolls damage within the listed bounds and assumes a successful noncritical proc hit. Exact rounding, spell resistance, secondary target behavior and trigger rates need live verification. Warrior-only catalog admission describes the implemented scope. It does not infer a class mask or unlock unsupported classes in shared preparation.

The same effect catalog links the phase 2 caster item The Restrained Essence of Sapphiron 23046 to spell 28779. The pinned row gives 40 passive spell power and 130 for 20 seconds on use, with a 120-second cooldown and a 20-second shared lockout. Current availability is unconfirmed.
