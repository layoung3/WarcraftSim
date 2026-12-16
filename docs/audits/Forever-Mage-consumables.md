# Mage consumables

Use the solo DPS builder to select buffs before combat. A duration longer than the buff still requires an explicit refresh policy. The modifier catalog retains each item's original tooltip value. The character calculation allocates an overlapping stat to the strongest applicable contributor, with deterministic ties, before talent and racial multiplication. Select a food, flask, elixirs, scrolls and temporary weapon oil independently. The weapon picker owns oils.

## Evidence and limitations

- New precombat entries cite [Bind on Forever](https://bindonforever.com/) item pages individually, including client build 1.60.1.71346 and the spell linked by the item. This expands the list by 27 selections. The two similarly named Sages elixirs have different item IDs and effects.
- [EV-0185](https://github.com/wowsims/forever/blob/91da52dadbb1f20782331d737e4e748df5d854c1/docs/evidence/EV-0185-elixir-stats-count-only-the-strongest-elixir.md) and [R-0054](https://github.com/wowsims/forever/blob/91da52dadbb1f20782331d737e4e748df5d854c1/docs/rulings/R-0054-elixir-and-scroll-stats-strongest-only.md) inform the per-stat rule for allowed combinations of elixirs, scrolls, Juju Power, Arcane Intellect and Fortitude. Existing exclusive families remain conservative. Crit from crit elixirs counts once. Some stacking interactions, including Crystal Force with other Spirit buffs and Juju Guile with other Intellect buffs, are unverified and modeled as additive. This does not reproduce every live aura interaction.
- Crystal Force adds 30 Spirit and therefore modifies the Mage Evocation ticks. School bonuses use existing spell coefficients. Frostfire uses the larger of Fire and Frost. Spells with unresolved coefficients do not gain invented scaling.
- [Stratholme Holy Water](https://bindonforever.com/spell/17291) uses the Mage equipment context enemy type, matching undead case-insensitively. All configured enemies are assumed to share it. See also [EV-0231](https://github.com/wowsims/forever/blob/91da52dadbb1f20782331d737e4e748df5d854c1/docs/evidence/EV-0231-holy-water-logs-only-its-undead-targets.md). [Crystal Charge](https://bindonforever.com/spell/15239) needs no Engineering. [Iron Grenade](https://bindonforever.com/spell/4068), [Thorium Grenade](https://bindonforever.com/spell/19769) and [Dense Dynamite](https://bindonforever.com/spell/23063) use a one-second cast.
- The scheduler prioritizes mean damage per target for ready items. It honors inventory, disabling, Engineering skill, start time and Sapper's health reserve. Boss simulations ignore grenade stuns. The provisional shared 60-second lockout, always-hit noncritical damage, nine-target cap and in-range assumption can differ from live play. Sapper retains its separate 300-second personal cooldown. A started cast consumes one inventory use even if interrupted.

## Optional opening cast

In Mage opening & armor, choose a learned spell or leave the default None. The typed request uses `prePullSpell` with the lowercase spell key. The normal executor starts and completes one opening cast at time zero and records its elapsed cast time separately in `mage-pre-pull-cast-seconds`. Mana, hit, crit, procs, periodic damage and any unexpired portion of the global cooldown follow the same paths as later casts. The configured starting mana is measured before paying for this cast. An unaffordable or unlearned selection is rejected.

The opening spell launches at the pull with the active buffs. Projectile damage and hit effects follow after the configured travel time. With no timed preparation, Mage Armor selected for an adaptive rotation still takes its regular action after the opener.

## Timed preparation

Set negative seconds under **Encounter → Mage opening & armor**. For example, this typed Mage request fragment casts two self buffs before an opening Fireball.

```json
{"prePullActions":[{"spell":"mage-armor","timeSeconds":-12},{"spell":"mana-shield","timeSeconds":-9}],"prePullSpell":"fireball"}
```

The simulation sorts these actions by time, preserving input order on ties. Each of Mage Armor, Mana Shield, Ice Barrier, Arcane Power and Combustion can appear once from −60 seconds up to but excluding zero. Required talents, mana and global cooldowns apply. The starting mana setting refers to the earliest action. Negative-time events use the normal self-buff executor, mana regeneration and class processors. The simulation carries remaining cooldowns, absorbs, auras and mana into combat. Preparation does not extend the DPS denominator.

These are planning assumptions. Equipment effect processors, racial activations, the combat item scheduler, reaction delay and enemy actions begin at the pull. Finish preparations and the global cooldown before starting the optional opening hardcast, which completes at zero. In-combat Mage Armor maintenance checks the existing aura.

## In-combat mana timing

Set inventory on `combatItems`. A manual schedule such as `"manaItemTimings":[{"itemKey":"major-mana-potion","timeSeconds":35}]` schedules one use, with 35 seconds as the earliest time. Supply one charge per listed use. Additional stocked charges of that item stay unused. Unlisted items remain automatic and check their mana percentage threshold. Manual uses bypass that threshold. Both modes still check deficit, cooldowns, input readiness, cast locks and the rune health reserve. When more than one item is due, the scheduler rechecks capacity after each use.

Mage mana consumables always require room for the maximum possible gain. A Major Mana Potion requires 2,250 missing mana, or 2,700 with Alchemist's Stone. This also applies to older builds with the half-mean policy. This rule covers instant consumables. Evocation uses its own mana threshold and can still restore less than the theoretical sum of its ticks.


## Spellblasting Potions

[Forever spell data](https://github.com/wowsims/forever/blob/7f10bcf381a8bcfce5163a0b66085293f05437fb/sim/core/spelldata/spells_auto_gen.go#L34421-L34428) lists Major Spellblasting Potion (250937, spell 1251932) at +47 spell damage and Superior (250936, spell 1251931) at +33. Both last 30 seconds and share category 4's 120-second potion cooldown. The Mage samples the bonus when starting a cast and multiplies it by each component's spell coefficient. Casts spanning an aura boundary may differ from the server.

In the [142-kill snapshot](../../tools/mage_benchmark_kills.json), compare the minimum reported spell power on casts 0.2–27 seconds after each use with the minimum 32–51 seconds afterward. Of the windows containing both samples, 30 of 33 Major pairs had a difference of 47 and both Superior pairs had a difference of 33. Other buffs can affect these differences.

Use the **Supported combat consumables** panel to prepare charges. Empty timing fields allow automatic use at the first legal opportunity. For an explicit opening potion and later mana potion, schedule both as shown below.

```json
{
  "majorSpellblastingPotionCharges": 1,
  "majorManaPotionCharges": 1,
  "manaItemTimings": [
    {"itemKey":"major-spellblasting-potion","timeSeconds":12},
    {"itemKey":"major-mana-potion","timeSeconds":132}
  ]
}
```

Manual timing is a lower bound. A cast in progress or active potion cooldown delays execution. Mana recovery also requires sufficient missing mana.
