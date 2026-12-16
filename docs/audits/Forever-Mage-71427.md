# Mage mechanics after the 71427 comparison

The [original audit](Forever-all-class-abilities.md) records the earlier values. Running `python tools/audit_forever_abilities.py /path/to/forever` against [30719d8](https://github.com/wowsims/forever/tree/30719d894e2140f8041bc0dbc976c8dfafbecade) now matches all nine direct coefficients checked. This checks generated spell data. Live damage also depends on buffs, target modifiers and rounding.

| Direct spell | Level 60 mean before power | Power coefficient |
| --- | ---: | ---: |
| Arcane Blast | 236 | 0.429 |
| Arcane Wrath | 451 | 1 |
| Fireball | 483 | 1 |
| Pyroblast | 583 | 1 |
| Frostbolt | 475 | 0.814 |
| Frostfire Bolt | 292 | 0.814 |
| Ice Lance | 148.6 | 0.115 |
| Fire Blast | 453 | 0.429 |
| Scorch | 181.4 | 0.429 |

Explicit tuning overrides remain effective. Arcane Blast retains its legacy input scale, so its default input is 236 divided by 0.6. Arcane Wrath includes 5% of maximum mana in bonus power. The table excludes periodic damage.

## Log evidence

- [EV-0190](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0190-arcane-blast-counts-the-arcane-charge-it-adds.md) reports 182 mana per step, matching 15% of the client Mage base of 1,213 rounded to the nearest point. The cast pays for existing charges and the impact counts its new charge, up to four. The model estimates charge expiry using cast time at the start of the cast. Pushback across an expiry boundary can differ.
- [EV-0098](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0098-arcane-concentration-chance-split-hotfix.md) supports splitting Arcane Concentration across channel start and five missiles. Each eligible opportunity rolls one sixth of the normal chance. A clipped channel loses its remaining rolls. The run metric `mage-clearcasting-rolls` counts actual rolls.

## Equipment

[EV-0297](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/docs/evidence/EV-0297-soulrip-staff-and-prism-of-duality-procs.md) reports these rates from other players' combat logs. On each landed direct spell hit the proc probability is the rate times the greater of 1.5 seconds and cast duration, divided by 60. The effect can miss or crit. Periodic damage and item damage cannot start another proc.

| Item | Rate per minute | Result |
| --- | ---: | --- |
| Prism of Duality 278304 | 2.8 | 123–185 damage, equal chances of Arcane and Nature, triple against elf |
| Soulrip Staff 278229 | 2.1 | 82–114 Shadow damage, triple against undead. Restores up to 98 mana on a landed proc against a mana-bearing primary target |

Choose enemy type and **Primary target has mana** in the Mage encounter equipment conditions. The mana option defaults off. The model assumes immediate impact, uses the simulated cast duration, does not exhaust the enemy mana pool and does not simulate area-channel landing events or combined undead and elf identity.

Fourteen glove records add 285 to the 570 Mana Shield absorb. Four more (227114, 227115, 231599, 231608) grant 50% resistance to pushback during Arcane Blast. The tooltip values come from the 71346 item snapshot. Stacking additively with Improved Channeling up to 100% is provisional. Only client or observed records with an exact single matching effect qualify. Faction and class gates still apply.
