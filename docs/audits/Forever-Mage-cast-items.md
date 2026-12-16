# Mage caster equipment for build 71427

The [item database](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/assets/database/db.json), [spell rows](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go) and [trinket implementation](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/common/forever/items_trinkets.go) supply the values below. The item selector distinguishes observed and client records. Client data can describe rewards from a later phase. Use the client-only exclusion in Determine BiS when considering currently observed items.

## Measured weapon triggers

The proc rate is multiplied by cast seconds with a 1.5 second minimum, then divided by 60. The solo Mage rolls on landed direct damage, Arcane Missiles start and each landed missile. Damage over time and item procs cannot roll these weapons. A proc resolves immediately in this model. Non-damaging debuff landings and area-channel initialization remain outside the model.

| Item | Rate per minute | Internal cooldown | Result |
| --- | ---: | ---: | --- |
| [Blade of Eternal Darkness 17780](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0025-blade-of-eternal-darkness-cast-time-rate.md) | 1.8 | 100 ms | 112 Shadow damage. [104 mana even on a resist](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0108-blade-of-eternal-darkness-mana-on-every-proc.md). |
| [Kindling Stave 11750](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0219-kindling-stave-rate.md) | 1.85 | 10 ms | 70 average Fire damage, triple against plants. Skips killing blows. |

The same client rows supply 100 ms for Prism of Duality and 1 second for Soulrip Staff. The earlier item snapshot omitted 60 spell power from Kindling Stave and Glacial Spike. Each receives the database total once.

## Provisional cast and use rules

- Glacial Spike 20035 rolls 6% for 50 mana per completed Frostbolt. Wrath of Cenarius 21190 rolls 5% per completed damaging cast for 132 spell power over ten seconds. The latter follows the [reference cast callback](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/common/forever/stat_bonus_procs_auto_gen.go). A landed-hit requirement remains uncertain.
- Darkmoon Card Blue Dragon 19288 rolls 3% per completed damaging cast for 150 Spirit over 15 seconds. The Spirit increase adds 18.75 mana per second before the five-second rule and 600 mana per Evocation tick, subject to the mana cap.
- Zandalarian Hero Charm 19950 starts at 204 spell power and loses 17 after each completed damaging cast. Talisman of Ascendance 22678 adds 40 spell power after each landed direct hit through five stacks and expires on the sixth hit. These last at most 20 seconds. The existing live spell-power model scales direct effects. Periodic snapshots and channel interactions need further calibration.
- Everlook Delivery Bot 274760 marks the primary target for 20 seconds. Six to eight landed spells trigger one 467 Fire damage roll. Snow halves the threshold, rounded down. The simulation assumes immediate impact and a 300-second cooldown.
- Robes of Insight 940 and Burst of Knowledge 11832 reduce the combined mana payment by 200 for 12 seconds and 150 for ten seconds respectively. The simulator checks the discount at payment time and floors the cost at zero. Personal cooldowns are 600 and 360 seconds. Burst shares category 2554 with [mana trinkets](Forever-Mage-mana-items.md).

Damage trinkets use the first available shared window. The search tests dynamic candidates across Mage slots within its evaluation budget. It does not search all cooldown schedules. See also [passive weapons](Forever-Mage-passive-weapons.md) and [cast-to-impact measurements](Forever-Mage-logs.md).
