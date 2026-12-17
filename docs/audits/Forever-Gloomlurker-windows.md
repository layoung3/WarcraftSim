# Old Gloomlurker add availability

Every add stays outside cleave range of the boss and every other add. This is the requested encounter positioning rule. Assign a unique, nonzero cleave group to each target for its entire active window. Direct target selection and individual DoTs remain possible. The preset in `solo-dps-raids.js` keeps one 16-second window every 42 seconds from 40s, up to eight. The Warlock comparison also separates its timed targets.

The caster profiles in `tools/gloom_windows.py` instead use first raid damage through one millisecond after last damage for each distinct target and instance. These are estimates of contact. The raid DamageDone responses had no continuation. Times are seconds after pull, excluding the end.

| Enemy | [Elemental report](https://forever.warcraftlogs.com/reports/DFaAWnyg8RvJd39x#fight=44) | [Balance report](https://forever.warcraftlogs.com/reports/CAYcprNaLqjT3MRy#fight=6) |
|---|---:|---:|
| Foglurker 1 | 7.349–168.876 | 13.013–107.811 |
| Foglurker 2 | 7.951–168.932 | — |
| Mist-Forgotten Horror 1 | 39.938–50.350 | — |
| Mist-Forgotten Horror 2 | 78.839–89.910 | — |
| Mist-Forgotten Horror 3 | 126.731–136.262 | — |

The Shaman's log includes add damage. Its ranked DPS is excluded from the single-target comparison. The new Druid dealt all 97,007 damage to Old Gloomlurker. These profiles use single-target priorities, with Searing Totem for Elemental and no scheduled Hurricane for Balance. Chain Lightning remains available as a single-target spell under the usual mana rules.

Both scripts reject any damage to secondary targets on this encounter. With and without observed pauses, all 50 Shaman seeds matched their boss-only results and all 40 Druid seeds reproduced the boss-only summary and spell means. Use `--static` to rerun without the timed enemies.
